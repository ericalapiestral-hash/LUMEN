using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Lumen {
 internal sealed class StartupEntry {
  public string Name,Command;public RegistryValueKind Kind;public bool Saved;
  public override string ToString(){return (Saved?"[중지 기록] ":"[등록됨] ")+Name;}
 }
 internal sealed class StartupStore {
  readonly RegistryKey hive;readonly string source,backup;
  public StartupStore(RegistryKey h,string run,string saved){hive=h;source=run;backup=saved;}
  static StartupEntry Read(RegistryKey key,string name,bool saved){if(key==null||string.IsNullOrWhiteSpace(name)||!key.GetValueNames().Contains(name,StringComparer.OrdinalIgnoreCase))return null;var kind=key.GetValueKind(name);if(kind!=RegistryValueKind.String&&kind!=RegistryValueKind.ExpandString)return null;var command=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;if(command==null)return null;return new StartupEntry{Name=name,Command=command,Kind=kind,Saved=saved};}
  static bool Equal(StartupEntry a,StartupEntry b){return a!=null&&b!=null&&a.Kind==b.Kind&&a.Command==b.Command;}
  public List<StartupEntry> List(){var list=new List<StartupEntry>();foreach(bool saved in new[]{false,true})using(var k=hive.OpenSubKey(saved?backup:source,false)){if(k!=null)foreach(string name in k.GetValueNames()){var e=Read(k,name,saved);if(e!=null)list.Add(e);}}return list.OrderBy(x=>x.Saved).ThenBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();}
  public void Disable(StartupEntry selected){if(selected==null||selected.Saved)throw new IOException("등록 항목을 선택하세요.");using(var run=hive.OpenSubKey(source,true))using(var save=hive.CreateSubKey(backup)){var current=Read(run,selected.Name,false);if(!Equal(current,selected))throw new IOException("목록을 새로고침하세요.");if(save.GetValueNames().Contains(selected.Name,StringComparer.OrdinalIgnoreCase))throw new IOException("이미 복구 기록 존재");save.SetValue(selected.Name,current.Command,current.Kind);save.Flush();if(!Equal(Read(save,selected.Name,true),current)||!Equal(Read(run,selected.Name,false),current))throw new IOException("백업 또는 원본 확인 실패 · 복구 기록 유지");run.DeleteValue(selected.Name,true);run.Flush();if(run.GetValueNames().Contains(selected.Name,StringComparer.OrdinalIgnoreCase))throw new IOException("등록 해제 확인 실패");}}
  public void Restore(StartupEntry selected){if(selected==null||!selected.Saved)throw new IOException("중지 기록을 선택하세요.");using(var save=hive.OpenSubKey(backup,true))using(var run=hive.CreateSubKey(source)){var saved=Read(save,selected.Name,true);if(!Equal(saved,selected))throw new IOException("복구 기록이 변경됐습니다.");bool exists=run.GetValueNames().Contains(selected.Name,StringComparer.OrdinalIgnoreCase);if(exists&&!Equal(Read(run,selected.Name,false),saved))throw new IOException("동일 이름의 다른 등록값이 있습니다. 덮어쓰지 않습니다.");if(!exists){run.SetValue(saved.Name,saved.Command,saved.Kind);run.Flush();}if(!Equal(Read(run,saved.Name,false),saved))throw new IOException("복원 확인 실패");save.DeleteValue(saved.Name,true);save.Flush();}}
 }
 internal sealed class AppEntry {
  public int Pid;public long Start;public string Name,Title;public long Bytes;
  public override string ToString(){return Name+" · "+(Bytes/1048576.0).ToString("0")+" MB · "+Title;}
 }
 internal sealed class ResourcePanel:UserControl {
  readonly ListBox apps,startups;readonly Label appStatus,startupStatus;readonly StartupStore store=new StartupStore(Registry.CurrentUser,@"Software\Microsoft\Windows\CurrentVersion\Run",@"Software\LUMEN\StartupBackup");readonly Func<uint> gamePid;
  public ResourcePanel(Func<uint> target){gamePid=target;Width=385;Height=560;BackColor=WorkspaceUi.CardColor;ForeColor=Studio.Ink;var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=10};Controls.Add(grid);int[] heights={28,44,128,42,45,28,44,128,42,55};foreach(int h in heights)grid.RowStyles.Add(new RowStyle(SizeType.Absolute,h));Height=heights.Sum();
   grid.Controls.Add(LabelFor("실행 중인 앱 · 메모리 사용량"),0,0);grid.Controls.Add(ButtonFor("열린 앱 검사",delegate{ReadApps();}),0,1);apps=ListFor();grid.Controls.Add(apps,0,2);grid.Controls.Add(ButtonFor("선택한 앱에 정상 종료 요청",delegate{CloseApp();}),0,3);appStatus=LabelFor("강제 종료·RAM 강제 비우기는 하지 않습니다.");grid.Controls.Add(appStatus,0,4);
   grid.Controls.Add(LabelFor("현재 사용자 시작 프로그램 (Run)"),0,5);grid.Controls.Add(ButtonFor("시작 프로그램 / 백업 갱신",delegate{ReadStartup();}),0,6);startups=ListFor();grid.Controls.Add(startups,0,7);var buttons=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));buttons.Controls.Add(ButtonFor("등록 해제",delegate{Startup(false);}),0,0);buttons.Controls.Add(ButtonFor("원래 등록 복구",delegate{Startup(true);}),1,0);grid.Controls.Add(buttons,0,8);startupStatus=LabelFor("자동 일괄 중지 없음 · 보안 및 필수 앱은 유지하세요.");grid.Controls.Add(startupStatus,0,9);startups.SelectedIndexChanged+=delegate{var e=startups.SelectedItem as StartupEntry;if(e!=null)startupStatus.Text=e.Command;};
  }
  static Label LabelFor(string s){return new Label{Text=s,Dock=DockStyle.Fill,ForeColor=Studio.Ink,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};}
  static Button ButtonFor(string s,EventHandler e){var b=WorkspaceUi.Button(s,385,e);b.Dock=DockStyle.Fill;return b;}
  static ListBox ListFor(){return new ListBox{Dock=DockStyle.Fill,BackColor=Studio.Surface,ForeColor=Studio.Ink,HorizontalScrollbar=true,IntegralHeight=false};}
  static bool Excluded(string n){n=(n??"").ToLowerInvariant();return n=="explorer"||n=="taskmgr"||n=="dwm"||n=="winlogon"||n=="lsass"||n=="csrss"||n=="services"||n=="system"||n=="msmpeng"||n=="securityhealthsystray"||n=="securityhealthservice"||n.Contains("securityhealth")||n.Contains("msmpeng")||n.Contains("antimalware")||n.Contains("antivirus")||n.Contains("defender")||n.Contains("anticheat")||n.Contains("vgc");}
  static bool Eligible(Process p,uint game,int session){return p.Id!=Process.GetCurrentProcess().Id&&p.Id!=(int)game&&p.SessionId==session&&p.MainWindowHandle!=IntPtr.Zero&&!Excluded(p.ProcessName)&&Tone.Recommend(p.ProcessName,false)<0;}
  void ReadApps(){apps.Items.Clear();var result=new List<AppEntry>();uint target=gamePid();int session;using(var p=Process.GetCurrentProcess())session=p.SessionId;foreach(var p in Process.GetProcesses()){using(p){try{if(Eligible(p,target,session))result.Add(new AppEntry{Pid=p.Id,Start=p.StartTime.ToUniversalTime().Ticks,Name=p.ProcessName,Title=p.MainWindowTitle,Bytes=p.WorkingSet64});}catch{}}}foreach(var e in result.OrderByDescending(x=>x.Bytes))apps.Items.Add(e);appStatus.Text=result.Count+"개 앱 · 작업을 저장한 뒤 불필요한 앱만 선택하세요.";}
  void CloseApp(){var e=apps.SelectedItem as AppEntry;if(e==null||UpdateEngine.Smoke)return;if(MessageBox.Show(e.Name+"에 정상 종료 요청을 보낼까요? 저장되지 않은 작업을 확인하세요.","LUMEN",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;try{int session;using(var self=Process.GetCurrentProcess())session=self.SessionId;using(var p=Process.GetProcessById(e.Pid)){if(p.StartTime.ToUniversalTime().Ticks!=e.Start||!Eligible(p,gamePid(),session))throw new IOException("프로세스 변경 또는 보호 대상");appStatus.Text=p.CloseMainWindow()?"종료 요청 전송 · 앱이 저장/종료 여부를 결정합니다.":"종료 요청 불가";}}catch(Exception ex){appStatus.Text=ex.Message;}}
  void ReadStartup(){try{startups.Items.Clear();foreach(var e in store.List())startups.Items.Add(e);startupStatus.Text=startups.Items.Count+"개 · 현재 사용자 Run 키만 관리";}catch(Exception e){startupStatus.Text=e.Message;}}
  void Startup(bool restore){var e=startups.SelectedItem as StartupEntry;if(e==null||UpdateEngine.Smoke)return;if(!restore&&(Excluded(e.Name)||Excluded(e.Command))){startupStatus.Text="보안 또는 필수 프로그램으로 추정되어 제외했습니다.";return;}if(MessageBox.Show(e.Name+"\r\n"+e.Command+"\r\n\r\n"+(restore?"이전 등록을 복구할까요?":"다음 로그인부터 자동 실행되지 않도록 등록을 해제할까요? 보안·접근성·필수 프로그램은 변경하지 마세요."),"LUMEN",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;try{if(restore)store.Restore(e);else store.Disable(e);ReadStartup();startupStatus.Text=restore?"원래 등록 복구 완료":"원래 값 백업 및 등록 해제 완료";}catch(Exception ex){startupStatus.Text=ex.Message;}}
 }
}
