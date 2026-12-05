using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Lumen {
 internal sealed class LiveCsv {
  readonly uint pid; readonly object gate=new object();int time=-1,process=-1,swap=-1;readonly Dictionary<string,Queue<Sample>> groups=new Dictionary<string,Queue<Sample>>();readonly Dictionary<string,List<double>> all=new Dictionary<string,List<double>>();readonly bool keepAll;struct Sample{public DateTime At;public double Ms;}
  public LiveCsv(uint target,bool benchmark){pid=target;keepAll=benchmark;}
  internal void Feed(string line,DateTime now){if(string.IsNullOrWhiteSpace(line)||line.Length>16384)return;var a=line.Split(',').Select(x=>x.Trim().Trim('"')).ToArray();lock(gate){if(time<0){time=Array.FindIndex(a,x=>x.Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase)||x.Equals("MsBetweenAppPresents",StringComparison.OrdinalIgnoreCase));process=Array.FindIndex(a,x=>x.Equals("ProcessID",StringComparison.OrdinalIgnoreCase));swap=Array.FindIndex(a,x=>x.Equals("SwapChainAddress",StringComparison.OrdinalIgnoreCase));return;}if(process<0||time>=a.Length||process>=a.Length||swap>=a.Length||a[process]!=pid.ToString(CultureInfo.InvariantCulture))return;double ms;if(!double.TryParse(a[time],NumberStyles.Float,CultureInfo.InvariantCulture,out ms)||double.IsNaN(ms)||double.IsInfinity(ms)||ms<=0||ms>10000)return;string key=swap<0?"default":a[swap];Queue<Sample> q;if(!groups.TryGetValue(key,out q)){if(groups.Count>=64)return;q=new Queue<Sample>();groups[key]=q;}q.Enqueue(new Sample{At=now,Ms=ms});while(q.Count>8192||(q.Count>0&&(now-q.Peek().At).TotalSeconds>3))q.Dequeue();if(keepAll){List<double> v;if(!all.TryGetValue(key,out v)){v=new List<double>();all[key]=v;}if(v.Count<120000)v.Add(ms);}}}
  internal FrameSummary Snapshot(DateTime now){lock(gate){foreach(var q in groups.Values)while(q.Count>0&&(now-q.Peek().At).TotalSeconds>3)q.Dequeue();var best=groups.Values.OrderByDescending(q=>q.Count).FirstOrDefault();if(best==null||best.Count<2||(now-best.Last().At).TotalSeconds>2)return null;return FrameSummary.Calculate(best.Select(x=>x.Ms));}}
  internal FrameSummary Complete(){lock(gate){var best=all.Values.OrderByDescending(v=>v.Count).FirstOrDefault();return best==null||best.Count<2?null:FrameSummary.Calculate(best);}}
 }
 internal sealed class EmbeddedPresentMon {
  internal const string Version="2.6.1",Digest="809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a";
  internal static bool Available{get{using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumen.PresentMon.exe"))return s!=null;}}
  internal static string Extract(){string dir=Path.Combine(UpdateEngine.Home,"presentmon-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string exe=Path.Combine(dir,"PresentMon.exe");try{using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumen.PresentMon.exe")){if(s==null)throw new IOException("내장 PresentMon 엔진 없음");using(var f=new FileStream(exe,FileMode.CreateNew))s.CopyTo(f);}if(!string.Equals(UpdateEngine.Hash(exe),Digest,StringComparison.OrdinalIgnoreCase))throw new IOException("PresentMon SHA-256 검증 실패");using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumen.PresentMon.License")){if(s==null)throw new IOException("PresentMon 라이선스 없음");using(var f=new FileStream(Path.Combine(dir,"LICENSE.txt"),FileMode.CreateNew))s.CopyTo(f);}return exe;}catch{try{Directory.Delete(dir,true);}catch{}throw;}}
  internal static void Remove(string exe){if(string.IsNullOrEmpty(exe))return;try{File.Delete(exe);File.Delete(Path.Combine(Path.GetDirectoryName(exe),"LICENSE.txt"));Directory.Delete(Path.GetDirectoryName(exe));}catch{}}
 }
 internal sealed class LiveCapture {
  readonly object gate=new object();Thread thread;volatile bool stop;LiveCsv csv;string status="측정 대기";FrameSummary final;bool running,manual;uint target;bool failed;string exe;
  public bool Running{get{lock(gate)return running;}}public bool Manual{get{lock(gate)return manual;}}public uint Target{get{lock(gate)return target;}}public bool Failed{get{lock(gate)return failed;}}public string Status{get{lock(gate)return status;}}
  public FrameSummary Snapshot(){LiveCsv p;lock(gate)p=csv;return p==null?null:p.Snapshot(DateTime.UtcNow);}
  public FrameSummary TakeFinal(){lock(gate){var f=final;final=null;return f;}}
  public bool Start(uint pid,bool benchmark){lock(gate){if(running||pid==0)return false;stop=false;failed=false;final=null;target=pid;manual=benchmark;csv=new LiveCsv(pid,benchmark);running=true;status=benchmark?"15초 측정 준비":"실시간 측정 준비";thread=new Thread(()=>Run(pid,benchmark,csv)){IsBackground=true,Name="LUMEN PresentMon"};thread.Start();return true;}}
  void State(string s){lock(gate)status=s;}
  static ProcessStartInfo Info(string file,string args){return new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(file)};}
  void StopSession(string session){try{using(var p=Process.Start(new ProcessStartInfo(exe,"--session_name "+session+" --terminate_existing_session"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)})){if(p!=null&&!p.WaitForExit(2000))p.Kill();}}catch{}}
  void Run(uint pid,bool benchmark,LiveCsv parser){string session="LUMEN-"+Guid.NewGuid().ToString("N");bool bad=false;try{if(exe==null)exe=EmbeddedPresentMon.Extract();if(stop)return;string args="--process_id "+pid+" --output_stdout --v1_metrics --no_console_stats --session_name "+session+" --terminate_on_proc_exit --timed "+(benchmark?"15":"60")+" --terminate_after_timed"+(benchmark?" --delay 3":"");
    using(var p=new Process{StartInfo=Info(exe,args)}){var errors=new System.Text.StringBuilder();p.OutputDataReceived+=delegate(object o,DataReceivedEventArgs e){if(e.Data!=null)parser.Feed(e.Data,DateTime.UtcNow);};p.ErrorDataReceived+=delegate(object o,DataReceivedEventArgs e){if(e.Data!=null&&errors.Length<2000)errors.AppendLine(e.Data);};if(!p.Start())throw new IOException("측정 엔진 실행 실패");p.BeginOutputReadLine();p.BeginErrorReadLine();State(benchmark?"3초 후 15초 측정 중":"실시간 프레임 수집 중");var clock=Stopwatch.StartNew();while(!p.WaitForExit(150)){if(stop||clock.ElapsedMilliseconds>(benchmark?35000:75000)){StopSession(session);if(!p.WaitForExit(2000))p.Kill();if(!stop)throw new IOException("측정 시간 초과");break;}}p.WaitForExit();if(!stop&&p.ExitCode!=0)throw new IOException("PresentMon 오류 "+p.ExitCode+" · ETW 권한 확인\r\n"+errors.ToString().Trim());}
    if(!stop&&benchmark){var f=parser.Complete();if(f==null)throw new IOException("유효한 프레임 데이터 없음");lock(gate)final=f;}
    if(!stop&&!benchmark&&parser.Snapshot(DateTime.UtcNow)==null)throw new IOException("프레임 데이터 없음 · 게임 렌더링 및 ETW 권한 확인");
    State(stop?"측정 중지":"측정 완료");
   }catch(Exception ex){bad=!stop;State(stop?"측정 중지":ex.Message);if(bad)UpdateEngine.Log("PresentMon: "+ex.Message);}finally{lock(gate){running=false;failed=bad;csv=null;}}}
  public void Stop(){stop=true;}
  public void Shutdown(){Stop();Thread t;lock(gate)t=thread;if(t!=null&&t.IsAlive)t.Join(5000);if(t==null||!t.IsAlive){EmbeddedPresentMon.Remove(exe);exe=null;}}
 }
}
