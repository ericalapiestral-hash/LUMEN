using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Xml;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Lumen {
 internal sealed class BoostItem {
  public readonly string Id,Name,Description,Kind,Key,Field,Target;public readonly bool Recommended;
  public BoostItem(string id,string name,string desc,string kind,string key,string field,string target,bool recommended){Id=id;Name=name;Description=desc;Kind=kind;Key=key;Field=field;Target=target;Recommended=recommended;}
 }
 internal interface IBoostBackend {
  string Scope(BoostItem item);
  string Read(BoostItem item,string scope);
  void Write(BoostItem item,string scope,string value);
  string Desired(BoostItem item,string before);
 }
 internal sealed class WindowsBoost:IBoostBackend {
  internal static readonly BoostItem[] Items={
   new BoostItem("game-mode","Windows 게임 모드","게임 모드 활성화. Windows의 게임 자원 관리 기능입니다.","reg",@"Software\Microsoft\GameBar","AutoGameModeEnabled","1",true),
   new BoostItem("capture","게임 캡처 끄기","Windows 게임 녹화/캡처 설정을 끕니다. 녹화 단축키가 필요하면 선택하지 마세요. Windows 버전에 따라 반영 방식이 다릅니다.","reg",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","AppCaptureEnabled","0",false),
   new BoostItem("dvr","게임 DVR 녹화 끄기","현재 사용자의 게임 DVR 설정을 변경합니다. Game Bar 녹화 기능에 영향을 줄 수 있습니다.","reg",@"System\GameConfigStore","GameDVR_Enabled","0",false),
   new BoostItem("history","백그라운드 녹화 끄기","최근 플레이 녹화 설정을 끕니다. Windows 버전에 따라 적용되지 않을 수 있습니다.","reg",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","HistoricalCaptureEnabled","0",false),
   new BoostItem("cpu-max","CPU 최대 성능 100% (AC)","현재 전원 계획의 전원 연결 시 최대 CPU 성능을 100%로 설정합니다. 발열·전력 증가 가능.","power","54533251-82be-4824-96c1-47b60b740d00","bc5038f7-23e0-4960-96da-33abaf5935ec","100",false),
   new BoostItem("cpu-min","CPU 최소 성능 100% (AC)","클럭 저하를 줄이기 위한 선택형 테스트입니다. 유휴 전력·발열 증가 가능. 기본 추천 제외.","power","54533251-82be-4824-96c1-47b60b740d00","893dee8e-2bef-41e0-89c6-b55d0929964c","100",false),
   new BoostItem("pcie","PCIe 링크 절전 해제 (AC)","PCI Express ASPM을 끕니다. 절전 전환에 따른 지연 가능성을 줄이지만 전력 사용이 늘 수 있습니다.","power","501a4d13-42af-4429-9fd1-a8218c268e20","ee12f906-d277-404b-b6da-e5fa1a576df5","0",false),
   new BoostItem("disk","디스크 자동 절전 해제 (AC)","디스크 유휴 시간 제한을 0으로 설정합니다. HDD 재회전 지연에 도움이 될 수 있으나 SSD 게임 FPS 향상을 보장하지 않습니다.","power","0012ee47-9041-4b5d-9b77-535fba8b1442","6738e2c4-e8a5-4a42-b16a-e040e769756e","0",false),
   new BoostItem("cpu-boost","CPU 부스트 활성 (AC)","지원 CPU의 정격 이상 부스트를 허용합니다. 오버클럭이 아니며 발열에 따라 효과가 달라집니다.","power","54533251-82be-4824-96c1-47b60b740d00","be337238-0d82-4146-a960-4f3749d470c7","1",false),
   new BoostItem("cpu-epp","CPU 성능 우선 EPP (AC)","CPPC/HWP 지원 시스템의 성능 선호도 0. 지원하지 않는 CPU에서는 효과가 없을 수 있습니다.","power","54533251-82be-4824-96c1-47b60b740d00","36687f9e-e3a5-4dbf-b1dc-15eb381c6863","0",false),
   new BoostItem("wifi-power","Wi-Fi 최대 성능 (AC)","무선 어댑터 전원 절약을 줄입니다. 지원 드라이버에서만 효과가 있으며 인터넷 경로 자체를 변경하지 않습니다.","power","19cbb8fa-5279-450e-9fac-8a3d5fedd0c1","12bbebe6-58d6-4636-95bb-3217ef867c1a","0",false),
   new BoostItem("mouse","마우스 가속 해제","Windows 포인터 가속을 끕니다. Raw Input을 사용하는 게임에는 효과가 없을 수 있습니다.","mouse","","","0",false),
   new BoostItem("animation","창 내부 애니메이션 끄기","Windows UI의 애니메이션을 줄입니다. 게임 FPS 상승보다는 데스크톱 반응성/사용감 설정입니다.","spi","4162","4163","0",false),
   new BoostItem("menu","메뉴 애니메이션 끄기","메뉴 표시 애니메이션을 끕니다. 게임 FPS 최적화가 아닌 UI 반응성 설정입니다.","spi","4098","4099","0",false),
   new BoostItem("tooltip","툴팁 애니메이션 끄기","툴팁 애니메이션을 끕니다. 게임 렌더링에는 직접적인 효과가 없습니다.","spi","4118","4119","0",false)
  };
  [DllImport("powrprof.dll")]static extern uint PowerReadACValueIndex(IntPtr root,ref Guid scheme,ref Guid subgroup,ref Guid setting,out uint index);
  [DllImport("powrprof.dll")]static extern uint PowerWriteACValueIndex(IntPtr root,ref Guid scheme,ref Guid subgroup,ref Guid setting,uint index);
  [DllImport("powrprof.dll")]static extern uint PowerSetActiveScheme(IntPtr root,ref Guid scheme);
  [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool SpiGet(uint action,uint param,[Out] int[] data,uint flags);
  [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool SpiSetArray(uint action,uint param,int[] data,uint flags);
  [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool SpiSetValue(uint action,uint param,IntPtr value,uint flags);
  readonly PowerLease power;
  public WindowsBoost(string root){power=new PowerLease(root);}
  public string Scope(BoostItem item){return item.Kind=="power"?power.Current().ToString("D"):"user";}
  static int Number(string s,int min,int max){int n;if(!int.TryParse(s,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<min||n>max)throw new IOException("지원하지 않는 설정 값");return n;}
  static string Num(long n){return n.ToString(CultureInfo.InvariantCulture);}
  static int[] Mouse(string s){var a=s.Split(',');if(a.Length!=3)throw new IOException("마우스 값 오류");return new[]{Number(a[0],0,10000),Number(a[1],0,10000),Number(a[2],0,2)};}
  static void Check(uint rc){if(rc!=0)throw new IOException("Windows 전원 API 오류 "+rc);}
  static void Check(bool ok){if(!ok)throw new IOException("Windows 설정 API 오류 "+Marshal.GetLastWin32Error());}
  public string Read(BoostItem i,string scope){
   if(i.Kind=="reg"){using(var k=Registry.CurrentUser.OpenSubKey(i.Key,false)){if(k==null||!k.GetValueNames().Any(x=>string.Equals(x,i.Field,StringComparison.OrdinalIgnoreCase)))return "missing";if(k.GetValueKind(i.Field)!=RegistryValueKind.DWord)throw new IOException("예상과 다른 레지스트리 형식");return Num((int)k.GetValue(i.Field));}}
   if(i.Kind=="power"){Guid g=Guid.Parse(scope),sub=Guid.Parse(i.Key),field=Guid.Parse(i.Field);uint n;Check(PowerReadACValueIndex(IntPtr.Zero,ref g,ref sub,ref field,out n));return Num(n);}
   if(i.Kind=="mouse"){int[] a=new int[3];Check(SpiGet(3,0,a,0));return string.Join(",",a.Select(x=>Num(x)));}
   if(i.Kind=="spi"){int[] a=new int[1];Check(SpiGet((uint)Number(i.Key,0,65535),0,a,0));return a[0]==0?"0":"1";}
   throw new IOException("Unknown setting");
  }
  public string Desired(BoostItem i,string before){if(i.Kind=="mouse"){var a=Mouse(before);a[2]=0;return string.Join(",",a.Select(x=>Num(x)));}if(i.Id=="cpu-boost"&&before!="0")return before;return i.Target;}
  public void Write(BoostItem i,string scope,string value){
   if(i.Kind=="reg"){if(value=="missing"){using(var k=Registry.CurrentUser.OpenSubKey(i.Key,true)){if(k!=null)k.DeleteValue(i.Field,false);}}else{int n=Number(value,int.MinValue,int.MaxValue);using(var k=Registry.CurrentUser.CreateSubKey(i.Key)){if(k==null)throw new IOException("레지스트리 접근 실패");k.SetValue(i.Field,n,RegistryValueKind.DWord);}}return;}
   if(i.Kind=="power"){Guid g=Guid.Parse(scope),sub=Guid.Parse(i.Key),field=Guid.Parse(i.Field);uint n;if(!uint.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out n))throw new IOException("전원 값 오류");Check(PowerWriteACValueIndex(IntPtr.Zero,ref g,ref sub,ref field,n));if(power.Current()==g)Check(PowerSetActiveScheme(IntPtr.Zero,ref g));return;}
   if(i.Kind=="mouse"){Check(SpiSetArray(4,0,Mouse(value),3));return;}
   if(i.Kind=="spi"){Check(SpiSetValue((uint)Number(i.Field,0,65535),0,new IntPtr(Number(value,0,1)),3));return;}
   throw new IOException("Unknown setting");
  }
 }
 internal sealed class BoostJournal {
  sealed class Entry {public string Id,Scope,Before,After;}
  readonly string file;readonly IBoostBackend backend;readonly BoostItem[] items;readonly List<Entry> entries=new List<Entry>();
  public BoostJournal(string root,IBoostBackend b,BoostItem[] list,string filename="boost-recovery.xml"){file=Path.Combine(root,filename);backend=b;items=list;Load();}
  public int Pending{get{return entries.Count;}}
  void Load(){if(!File.Exists(file))return;var d=new XmlDocument{XmlResolver=null};var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1000000};using(var reader=XmlReader.Create(file,settings))d.Load(reader);if(d.DocumentElement==null||d.DocumentElement.Name!="boost")throw new IOException("최적화 복구 파일 오류");foreach(XmlElement n in d.DocumentElement.SelectNodes("entry")){var e=new Entry{Id=n.GetAttribute("id"),Scope=n.GetAttribute("scope"),Before=n.GetAttribute("before"),After=n.GetAttribute("after")};var i=items.FirstOrDefault(x=>x.Id==e.Id);Guid g;if(i==null||(i.Kind=="power"?!Guid.TryParse(e.Scope,out g):i.Kind=="gpu"||i.Kind=="display"?!System.Text.RegularExpressions.Regex.IsMatch(e.Scope,"^"+i.Kind+"-[0-9a-f]{16}$"):e.Scope!="user")||e.Before.Length>128||e.After.Length>128||entries.Any(x=>x.Id==e.Id&&x.Scope==e.Scope))throw new IOException("최적화 복구 기록 오류");entries.Add(e);}}
  void Save(){Directory.CreateDirectory(Path.GetDirectoryName(file));var d=new XmlDocument();var root=d.CreateElement("boost");d.AppendChild(root);foreach(var e in entries){var n=d.CreateElement("entry");n.SetAttribute("id",e.Id);n.SetAttribute("scope",e.Scope);n.SetAttribute("before",e.Before);n.SetAttribute("after",e.After);root.AppendChild(n);}string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){d.Save(f);f.Flush(true);}if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}finally{if(File.Exists(tmp))try{File.Delete(tmp);}catch{}}}
  Entry Find(BoostItem i,string scope){return entries.FirstOrDefault(x=>x.Id==i.Id&&x.Scope==scope);}
  public string Inspect(BoostItem i){try{string scope=backend.Scope(i),value=backend.Read(i,scope),desired=backend.Desired(i,value);return value==desired?"설정값 일치":Find(i,scope)!=null?"변경됨 · 복구 기록 있음":value=="missing"?"기본/미설정":"현재 "+value;}catch(Exception ex){return "조회 불가 · "+ex.Message;}}
  public string Apply(BoostItem i){string scope=backend.Scope(i),before=backend.Read(i,scope),after=backend.Desired(i,before);if(before==after)return "이미 설정값 일치";if(Find(i,scope)!=null)throw new IOException("이 항목은 기존 복구 기록이 있습니다. 먼저 복구하세요.");var e=new Entry{Id=i.Id,Scope=scope,Before=before,After=after};entries.Add(e);try{Save();}catch{entries.Remove(e);throw;}try{backend.Write(i,scope,after);if(backend.Read(i,scope)!=after)throw new IOException("설정값 읽기 불일치");return "적용 및 읽기 확인";}catch(Exception ex){try{if(backend.Read(i,scope)==after)backend.Write(i,scope,before);if(backend.Read(i,scope)==before){entries.Remove(e);try{Save();}catch{entries.Add(e);throw;}}}catch{}throw new IOException(ex.Message+" · 복구 기록 확인",ex);}}
  public string RestoreAll(){int ok=0,conflict=0,fail=0;foreach(var e in entries.ToArray().Reverse()){try{var i=items.First(x=>x.Id==e.Id);string current=backend.Read(i,e.Scope);if(current!=e.Before&&current!=e.After){conflict++;continue;}if(current==e.After){backend.Write(i,e.Scope,e.Before);if(backend.Read(i,e.Scope)!=e.Before)throw new IOException("복구 읽기 불일치");}entries.Remove(e);try{Save();}catch{entries.Add(e);throw;}ok++;}catch(Exception ex){fail++;UpdateEngine.Log("Boost restore "+e.Id+": "+ex.Message);}}return string.Format("복구 {0}개 / 외부 변경 보존 {1}개 / 실패 {2}개 / 남은 기록 {3}개",ok,conflict,fail,Pending);}
 }
 internal sealed class BoostPanel:UserControl {
  readonly CheckedListBox list;readonly Label detail,summary;readonly TextBox report;readonly Button apply,restore,refresh;readonly ComboBox mode;BoostJournal journal;readonly BoostItem[] items=WindowsBoost.Items;
  public BoostPanel(){Width=385;Height=720;BackColor=WorkspaceUi.CardColor;ForeColor=Studio.Ink;
   var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Margin=new Padding(0)};p.RowStyles.Add(new RowStyle(SizeType.Absolute,54));p.RowStyles.Add(new RowStyle(SizeType.Absolute,36));p.RowStyles.Add(new RowStyle(SizeType.Absolute,218));p.RowStyles.Add(new RowStyle(SizeType.Absolute,92));p.RowStyles.Add(new RowStyle(SizeType.Absolute,48));p.RowStyles.Add(new RowStyle(SizeType.Absolute,48));p.RowStyles.Add(new RowStyle(SizeType.Absolute,58));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(p);
   summary=new Label{Dock=DockStyle.Fill,Text="실제 Windows 설정 검사",ForeColor=Studio.Accent,TextAlign=ContentAlignment.MiddleLeft};p.Controls.Add(summary,0,0);
   mode=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Studio.Surface,ForeColor=Studio.Ink};mode.Items.AddRange(new object[]{"맞춤 추천 · 균형", "게임 성능 우선 (AC)", "최대 성능 테스트 (AC · 발열 주의)", "Wi-Fi 성능 우선 (AC)", "직접 선택"});mode.SelectedIndex=0;p.Controls.Add(mode,0,1);
   list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BackColor=Studio.Surface,ForeColor=Studio.Ink,HorizontalScrollbar=true,IntegralHeight=false};p.Controls.Add(list,0,2);detail=new Label{Dock=DockStyle.Fill,ForeColor=Studio.Ink,TextAlign=ContentAlignment.MiddleLeft};p.Controls.Add(detail,0,3);
   refresh=WorkspaceUi.Button("상태 검사 / 추천 선택",385,delegate{Inspect(true);});refresh.Dock=DockStyle.Fill;p.Controls.Add(refresh,0,4);
   apply=WorkspaceUi.Button("선택 항목 한 번에 적용",385,delegate{Apply();});apply.Dock=DockStyle.Fill;apply.BackColor=Studio.Accent;apply.ForeColor=Studio.Bg;p.Controls.Add(apply,0,5);
   restore=WorkspaceUi.Button("LUMEN 변경 설정 모두 복구",385,delegate{Restore();});restore.Dock=DockStyle.Fill;p.Controls.Add(restore,0,6);
   report=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Studio.Bg,ForeColor=Studio.Ink,Text="설정을 선택한 후 적용하세요. 자동으로 시스템을 변경하지 않습니다."};p.Controls.Add(report,0,7);
   mode.SelectedIndexChanged+=delegate{if(mode.SelectedIndex!=4)Inspect(true);};
   list.SelectedIndexChanged+=delegate{int n=list.SelectedIndex;detail.Text=n<0?"항목을 선택하면 설명이 표시됩니다.":items[n].Description;};
   try{journal=new BoostJournal(UpdateEngine.Home,new WindowsBoost(UpdateEngine.Home),items);Inspect(true);}catch(Exception ex){summary.Text="복구 기록 오류 · "+ex.Message;apply.Enabled=refresh.Enabled=restore.Enabled=false;}
  }
  public int Pending{get{return journal==null?0:journal.Pending;}}
  public void SelectNetwork(){mode.SelectedIndex=3;Inspect(true);}
  internal static bool RecommendItem(string id,int profile,bool ac,bool wifi,int cores){if(id=="game-mode")return profile!=3;if(!ac)return false;if(profile==3)return wifi&&id=="wifi-power";if(profile==0)return id=="cpu-max"&&cores>=4;if(profile==1||profile==2){if(id=="cpu-max"||id=="cpu-boost"||id=="cpu-epp"||id=="pcie")return true;if(id=="wifi-power")return wifi;if(profile==2&&(id=="cpu-min"||id=="disk"))return true;}return false;}
  static bool Wifi(){try{return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(x=>x.NetworkInterfaceType==System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211&&x.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);}catch{return false;}}
  public void Inspect(bool recommended=false){if(journal==null)return;var selected=list.CheckedIndices.Cast<int>().ToArray();int index=list.SelectedIndex;list.BeginUpdate();list.Items.Clear();int matched=0,unavailable=0;bool ac=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Online,wifi=Wifi();int cores=Environment.ProcessorCount;for(int i=0;i<items.Length;i++){string state=journal.Inspect(items[i]);if(state=="설정값 일치")matched++;if(state.StartsWith("조회 불가"))unavailable++;list.Items.Add(items[i].Name+" · "+state,(recommended?RecommendItem(items[i].Id,mode.SelectedIndex,ac,wifi,cores)&&state!="설정값 일치":selected.Contains(i))&&!state.StartsWith("조회 불가"));}list.EndUpdate();if(index>=0&&index<list.Items.Count)list.SelectedIndex=index;summary.Text=matched+"/"+items.Length+" 설정값 일치 · 조회 불가 "+unavailable+"개\r\n"+cores+" 논리 CPU · "+(ac?"AC":"배터리/알 수 없음")+" · "+(wifi?"Wi-Fi 연결":"Wi-Fi 미감지")+" · 복구 "+journal.Pending+"개";}
  void Apply(){if(journal==null||UpdateEngine.Smoke)return;var selected=list.CheckedIndices.Cast<int>().ToArray();if(selected.Length==0){report.Text="먼저 변경할 항목을 선택하세요.";return;}if(MessageBox.Show(string.Join("\r\n",selected.Select(x=>items[x].Name))+"\r\n\r\n선택한 설정을 실제로 변경합니다. 전원·발열·녹화 기능에 영향이 있을 수 있습니다. 적용할까요?","LUMEN 최적화",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;var a=new List<string>();foreach(int n in selected){try{a.Add(items[n].Name+": "+journal.Apply(items[n]));}catch(Exception ex){a.Add(items[n].Name+": 실패 · "+ex.Message);}}report.Text=string.Join("\r\n",a);Inspect();}
  public void Restore(){if(journal==null||UpdateEngine.Smoke)return;if(journal.Pending==0){report.Text="복구할 변경 사항 없음";return;}if(MessageBox.Show("LUMEN이 저장한 원래 값을 복구할까요? 외부에서 다시 변경한 값은 유지합니다.","LUMEN 복구",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;report.Text=journal.RestoreAll();Inspect();}
 }
}
