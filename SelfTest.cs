using System;
using System.Diagnostics;
namespace Lumen {
 static class SelfTest {
  public static int Run(){try{
   if(FileVersionInfo.GetVersionInfo(System.Windows.Forms.Application.ExecutablePath).FileVersion!="4.1.0.0")return 1;
   if(Tone.Names.Length!=Tone.Default.Length||Tone.Min.Length!=Tone.Default.Length||Tone.Max.Length!=Tone.Default.Length)return 2;
   foreach(int[] p in Tone.PresetValues){if(Tone.Pack(Tone.Parse(Tone.Pack(p)))!=Tone.Pack(p))return 3;for(int c=0;c<3;c++){double prev=-1;for(int i=0;i<=255;i++){double x=Tone.Eval(i/255.0,c,p);if(double.IsNaN(x)||x<0||x>1||x<prev-1e-9)return 4;prev=x;}}}
   for(int i=0;i<=255;i++)if(Math.Abs(Tone.Eval(i/255.0,0,Tone.Default)-i/255.0)>1e-9)return 5;
   if(Tone.Parse("999,0,-999")[0]!=Tone.Max[0]||Tone.Parse("999,0,-999")[1]!=Tone.Min[1])return 6;
   if(!Gamma.Similar(new ushort[]{0,1000,65535},new ushort[]{0,1100,65535})||Gamma.Similar(new ushort[]{0,1000,65535},new ushort[]{0,3000,65535}))return 7;
   return 0;
  }catch{return 99;}}
 }
}
