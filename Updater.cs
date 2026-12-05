using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
[assembly: AssemblyVersion("5.3.0.0")]
[assembly: AssemblyFileVersion("5.3.0.0")]
namespace Lumen {
 sealed class ReleaseInfo { public Version Version; public string Url, Hash, ChecksumUrl; public long Size; }
 sealed class TimedClient:WebClient {protected override WebRequest GetWebRequest(Uri address){var r=base.GetWebRequest(address);r.Timeout=25000;var h=r as HttpWebRequest;if(h!=null)h.ReadWriteTimeout=25000;return r;}}
 static class UpdateEngine {
  const string Repo="ericalapiestral-hash/LUMEN",Root="https://github.com/"+Repo,Api="https://api.github.com/repos/"+Repo+"/releases/latest";
  static readonly Version Current=new Version(5,3,0,0);
  public static bool Smoke;
  public static string Home {get{if(Smoke){string h=Environment.GetEnvironmentVariable("LUMEN_UPDATE_TEST_HOME");if(string.IsNullOrEmpty(h))throw new IOException("Missing test home");return Path.GetFullPath(h);}return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LUMEN");}}
  public static string LogPath {get{return Path.Combine(Home,"update.log");}}
  static readonly object LogLock=new object();
  public static void Log(string message){try{lock(LogLock){Directory.CreateDirectory(Home);File.AppendAllText(LogPath,DateTime.Now.ToString("o")+" "+message+Environment.NewLine,Encoding.UTF8);}}catch{}}
  public static bool SkipStartupCheck(){string v=Environment.GetEnvironmentVariable("LUMEN_UPDATE_SKIP");Environment.SetEnvironmentVariable("LUMEN_UPDATE_SKIP",null);return Smoke||v=="1";}
  static TimedClient Client(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;var c=new TimedClient();c.Headers[HttpRequestHeader.UserAgent]="LUMEN/5.3.0";c.Headers[HttpRequestHeader.CacheControl]="no-cache";return c;}
  static string Small(string url){using(var c=Client())using(var stream=c.OpenRead(url))using(var ms=new MemoryStream()){byte[] b=new byte[8192];int n;while((n=stream.Read(b,0,b.Length))>0){if(ms.Length+n>1024*1024)throw new IOException("Metadata too large");ms.Write(b,0,n);}return Encoding.UTF8.GetString(ms.ToArray()).TrimStart('\uFEFF');}}
  static Dictionary<string,object> Json(string url){var d=new JavaScriptSerializer().DeserializeObject(Small(url)) as Dictionary<string,object>;if(d==null)throw new IOException("Invalid update metadata");return d;}
  static string Field(Dictionary<string,object> d,string k){object v;return d.TryGetValue(k,out v)?Convert.ToString(v):"";}
  static ReleaseInfo Metadata(string tag,string name,long size,string hash,string url,string checksum){Version ver;if(!Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$")||!Version.TryParse(tag.Substring(1)+".0",out ver)||name!="LUMEN.exe"||size<1024||size>50*1024*1024)throw new IOException("Invalid release metadata");string prefix=Root+"/releases/download/"+tag+"/";if(url!=prefix+name||checksum!=prefix+"SHA256SUMS.txt"||(!string.IsNullOrEmpty(hash)&&!Regex.IsMatch(hash,@"^[a-fA-F0-9]{64}$")))throw new IOException("Invalid release URL or hash");return new ReleaseInfo{Version=ver,Url=url,ChecksumUrl=checksum,Hash=hash,Size=size};}
  static ReleaseInfo FromApi(){var d=Json(Api);if(Convert.ToBoolean(d["draft"])||Convert.ToBoolean(d["prerelease"]))throw new IOException("Not a stable release");Dictionary<string,object> exe=null,sum=null;foreach(var item in (object[])d["assets"]){var a=item as Dictionary<string,object>;if(a==null)continue;if(Field(a,"name")=="LUMEN.exe")exe=a;if(Field(a,"name")=="SHA256SUMS.txt")sum=a;}if(exe==null||sum==null)throw new IOException("Missing release assets");string digest=Field(exe,"digest");if(digest.StartsWith("sha256:",StringComparison.Ordinal))digest=digest.Substring(7);else if(digest!="")throw new IOException("Unsupported digest");return Metadata(Field(d,"tag_name"),Field(exe,"name"),Convert.ToInt64(exe["size"]),digest,Field(exe,"browser_download_url"),Field(sum,"browser_download_url"));}
  static ReleaseInfo FromManifest(){var d=Json(Root+"/releases/latest/download/update-manifest.json");if(Convert.ToInt32(d["schema"])!=1)throw new IOException("Unsupported manifest");string tag=Field(d,"version"),name=Field(d,"name"),hash=Field(d,"sha256"),prefix=Root+"/releases/download/"+tag+"/";if(!Regex.IsMatch(hash,@"^[a-fA-F0-9]{64}$"))throw new IOException("Missing manifest digest");return Metadata(tag,name,Convert.ToInt64(d["size"]),hash,prefix+name,prefix+"SHA256SUMS.txt");}
  public static ReleaseInfo Check(){Exception last=null;for(int attempt=0;attempt<2;attempt++){foreach(Func<ReleaseInfo> source in new Func<ReleaseInfo>[] {FromApi,FromManifest}){try{var info=source();return info.Version>Current?info:null;}catch(Exception ex){last=ex;Log("Discovery: "+ex.Message);}}if(attempt==0)Thread.Sleep(1000);}throw new IOException("업데이트 서버 연결 실패",last);}
  internal static string Hash(string file){using(var f=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
  internal static string ChecksumFor(string data){foreach(string line in data.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){var m=Regex.Match(line.TrimStart('\uFEFF'),@"^([a-fA-F0-9]{64})\s+\*?LUMEN\.exe\s*$");if(m.Success)return m.Groups[1].Value;}throw new IOException("SHA-256 checksum missing");}
  static string RunningPath(){try{using(var p=Process.GetCurrentProcess())return Path.GetFullPath(p.MainModule.FileName);}catch{return "";}}
  static string AssemblyPath(){try{return Assembly.GetExecutingAssembly().Location;}catch{return "";}}
  static bool MatchesRunning(string path){try{if(string.IsNullOrEmpty(path)||!File.Exists(path))return false;var a=AssemblyName.GetAssemblyName(path);var current=Assembly.GetExecutingAssembly().GetName();return string.Equals(a.Name,current.Name,StringComparison.OrdinalIgnoreCase)&&a.Version==current.Version;}catch{return false;}}
  static bool WritableDirectory(string dir){string probe=null;try{Directory.CreateDirectory(dir);probe=Path.Combine(dir,".LUMEN-probe-"+Guid.NewGuid().ToString("N"));using(var f=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){}return true;}catch{return false;}finally{if(probe!=null)try{File.Delete(probe);}catch{}}}
  internal static string RecoveryTarget(string root){string dir=Path.Combine(root,"app");Directory.CreateDirectory(dir);string path=Path.Combine(dir,"LUMEN.exe");if(File.Exists(path)||Directory.Exists(path)){dir=Path.Combine(dir,"recovered-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);path=Path.Combine(dir,"LUMEN.exe");}return path;}
  static string ResolveTarget(out bool recovery){string running=RunningPath();foreach(string raw in new[]{running,Application.ExecutablePath,AssemblyPath()}){try{if(string.IsNullOrEmpty(raw))continue;string path=Path.GetFullPath(raw);Log("Checking active executable path: "+path);if(MatchesRunning(path)&&WritableDirectory(Path.GetDirectoryName(path))){recovery=false;return path;}}catch(Exception ex){Log("Path check: "+ex.Message);}}
   recovery=true;string target=RecoveryTarget(Home);Log("Original path unavailable; safe recovery target: "+target);return target;}
  static string StageDir(){return Path.Combine(Home,"updates");}
  public static string CurrentLocation(){string p=RunningPath();return (File.Exists(p)?"현재 실행 파일: ":"현재 실행 경로가 사라짐: ")+p+"\r\n복구 위치: "+Path.Combine(Home,"app","LUMEN.exe");}
  public static string Stage(ReleaseInfo info,Action<long,long> progress,Func<bool> cancelled){Directory.CreateDirectory(StageDir());string path=Path.Combine(StageDir(),".LUMEN-update-"+Guid.NewGuid().ToString("N")+".exe");for(int attempt=1;attempt<=3;attempt++){try{if(cancelled())throw new OperationCanceledException();string expected=ChecksumFor(Small(info.ChecksumUrl));if(!string.IsNullOrEmpty(info.Hash)&&!string.Equals(info.Hash,expected,StringComparison.OrdinalIgnoreCase))throw new IOException("Release checksum mismatch");using(var c=Client())using(var input=c.OpenRead(info.Url))using(var output=new FileStream(path,FileMode.CreateNew)){byte[] b=new byte[65536];int n;long total=0;while((n=input.Read(b,0,b.Length))>0){if(cancelled())throw new OperationCanceledException();total+=n;if(total>info.Size)throw new IOException("Asset exceeds expected size");output.Write(b,0,n);progress(total,info.Size);}output.Flush(true);if(total!=info.Size)throw new IOException("Incomplete download");}if(cancelled())throw new OperationCanceledException();if(!string.Equals(Hash(path),expected,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 mismatch");if(FileVersionInfo.GetVersionInfo(path).FileVersion!=info.Version.ToString())throw new IOException("Asset version mismatch");info.Hash=expected;Log("Staged update "+info.Version);return path;}catch(OperationCanceledException){DeleteStaged(path);throw;}catch(Exception e){DeleteStaged(path);Log("Download "+attempt+"/3: "+e.Message);if(attempt==3)throw;Thread.Sleep(attempt*1000);}}throw new IOException("Download failed");}
  public static void DeleteStaged(string path){try{if(!string.IsNullOrEmpty(path)&&Regex.IsMatch(Path.GetFileName(path),@"^\.LUMEN-update-[a-f0-9]{32}\.exe$")&&string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(StageDir()),StringComparison.OrdinalIgnoreCase))File.Delete(path);}catch{}}
  static string Quote(string s){return "'"+s.Replace("'","''")+"'";}
  static string Script(string old,string staged,int pid,string ready,string ack,string log,string digest,bool test,bool recovery=false){return "$old="+Quote(old)+"\n$new="+Quote(staged)+"\n$ready="+Quote(ready)+"\n$ack="+Quote(ack)+"\n$log="+Quote(log)+"\n$digest="+Quote(digest)+"\n$parentId="+pid+"\n$test="+(test?"$true":"$false")+"\n$recovery="+(recovery?"$true":"$false")+"\n"+Helper;}
  static Process Launch(string script,string cwd){string ps=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"System32\WindowsPowerShell\v1.0\powershell.exe");if(!File.Exists(ps))throw new IOException("Windows PowerShell not found");var si=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=cwd};si.EnvironmentVariables.Remove("LUMEN_UPDATE_READY");si.EnvironmentVariables.Remove("LUMEN_UPDATE_SKIP");si.EnvironmentVariables.Remove("LUMEN_UPDATE_TEST_HOME");var p=Process.Start(si);if(p==null)throw new IOException("Update helper did not start");return p;}
  public static void LaunchInstaller(string staged,ReleaseInfo info){
   if(!File.Exists(staged)||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(staged)),Path.GetFullPath(StageDir()),StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid staged update path");
   bool recovery;string target=ResolveTarget(out recovery);Directory.CreateDirectory(Home);string token=Guid.NewGuid().ToString("N"),ack=Path.Combine(Home,"ack-"+token),ready=Path.Combine(Home,"ready-"+token);
   string sibling=Path.Combine(Path.GetDirectoryName(target),".LUMEN-update-"+token+".exe");bool accepted=false;
   try{try{File.Copy(staged,sibling,false);}catch(IOException){if(recovery)throw;recovery=true;target=RecoveryTarget(Home);sibling=Path.Combine(Path.GetDirectoryName(target),".LUMEN-update-"+token+".exe");File.Copy(staged,sibling,false);}catch(UnauthorizedAccessException){if(recovery)throw;recovery=true;target=RecoveryTarget(Home);sibling=Path.Combine(Path.GetDirectoryName(target),".LUMEN-update-"+token+".exe");File.Copy(staged,sibling,false);}
    if(!string.Equals(Hash(sibling),info.Hash,StringComparison.OrdinalIgnoreCase))throw new IOException("Copied update checksum mismatch");
    using(var p=Launch(Script(target,sibling,Process.GetCurrentProcess().Id,ready,ack,LogPath,info.Hash,false,recovery),Path.GetDirectoryName(target))){var deadline=Stopwatch.StartNew();while(deadline.ElapsedMilliseconds<12000){if(File.Exists(ack)&&!p.HasExited){accepted=true;DeleteStaged(staged);return;}if(p.HasExited)throw new IOException("업데이트 도우미 시작 실패 · "+LogPath);Thread.Sleep(100);}try{p.Kill();p.WaitForExit(3000);}catch{}throw new IOException("업데이트 도우미 응답 시간 초과 · 현재 버전 유지");}
   }finally{if(!accepted)try{File.Delete(sibling);}catch{}}
  }
  public static void ReportReady(){string marker=Environment.GetEnvironmentVariable("LUMEN_UPDATE_READY");Environment.SetEnvironmentVariable("LUMEN_UPDATE_READY",null);if(string.IsNullOrEmpty(marker))return;try{string p=Path.GetFullPath(marker);if(!string.Equals(Path.GetDirectoryName(p),Path.GetFullPath(Home),StringComparison.OrdinalIgnoreCase)||!Regex.IsMatch(Path.GetFileName(p),@"^ready-[a-f0-9]{32}$"))return;File.WriteAllText(p,"ready",Encoding.ASCII);}catch(Exception ex){Log("Startup marker failed: "+ex.Message);}}
  public static int IntegrationTest(){string root=Path.Combine(Path.GetTempPath(),"LUMEN update test ' "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{string old=Path.Combine(root,"Renamed LUMEN.exe"),staged=Path.Combine(root,"staged.exe"),log=Path.Combine(root,"update.log");File.Copy(Application.ExecutablePath,old);string original=Hash(old);for(int i=0;i<2;i++){if(i==0)File.Copy(Application.ExecutablePath,staged);else File.WriteAllText(staged,"not an executable");string token=Guid.NewGuid().ToString("N");using(var p=Launch(Script(old,staged,0,Path.Combine(root,"ready-"+token),Path.Combine(root,"ack-"+token),log,Hash(staged),true),root)){if(!p.WaitForExit(180000)){p.Kill();return 21;}if((i==0&&p.ExitCode!=0)||(i==1&&p.ExitCode==0))return 22;}if(!File.Exists(old)||Hash(old)!=original||File.Exists(staged)||Directory.GetFiles(root,"*.bak-*").Length!=0||Directory.GetFiles(root,"*.failed-*").Length!=0)return 23;}string recovered=RecoveryTarget(root);File.Copy(Application.ExecutablePath,staged);string rt=Guid.NewGuid().ToString("N");using(var p=Launch(Script(recovered,staged,0,Path.Combine(root,"ready-"+rt),Path.Combine(root,"ack-"+rt),log,Hash(staged),true,true),Path.GetDirectoryName(recovered))){if(!p.WaitForExit(180000)){p.Kill();return 26;}if(p.ExitCode!=0)return 27;}if(!File.Exists(recovered)||Hash(recovered)!=original||File.Exists(staged)||RecoveryTarget(root)==recovered)return 28;
   string data=File.ReadAllText(log);return data.Contains("SUCCESS")&&data.Contains("ROLLBACK: previous executable restored.")&&data.Contains("RECOVERY: installing to")?0:24;}catch(Exception ex){File.WriteAllText(Path.Combine(root,"test-error.txt"),ex.ToString());return 25;}finally{try{File.Copy(Path.Combine(root,"update.log"),Path.Combine(Path.GetDirectoryName(Application.ExecutablePath),"update-integration.log"),true);}catch{}try{Directory.Delete(root,true);}catch{}}}
  public static void CleanupHelper(string[] args){if(args.Length!=3||args[0]!="--cleanup-helper")return;int pid; if(!int.TryParse(args[1],out pid))return;string path;try{path=Path.GetFullPath(args[2]);if(!string.Equals(Path.GetDirectoryName(path),Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)||!Regex.IsMatch(Path.GetFileName(path),@"^LUMEN-installer-[a-f0-9]{32}\.exe$"))return;}catch{return;}var thread=new System.Threading.Thread(delegate(){try{using(var proc=Process.GetProcessById(pid)){if(!proc.WaitForExit(30000))return;}}catch(ArgumentException){}catch{return;}for(int i=0;i<5;i++){try{File.Delete(path);return;}catch{System.Threading.Thread.Sleep(500);}}});thread.IsBackground=true;thread.Start();}

  static readonly string Helper=@"
$ErrorActionPreference='Stop'
$bak=$old+'.bak-'+[Guid]::NewGuid().ToString('N')
$failed=$old+'.failed-'+[Guid]::NewGuid().ToString('N')
$moved=$false
$installed=$false
$child=$null
$lock=$null
function Write-Log([string]$message) {
    try { Add-Content -LiteralPath $log -Value (""$(Get-Date -Format o) $message"") -Encoding UTF8 } catch {}
}
function Move-Retry([string]$src,[string]$dst) {
    for ($i=0;$i -lt 80;$i++) {
        try { Move-Item -LiteralPath $src -Destination $dst -Force -ErrorAction Stop;return }
        catch { if ($i -eq 79) {throw};Start-Sleep -Milliseconds 500 }
    }
}
function Remove-Generated([string]$path) {
    for ($i=0;$i -lt 20;$i++) {
        try {
            if (Test-Path -LiteralPath $path -PathType Leaf) {Remove-Item -LiteralPath $path -Force -ErrorAction Stop}
            return
        } catch {
            if ($i -eq 19) {Write-Log (""CLEANUP DEFERRED: ""+$path);return}
            Start-Sleep -Milliseconds 250
        }
    }
}
function Start-App([bool]$rollback) {
    $env:LUMEN_UPDATE_SKIP='1'
    if ($rollback) { Remove-Item Env:LUMEN_UPDATE_READY -ErrorAction SilentlyContinue }
    else { $env:LUMEN_UPDATE_READY=$ready }
    if ($test) {
        $env:LUMEN_UPDATE_TEST_HOME=Split-Path -Parent $log
        $proc=Start-Process -FilePath $old -WorkingDirectory (Split-Path -Parent $old) -ArgumentList '--update-smoke-test' -PassThru
    } else { $proc=Start-Process -FilePath $old -WorkingDirectory (Split-Path -Parent $old) -PassThru }
    return $proc
}
try {
    # Keep coordination files in the app data directory, not on the desktop.
    $pathBytes=[Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($old).ToUpperInvariant())
    $lockHash=[Security.Cryptography.SHA256]::Create()
    try {$lockName=[BitConverter]::ToString($lockHash.ComputeHash($pathBytes)).Replace('-','')}
    finally {$lockHash.Dispose()}
    $lockPath=Join-Path (Split-Path -Parent $log) (""update-""+$lockName+"".lock"")
    $lock=[System.IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None')
    if (!(Test-Path -LiteralPath $new -PathType Leaf)) {throw 'Missing staged update.'}
    if ($recovery) {
        if (Test-Path -LiteralPath $old) {throw 'Recovery destination already exists.'}
        Write-Log (""RECOVERY: installing to ""+$old)
    } elseif (!(Test-Path -LiteralPath $old -PathType Leaf)) {throw 'Current executable moved during update; retry to recover.'}
    $sha=[System.Security.Cryptography.SHA256]::Create()
    $inputStream=[System.IO.File]::OpenRead($new)
    try {$actual=[BitConverter]::ToString($sha.ComputeHash($inputStream)).Replace('-','')}
    finally {$inputStream.Dispose();$sha.Dispose()}
    if ($digest -notmatch '^[a-fA-F0-9]{64}$' -or $actual -ne $digest) {throw 'Staged update checksum mismatch.'}
    Set-Content -LiteralPath $ack -Value 'ready' -Encoding ASCII
    Write-Log 'Helper ready; waiting for application exit.'
    if ($parentId -gt 0) {
        $p=Get-Process -Id $parentId -ErrorAction SilentlyContinue
        if ($p -and (-not $p.WaitForExit(60000))) {throw 'Old application did not exit.'}
    }
    # Renaming the old executable may require waiting for the onefile parent to release it.
    if ($recovery) {
        if (Test-Path -LiteralPath $old) {throw 'Recovery destination already exists.'}
        [System.IO.File]::Move($new,$old)
    } else {
        Move-Retry $old $bak
        $moved=$true
        Move-Retry $new $old
    }
    $installed=$true
    $child=Start-App $false
    $deadline=(Get-Date).AddSeconds(90)
    do {
        if (Test-Path -LiteralPath $ready) {
            Write-Log 'SUCCESS: new application started.'
            # A ready marker confirms the replacement; cleanup is non-fatal.
            Remove-Generated $bak
            
            Remove-Item -LiteralPath $ready -Force -ErrorAction SilentlyContinue
            if ($test) { $child.WaitForExit(15000) | Out-Null }
            exit 0
        }
        $child.Refresh()
        if ($child.HasExited) {throw ""New application exited before startup: $($child.ExitCode)""}
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    throw 'New application startup timed out.'
} catch {
    $why=$_.Exception.Message
    Write-Log (""FAILED: ""+$why)
    try {
        if ($child -and (-not $child.HasExited)) {
            & taskkill.exe /PID $child.Id /T /F | Out-Null
            $child.WaitForExit(15000) | Out-Null
        }
        if ($installed -and (Test-Path -LiteralPath $old)) {
            Move-Retry $old $failed
        }
        if ($moved -and (Test-Path -LiteralPath $bak)) {
            Move-Retry $bak $old
            Write-Log 'ROLLBACK: previous executable restored.'
            Remove-Generated $failed
            if (!$test) { Start-App $true | Out-Null }
        } elseif ($recovery) {
            Remove-Generated $failed
            Write-Log 'RECOVERY FAILED: no original executable at recovery destination.'
        } elseif (!$moved -and (Test-Path -LiteralPath $ack) -and !$test) {
            # Relaunch only if the original process has already exited.
            if (!(Get-Process -Id $parentId -ErrorAction SilentlyContinue)) {Start-App $true | Out-Null}
        }
    } catch {Write-Log (""ROLLBACK ERROR: ""+$_.Exception.Message)}
    if (!$test -and (Test-Path -LiteralPath $ack)) {
        try {
            Add-Type -AssemblyName System.Windows.Forms
            [System.Windows.Forms.MessageBox]::Show(""Update failed. Previous version restored if possible. Log: ""+$log,""LUMEN"",'OK','Error') | Out-Null
        } catch {}
    }
    exit 1
} finally {
    # Never discard a recoverable backup after a failed rollback.
    if ($lock) {
        if ($recovery -or ((Test-Path -LiteralPath $old -PathType Leaf) -and (!$moved -or !(Test-Path -LiteralPath $bak)))) {
            Remove-Generated $new
        }
        $lock.Dispose()
    }
    Remove-Item -LiteralPath $ack -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $ready -Force -ErrorAction SilentlyContinue
}
";
 }
}
