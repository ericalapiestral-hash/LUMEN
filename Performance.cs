using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Lumen {
 internal sealed class PingSummary {
  public int Sent, Received;public double Mean,Jitter,Loss;public long Min,Max;
  internal static PingSummary Calculate(IList<long> data){var p=new PingSummary{Sent=data.Count};long sum=0,prev=-1;double diff=0;int pairs=0;foreach(long n in data){if(n<0){prev=-1;continue;}if(p.Received==0){p.Min=n;p.Max=n;}else{p.Min=Math.Min(p.Min,n);p.Max=Math.Max(p.Max,n);}p.Received++;sum+=n;if(prev>=0){diff+=Math.Abs(n-prev);pairs++;}prev=n;}p.Mean=p.Received==0?0:sum/(double)p.Received;p.Jitter=pairs==0?double.NaN:diff/pairs;p.Loss=p.Sent==0?0:100.0*(p.Sent-p.Received)/p.Sent;return p;}
  public string Display(){return Received==0?"응답 없음 · 손실 "+Loss.ToString("0")+"%":string.Format("평균 {0:0.0} ms  ·  최소/최대 {1}/{2} ms\r\n지터 {3} ms  ·  ICMP 손실 {4:0.0}% ({5}/{6})",Mean,Min,Max,double.IsNaN(Jitter)?"—":Jitter.ToString("0.0"),Loss,Sent-Received,Sent);}
 }
 internal sealed class FrameSummary {
  public int Count; public double Fps,P95,P99,Low1; 
  internal static FrameSummary Calculate(IEnumerable<double> times){var a=times.Where(x=>!double.IsNaN(x)&&!double.IsInfinity(x)&&x>0&&x<=10000).OrderBy(x=>x).ToArray();if(a.Length<2)throw new IOException("유효한 프레임 샘플이 부족합니다.");int n=Math.Max(1,(int)Math.Ceiling(a.Length*.01));return new FrameSummary{Count=a.Length,Fps=1000/a.Average(),P95=a[(int)Math.Ceiling(a.Length*.95)-1],P99=a[(int)Math.Ceiling(a.Length*.99)-1],Low1=1000/a.Skip(a.Length-n).Average()};}
  internal static int Suggest(double p95,int hz,bool vrr){if(double.IsNaN(p95)||p95<=0||hz<30)return 0;int limit=Math.Min(hz-(vrr?3:0),(int)Math.Floor(1000/p95));if(limit<20)return Math.Max(1,limit);return Math.Max(5,limit/5*5);}
  internal static FrameSummary Read(string path,uint pid){var info=new FileInfo(path);if(!info.Exists||info.Length>80*1024*1024)throw new IOException("CSV 파일 없음 또는 크기 초과");var groups=new Dictionary<string,List<double>>(StringComparer.OrdinalIgnoreCase);using(var reader=new StreamReader(path)){var first=reader.ReadLine();if(first==null)throw new IOException("빈 CSV");var header=first.Split(',').Select(x=>x.Trim().Trim('"')).ToArray();int ti=Array.FindIndex(header,x=>x.Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase)||x.Equals("MsBetweenAppPresents",StringComparison.OrdinalIgnoreCase));int pi=Array.FindIndex(header,x=>x.Equals("ProcessID",StringComparison.OrdinalIgnoreCase));int si=Array.FindIndex(header,x=>x.Equals("SwapChainAddress",StringComparison.OrdinalIgnoreCase));if(ti<0)throw new IOException("PresentMon 프레임 간격 열 없음");string line;int rows=0;while((line=reader.ReadLine())!=null){if(++rows>1000000)throw new IOException("CSV 행 수 초과");var cols=line.Split(',');if(ti>=cols.Length||(pi>=cols.Length)||(si>=cols.Length))continue;string p=pi>=0?cols[pi].Trim().Trim('"'):"";if(pid!=0&&p!=pid.ToString(CultureInfo.InvariantCulture))continue;double v;if(!double.TryParse(cols[ti].Trim().Trim('"'),NumberStyles.Float,CultureInfo.InvariantCulture,out v)||double.IsNaN(v)||double.IsInfinity(v)||v<=0||v>10000)continue;string key=p+"|"+(si>=0?cols[si]:"default");List<double> list;if(!groups.TryGetValue(key,out list)){list=new List<double>();groups[key]=list;}list.Add(v);}}if(groups.Count==0)throw new IOException("대상 프로세스의 프레임 데이터 없음");return Calculate(groups.Values.OrderByDescending(x=>x.Count).First());}
 }
 internal sealed class PriorityLease:IDisposable {
  Process process; ProcessPriorityClass original; public string State="꺼짐";
  public bool Active{get{return process!=null;}}
  public bool Start(uint pid){if(process!=null)return false;Process p=null;try{p=Process.GetProcessById((int)pid);if(p.Id==Process.GetCurrentProcess().Id)throw new InvalidOperationException("LUMEN 자체는 변경하지 않습니다.");var old=p.PriorityClass;if(old!=ProcessPriorityClass.Normal){State="기존 우선순위 유지: "+old;return false;}p.PriorityClass=ProcessPriorityClass.AboveNormal;original=old;process=p;p=null;State="Above Normal 적용";return true;}catch(Exception e){State="적용 불가: "+e.Message;return false;}finally{if(p!=null)p.Dispose();}}
  public bool IsFor(uint pid){try{return process!=null&&!process.HasExited&&process.Id==(int)pid;}catch{return false;}}
  public void Dispose(){if(process==null)return;try{if(!process.HasExited&&process.PriorityClass==ProcessPriorityClass.AboveNormal)process.PriorityClass=original;State="원래 우선순위 복원";}catch(Exception ex){State="복원 실패: "+ex.Message;UpdateEngine.Log(State);}finally{process.Dispose();process=null;}}
 }
 internal sealed class TrafficSampler {
  sealed class Counter{public long Sent,Received;public DateTime At;}
  readonly Dictionary<string,Counter> last=new Dictionary<string,Counter>();
  internal static double Mbps(long before,long after,double seconds){return after<before||seconds<=0?double.NaN:(after-before)*8.0/1000000/seconds;}
  public string Read(){var lines=new List<string>();var now=DateTime.UtcNow;var seen=new HashSet<string>();try{foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||(n.NetworkInterfaceType!=NetworkInterfaceType.Ethernet&&n.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211&&n.NetworkInterfaceType!=NetworkInterfaceType.GigabitEthernet))continue;try{var stats=n.GetIPv4Statistics();seen.Add(n.Id);Counter old;string rate="측정 중";if(last.TryGetValue(n.Id,out old)){double dt=(now-old.At).TotalSeconds,up=Mbps(old.Sent,stats.BytesSent,dt),down=Mbps(old.Received,stats.BytesReceived,dt);if(!double.IsNaN(up)&&!double.IsNaN(down))rate=string.Format("↓ {0:0.00} / ↑ {1:0.00} Mbps",down,up);}last[n.Id]=new Counter{Sent=stats.BytesSent,Received=stats.BytesReceived,At=now};lines.Add(n.Name+" · "+rate);}catch{}}foreach(string id in last.Keys.Where(x=>!seen.Contains(x)).ToArray())last.Remove(id);}catch{return "네트워크 송수신량 조회 불가";}return lines.Count==0?"활성 유선/무선 어댑터 없음":string.Join("\r\n",lines.Take(3));}
 }
 internal sealed class PerformancePanel:UserControl {
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  readonly Func<IntPtr> gameWindow; readonly Action openAmd;readonly Action networkBoost; readonly PriorityLease lease=new PriorityLease();
  readonly CheckBox boost,vrr,liveAuto,liveOverlay;readonly NumericUpDown refresh;readonly TextBox host;readonly Label game,priority,ping,frames,cap,compareResult,trafficLabel;readonly TrafficSampler traffic=new TrafficSampler();FrameSummary baseline;uint baselinePid;int comparePhase;string baselineName;readonly Button probe,capture;readonly BackgroundWorker network=new BackgroundWorker();readonly LiveCapture live=new LiveCapture();uint manualPending,livePid;DateTime retryAfter;FrameSummary liveNow;bool suspended;bool lastFailure;public bool AutoPriority{get{return boost.Checked;}set{boost.Checked=value;}}public uint DetectedPid{get{return GamePid();}}public bool AutoMeasure{get{return liveAuto.Checked;}set{liveAuto.Checked=value;}}public bool ShowFrameOverlay{get{return liveOverlay.Checked;}set{liveOverlay.Checked=value;}}public FrameSummary CurrentFrames{get{return liveNow;}}
  DateTime next=DateTime.MinValue;uint attempted;FrameSummary latest;PingSummary recentPing;string recentTarget="";DateTime frameAt,pingAt;WorkspaceUi.CardGrid grid;public bool NetworkVisible{get;private set;}public string FrameValue{get{return liveNow!=null?liveNow.Fps.ToString("0")+" FPS":latest==null?"—":latest.Fps.ToString("0")+" FPS";}}public string FrameDetail{get{return liveNow!=null?"실시간 · 최근 3초":latest==null?"게임 감지 / 측정 대기":"최근 측정 "+frameAt.ToString("HH:mm");}}public string PingValue{get{return recentPing==null?"—":recentPing.Received==0?"응답 없음":recentPing.Mean.ToString("0.0")+" ms";}}public string PingDetail{get{return recentPing==null?"ICMP 측정 전":recentTarget+" · "+pingAt.ToString("HH:mm");}}public string LatestFrameText{get{return liveNow!=null?"FPS · "+liveNow.Fps.ToString("0.0")+" (실시간)":latest==null?"FPS · 측정 전":"FPS · "+latest.Fps.ToString("0.0")+" (최근 측정 "+frameAt.ToString("HH:mm")+")";}}public string LatestPingText{get{return recentPing==null?"핑 · 측정 전":recentPing.Received==0?"ICMP · 응답 없음":"ICMP · "+recentPing.Mean.ToString("0.0")+" ms / "+recentTarget+" ("+pingAt.ToString("HH:mm")+")";}} volatile bool closing; bool refreshing;
  public PerformancePanel(Func<IntPtr> getGame,Action amd,Action net){gameWindow=getGame;openAmd=amd;networkBoost=net;Dock=DockStyle.Fill;BackColor=Studio.Bg;ForeColor=Studio.Ink;
   var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(4)};Controls.Add(panel);
   panel.Controls.Add(Heading("게임 성능",16));panel.Controls.Add(TextLine("게임을 변경하거나 DLL을 삽입하지 않는 성능 도구입니다.",40));
   game=TextLine("게임 대기 중",30);panel.Controls.Add(game);
   panel.Controls.Add(Heading("CPU 우선순위",12));boost=new WorkspaceUi.Switch{Text="게임 CPU 우선순위 Above Normal (선택)",Width=385,Height=30,ForeColor=Studio.Ink};panel.Controls.Add(boost);priority=TextLine("꺼짐 · 게임 종료/옵션 해제 시 복원",48);panel.Controls.Add(priority);boost.CheckedChanged+=delegate{attempted=0;if(!boost.Checked)lease.Dispose();next=DateTime.MinValue;};
   panel.Controls.Add(TextLine("CPU 경합 시 도움이 될 수 있으나 FPS 증가를 보장하지 않습니다. High/Realtime 및 강제 프로세스 종료는 사용하지 않습니다.",62));
   panel.Controls.Add(Heading("실시간 FPS 및 벤치마크",12));
   panel.Controls.Add(TextLine("PresentMon 2.6.1 내장 · 별도 설치 및 경로 선택 불필요. ETW 측정 권한이 필요할 수 있습니다.",58));
   liveAuto=new WorkspaceUi.Switch{Text="게임 감지 시 자동 프레임 측정",Width=385,Height=32,Checked=true,ForeColor=Studio.Ink};panel.Controls.Add(liveAuto);
   liveOverlay=new WorkspaceUi.Switch{Text="게임 위에 FPS / 프레임타임 표시",Width=385,Height=32,Checked=false,ForeColor=Studio.Ink};panel.Controls.Add(liveOverlay);
   liveAuto.CheckedChanged+=delegate{if(!liveAuto.Checked&&live.Running&&!live.Manual)live.Stop();retryAfter=DateTime.MinValue;};
   capture=ButtonFor("현재 게임 15초 측정 (게임으로 돌아가기)",delegate{StartCapture();});panel.Controls.Add(capture);panel.Controls.Add(ButtonFor("A · 최적화 전 15초 측정",delegate{StartComparison(1);}));panel.Controls.Add(ButtonFor("B · 최적화 후 15초 측정",delegate{StartComparison(2);}));compareResult=TextLine("같은 게임·장소·그래픽 옵션에서 A와 B를 측정하세요.",104);panel.Controls.Add(compareResult);panel.Controls.Add(ButtonFor("측정 중지",delegate{liveAuto.Checked=false;manualPending=0;comparePhase=0;live.Stop();}));
   panel.Controls.Add(ButtonFor("PresentMon CSV 불러오기",delegate{using(var d=new OpenFileDialog{Filter="CSV (*.csv)|*.csv"}){if(d.ShowDialog()==DialogResult.OK){try{SetFrames(FrameSummary.Read(d.FileName,0));}catch(Exception e){frames.Text=e.Message;}}}}));
   frames=TextLine("측정 전 · FPS / 1% low / P95 / P99",72);panel.Controls.Add(frames);
   var row=new FlowLayoutPanel{Width=385,Height=37,WrapContents=false};row.Controls.Add(new Label{Text="모니터 Hz",Width=95,Height=26,ForeColor=Studio.Ink});refresh=new NumericUpDown{Minimum=30,Maximum=500,Value=60,Width=70,BackColor=Studio.Surface,ForeColor=Studio.Ink};row.Controls.Add(refresh);vrr=new WorkspaceUi.Switch{Text="FreeSync / VRR",Width=155,Height=30,ForeColor=Studio.Ink};row.Controls.Add(vrr);panel.Controls.Add(row);
   cap=TextLine("측정 후 안정적인 FPS 제한값을 추천합니다.",55);panel.Controls.Add(cap);refresh.ValueChanged+=delegate{RefreshCap();};vrr.CheckedChanged+=delegate{RefreshCap();};
   panel.Controls.Add(ButtonFor("LUMEN GPU 직접 제어 · FreeSync / FPS / Anti-Lag",delegate{openAmd();}));panel.Controls.Add(ButtonFor("Windows 그래픽 설정 열기",delegate{OpenLink("ms-settings:display-advancedgraphics");}));panel.Controls.Add(ButtonFor("Windows 게임 모드 설정 열기",delegate{OpenLink("ms-settings:gaming-gamemode");}));
   panel.Controls.Add(TextLine("추천 제한값은 GPU 직접 제어의 FRTC에서 지원되는 경우 적용하세요. 미지원 시 게임 내 FPS 제한을 사용하세요.",65));
   panel.Controls.Add(Heading("핑 / 지터 / 패킷 손실",12));trafficLabel=TextLine("네트워크 송수신량 · 측정 대기",95);panel.Controls.Add(trafficLabel);panel.Controls.Add(ButtonFor("Wi-Fi 전원 성능 직접 최적화",delegate{networkBoost();}));panel.Controls.Add(TextLine("지원되는 무선 드라이버에서 AC 절전을 줄입니다. 유선 및 게임 서버의 지연은 별개입니다.",55));host=new TextBox{Width=385,BackColor=Studio.Surface,ForeColor=Studio.Ink,Text="1.1.1.1"};panel.Controls.Add(host);panel.Controls.Add(TextLine("테스트 대상 IP 또는 호스트명 · 게임 서버 IP를 알고 있으면 입력하세요. ICMP 결과는 게임 내 UDP 핑과 다를 수 있습니다.",55));
   probe=ButtonFor("네트워크 테스트 (12회)",delegate{StartPing();});panel.Controls.Add(probe);panel.Controls.Add(ButtonFor("기본 게이트웨이 테스트",delegate{try{host.Text=Gateway();StartPing();}catch(Exception e){ping.Text=e.Message;}}));ping=TextLine("측정 전",78);panel.Controls.Add(ping);
   panel.Controls.Add(TextLine("지터/손실이 높으면 유선 연결, 업로드/다운로드 중단, 공유기 부하를 확인하세요. DNS 변경만으로 게임 핑이 줄어들지는 않습니다.",65));
   network.DoWork+=delegate(object o,DoWorkEventArgs e){var data=new List<long>();using(var p=new Ping()){for(int i=0;i<12&&!closing;i++){try{var reply=p.Send((string)e.Argument,1000);data.Add(reply.Status==IPStatus.Success?reply.RoundtripTime:-1);}catch(PingException){data.Add(-1);}if(i<11)Thread.Sleep(250);}}e.Result=PingSummary.Calculate(data);};
   network.RunWorkerCompleted+=delegate(object o,RunWorkerCompletedEventArgs e){if(closing||IsDisposed)return;probe.Enabled=true;if(e.Error!=null)ping.Text=e.Error.Message;else{recentPing=(PingSummary)e.Result;pingAt=DateTime.Now;ping.Text=recentPing.Display();}};
   grid=WorkspaceUi.Cardify(panel,WorkspaceUi.IsHeading);ShowNetwork(false);
  }
  public void JumpTo(string title){if(grid!=null)grid.JumpTo(title);}
  public void ShowNetwork(bool network){NetworkVisible=network;grid.SelectGroups(i=>network?i==3:i!=3);}
  static Label Heading(string text,int size){return new Label{Text=text,Width=385,Height=36,ForeColor=Studio.Accent,Font=new Font("Malgun Gothic",size,FontStyle.Bold)};}
  static Label TextLine(string text,int height){return new Label{Text=text,Width=385,Height=height,ForeColor=Studio.Ink,TextAlign=ContentAlignment.MiddleLeft};}
  static Button ButtonFor(string text,EventHandler click){return WorkspaceUi.Button(text,385,click);}
  static void OpenLink(string url){try{Process.Start(url);}catch(Exception e){MessageBox.Show(e.Message,"LUMEN");}}
  uint GamePid(){uint pid=0;IntPtr h=gameWindow();if(h!=IntPtr.Zero)GetWindowThreadProcessId(h,out pid);return pid;}
  public void Pulse(){if(closing||suspended||UpdateEngine.Smoke||DateTime.UtcNow<next)return;next=DateTime.UtcNow.AddSeconds(1);uint pid=GamePid();string name="";if(pid>0){try{using(var p=Process.GetProcessById((int)pid))name=p.ProcessName;}catch{pid=0;}}
   game.Text=pid==0?"게임 대기 중":"감지 게임 · "+name+" (PID "+pid+")";
   if(lease.Active&&!lease.IsFor(pid))lease.Dispose();
   if(pid==0)attempted=0;
   if(boost.Checked&&pid!=0&&attempted!=pid){attempted=pid;lease.Start(pid);}
   priority.Text=boost.Checked?lease.State:lease.Active?lease.State:"꺼짐 · 기존 우선순위 유지";if(NetworkVisible&&Visible)trafficLabel.Text=traffic.Read();PulseCapture(pid);
  }
  void StartPing(){if(network.IsBusy||closing)return;string target=host.Text.Trim();IPAddress address;if(!IPAddress.TryParse(target,out address)&&Uri.CheckHostName(target)!=UriHostNameType.Dns){ping.Text="IP 또는 호스트 이름을 입력하세요.";return;}probe.Enabled=false;recentTarget=target;recentPing=null;ping.Text="ICMP 측정 중 · "+target;network.RunWorkerAsync(target);}
  static string Gateway(){foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;foreach(var g in n.GetIPProperties().GatewayAddresses){if(g.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&!g.Address.Equals(IPAddress.Any))return g.Address.ToString();}}throw new IOException("IPv4 기본 게이트웨이를 찾지 못했습니다.");}
  void StartCapture(){comparePhase=0;QueueCapture();}
  void StartComparison(int phase){uint pid=GamePid();if(pid==0){compareResult.Text="게임을 먼저 실행하세요.";return;}if(phase==2&&(baseline==null||baselinePid!=pid)){compareResult.Text="같은 게임 프로세스에서 A를 먼저 측정하세요.";return;}if(live.Running&&live.Manual||manualPending!=0){compareResult.Text="현재 수동 측정이 끝난 뒤 다시 시도하세요.";return;}comparePhase=phase;compareResult.Text=(phase==1?"A":"B")+" 측정 준비 · 같은 게임 장면으로 돌아가세요.";QueueCapture();}
  void QueueCapture(){if(closing||suspended)return;uint pid=GamePid();if(pid==0){frames.Text="게임을 먼저 실행하세요.";return;}manualPending=pid;retryAfter=DateTime.MinValue;if(live.Running)live.Stop();frames.Text="15초 측정 준비 · 게임으로 돌아가세요.";capture.Enabled=false;}
  void PulseCapture(uint pid){if(suspended||UpdateEngine.Smoke)return;
   if(livePid!=pid){if(baselinePid!=pid){baseline=null;baselinePid=0;compareResult.Text="게임 변경 · 비교를 다시 시작하세요.";}if(manualPending!=pid)comparePhase=0;livePid=pid;liveNow=null;latest=null;retryAfter=DateTime.MinValue;lastFailure=false;if(live.Running&&live.Target!=pid)live.Stop();if(manualPending!=pid)manualPending=0;}
   if(pid==0){if(live.Running)live.Stop();liveNow=null;capture.Enabled=true;frames.Text="게임 대기 중 · 자동 측정 대기";return;}
   if(live.Running){liveNow=live.Target==pid?live.Snapshot():null;frames.Text=liveNow==null?live.Status:string.Format("실시간 {0:0.0} FPS · 1% low {1:0.0} FPS\r\nP95 {2:0.0} ms · P99 {3:0.0} ms\r\n최근 3초 · {4}개 프레임",liveNow.Fps,liveNow.Low1,liveNow.P95,liveNow.P99,liveNow.Count);if(liveNow!=null&&!live.Manual){latest=liveNow;frameAt=DateTime.Now;RefreshCap();}return;}
   liveNow=null;var final=live.TakeFinal();if(final!=null&&live.Target==pid){SetFrames(final);if(comparePhase==1){baseline=final;baselinePid=pid;compareResult.Text=string.Format("A 저장 · {0:0.0} FPS / 1% low {1:0.0} / P95 {2:0.0} ms\r\n최적화 적용 후 같은 장면에서 B 측정",final.Fps,final.Low1,final.P95);}else if(comparePhase==2&&baseline!=null&&baselinePid==pid)compareResult.Text=CompareFrames(baseline,final);comparePhase=0;}
   if(live.Failed&&!lastFailure){if(comparePhase!=0&&manualPending==0){compareResult.Text="비교 측정 실패 · 다시 측정하세요.";comparePhase=0;}lastFailure=true;retryAfter=DateTime.UtcNow.AddSeconds(30);frames.Text=live.Status+" · 30초 후 재시도";}
   capture.Enabled=true;
   if(manualPending==pid){manualPending=0;lastFailure=false;live.Start(pid,true);capture.Enabled=false;return;}
   if(liveAuto.Checked&&DateTime.UtcNow>=retryAfter){lastFailure=false;live.Start(pid,false);}
  }
  internal static string CompareFrames(FrameSummary a,FrameSummary b){return string.Format("A → B (15초씩)\r\n평균 FPS {0:0.0} → {1:0.0} ({2:+0.0;-0.0;0.0}%)\r\n1% low {3:0.0} → {4:0.0} ({5:+0.0;-0.0;0.0}%)\r\nP95 {6:0.0} → {7:0.0} ms (낮을수록 좋음)",a.Fps,b.Fps,100*(b.Fps/a.Fps-1),a.Low1,b.Low1,100*(b.Low1/a.Low1-1),a.P95,b.P95);}
  void SetFrames(FrameSummary f){latest=f;frameAt=DateTime.Now;frames.Text=string.Format("평균 {0:0.0} FPS · 1% low {1:0.0} FPS\r\nP95 {2:0.0} ms · P99 {3:0.0} ms\r\n프레임 샘플 {4}",f.Fps,f.Low1,f.P95,f.P99,f.Count);RefreshCap();}
  void RefreshCap(){if(latest==null)return;int n=FrameSummary.Suggest(latest.P95,(int)refresh.Value,vrr.Checked);cap.Text="추천 FPS 제한: "+n+" FPS · P95 기준 보수적 추정\r\n게임 설정에서 적용 후 다시 측정하세요.";}
  public void Shutdown(){suspended=true;manualPending=0;comparePhase=0;live.Shutdown();lease.Dispose();attempted=0;}
  public void Resume(){suspended=false;next=DateTime.MinValue;attempted=0;}
  protected override void Dispose(bool disposing){if(disposing){closing=true;live.Shutdown();lease.Dispose();}base.Dispose(disposing);}
 }
}
