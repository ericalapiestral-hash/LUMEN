using System;
using System.Diagnostics;
namespace Lumen {
 static class SelfTest {
  public static int Run(){try{
   if(FileVersionInfo.GetVersionInfo(System.Windows.Forms.Application.ExecutablePath).FileVersion!="6.3.0.0")return 1;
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
   var resources=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames();
   foreach(string resource in resources)if(resource.IndexOf("PresentMon",StringComparison.OrdinalIgnoreCase)>=0||resource.IndexOf("NativeDriver",StringComparison.OrdinalIgnoreCase)>=0)return 14;
   var assembly=System.Reflection.Assembly.GetExecutingAssembly();foreach(string name in new[]{"PerformancePanel","DriverPanel","SystemSuite","BoostPanel","LiveCapture","ResourcePanel"})if(assembly.GetType("Lumen."+name)!=null)return 15;
   return 0;
  }catch{return 99;}}
 }
}
