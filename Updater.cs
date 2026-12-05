using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
[assembly: AssemblyVersion("4.0.0.0")]
[assembly: AssemblyFileVersion("4.0.0.0")]
namespace Lumen {
 sealed class ReleaseInfo { public Version Version; public string Url, Hash; public long Size; }
 sealed class TimedClient:WebClient {protected override WebRequest GetWebRequest(Uri address){var r=base.GetWebRequest(address);r.Timeout=20000;var h=r as HttpWebRequest;if(h!=null)h.ReadWriteTimeout=20000;return r;}}
 static class UpdateEngine {
  // Public releases only. No GitHub credential is read or stored.
  const string Repo="ericalapiestral-hash/LUMEN";
  static readonly Version Current=new Version(4,0,0,0);
  static TimedClient Client(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;var c=new TimedClient();c.Headers[HttpRequestHeader.UserAgent]="LUMEN/4.0.0";return c;}
  public static ReleaseInfo Check(){using(var c=Client()){
   var json=new JavaScriptSerializer().DeserializeObject(c.DownloadString("https://api.github.com/repos/"+Repo+"/releases/latest")) as Dictionary<string,object>;
   if(json==null)throw new IOException("Invalid GitHub response");var tag=Convert.ToString(json["tag_name"]);if(!Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$"))throw new IOException("Unexpected release tag");
   Version version;if(!Version.TryParse(tag.Substring(1)+".0",out version))throw new IOException("Invalid version");if(version<=Current)return null;
   foreach(var item in (object[])json["assets"]){var a=item as Dictionary<string,object>;if(a==null||Convert.ToString(a["name"])!="LUMEN.exe")continue;
    string url=Convert.ToString(a["browser_download_url"]),expected="https://github.com/"+Repo+"/releases/download/"+tag+"/LUMEN.exe";if(!string.Equals(url,expected,StringComparison.OrdinalIgnoreCase))throw new IOException("Unexpected asset URL");
    object digest;if(!a.TryGetValue("digest",out digest)||!Regex.IsMatch(Convert.ToString(digest),@"^sha256:[a-fA-F0-9]{64}$"))throw new IOException("Release SHA-256 digest unavailable");
    long size=Convert.ToInt64(a["size"]);if(size<1024||size>50*1024*1024)throw new IOException("Unexpected asset size");return new ReleaseInfo{Version=version,Url=url,Hash=Convert.ToString(digest).Substring(7),Size=size};}
   throw new IOException("LUMEN.exe release asset not found");}}
  static string Hash(string file){using(var f=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
  static void Validate(string path,string hash){if(!string.Equals(Hash(path),hash,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 mismatch");}
  public static string Stage(ReleaseInfo info){string dir=Path.GetDirectoryName(Application.ExecutablePath);string path=Path.Combine(dir,".LUMEN-update-"+Guid.NewGuid().ToString("N")+".exe");try{using(var c=Client())using(var input=c.OpenRead(info.Url))using(var output=new FileStream(path,FileMode.CreateNew)){byte[] b=new byte[32768];int n;long total=0;while((n=input.Read(b,0,b.Length))>0){total+=n;if(total>info.Size)throw new IOException("Asset exceeds expected size");output.Write(b,0,n);}if(total!=info.Size)throw new IOException("Incomplete download");}Validate(path,info.Hash);if(FileVersionInfo.GetVersionInfo(path).FileVersion!=info.Version.ToString())throw new IOException("Asset version mismatch");return path;}catch{try{File.Delete(path);}catch{}throw;}}
  public static void DeleteStaged(string path){try{if(!string.IsNullOrEmpty(path)&&Path.GetFileName(path).StartsWith(".LUMEN-update-",StringComparison.Ordinal)&&string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetDirectoryName(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase))File.Delete(path);}catch{}}
  public static void CleanupHelper(string[] args){if(args.Length!=3||args[0]!="--cleanup-helper")return;int pid; if(!int.TryParse(args[1],out pid))return;string path;try{path=Path.GetFullPath(args[2]);if(!string.Equals(Path.GetDirectoryName(path),Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)||!Regex.IsMatch(Path.GetFileName(path),@"^LUMEN-installer-[a-f0-9]{32}\.exe$"))return;}catch{return;}var thread=new System.Threading.Thread(delegate(){try{using(var proc=Process.GetProcessById(pid)){if(!proc.WaitForExit(30000))return;}}catch(ArgumentException){}catch{return;}for(int i=0;i<5;i++){try{File.Delete(path);return;}catch{System.Threading.Thread.Sleep(500);}}});thread.IsBackground=true;thread.Start();}
  static string Q(string value){return "\""+value+"\"";}
  public static void LaunchInstaller(string staged,ReleaseInfo info){string helper=Path.Combine(Path.GetTempPath(),"LUMEN-installer-"+Guid.NewGuid().ToString("N")+".exe");File.Copy(Application.ExecutablePath,helper);try{var p=Process.Start(new ProcessStartInfo(helper,"--apply-update "+Process.GetCurrentProcess().Id+" "+Q(Application.ExecutablePath)+" "+Q(staged)+" "+info.Hash){UseShellExecute=false});if(p==null)throw new IOException("Installer did not launch");p.Dispose();}catch{try{File.Delete(helper);}catch{}throw;}}
  public static bool TryInstall(string[] args){if(args.Length==0||args[0]!="--apply-update")return false;string target=null,backup=null;bool replaced=false;try{if(args.Length!=5)throw new IOException("Invalid installer parameters");int pid=int.Parse(args[1]);target=Path.GetFullPath(args[2]);string staged=Path.GetFullPath(args[3]);if(!string.Equals(Path.GetFileName(target),"LUMEN.exe",StringComparison.OrdinalIgnoreCase)||!string.Equals(Path.GetDirectoryName(staged),Path.GetDirectoryName(target),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(staged).StartsWith(".LUMEN-update-",StringComparison.Ordinal))throw new IOException("Invalid update path");if(!Regex.IsMatch(args[4],@"^[a-fA-F0-9]{64}$"))throw new IOException("Invalid SHA-256");try{using(var p=Process.GetProcessById(pid)){if(!p.WaitForExit(45000))throw new IOException("LUMEN did not exit; update cancelled");}}catch(ArgumentException){}Validate(staged,args[4]);backup=target+"."+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")+".bak";File.Replace(staged,target,backup);replaced=true;var next=Process.Start(new ProcessStartInfo(target,"--cleanup-helper "+Process.GetCurrentProcess().Id+" "+Q(Application.ExecutablePath)){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=false});if(next==null)throw new IOException("Restart failed");next.Dispose();}catch(Exception e){if(replaced){try{File.Replace(backup,target,null);Process.Start(target);}catch{}}MessageBox.Show("Update failed: "+e.Message,"LUMEN updater");}return true;}
 }
}
