using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml;

namespace Lumen {
 static class Program {
  [STAThread] static void Main(string[] args){
   if(args.Length==1&&args[0]=="--self-test"){Environment.ExitCode=SelfTest.Run();return;}
   if(args.Length==1&&args[0]=="--update-integration-test"){Environment.ExitCode=UpdateEngine.IntegrationTest();return;}
   bool overlayTest=args.Length==1&&args[0]=="--overlay-smoke-test";UpdateEngine.Smoke=overlayTest||(args.Length==1&&args[0]=="--update-smoke-test");
   UpdateEngine.CleanupHelper(args);bool created;using(var m=new System.Threading.Mutex(true,UpdateEngine.Smoke?"Local\\LUMEN_SMOKE_"+Guid.NewGuid().ToString("N"):"Local\\LUMEN_100",out created)){
    if(!created){MessageBox.Show("LUMEN이 이미 실행 중입니다.");return;}
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    using(var studio=new Studio()){studio.Shown+=delegate{studio.BeginInvoke((MethodInvoker)delegate{if(overlayTest){try{Environment.ExitCode=studio.TestOverlay()?0:31;}catch{Environment.ExitCode=32;}}else UpdateEngine.ReportReady();if(UpdateEngine.Smoke)studio.ExitSmoke();});};Application.Run(studio);}
   }
  }
 }
 static class Tone {
  public static readonly string[] Names={"밝기","감마","명암","암부 보정","하이라이트","색온도 (따뜻함)","빨강","초록","파랑"};
  public static readonly int[] Min={-30,80,-35,0,-35,-30,-20,-20,-20},Max={45,145,35,75,35,30,20,20,20},Default={0,100,0,0,0,0,0,0,0};
  public static readonly string[] Presets={"원본","배틀그라운드 · 밝은 암부","원신 · 자연스러운 색","일반 FPS","야간 · 따뜻한 색","부드러운 명암"};
  public static readonly int[][] PresetValues={new[]{0,100,0,0,0,0,0,0,0},new[]{10,125,5,42,0,0,0,0,0},new[]{5,110,12,10,3,3,0,0,0},new[]{8,120,8,30,0,0,0,0,0},new[]{-8,105,-8,12,-8,20,0,0,0},new[]{4,115,-18,25,-8,0,0,0,0}};
  public static int[] Copy(int[] a){return (int[])a.Clone();}
  public static double Eval(double x,int ch,int[] v){double y=Math.Pow(x,100.0/v[1]);y+=v[0]/100.0*y*(1-y);y+=v[3]/100.0*y*(1-y)*(1-y);y+=v[4]/100.0*y*y*(1-y);y+=v[2]/100.0*y*(1-y)*(2*y-1);
   double temp=v[5]/100.0; double k=(ch==0?temp:ch==1?temp*0.15:-temp)+v[6+ch]/100.0; y+=k*y*(1-y);return Math.Max(0,Math.Min(1,y));}
  public static string Pack(int[] v){return string.Join(",",Array.ConvertAll(v,x=>x.ToString(CultureInfo.InvariantCulture)));}
  public static int[] Parse(string s){var a=s.Split(',');var v=Copy(Default);for(int i=0;i<v.Length&&i<a.Length;i++){int n;if(int.TryParse(a[i],out n))v[i]=Math.Max(Min[i],Math.Min(Max[i],n));}return v;}
 }
 sealed class Gamma : IDisposable {
  [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateDC(string driver,string device,string output,IntPtr init);
  [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
  [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr dc,[Out] ushort[] ramp);
  [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr dc,[In] ushort[] ramp);
  public string Name; public bool Available,Changed; ushort[] original=new ushort[768], expected; public string Verification="미확인";
  public Gamma(string name){Name=name;IntPtr dc=CreateDC("DISPLAY",Name,null,IntPtr.Zero);if(dc==IntPtr.Zero)return;try{Available=GetDeviceGammaRamp(dc,original);}finally{DeleteDC(dc);}}
  public static bool Similar(ushort[] a,ushort[] b){if(a==null||b==null||a.Length!=b.Length||a.Length==0)return false;long sum=0;for(int i=0;i<a.Length;i++){int d=Math.Abs((int)a[i]-b[i]);if(d>1024)return false;sum+=d;}return sum<=256L*a.Length;}
  public bool Verify(){var actual=new ushort[768];IntPtr dc=CreateDC("DISPLAY",Name,null,IntPtr.Zero);if(dc==IntPtr.Zero){Verification="읽기 실패";return false;}bool read;try{read=GetDeviceGammaRamp(dc,actual);}finally{DeleteDC(dc);}bool ok=read&&Similar(expected,actual);Verification=!read?"읽기 실패":ok?"감마값 일치":"감마값 불일치";return ok;}
  bool Set(ushort[] a){IntPtr dc=CreateDC("DISPLAY",Name,null,IntPtr.Zero);if(dc==IntPtr.Zero)return false;try{return SetDeviceGammaRamp(dc,a);}finally{DeleteDC(dc);}}
  public bool Apply(int[] values){if(!Available)return false;var a=new ushort[768];for(int ch=0;ch<3;ch++){for(int i=0;i<256;i++){double f=Tone.Eval(i/255.0,ch,values)*255;int lo=(int)Math.Floor(f),hi=Math.Min(lo+1,255);a[ch*256+i]=(ushort)Math.Round(original[ch*256+lo]+(original[ch*256+hi]-original[ch*256+lo])*(f-lo));}}expected=a;bool ok=Set(a);if(ok)Changed=true;else Verification="요청 거부";return ok;}
  public bool Restore(){if(!Changed)return true;bool ok=Set(original);if(ok){Changed=false;expected=null;Verification="원본 복원 요청";}return ok;}
  public void Dispose(){Restore();}
 }
 class Studio : Form {
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
  [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int command);
  [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
  [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
  internal static readonly Color Bg=Color.FromArgb(15,18,25),Surface=Color.FromArgb(25,30,41),Ink=Color.FromArgb(238,242,250),Muted=Color.FromArgb(164,176,196),Accent=Color.FromArgb(124,164,255);
  StudioSlider[] tracks=new StudioSlider[9];Label[] nums=new Label[9];Label status,context,scopeState,engineState,monitorState; Panel nav,body,colors,config; Button filterNav,settingsNav; Size desktopSize=new Size(770,760); OverlayView overlayView; IntPtr overlayTarget; DateTime nextVerify=DateTime.MinValue; int retryCount; bool verifyPending; IntPtr observedForeground,profileWindow; DateTime settleUntil=DateTime.MinValue; string previousContext="",diagnosticState="보정 꺼짐";Button toggle,compare,overlayBtn;ComboBox preset,monitor,profile;CheckBox auto,autoload,autoUpdate,hotNotice,keepOnSwitch;TextBox games;Curve graph;NotifyIcon tray;Timer timer;
  Dictionary<string,int[]> profiles=new Dictionary<string,int[]>(StringComparer.OrdinalIgnoreCase);Dictionary<int,bool> keys=new Dictionary<int,bool>();
  int[] vals=Tone.Copy(Tone.Default);bool updating,enabled,comparing,overlay,quitting,uiReady;string activeGame="",lastKey="",lastError="",foregroundName="";IntPtr lastGameWindow;Gamma device;string settings=Path.Combine(UpdateEngine.Home,"settings-v2.xml");
  public Studio(){Text="LUMEN 4.3.1.1 | Game Color Studio";BackColor=Bg;ForeColor=Ink;Font=new Font("Malgun Gothic",9F);AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterScreen;ClientSize=desktopSize;MinimumSize=new Size(440,500);Icon=SystemIcons.Application;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(16),BackColor=Bg};shell.RowStyles.Add(new RowStyle(SizeType.Absolute,96));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,74));Controls.Add(shell);
   var head=new Panel{Dock=DockStyle.Fill};shell.Controls.Add(head,0,0);head.Controls.Add(L("LUMEN",3,0,260,42,25,Ink));head.Controls.Add(L("S T U D I O   /   4.3.1",5,44,410,20,9,Muted));context=L("대기 중",5,66,650,23,10,Accent);head.Controls.Add(context);
   var workspace=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.Controls.Add(workspace,0,1);
   nav=new Panel{Dock=DockStyle.Fill,BackColor=Surface,Margin=new Padding(0,0,12,0)};workspace.Controls.Add(nav,0,0);
   var nf=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(10),AutoScroll=true};nav.Controls.Add(nf);
   nf.Controls.Add(new Label{Text="WORKSPACE",Width=140,Height=28,ForeColor=Muted,Font=new Font("Segoe UI",9,FontStyle.Bold)});
   filterNav=B("화면 필터",140,delegate{ShowPage(false);});settingsNav=B("게임 / 설정",140,delegate{ShowPage(true);});nf.Controls.Add(filterNav);nf.Controls.Add(settingsNav);
   nf.Controls.Add(new Label{Text="LIVE STATUS",Width=140,Height=32,ForeColor=Muted,Font=new Font("Segoe UI",9,FontStyle.Bold),Margin=new Padding(3,16,3,0)});
   scopeState=new Label{Width=140,Height=45,ForeColor=Ink};engineState=new Label{Width=140,Height=72,ForeColor=Accent};monitorState=new Label{Width=140,Height=48,ForeColor=Muted};nf.Controls.Add(scopeState);nf.Controls.Add(engineState);nf.Controls.Add(monitorState);
   nf.Controls.Add(B("진단 정보 복사",140,delegate{CopyDiagnostics();}));nf.Controls.Add(B("AMD Software",140,delegate{OpenAMD();}));
   nf.Controls.Add(new Label{Text="Alt + Z  패널\r\nCtrl + Alt + F10\r\n원본 복원",Width=140,Height=72,ForeColor=Muted});
   body=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};workspace.Controls.Add(body,1,0);colors=Page("화면 필터");config=Page("게임 / 설정");body.Controls.Add(config);body.Controls.Add(colors);
   var stack=Stack();colors.Controls.Add(stack);
   stack.Controls.Add(new Label{Text="화면 필터",Width=382,Height=36,Font=new Font("Malgun Gothic",16,FontStyle.Bold),ForeColor=Ink});
   stack.Controls.Add(Help("프리셋 선택 → 보정 켜기 · 적용 범위를 확인하세요.",35));
   var quick=new FlowLayoutPanel{Width=382,Height=39,WrapContents=false};quick.Controls.Add(B("적용 범위 전환",178,delegate{auto.Checked=!auto.Checked;lastKey="";Tick();SaveSettings();}));quick.Controls.Add(B("원본 비교",178,delegate{Compare();}));stack.Controls.Add(quick);
   preset=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=382,BackColor=Surface,ForeColor=Ink};preset.Items.AddRange(Tone.Presets);preset.Items.Add("사용자 설정");preset.SelectedIndex=0;stack.Controls.Add(preset);preset.SelectedIndexChanged+=delegate{if(!updating&&preset.SelectedIndex>=0&&preset.SelectedIndex<Tone.PresetValues.Length)SetValues(Tone.PresetValues[preset.SelectedIndex],false);};
   graph=new Curve{Size=new Size(382,112),Margin=new Padding(3,5,3,6)};stack.Controls.Add(graph);
   for(int i=0;i<tracks.Length;i++){int idx=i;var line=new Panel{Width=382,Height=43,BackColor=Surface,Margin=new Padding(3,2,3,2)};line.Controls.Add(L(Tone.Names[i],8,1,280,20,9,Ink));nums[i]=L("",305,1,68,20,9,Accent);nums[i].TextAlign=ContentAlignment.MiddleRight;line.Controls.Add(nums[i]);tracks[i]=new StudioSlider{Location=new Point(8,22),Size=new Size(364,20),Minimum=Tone.Min[i],Maximum=Tone.Max[i],Value=Tone.Default[i],BackColor=Surface,AccessibleName=Tone.Names[i]};line.Height=50;line.Controls.Add(tracks[i]);stack.Controls.Add(line);tracks[i].ValueChanged+=delegate{if(updating)return;vals[idx]=tracks[idx].Value;updating=true;preset.SelectedIndex=Tone.PresetValues.Length;updating=false;RefreshUI();lastKey="";};}
   var buttons=new FlowLayoutPanel{Width=382,Height=39,WrapContents=false};buttons.Controls.Add(B("필터 초기화",120,delegate{SetValues(Tone.Default,true);}));buttons.Controls.Add(B("이전 프리셋",120,delegate{Cycle(-1);}));buttons.Controls.Add(B("다음 프리셋",120,delegate{Cycle(1);}));stack.Controls.Add(buttons);
   var cfg=Stack();config.Controls.Add(cfg);cfg.Controls.Add(new Label{Text="게임 및 설정",Width=382,Height=36,Font=new Font("Malgun Gothic",16,FontStyle.Bold),ForeColor=Ink});cfg.Controls.Add(Section("게임 자동 적용"));auto=new CheckBox{Text="등록된 게임이 활성화될 때만 적용",Width=382,Height=28,Checked=false,ForeColor=Ink};cfg.Controls.Add(auto);auto.CheckedChanged+=delegate{lastKey="";};keepOnSwitch=new CheckBox{Text="Alt+Tab 중에도 게임 보정 유지 (모니터 전체)",Width=382,Height=30,Checked=true,ForeColor=Ink};cfg.Controls.Add(keepOnSwitch);keepOnSwitch.CheckedChanged+=delegate{lastKey="";};cfg.Controls.Add(Help("게임 종료 시 원본으로 복원합니다. 체크 해제 시 게임 밖에서는 원본으로 표시됩니다.",45));autoload=new CheckBox{Text="게임별 저장 프로필 자동 불러오기",Width=382,Height=28,Checked=true,ForeColor=Ink};cfg.Controls.Add(autoload);
   cfg.Controls.Add(Help("대상 실행 파일 이름 (쉼표 또는 줄바꿈으로 구분)"));games=new TextBox{Width=382,Height=65,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Surface,ForeColor=Ink,Text="TslGame.exe, GenshinImpact.exe, YuanShen.exe"};cfg.Controls.Add(games);games.TextChanged+=delegate{lastKey="";UpdateProfiles();};
   cfg.Controls.Add(B("최근 감지한 창을 대상에 추가",382,delegate{if(string.IsNullOrEmpty(foregroundName)){Say("감지된 외부 창이 없습니다.");return;}if(!IsGame(foregroundName)){games.Text=games.Text.Trim().TrimEnd(',')+", "+foregroundName+".exe";}Say("대상 추가: "+foregroundName);}));
   cfg.Controls.Add(B("실행 중인 창 직접 선택",382,delegate{ChooseGame();}));cfg.Controls.Add(Section("게임별 프로필"));profile=new ComboBox{Width=382,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Surface,ForeColor=Ink};cfg.Controls.Add(profile);
   var pb=new FlowLayoutPanel{Width=382,Height=39,WrapContents=false};pb.Controls.Add(B("저장",120,delegate{ProfileAction(0);}));pb.Controls.Add(B("불러오기",120,delegate{ProfileAction(1);}));pb.Controls.Add(B("삭제",120,delegate{ProfileAction(2);}));cfg.Controls.Add(pb);cfg.Controls.Add(B("프로필 전체 백업",382,delegate{ExportSettings();}));cfg.Controls.Add(B("프로필 백업 복원",382,delegate{ImportSettings();}));
   cfg.Controls.Add(Section("모니터 선택"));monitor=new ComboBox{Width=382,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Surface,ForeColor=Ink};cfg.Controls.Add(monitor);RefreshMonitors(null);monitor.SelectedIndexChanged+=delegate{lastKey="";};cfg.Controls.Add(B("모니터 목록 새로고침",382,delegate{RefreshMonitors(monitor.SelectedItem as string);lastKey="";}));
   cfg.Controls.Add(Section("진단 및 호환성"));cfg.Controls.Add(Help("Windows GDI / SDR · 감마값 읽기 확인은 실제 게임 화면 반영을 보장하지 않습니다.",55));cfg.Controls.Add(B("진단 정보 복사",382,delegate{CopyDiagnostics();}));cfg.Controls.Add(B("바탕화면 테스트 방법",382,delegate{MessageBox.Show("적용 범위를 전체 화면으로 설정하고 밝은 프리셋과 보정 켜기를 누르세요. 바탕화면만 변하면 게임이나 드라이버가 감마를 제한하는 것입니다. HDR을 끄고 AMD Software 사용자 지정 색상을 확인하세요.","LUMEN 진단");}));cfg.Controls.Add(Section("오버레이 / 전역 단축키"));cfg.Controls.Add(Help("게임 포커스를 유지하는 별도 패널입니다. 게임이 마우스를 잠그면 키보드 단축키를 사용하세요. 독점 전체화면에서는 패널이 보이지 않을 수 있습니다.",68));cfg.Controls.Add(Help("Alt + Z 또는 Ctrl + Alt + F6 : 오버레이\r\nCtrl + Alt + F9 : 보정 켜기 / 끄기\r\nCtrl + Alt + F10 : 즉시 원본 복원\r\nCtrl + Alt + F8 : 원본 비교 전환\r\nCtrl + Alt + F7 : 다음 프리셋\r\nAlt+Z / Ctrl+Alt+F6 : 오버레이 닫기",125));
   cfg.Controls.Add(Help("전체화면 단축키: Ctrl+Alt+↑/↓ 밝기, ←/→ 암부, PgUp/PgDn 감마. 화면 보정 지원 여부는 게임/드라이버에 따라 다릅니다.",70));cfg.Controls.Add(Help("Ctrl+Alt+Home : 조절 항목 순환 / Insert : 증가 / Delete : 감소. Ctrl+Alt+End : 현재 항목 초기화.",65));
   hotNotice=new CheckBox{Text="전체화면 조절 알림 (Windows 알림)",Width=382,Height=28,Checked=false,ForeColor=Ink};cfg.Controls.Add(hotNotice);
   autoUpdate=new CheckBox{Text="시작 시 새 버전 자동 확인",Width=382,Height=28,Checked=true,ForeColor=Ink};cfg.Controls.Add(autoUpdate);
   cfg.Controls.Add(B("GitHub 업데이트 확인",382,delegate{CheckUpdate(true);}));cfg.Controls.Add(B("업데이트 다운로드 취소",382,delegate{if(downloading){cancelDownload=true;Say("업데이트 취소 중");}}));cfg.Controls.Add(B("실행 파일 / 복구 위치 확인",382,delegate{MessageBox.Show(UpdateEngine.CurrentLocation(),"LUMEN 경로 진단");}));cfg.Controls.Add(B("업데이트 로그 열기",382,delegate{try{if(!File.Exists(UpdateEngine.LogPath))UpdateEngine.Log("No previous updates");Process.Start("notepad.exe","\""+UpdateEngine.LogPath+"\"");}catch(Exception ex){Say(ex.Message);}}));cfg.Controls.Add(B("GitHub 릴리스 페이지 열기",382,delegate{try{Process.Start("https://github.com/ericalapiestral-hash/LUMEN/releases");}catch(Exception ex){Say(ex.Message);}}));cfg.Controls.Add(B("현재 필터 다시 적용",382,delegate{lastKey="";Tick();}));cfg.Controls.Add(B("단축키 등록 상태 확인",382,delegate{var t="";foreach(var kv in keys)t+=HotName(kv.Key)+": "+(kv.Value?"등록 성공":"등록 실패 (다른 앱과 충돌 가능)")+"\r\n";MessageBox.Show(t,"LUMEN 단축키");}));cfg.Controls.Add(B("설정 저장",382,delegate{if(SaveSettings())Say("설정 저장 완료");}));cfg.Controls.Add(B("AMD Software 열기 (설치된 경우)",382,delegate{OpenAMD();}));cfg.Controls.Add(Help("채도·색조·선명도는 호환 싱글 플레이 게임의 별도 LUMEN.fx 필터 또는 AMD Software에서 조절하세요.",45));
   var foot=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2};foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,34));foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));foot.RowStyles.Add(new RowStyle(SizeType.Absolute,37));foot.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.Controls.Add(foot,0,2);toggle=B("보정 켜기",130,delegate{SetEnabled(!enabled);});toggle.BackColor=Accent;toggle.ForeColor=Bg;compare=B("원본 비교",130,delegate{Compare();});overlayBtn=B("게임 오버레이",130,delegate{ToggleOverlay();});foreach(var b in new[]{toggle,compare,overlayBtn})b.Dock=DockStyle.Fill;foot.Controls.Add(toggle,0,0);foot.Controls.Add(compare,1,0);foot.Controls.Add(overlayBtn,2,0);status=new Label{Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};foot.Controls.Add(status,0,1);foot.SetColumnSpan(status,3);
   tray=new NotifyIcon{Icon=SystemIcons.Application,Visible=true,Text="LUMEN 4.3.1"};var menu=new ContextMenuStrip();menu.Items.Add("설정 열기",null,delegate{OpenDesktop();});menu.Items.Add("게임 오버레이",null,delegate{ToggleOverlay();});menu.Items.Add("보정 전환",null,delegate{SetEnabled(!enabled);});menu.Items.Add("원본 복원",null,delegate{SetEnabled(false);});menu.Items.Add("업데이트 확인",null,delegate{CheckUpdate(true);});menu.Items.Add("종료",null,delegate{quitting=true;Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{OpenDesktop();};
   LoadSettings();UpdateProfiles();RefreshUI();uiReady=true;ShowPage(false);UpdateSidebar();Say("준비 완료 · 보정 꺼짐");timer=new Timer{Interval=120};timer.Tick+=delegate{Tick();};timer.Start();KeyPreview=true;KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape&&overlay){CloseOverlay();e.Handled=true;}};
   Resize+=delegate{if(WindowState==FormWindowState.Minimized){WindowState=FormWindowState.Normal;HidePanel(false);}};
   Shown+=delegate{if(!updateStarted){updateStarted=true;if(!UpdateEngine.SkipStartupCheck()&&autoUpdate.Checked)CheckUpdate(false);}};FormClosing+=OnClosingRequested;Application.ApplicationExit+=delegate{if(device!=null)device.Restore();};
  }
  static Panel Page(string s){return new Panel{Dock=DockStyle.Fill,BackColor=Bg,ForeColor=Ink,Padding=new Padding(4),AccessibleName=s};}
  void ShowPage(bool settingsPage){config.Visible=settingsPage;colors.Visible=!settingsPage;if(settingsPage)config.BringToFront();else colors.BringToFront();filterNav.BackColor=settingsPage?Surface:Accent;filterNav.ForeColor=settingsPage?Ink:Bg;settingsNav.BackColor=settingsPage?Accent:Surface;settingsNav.ForeColor=settingsPage?Bg:Ink;}
  void UpdateSidebar(){if(scopeState==null||auto==null)return;scopeState.Text=auto.Checked?(keepOnSwitch.Checked?"범위 · 게임 실행 중":"범위 · 게임 활성 중"):"범위 · 전체 화면";engineState.Text=enabled?(comparing?"원본 비교":diagnosticState):"보정 꺼짐";monitorState.Text="디스플레이\r\n"+(device==null?"자동 선택":device.Name);}
  void CopyDiagnostics(){var report="LUMEN 4.3.1.1\r\n엔진: Windows GDI / SDR\r\n범위: "+(auto.Checked?"등록 게임":"전체 디스플레이")+"\r\nAlt+Tab 유지: "+keepOnSwitch.Checked+"\r\n활성 게임: "+activeGame+"\r\n최근 창: "+foregroundName+"\r\n상태: "+diagnosticState+"\r\n오류: "+lastError+"\r\n모니터: "+(device==null?"미선택":device.Name)+"\r\n읽기 검증: "+(device==null?"미확인":device.Verification)+"\r\n설정: "+Tone.Pack(vals);try{Clipboard.SetText(report);Say("진단 정보 복사 완료");}catch{MessageBox.Show(report,"LUMEN 진단");}}
  void ChooseGame(){var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in Process.GetProcesses()){using(p){try{if(p.Id!=OwnPid&&p.MainWindowHandle!=IntPtr.Zero)names.Add(p.ProcessName);}catch{}}}using(var dlg=new Form{Text="실행 중인 창 선택",Size=new Size(400,460),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink}){var list=new ListBox{Dock=DockStyle.Fill,BackColor=Surface,ForeColor=Ink};foreach(var n in names)list.Items.Add(n);var ok=B("게임 등록",150,delegate{if(list.SelectedItem!=null){dlg.DialogResult=DialogResult.OK;dlg.Close();}});ok.Dock=DockStyle.Bottom;dlg.Controls.Add(list);dlg.Controls.Add(ok);if(dlg.ShowDialog(this)==DialogResult.OK&&list.SelectedItem!=null){string n=list.SelectedItem.ToString();if(!IsGame(n))games.Text=games.Text.Trim().TrimEnd(',')+", "+n+".exe";SaveSettings();Say("게임 등록: "+n);}}}
  static FlowLayoutPanel Stack(){return new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,BackColor=Bg,Padding=new Padding(2)};}
  static Label L(string t,int x,int y,int w,int h,int size,Color c){return new Label{Text=t,Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Malgun Gothic",size),ForeColor=c,TextAlign=ContentAlignment.MiddleLeft};}
  static Label Section(string s){return new Label{Text=s,Width=382,Height=32,ForeColor=Accent,Font=new Font("Malgun Gothic",11,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};}
  static Label Help(string s,int h=26){return new Label{Text=s,Width=382,Height=h,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft};}
  static Button B(string text,int w,EventHandler handler){var b=new Button{Text=text,Width=w,Height=33,FlatStyle=FlatStyle.Flat,BackColor=Surface,ForeColor=Ink,Cursor=Cursors.Hand};b.FlatAppearance.BorderSize=0;b.Click+=handler;return b;}
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);RegisterAll();}
  protected override void OnHandleDestroyed(EventArgs e){foreach(var p in keys)if(p.Value)UnregisterHotKey(Handle,p.Key);keys.Clear();base.OnHandleDestroyed(e);}
  void RegisterAll(){keys[101]=RegisterHotKey(Handle,101,0x4001,0x5A);keys[102]=RegisterHotKey(Handle,102,0x4003,0x78);keys[103]=RegisterHotKey(Handle,103,0x4003,0x79);keys[104]=RegisterHotKey(Handle,104,0x4003,0x77);keys[105]=RegisterHotKey(Handle,105,0x4003,0x76);keys[106]=RegisterHotKey(Handle,106,0x4003,0x75);keys[107]=RegisterHotKey(Handle,107,0x4003,0x26);keys[108]=RegisterHotKey(Handle,108,0x4003,0x28);keys[109]=RegisterHotKey(Handle,109,0x4003,0x25);keys[110]=RegisterHotKey(Handle,110,0x4003,0x27);keys[111]=RegisterHotKey(Handle,111,0x4003,0x21);keys[112]=RegisterHotKey(Handle,112,0x4003,0x22);keys[113]=RegisterHotKey(Handle,113,0x4003,0x24);keys[114]=RegisterHotKey(Handle,114,0x4003,0x2D);keys[115]=RegisterHotKey(Handle,115,0x4003,0x2E);keys[116]=RegisterHotKey(Handle,116,0x4003,0x23);}
  string HotName(int id){if(id>=113&&id<=116)return "Ctrl+Alt+"+new[]{"Home","Insert","Delete","End"}[id-113];if(id>=107&&id<=112)return "Ctrl+Alt+"+new[]{"Up","Down","Left","Right","PageUp","PageDown"}[id-107];return id==101?"Alt+Z":id==102?"Ctrl+Alt+F9":id==103?"Ctrl+Alt+F10":id==104?"Ctrl+Alt+F8":id==105?"Ctrl+Alt+F7":"Ctrl+Alt+F6";}
  protected override void WndProc(ref Message m){if(uiReady&&(m.Msg==0x007E||m.Msg==0x0218)){ScheduleTransition();}if(m.Msg==0x312&&uiReady){switch(m.WParam.ToInt32()){case 101:case 106:ToggleOverlay();break;case 102:SetEnabled(!enabled);break;case 103:SetEnabled(false);break;case 104:Compare();break;case 105:Cycle(1);break;case 107:Adjust(0,3);break;case 108:Adjust(0,-3);break;case 109:Adjust(3,-5);break;case 110:Adjust(3,5);break;case 111:Adjust(1,5);break;case 112:Adjust(1,-5);break;case 113:selectedFilter=(selectedFilter+1)%Tone.Names.Length;Notice("선택: "+Tone.Names[selectedFilter]);break;case 114:Adjust(selectedFilter,selectedFilter==1?5:3);break;case 115:Adjust(selectedFilter,selectedFilter==1?-5:-3);break;case 116:Adjust(selectedFilter,Tone.Default[selectedFilter]-vals[selectedFilter]);break;}}base.WndProc(ref m);}
  bool updateStarted, checkingUpdate, handoff; volatile bool cancelDownload, downloading; int selectedFilter; ReleaseInfo pendingUpdate;
  void Notice(string message){Say(message);if(overlayView!=null)overlayView.Sync();if(!overlay&&hotNotice!=null&&hotNotice.Checked&&tray!=null){try{tray.ShowBalloonTip(1000,"LUMEN",message,ToolTipIcon.None);}catch{}}}
  void Adjust(int index,int delta){TrackForeground();if(!ShouldApply()){Say("등록된 게임을 활성화하세요.");return;}var a=Tone.Copy(vals);a[index]=Math.Max(Tone.Min[index],Math.Min(Tone.Max[index],a[index]+delta));SetValues(a,true);if(!enabled)SetEnabled(true);else Tick();SaveSettings();if(enabled)Notice(Tone.Names[index]+" : "+(index==1?(vals[index]/100.0).ToString("0.00"):vals[index].ToString()));}
  void CheckUpdate(bool manual){if(checkingUpdate){if(manual)Say("업데이트 확인 중");return;}checkingUpdate=true;if(manual)Say("GitHub 업데이트 확인 중");var worker=new System.ComponentModel.BackgroundWorker();worker.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){e.Result=UpdateEngine.Check();};worker.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){checkingUpdate=false;worker.Dispose();if(IsDisposed||quitting)return;if(e.Error!=null){if(manual)MessageBox.Show("업데이트 확인 실패: "+e.Error.Message,"LUMEN");return;}var info=e.Result as ReleaseInfo;if(info==null){if(manual)MessageBox.Show("최신 버전입니다.","LUMEN");return;}TrackForeground();if(!manual&&(ValidGame()||overlay)){pendingUpdate=info;Say("새 버전 확인 · 게임 종료 후 알림");return;}OfferUpdate(info);};worker.RunWorkerAsync();}
  void OfferUpdate(ReleaseInfo info){if(MessageBox.Show("새 버전 "+info.Version+"을 설치할까요?\r\n설치 시 LUMEN만 종료 후 다시 실행됩니다.","LUMEN 업데이트",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)DownloadUpdate(info);}
  void DownloadUpdate(ReleaseInfo info){if(checkingUpdate)return;checkingUpdate=true;downloading=true;cancelDownload=false;Say("업데이트 다운로드 중");var worker=new System.ComponentModel.BackgroundWorker{WorkerReportsProgress=true};
   worker.ProgressChanged+=delegate(object sender,System.ComponentModel.ProgressChangedEventArgs e){Say("업데이트 다운로드 "+e.ProgressPercentage+"%");};
   worker.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){e.Result=UpdateEngine.Stage(info,(n,t)=>worker.ReportProgress((int)(100*n/t)),()=>cancelDownload);};
   worker.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){downloading=false;worker.Dispose();if(IsDisposed||quitting){checkingUpdate=false;if(e.Error==null&&!e.Cancelled)UpdateEngine.DeleteStaged(e.Result as string);return;}if(e.Error!=null){checkingUpdate=false;if(e.Error is OperationCanceledException){Say("업데이트 취소 · 현재 버전 유지");return;}MessageBox.Show("업데이트 다운로드 실패: "+e.Error.Message+"\r\n"+UpdateEngine.LogPath,"LUMEN");return;}
    string staged=(string)e.Result;if(cancelDownload){checkingUpdate=false;UpdateEngine.DeleteStaged(staged);Say("업데이트 취소");return;}
    try{if(!Restore())throw new IOException("화면 원본 복원에 실패했습니다.");enabled=false;RefreshUI();if(!SaveSettings())throw new IOException("설정 저장에 실패했습니다.");}
    catch(Exception ex){checkingUpdate=false;UpdateEngine.DeleteStaged(staged);MessageBox.Show(ex.Message,"LUMEN");return;}
    handoff=true;Say("업데이트 도우미 준비 중");var helper=new System.ComponentModel.BackgroundWorker();helper.DoWork+=delegate{UpdateEngine.LaunchInstaller(staged,info);};helper.RunWorkerCompleted+=delegate(object o,System.ComponentModel.RunWorkerCompletedEventArgs done){helper.Dispose();checkingUpdate=false;handoff=false;if(done.Error!=null){UpdateEngine.DeleteStaged(staged);MessageBox.Show("업데이트 시작 실패: "+done.Error.Message+"\r\n"+UpdateEngine.LogPath,"LUMEN");return;}quitting=true;Close();};helper.RunWorkerAsync();
   };worker.RunWorkerAsync();}
  internal void ExitSmoke(){quitting=true;Close();}

  void Say(string s){if(status!=null)status.Text=s;}
  void SetState(string s){diagnosticState=s;Say(s);UpdateSidebar();if(overlayView!=null)overlayView.Sync();}
  void RefreshUI(){if(!uiReady&&graph==null)return;for(int i=0;i<nums.Length;i++)if(nums[i]!=null)nums[i].Text=i==1?(vals[i]/100.0).ToString("0.00"):vals[i].ToString("+0;-0;0");if(graph!=null){graph.Values=Tone.Copy(vals);graph.Invalidate();}if(toggle!=null)toggle.Text=enabled?"보정 끄기":"보정 켜기";if(compare!=null)compare.Text=comparing?"보정 비교":"원본 비교";if(overlayView!=null)overlayView.Sync();}
  void SetValues(int[] v,bool select){vals=Tone.Copy(v);updating=true;for(int i=0;i<tracks.Length;i++)tracks[i].Value=vals[i];if(select){int j=Array.FindIndex(Tone.PresetValues,a=>Tone.Pack(a)==Tone.Pack(vals));preset.SelectedIndex=j<0?Tone.PresetValues.Length:j;}updating=false;RefreshUI();lastKey="";}
  void Cycle(int d){int i=preset.SelectedIndex;if(i<0||i>=Tone.PresetValues.Length)i=d>0?-1:0;i=(i+d+Tone.PresetValues.Length)%Tone.PresetValues.Length;SetValues(Tone.PresetValues[i],true);Say("프리셋: "+Tone.Presets[i]);}
  void SetEnabled(bool on){if(handoff&&on){Say("업데이트 설치 준비 중");return;}if(on&&device!=null&&!device.Changed)device=null;enabled=on;comparing=false;lastError="";lastKey="";retryCount=0;verifyPending=false;nextVerify=DateTime.MinValue;settleUntil=DateTime.MinValue;RefreshUI();UpdateSidebar();if(!on){bool ok=Restore();SetState(ok?"보정 꺼짐 · 원본 복원":"원본 복원 실패 · F10으로 재시도");}else Tick();}
  void Compare(){if(!enabled){Say("먼저 보정을 켜세요.");return;}comparing=!comparing;lastKey="";RefreshUI();Tick();}
  bool Restore(){return device==null||device.Restore();}
  static readonly int OwnPid=GetOwnPid();
  static int GetOwnPid(){using(var p=Process.GetCurrentProcess())return p.Id;}
  string ProcessName(IntPtr hwnd){uint pid;GetWindowThreadProcessId(hwnd,out pid);try{using(var p=Process.GetProcessById((int)pid)){return p.Id==OwnPid?"@LUMEN":p.ProcessName;}}catch{return "";}}
  IEnumerable<string> Targets(){if(games==null)yield break;foreach(string s in games.Text.Split(new[]{',',';','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){string n=s.Trim();if(n.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))n=n.Substring(0,n.Length-4);if(n.Length>0)yield return n;}}
  bool IsGame(string n){foreach(string s in Targets())if(string.Equals(s,n,StringComparison.OrdinalIgnoreCase))return true;return false;}
  bool ValidGame(){return lastGameWindow!=IntPtr.Zero&&IsWindow(lastGameWindow)&&IsGame(ProcessName(lastGameWindow));}
  internal static bool FilterAllowed(bool onlyGame,bool foregroundGame,bool keep,bool liveGame){return !onlyGame||foregroundGame||(keep&&liveGame);}
  bool ShouldApply(){return FilterAllowed(auto.Checked,activeGame!="",keepOnSwitch.Checked,ValidGame());}
  void ScheduleTransition(){lastKey="";retryCount=0;verifyPending=false;settleUntil=DateTime.UtcNow.AddMilliseconds(350);nextVerify=DateTime.MinValue;}
  void TrackForeground(){IntPtr h=GetForegroundWindow();if(h!=observedForeground){observedForeground=h;ScheduleTransition();}
   if(lastGameWindow!=IntPtr.Zero&&!ValidGame()){lastGameWindow=IntPtr.Zero;profileWindow=IntPtr.Zero;activeGame="";ScheduleTransition();}
   string n=ProcessName(h);if(overlay&&overlayTarget!=IntPtr.Zero&&h!=overlayTarget)CloseOverlay();if(n=="@LUMEN"){activeGame="";return;}if(!string.IsNullOrEmpty(n))foregroundName=n;
   if(IsGame(n)){lastGameWindow=h;activeGame=n;if(profileWindow!=h){profileWindow=h;if(autoload.Checked&&profiles.ContainsKey(n))SetValues(profiles[n],true);}}
   else{activeGame="";}
  }
  Screen TargetScreen(){if(monitor!=null&&monitor.SelectedIndex>0){string n=monitor.SelectedItem as string;foreach(var s in Screen.AllScreens)if(s.DeviceName==n)return s;}return ValidGame()?Screen.FromHandle(lastGameWindow):Screen.PrimaryScreen;}
  void RefreshMonitors(string old){monitor.Items.Clear();monitor.Items.Add("자동 · 게임 모니터");foreach(var s in Screen.AllScreens)monitor.Items.Add(s.DeviceName);monitor.SelectedIndex=old!=null&&monitor.Items.Contains(old)?monitor.Items.IndexOf(old):0;}
  internal static int RetryDelay(int attempt){return attempt<=1?450:attempt==2?900:1800;}
  void Tick(){if(!uiReady)return;TrackForeground();if(overlayView!=null&&overlay)overlayView.Sync();string currentContext=activeGame+"|"+(auto.Checked?"auto":"global")+"|"+keepOnSwitch.Checked+"|"+lastGameWindow.ToInt64();if(previousContext!=currentContext){previousContext=currentContext;ScheduleTransition();}
   UpdateSidebar();if(pendingUpdate!=null&&!ValidGame()&&!overlay&&Visible&&!checkingUpdate){var p=pendingUpdate;pendingUpdate=null;OfferUpdate(p);}
   context.Text=activeGame!=""?"게임 · "+activeGame:ValidGame()?"게임 유지 · "+ProcessName(lastGameWindow):"대기 · "+foregroundName;if(!enabled)return;
   bool target=ShouldApply();if(comparing||!target){string k=comparing?"compare":"wait";if(k!=lastKey){if(!Restore()){Fail("원본 복원 실패");return;}lastKey=k;verifyPending=false;SetState(comparing?"원본 비교 중 · F8로 돌아가기":"대기 중 · 게임 창 활성화 필요");}return;}
   if(DateTime.UtcNow<settleUntil)return;
   var screen=TargetScreen();string key=screen.DeviceName+":"+Tone.Pack(vals);
   if(key!=lastKey){lastKey=key;retryCount=0;verifyPending=true;nextVerify=DateTime.MinValue;}
   if(DateTime.UtcNow<nextVerify)return;
   if(device==null||device.Name!=screen.DeviceName){if(!Restore()){Fail("이전 모니터 복원 실패");return;}device=new Gamma(screen.DeviceName);verifyPending=true;}
   if(!device.Available&&!device.Changed)device=new Gamma(screen.DeviceName);
   if(!verifyPending&&device.Changed&&device.Verify()){retryCount=0;nextVerify=DateTime.UtcNow.AddSeconds(2);if(diagnosticState!="감마값 일치 · 화면 확인 필요")SetState("감마값 일치 · 화면 확인 필요");return;}
   if(retryCount>=3){nextVerify=DateTime.UtcNow.AddSeconds(2);verifyPending=false;SetState("감마값 유지 실패 · 전환/재적용 또는 HDR 확인");return;}
   retryCount++;verifyPending=false;
   if(device.Available&&device.Apply(vals)&&device.Verify()){
     nextVerify=DateTime.UtcNow.AddMilliseconds(700);SetState("감마값 일치 · 화면 확인 필요");return;
   }
   lastError=device.Available?"감마 적용/읽기 불일치":"감마 읽기 실패";
   nextVerify=DateTime.UtcNow.AddMilliseconds(RetryDelay(retryCount));
   SetState("감마 재확인 "+retryCount+"/3 · "+lastError);
  }
  void Fail(string why){enabled=false;comparing=false;lastError=why;lastKey="";bool ok=Restore();RefreshUI();SetState(why+(ok?" · 보정 중지":" · 복원 실패, F10 재시도"));}
  void ToggleOverlay(){if(overlay){CloseOverlay();return;}if(handoff||quitting)return;
   TrackForeground();overlayTarget=GetForegroundWindow();if(overlayTarget==IntPtr.Zero){Say("활성 창을 찾을 수 없습니다.");return;}
   Screen screen=overlayTarget==Handle?TargetScreen():Screen.FromHandle(overlayTarget);
   if(overlayView==null||overlayView.IsDisposed)overlayView=new OverlayView(this);
   overlay=true;overlayBtn.Text="오버레이 닫기";if(!overlayView.Present(screen.Bounds)){CloseOverlay();Say("오버레이 표시 실패");return;}overlayView.Sync();
   // Never force the game or our desktop window into the foreground.
   if(GetForegroundWindow()==overlayView.Handle){CloseOverlay();Say("오버레이 포커스 보호 · 패널 닫힘");return;}
   Say("오버레이 열림 · Alt+Z로 닫기");
  }
  void CloseOverlay(){if(!overlay)return;overlay=false;overlayTarget=IntPtr.Zero;if(overlayView!=null&&!overlayView.IsDisposed)overlayView.HideNative();if(overlayBtn!=null)overlayBtn.Text="게임 오버레이";if(uiReady&&!quitting)SaveSettings();}
  void HidePanel(bool returnGame){CloseOverlay();Hide();}
  void OpenDesktop(){CloseOverlay();TopMost=false;ShowInTaskbar=true;FormBorderStyle=FormBorderStyle.Sizable;Show();WindowState=FormWindowState.Normal;Activate();lastKey="";}
  internal static bool OverlayStyleOk(int style){return (style&0x08000000)!=0&&(style&0x80)!=0&&(style&0x40000)==0;}
  internal bool TestOverlay(){if(overlayView!=null)overlayView.Dispose();overlayView=new OverlayView(this);try{IntPtr before=GetForegroundWindow();bool shown=overlayView.Present(Screen.PrimaryScreen.Bounds);Application.DoEvents();int style=GetWindowLong(overlayView.Handle,-20);long mouse=SendMessage(overlayView.Handle,0x21,IntPtr.Zero,IntPtr.Zero).ToInt64();IntPtr fg=GetForegroundWindow();string report="visible="+overlayView.NativeVisible+" before="+before+" style=0x"+style.ToString("X8")+" requested=0x"+overlayView.ExtendedStyle.ToString("X8")+" mouse="+mouse+" foreground="+fg+" overlay="+overlayView.Handle;UpdateEngine.Log(report);return shown&&overlayView.NativeVisible&&OverlayStyleOk(style)&&mouse==3&&fg!=overlayView.Handle;}finally{overlayView.HideNative();overlayView.Dispose();overlayView=null;}}
  sealed class OverlayView:Form {
   readonly Studio owner; string stamp="";int drag=-1;
   const int W=360,H=654;
   readonly Font titleFont=new Font("Segoe UI",19,FontStyle.Bold),headFont=new Font("Malgun Gothic",10,FontStyle.Bold),bodyFont=new Font("Malgun Gothic",9),smallFont=new Font("Malgun Gothic",8);
   public OverlayView(Studio host){owner=host;Text="LUMEN Overlay";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;BackColor=Bg;TabStop=false;SetStyle(ControlStyles.Selectable,false);DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);}
   protected override bool ShowWithoutActivation{get{return true;}}
   protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle=(p.ExStyle|0x08000000|0x80)&~0x40000;return p;}}
   internal int ExtendedStyle{get{return CreateParams.ExStyle;}}
   protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=new IntPtr(3);return;}base.WndProc(ref m);}
   public bool NativeVisible{get{return IsHandleCreated&&IsWindowVisible(Handle);}}
   public void HideNative(){drag=-1;if(IsHandleCreated)ShowWindow(Handle,0);}
   public bool Present(Rectangle screen){int margin=12;double scale=Math.Min(1.15,Math.Min((screen.Width-2.0*margin)/W,(screen.Height-2.0*margin)/H));scale=Math.Max(0.25,scale);int w=Math.Min(screen.Width,Math.Max(1,(int)(W*scale))),h=Math.Min(screen.Height,Math.Max(1,(int)(H*scale)));Bounds=new Rectangle(screen.Right-w-margin,screen.Top+margin,w,h);bool ok=SetWindowPos(Handle,new IntPtr(-1),Bounds.X,Bounds.Y,Bounds.Width,Bounds.Height,0x0010|0x0040);Invalidate();return ok&&NativeVisible;}
   public void Sync(){if(!NativeVisible)return;string next=Tone.Pack(owner.vals)+"|"+owner.enabled+"|"+owner.comparing+"|"+owner.selectedFilter+"|"+owner.preset.SelectedIndex+"|"+owner.diagnosticState+"|"+owner.activeGame;if(next==stamp)return;stamp=next;Invalidate();}
   static void Rect(Graphics g,Color c,int x,int y,int w,int h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
   static void TextAt(Graphics g,string text,Font f,Color c,RectangleF r,bool right=false){using(var b=new SolidBrush(c))using(var format=new StringFormat{Alignment=right?StringAlignment.Far:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})g.DrawString(text,f,b,r,format);}
   void Btn(Graphics g,string label,int x,int y,int w,bool accent=false){Rect(g,accent?Accent:Surface,x,y,w,30);using(var b=new SolidBrush(accent?Bg:Ink))using(var f=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString(label,bodyFont,b,new RectangleF(x,y,w,30),f);}
   protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.ScaleTransform(ClientSize.Width/(float)W,ClientSize.Height/(float)H);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    Rect(g,Bg,0,0,W,H);Rect(g,Accent,0,0,3,H);TextAt(g,"LUMEN",titleFont,Ink,new RectangleF(17,8,230,34));TextAt(g,"GAME OVERLAY",smallFont,Muted,new RectangleF(18,42,230,18));Btn(g,"닫기",294,15,49);
    TextAt(g,owner.activeGame!=""?owner.activeGame:"디스플레이 필터",headFont,Accent,new RectangleF(18,64,324,20));
    int p=owner.preset.SelectedIndex;string name=p>=0&&p<Tone.Presets.Length?Tone.Presets[p]:"사용자 설정";Rect(g,Surface,16,91,328,40);Btn(g,"‹",20,96,32);Btn(g,"›",308,96,32);TextAt(g,name,bodyFont,Ink,new RectangleF(58,96,244,30));
    for(int i=0;i<Tone.Names.Length;i++){int y=140+i*43;bool selected=owner.selectedFilter==i;Rect(g,selected?Color.FromArgb(39,51,75):Surface,16,y,328,39);if(selected)Rect(g,Accent,16,y,3,39);TextAt(g,Tone.Names[i],bodyFont,Ink,new RectangleF(25,y+1,230,18));string value=i==1?(owner.vals[i]/100.0).ToString("0.00"):owner.vals[i].ToString("+0;-0;0");TextAt(g,value,bodyFont,Accent,new RectangleF(252,y+1,80,18),true);
     int px=28+(int)Math.Round(304.0*(owner.vals[i]-Tone.Min[i])/(Tone.Max[i]-Tone.Min[i]));using(var pen=new Pen(Color.FromArgb(70,81,100),3)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,28,y+28,332,y+28);}using(var pen=new Pen(Accent,3)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,28,y+28,px,y+28);}using(var b=new SolidBrush(Ink))g.FillEllipse(b,px-5,y+23,10,10);
    }
    Btn(g,owner.enabled?"보정 끄기":"보정 켜기",16,533,106,true);Btn(g,owner.comparing?"보정 비교":"원본 비교",127,533,106);Btn(g,"초기화",238,533,106);
    TextAt(g,owner.enabled?owner.diagnosticState:"보정 꺼짐",smallFont,owner.enabled?Accent:Muted,new RectangleF(18,570,324,20));
    TextAt(g,"Ctrl+Alt+Home  항목 선택",smallFont,Muted,new RectangleF(18,594,324,18));TextAt(g,"Ctrl+Alt+Insert/Delete  값 조절",smallFont,Muted,new RectangleF(18,613,324,18));TextAt(g,"Alt+Z  닫기   |   F10 (+Ctrl+Alt)  복원",smallFont,Muted,new RectangleF(18,632,324,18));
   }
   PointF Logical(Point p){return new PointF(p.X*W/(float)Math.Max(1,ClientSize.Width),p.Y*H/(float)Math.Max(1,ClientSize.Height));}
   void SetSlider(int index,float x){if(!owner.ShouldApply()){owner.Say("등록된 게임을 활성화하세요.");return;}int n=Tone.Min[index]+(int)Math.Round((Tone.Max[index]-Tone.Min[index])*Math.Max(0,Math.Min(1,(x-28)/304.0)));owner.selectedFilter=index;var a=Tone.Copy(owner.vals);a[index]=n;owner.SetValues(a,true);if(!owner.enabled)owner.SetEnabled(true);else owner.Tick();Sync();}
   protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;PointF p=Logical(e.Location);
    if(p.Y>=15&&p.Y<=45&&p.X>=294){owner.CloseOverlay();return;}
    if(p.Y>=91&&p.Y<=131){if(p.X<=54)owner.Cycle(-1);else if(p.X>=306)owner.Cycle(1);Sync();return;}
    if(p.Y>=140&&p.Y<527&&p.X>=16&&p.X<=344){int i=(int)((p.Y-140)/43);if(i>=0&&i<9){owner.selectedFilter=i;int local=(int)(p.Y-140)%43;if(local>=19&&local<=39){drag=i;SetSlider(i,p.X);}else Sync();}return;}
    if(p.Y>=533&&p.Y<=563){if(p.X>=16&&p.X<=122)owner.SetEnabled(!owner.enabled);else if(p.X>=127&&p.X<=233)owner.Compare();else if(p.X>=238&&p.X<=344){owner.SetValues(Tone.Default,true);owner.Tick();}Sync();}
   }
   protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(drag>=0&&e.Button==MouseButtons.Left)SetSlider(drag,Logical(e.Location).X);else drag=-1;}
   protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(drag>=0){drag=-1;owner.SaveSettings();}}
   protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible)drag=-1;}
   protected override void Dispose(bool disposing){if(disposing){titleFont.Dispose();headFont.Dispose();bodyFont.Dispose();smallFont.Dispose();}base.Dispose(disposing);}
  }
  void UpdateProfiles(){if(profile==null)return;string old=profile.SelectedItem as string;var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);foreach(string n in Targets())names.Add(n);foreach(string n in profiles.Keys)names.Add(n);profile.Items.Clear();foreach(string n in names)profile.Items.Add(n);if(old!=null&&profile.Items.Contains(old))profile.SelectedItem=old;else if(profile.Items.Count>0)profile.SelectedIndex=0;}
  void ProfileAction(int a){string n=profile.SelectedItem as string;if(string.IsNullOrEmpty(n)){Say("게임을 먼저 등록하세요.");return;}if(a==0){profiles[n]=Tone.Copy(vals);Say("저장 완료 · "+n);}else if(a==1){if(!profiles.ContainsKey(n)){Say("저장한 프로필이 없습니다.");return;}SetValues(profiles[n],true);Say("프로필 불러옴 · "+n);}else{profiles.Remove(n);Say("저장 프로필 삭제 · "+n);}SaveSettings();UpdateProfiles();}
  void OpenAMD(){try{string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"AMD\CNext\CNext\RadeonSoftware.exe");if(!File.Exists(path))throw new FileNotFoundException();Process.Start(path);}catch{MessageBox.Show("AMD Software를 찾을 수 없습니다. 시작 메뉴에서 AMD Software: Adrenalin Edition을 실행하세요.","LUMEN");}}
  void LoadSettings(){try{if(!File.Exists(settings)){string old=Path.Combine(Path.GetDirectoryName(settings),"settings.txt");if(File.Exists(old)){var a=File.ReadAllLines(old);if(a.Length>=6){SetValues(Tone.Parse(string.Join(",",new[]{a[0],a[1],a[2],a[3]})),true);auto.Checked=a[4]=="1";games.Text=a[5];}}return;}var d=ReadSettings(settings);var r=d.DocumentElement;profiles.Clear();SetValues(Tone.Parse(r.GetAttribute("values")),true);auto.Checked=r.GetAttribute("auto")!="0";autoload.Checked=r.GetAttribute("autoload")!="0";keepOnSwitch.Checked=r.GetAttribute("keepOnSwitch")!="0";autoUpdate.Checked=r.GetAttribute("autoUpdate")!="0";hotNotice.Checked=r.GetAttribute("hotNotice")=="1";var g=r.SelectSingleNode("games");if(g!=null)games.Text=g.InnerText;RefreshMonitors(r.GetAttribute("monitor"));foreach(XmlElement p in r.SelectNodes("profile")){string name=p.GetAttribute("name");if(name.Length>0)profiles[name]=Tone.Parse(p.InnerText);}}catch{Say("설정을 읽지 못했습니다.");}}
  static XmlDocument ReadSettings(string path){var f=new FileInfo(path);if(f.Length>1024*1024)throw new IOException("설정 파일 크기가 너무 큽니다.");var d=new XmlDocument();d.XmlResolver=null;var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024};using(var reader=XmlReader.Create(path,options))d.Load(reader);if(d.DocumentElement==null||d.DocumentElement.Name!="lumen")throw new IOException("LUMEN 설정 파일이 아닙니다.");return d;}
  void ExportSettings(){using(var dlg=new SaveFileDialog{Filter="LUMEN profiles (*.xml)|*.xml",FileName="LUMEN-profiles.xml"}){if(dlg.ShowDialog()!=DialogResult.OK)return;try{if(!SaveSettings())return;if(!string.Equals(Path.GetFullPath(dlg.FileName),Path.GetFullPath(settings),StringComparison.OrdinalIgnoreCase))File.Copy(settings,dlg.FileName,true);Say("프로필 백업 완료");}catch(Exception ex){MessageBox.Show(ex.Message,"LUMEN");}}}
  void ImportSettings(){using(var dlg=new OpenFileDialog{Filter="LUMEN profiles (*.xml)|*.xml"}){if(dlg.ShowDialog()!=DialogResult.OK)return;try{var d=ReadSettings(dlg.FileName);if(MessageBox.Show("현재 프로필을 백업한 뒤 가져온 설정으로 바꿀까요?","LUMEN",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;if(!SaveSettings())throw new IOException("현재 설정 저장 실패");File.Copy(settings,settings+".previous",true);SetEnabled(false);if(device!=null&&device.Changed)throw new IOException("원본 화면 복원 실패");string tmp=settings+".import";d.Save(tmp);File.Replace(tmp,settings,null);LoadSettings();UpdateProfiles();RefreshUI();Say("프로필 복원 완료 · 기존 설정 .previous 보관");}catch(Exception ex){MessageBox.Show(ex.Message,"LUMEN");}}}
  bool SaveSettings(){try{Directory.CreateDirectory(Path.GetDirectoryName(settings));var d=new XmlDocument();var r=d.CreateElement("lumen");d.AppendChild(r);r.SetAttribute("values",Tone.Pack(vals));r.SetAttribute("auto",auto.Checked?"1":"0");r.SetAttribute("autoload",autoload.Checked?"1":"0");r.SetAttribute("keepOnSwitch",keepOnSwitch.Checked?"1":"0");r.SetAttribute("autoUpdate",autoUpdate.Checked?"1":"0");r.SetAttribute("hotNotice",hotNotice.Checked?"1":"0");r.SetAttribute("monitor",monitor.SelectedItem as string??"");var g=d.CreateElement("games");g.InnerText=games.Text;r.AppendChild(g);foreach(var p in profiles){var x=d.CreateElement("profile");x.SetAttribute("name",p.Key);x.InnerText=Tone.Pack(p.Value);r.AppendChild(x);}string tmp=settings+".tmp";d.Save(tmp);if(File.Exists(settings))File.Replace(tmp,settings,null);else File.Move(tmp,settings);return true;}catch(Exception ex){Say("설정 저장 실패: "+ex.Message);return false;}}
  void OnClosingRequested(object sender,FormClosingEventArgs e){if(handoff&&e.CloseReason==CloseReason.UserClosing){quitting=false;e.Cancel=true;return;}if(!quitting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;SaveSettings();HidePanel(overlay);return;}if(!Restore()&&e.CloseReason==CloseReason.UserClosing){if(MessageBox.Show("원본 복원에 실패했습니다. 종료할까요?","LUMEN",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.No){quitting=false;e.Cancel=true;return;}}enabled=false;timer.Stop();CloseOverlay();if(overlayView!=null){overlayView.Dispose();overlayView=null;}SaveSettings();tray.Visible=false;tray.Dispose();}
  class StudioSlider:Control {
   int min,max=100,val;bool dragging;
   public int Minimum{get{return min;}set{min=value;Value=val;}}
   public int Maximum{get{return max;}set{max=value;Value=val;}}
   public int Value{get{return val;}set{int n=Math.Max(min,Math.Min(max,value));if(n==val)return;val=n;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
   public event EventHandler ValueChanged;
   public StudioSlider(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;}
   protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||k==Keys.Up||k==Keys.Down||k==Keys.Home||k==Keys.End||base.IsInputKey(k);}
   protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Down)Value--;else if(e.KeyCode==Keys.Right||e.KeyCode==Keys.Up)Value++;else if(e.KeyCode==Keys.Home)Value=Minimum;else if(e.KeyCode==Keys.End)Value=Maximum;else{base.OnKeyDown(e);return;}e.Handled=true;}
   void FromMouse(int x){double f=Math.Max(0,Math.Min(1,(x-8.0)/Math.Max(1,Width-16)));Value=min+(int)Math.Round((max-min)*f);}
   protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();Capture=true;dragging=true;FromMouse(e.X);}
   protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging&&Capture)FromMouse(e.X);}
   protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;}
   protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
   protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float y=Height/2f,x=8+(Width-16)*(val-min)/(float)Math.Max(1,max-min);using(var p=new Pen(Color.FromArgb(60,72,93),4)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,8,y,Width-8,y);}using(var p=new Pen(Accent,4)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,8,y,x,y);}using(var b=new SolidBrush(Focused?Color.White:Accent))g.FillEllipse(b,x-6,y-6,12,12);}
  }
  class Curve:Control{public int[] Values=Tone.Copy(Tone.Default);public Curve(){DoubleBuffered=true;BackColor=Surface;}protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;int w=Width-20,h=Height-22;using(var grid=new Pen(Color.FromArgb(55,64,78)))using(var neutral=new Pen(Muted)){for(int i=0;i<=4;i++){float x=10+w*i/4f,y=10+h*i/4f;g.DrawLine(grid,x,10,x,10+h);g.DrawLine(grid,10,y,10+w,y);}g.DrawLine(neutral,10,10+h,10+w,10);}var cs=new[]{Color.Salmon,Color.LightGreen,Color.SkyBlue};for(int c=0;c<3;c++){using(var p=new Pen(cs[c],1.8f)){var pts=new PointF[101];for(int i=0;i<=100;i++){double x=i/100.0;pts[i]=new PointF(10+w*(float)x,10+h*(1-(float)Tone.Eval(x,c,Values)));}g.DrawLines(p,pts);}}}}
 }
}
