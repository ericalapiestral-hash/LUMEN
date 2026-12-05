using System;
using System.Diagnostics;
namespace Lumen {
 sealed class FakeBoost:IBoostBackend {public string Value="missing";public bool Fail;public string Scope(BoostItem i){return "user";}public string Read(BoostItem i,string s){return Value;}public string Desired(BoostItem i,string b){return i.Target;}public void Write(BoostItem i,string s,string v){if(Fail)throw new System.IO.IOException("fake failure");Value=v;}}
 static class SelfTest {
  public static int Run(){try{
   if(FileVersionInfo.GetVersionInfo(System.Windows.Forms.Application.ExecutablePath).FileVersion!="5.6.0.0")return 1;
   if(Tone.Names.Length!=Tone.Default.Length||Tone.Min.Length!=Tone.Default.Length||Tone.Max.Length!=Tone.Default.Length)return 2;
   foreach(int[] p in Tone.PresetValues){if(Tone.Pack(Tone.Parse(Tone.Pack(p)))!=Tone.Pack(p))return 3;for(int c=0;c<3;c++){double prev=-1;for(int i=0;i<=255;i++){double x=Tone.Eval(i/255.0,c,p);if(double.IsNaN(x)||x<0||x>1||x<prev-1e-9)return 4;prev=x;}}}
   for(int i=0;i<=255;i++)if(Math.Abs(Tone.Eval(i/255.0,0,Tone.Default)-i/255.0)>1e-9)return 5;
   if(Tone.Parse("999,0,-999")[0]!=Tone.Max[0]||Tone.Parse("999,0,-999")[1]!=Tone.Min[1])return 6;
   if(!Gamma.Similar(new ushort[]{0,1000,65535},new ushort[]{0,1100,65535})||Gamma.Similar(new ushort[]{0,1000,65535},new ushort[]{0,3000,65535}))return 7;
   for(int a=0;a<2;a++)for(int b=0;b<2;b++)for(int c=0;c<2;c++)for(int d=0;d<2;d++){bool expect=a==0||b==1||(c==1&&d==1);if(Studio.FilterAllowed(a==1,b==1,c==1,d==1)!=expect)return 8;}
   if(Studio.RetryDelay(1)!=450||Studio.RetryDelay(2)!=900||Studio.RetryDelay(3)!=1800)return 9;
   if(UpdateEngine.ChecksumFor(new string('a',64)+"  LUMEN.exe")!=new string('a',64))return 10;
   if(!Studio.OverlayStyleOk(0x08000080)||Studio.OverlayStyleOk(0x08040080)||Studio.OverlayStyleOk(0x80))return 11;
   if(Tone.Recommend("TslGame.exe",false)!=1||Tone.Recommend("GenshinImpact",false)!=2||Tone.Recommend("cs2",false)!=3||Tone.Recommend("SCPSL.exe",false)!=3||Tone.Recommend("unknown",true)!=5||Tone.Recommend("notepad",false)!=-1)return 12;
   for(int i=0;i<Tone.Names.Length;i++){if(Tone.SliderValue(i,-1)!=Tone.Min[i]||Tone.SliderValue(i,2)!=Tone.Max[i])return 13;}
   var ping=PingSummary.Calculate(new long[]{10,20,-1,30,40});if(ping.Received!=4||Math.Abs(ping.Mean-25)>0.001||Math.Abs(ping.Jitter-10)>0.001||Math.Abs(ping.Loss-20)>0.001)return 14;
   var frame=FrameSummary.Calculate(new double[]{10,10,10,20});if(Math.Abs(frame.Fps-80)>0.001||frame.P95!=20||frame.Low1!=50||FrameSummary.Suggest(10,144,true)!=100)return 15;
   if(Math.Abs(SystemMetrics.Cpu(40,80,20,0,0,0)-60)>0.001)return 16;
   if(!PowerLease.ShouldRestore(PowerLease.High,PowerLease.High)||PowerLease.ShouldRestore(Guid.Empty,PowerLease.High))return 17;
   string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Lumen-clean-test-"+Guid.NewGuid().ToString("N"));try{System.IO.Directory.CreateDirectory(root);string tmp=System.IO.Path.Combine(root,"temp");System.IO.Directory.CreateDirectory(tmp);string old=System.IO.Path.Combine(tmp,"old.tmp");System.IO.File.WriteAllText(old,"test");System.IO.File.SetLastWriteTimeUtc(old,DateTime.UtcNow.AddDays(-31));var q=new Quarantine(root,tmp);var entries=q.Scan(true);if(entries.Count!=1||!Quarantine.SafeLeaf(old,tmp)||Quarantine.SafeLeaf(System.IO.Path.Combine(root,"outside.tmp"),tmp))return 18;string folder=q.Move(entries[0]);if(System.IO.File.Exists(old)||q.Entries().Count!=1)return 19;q.Restore(folder);if(System.IO.File.ReadAllText(old)!="test"||q.Entries().Count!=0)return 20;}finally{try{System.IO.Directory.Delete(root,true);}catch{}}
   var parser=new LiveCsv(42,true);var now=DateTime.UtcNow;parser.Feed("Application,ProcessID,SwapChainAddress,MsBetweenPresents",now);parser.Feed("game.exe,42,A,10",now);parser.Feed("game.exe,42,A,20",now);parser.Feed("other.exe,43,A,1",now);parser.Feed("game.exe,42,B,5",now);var live=parser.Snapshot(now);if(live==null||live.Count!=2||Math.Abs(live.Fps-1000.0/15)>0.01||parser.Snapshot(now.AddSeconds(4))!=null||parser.Complete().Count!=2)return 21;
   if(EmbeddedPresentMon.Available){using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumen.PresentMon.exe"))using(var sha=System.Security.Cryptography.SHA256.Create()){if(!string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),EmbeddedPresentMon.Digest,StringComparison.OrdinalIgnoreCase))return 22;}using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumen.PresentMon.License")){if(stream==null)return 23;}}
   string boostRoot=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Lumen-boost-test-"+Guid.NewGuid().ToString("N"));try{var fake=new FakeBoost();var item=WindowsBoost.Items[0];var journal=new BoostJournal(boostRoot,fake,WindowsBoost.Items);if(journal.Apply(item)!="적용 및 읽기 확인"||fake.Value!="1"||journal.Pending!=1)return 24;var reload=new BoostJournal(boostRoot,fake,WindowsBoost.Items);if(reload.Pending!=1)return 25;fake.Value="2";reload.RestoreAll();if(fake.Value!="2"||reload.Pending!=1)return 26;fake.Value="1";reload.RestoreAll();if(fake.Value!="missing"||reload.Pending!=0)return 27;fake.Fail=true;try{reload.Apply(item);return 28;}catch{}if(fake.Value!="missing"||reload.Pending!=0)return 29;}finally{try{System.IO.Directory.Delete(boostRoot,true);}catch{}}
   if(!BoostPanel.RecommendItem("cpu-max",1,true,false,8)||BoostPanel.RecommendItem("cpu-max",2,false,true,8)||BoostPanel.RecommendItem("cpu-min",1,true,true,8)||!BoostPanel.RecommendItem("cpu-min",2,true,true,8)||BoostPanel.RecommendItem("wifi-power",3,true,false,8))return 30;
   if(!PerformancePanel.CompareFrames(frame,frame).Contains("80.0")&&!PerformancePanel.CompareFrames(frame,frame).Contains("80,0"))return 31;
   string reg=@"Software\LUMEN-Test-"+Guid.NewGuid().ToString("N");try{using(var run=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(reg+@"\Run"))run.SetValue("test","%TEMP%\\example.exe",Microsoft.Win32.RegistryValueKind.ExpandString);var store=new StartupStore(Microsoft.Win32.Registry.CurrentUser,reg+@"\Run",reg+@"\Backup");var list=store.List();if(list.Count!=1||list[0].Saved)return 32;store.Disable(list[0]);list=store.List();if(list.Count!=1||!list[0].Saved||list[0].Kind!=Microsoft.Win32.RegistryValueKind.ExpandString)return 33;store.Restore(list[0]);list=store.List();if(list.Count!=1||list[0].Saved||list[0].Command!="%TEMP%\\example.exe")return 34;}finally{try{Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(reg,false);}catch{}}
   string sample="identity|gpu|gpu-0123456789abcdef\nfps|120|30|300|1";if(GpuBackend.Identity(sample,"gpu")!="gpu-0123456789abcdef"||GpuBackend.Value(sample,"fps")!="120")return 35;
   if(Math.Abs(TrafficSampler.Mbps(0,125000,1)-1)>0.001||!double.IsNaN(TrafficSampler.Mbps(10,2,1)))return 36;
   if(!DriverPanel.FormatMetrics("name|Test GPU\nusage|50\nvram|4000\ntotal|8000").Contains("Test GPU"))return 37;
   return 0;
  }catch{return 99;}}
 }
}
