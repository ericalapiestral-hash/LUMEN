using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
namespace Lumen {
 internal sealed class DriverPanel:UserControl {
  sealed class Item {public string Key;public NumericUpDown Value;public WorkspaceUi.Switch Toggle;public Label State;public Button Apply;public int Current;public bool Supported;}
  readonly List<Item> items=new List<Item>();readonly BackgroundWorker worker=new BackgroundWorker();readonly Label status;readonly Button refresh;bool queried,closing;string helper;
  public DriverPanel(){Dock=DockStyle.Fill;BackColor=Studio.Bg;ForeColor=Studio.Ink;
   var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(4)};Controls.Add(panel);
   panel.Controls.Add(new Label{Text="GPU 직접 제어",Width=385,Height=40,ForeColor=Studio.Accent,Font=new Font("Malgun Gothic",16,FontStyle.Bold)});
   panel.Controls.Add(Line("AMD Software 앱을 열지 않고 드라이버 API로 설정합니다. GPU/모니터가 각각 하나일 때만 해당 항목을 표시합니다.",62));
   panel.Controls.Add(Line("전역 드라이버 설정이며 앱 종료 후에도 유지됩니다. Anti-Lag와 Chill 등 충돌 설정은 드라이버가 거부할 수 있습니다. 기존 설정을 자동 변경하지 않습니다.",70));
   status=Line("장치 상태 읽기 전",52);panel.Controls.Add(status);refresh=ButtonFor("지원 기능 및 현재 값 확인",delegate{Read();});panel.Controls.Add(refresh);
   panel.Controls.Add(new Label{Text="프레임 및 동기화",Width=385,Height=36,Font=new Font("Malgun Gothic",12,FontStyle.Bold)});Add(panel,"antilag","Anti-Lag · 입력 지연");Add(panel,"chill","Chill · 동적 프레임");Add(panel,"frtc","FRTC · 프레임 제한");Add(panel,"fps","FRTC 최대 FPS");Add(panel,"freesync","FreeSync · 가변 주사율");
   panel.Controls.Add(new Label{Text="드라이버 색상",Width=385,Height=36,Font=new Font("Malgun Gothic",12,FontStyle.Bold)});panel.Controls.Add(Line("드라이버 색상 · 기존 감마 필터와 별개입니다. 이중 보정을 피하려면 화면 필터를 끄세요.",48));
   Add(panel,"brightness","밝기");Add(panel,"contrast","명암");Add(panel,"saturation","채도");Add(panel,"hue","색조");Add(panel,"temperature","색온도 (K)");
   worker.DoWork+=delegate(object sender,DoWorkEventArgs e){var args=(string[])e.Argument;string failure=null;if(args.Length==2){try{Execute(args[0]+" "+args[1]);}catch(Exception ex){failure=ex.Message;}}e.Result=new object[]{Execute("query"),failure};};
   worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){if(closing||IsDisposed)return;refresh.Enabled=true;if(e.Error!=null){status.Text=e.Error.Message;foreach(var it in items){it.Supported=false;it.Apply.Enabled=it.Value.Enabled=false;if(it.Toggle!=null)it.Toggle.Enabled=false;it.State.Text="확인 불가";}return;}var result=(object[])e.Result;Parse((string)result[0]);status.Text=result[1]==null?"드라이버 현재 값 읽기 완료 · 지원되는 항목만 활성화":"적용 실패 · "+result[1];};WorkspaceUi.Cardify(panel,WorkspaceUi.IsHeading);
  }
  static Label Line(string text,int height){return new Label{Text=text,Width=385,Height=height,ForeColor=Studio.Ink,TextAlign=ContentAlignment.MiddleLeft};}
  static Button ButtonFor(string text,EventHandler e){return WorkspaceUi.Button(text,385,e);}
  void Add(FlowLayoutPanel panel,string key,string title){var box=new Panel{Width=385,Height=84,BackColor=Studio.Surface};var it=new Item{Key=key};var label=Line(title,24);label.Location=new Point(8,2);label.Width=365;label.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;box.Controls.Add(label);it.State=Line("지원 확인 전",20);it.State.Location=new Point(8,26);it.State.Width=365;it.State.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;it.State.ForeColor=Studio.Muted;box.Controls.Add(it.State);it.Value=new NumericUpDown{Location=new Point(8,48),Width=115,Minimum=-100000,Maximum=100000,Enabled=false,BackColor=Studio.Bg,ForeColor=Studio.Ink};box.Controls.Add(it.Value);if(key=="antilag"||key=="chill"||key=="frtc"||key=="freesync"){it.Toggle=new WorkspaceUi.Switch{Text="사용",Location=new Point(8,48),Width=115,Height=32,Enabled=false,ForeColor=Studio.Ink};it.Value.Visible=false;box.Controls.Add(it.Toggle);it.Toggle.CheckedChanged+=delegate{it.Value.Value=it.Toggle.Checked?1:0;};}it.Apply=ButtonFor("적용",delegate{Set(it);});it.Apply.Location=new Point(135,48);it.Apply.Size=new Size(110,32);it.Apply.Enabled=false;box.Controls.Add(it.Apply);items.Add(it);panel.Controls.Add(box);}
  void Parse(string data){foreach(var it in items){it.Supported=false;it.State.Text="미지원 / 다중 장치 / 읽기 불가";}foreach(var line in data.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){var p=line.Split('|');if(p.Length!=5)continue;var it=items.Find(x=>x.Key==p[0]);int v,min,max,step;if(it==null||!int.TryParse(p[1],out v)||!int.TryParse(p[2],out min)||!int.TryParse(p[3],out max)||!int.TryParse(p[4],out step)||min>max||v<min||v>max||step<1||min< -100000||max>100000)continue;it.Value.Minimum=-100000;it.Value.Maximum=100000;it.Value.Minimum=min;it.Value.Maximum=max;it.Value.Increment=step;it.Value.Value=v;it.Current=v;if(it.Toggle!=null)it.Toggle.Checked=v==1;it.Supported=true;it.State.Text="현재 "+v+" · 범위 "+min+" ~ "+max+" / 단위 "+step;}foreach(var it in items){it.Apply.Enabled=it.Value.Enabled=it.Supported;if(it.Toggle!=null)it.Toggle.Enabled=it.Supported;}}
  void Set(Item it){if(!it.Supported||worker.IsBusy)return;int v=(int)it.Value.Value;if(v==it.Current)return;if(MessageBox.Show("이 값은 게임 전용이 아닌 드라이버 전역 설정입니다. 적용할까요?","LUMEN GPU",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Start(new[]{it.Key,v.ToString(CultureInfo.InvariantCulture)});}
  public void RefreshOnce(){if(!queried){queried=true;Read();}}
  void Read(){if(!worker.IsBusy)Start(new[]{"query"});}
  void Start(string[] args){if(closing||worker.IsBusy)return;refresh.Enabled=false;foreach(var it in items){it.Apply.Enabled=it.Value.Enabled=false;if(it.Toggle!=null)it.Toggle.Enabled=false;}status.Text="AMD 드라이버 응답 대기 중";worker.RunWorkerAsync(args);}
  string Execute(string args){if(helper==null){using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumen.NativeDriver.exe")){if(stream==null)throw new IOException("GPU 직접 제어 엔진이 포함되지 않은 빌드입니다.");string folder=Path.Combine(UpdateEngine.Home,"native-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);helper=Path.Combine(folder,"LumenNative.exe");using(var f=new FileStream(helper,FileMode.CreateNew))stream.CopyTo(f);}}
   var si=new ProcessStartInfo(helper,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(helper)};using(var p=Process.Start(si)){if(p==null)throw new IOException("GPU 엔진 실행 실패");var output=new System.Text.StringBuilder();p.OutputDataReceived+=delegate(object o,DataReceivedEventArgs e){if(e.Data!=null)output.AppendLine(e.Data);};p.BeginOutputReadLine();p.BeginErrorReadLine();if(!p.WaitForExit(20000)){try{p.Kill();}catch{}throw new IOException("GPU 드라이버 응답 시간 초과");}p.WaitForExit();string data=output.ToString();if(p.ExitCode!=0)throw new IOException(data.Trim());return data;}}
  protected override void Dispose(bool disposing){if(disposing){closing=true;if(!worker.IsBusy&&helper!=null)try{File.Delete(helper);Directory.Delete(Path.GetDirectoryName(helper));}catch{}}base.Dispose(disposing);}
 }
}
