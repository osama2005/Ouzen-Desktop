# Real production Quick launcher and native Windows wallpaper API; disposable hosted Windows only.
# Apply a generated static image, quit the whole application, reopen, then explicitly restore.
# A single hosted run does not establish physical reboot or mixed-monitor behavior.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedLauncherSha,
      [switch]$CheckLive)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Run pwsh -STA'}
$app=[IO.Path]::GetFullPath($App)
foreach($p in @(@('Ouzen.Desktop.Core.exe',$ExpectedCoreSha),@('OuzenDesktop.exe',$ExpectedLauncherSha))){
 $f=Join-Path $app $p[0]
 if(!(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ine $p[1]){throw "Production identity mismatch $($p[0])"}
}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$settings=Join-Path $profile 'settings.json'
$backup=Join-Path $profile 'original-wallpaper.json'
if((Test-Path $profile) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Expected unused test profile and no existing Ouzen instances'}
$fixture=Join-Path $env:RUNNER_TEMP ('Ouzen-wallpaper-fixtures-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $fixture | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface WallQaDesktop {
 [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
 [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] out string wallpaper);
 [PreserveSig] int GetMonitorDevicePathAt(uint n,[MarshalAs(UnmanagedType.LPWStr)] out string id);
 [PreserveSig] int GetMonitorDevicePathCount(out uint n);
 [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor,out WallQaNative.Rect rect);
 [PreserveSig] int SetBackgroundColor(uint color);
 [PreserveSig] int GetBackgroundColor(out uint color);
 [PreserveSig] int SetPosition(int position);
 [PreserveSig] int GetPosition(out int position);
}
public static class WallQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Rect{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,EnumProc callback,IntPtr data);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect bounds);
 [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,string text);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int capacity);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,StringBuilder text,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 static WallQaDesktop Open(){return (WallQaDesktop)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"),true));}
 static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 public static string[] Current(){
  var api=Open();try{
   uint n;Check(api.GetMonitorDevicePathCount(out n));
   if(n==0||n>64)throw new InvalidOperationException("No usable monitor");
   var results=new List<string>();for(uint i=0;i<n;i++){string id,p;Check(api.GetMonitorDevicePathAt(i,out id));Check(api.GetWallpaper(id,out p));results.Add(p??"");}
   return results.ToArray();
  }finally{Marshal.FinalReleaseComObject(api);}
 }
 public static bool All(string path){
  var normalized=Path.GetFullPath(path);
  foreach(var p in Current())if(String.IsNullOrEmpty(p)||!String.Equals(Path.GetFullPath(p),normalized,StringComparison.OrdinalIgnoreCase))return false;
  return true;
 }
 public static int Position(){var api=Open();try{int pos;Check(api.GetPosition(out pos));return pos;}finally{Marshal.FinalReleaseComObject(api);}}
 public static void SetBaseline(string path){var api=Open();try{Check(api.SetPosition(2));Check(api.SetWallpaper(null,path));}finally{Marshal.FinalReleaseComObject(api);}}
 public static uint Pid(IntPtr h){uint pid; GetWindowThreadProcessId(h,out pid);return pid;}
 static string Class(IntPtr h){var s=new StringBuilder(128);GetClassName(h,s,s.Capacity);return s.ToString();}
 public static string Text(IntPtr h){var s=new StringBuilder(4096);IntPtr result;return SendMessageTimeout(h,0x000d,(IntPtr)s.Capacity,s,2,1500,out result)==IntPtr.Zero?"":s.ToString();}
 public static IntPtr OwnedDialog(uint pid,IntPtr owner){
  var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&GetWindow(h,4)==owner&&Class(h)=="#32770"&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);
  if(list.Count>1)throw new InvalidOperationException("Ambiguous owned dialog");return list.Count==1?list[0]:IntPtr.Zero;
 }
 public static bool ChooseFile(IntPtr dialog,string path){
  // Standard OPENFILENAMEW Explorer-style dialog: edt1 or cmb13's embedded filename edit.
  var edit=GetDlgItem(dialog,0x480);
  if(edit==IntPtr.Zero || Class(edit)!="Edit"){
   var combo=GetDlgItem(dialog,0x47c);var matches=new List<IntPtr>();
   if(combo!=IntPtr.Zero)EnumChildWindows(combo,(h,d)=>{if(Class(h)=="Edit"&&IsWindowVisible(h)&&IsWindowEnabled(h))matches.Add(h);return true;},IntPtr.Zero);
   if(matches.Count!=1)return false;edit=matches[0];
  }
  if(Pid(edit)!=Pid(dialog)||!IsWindowEnabled(edit)||SendMessage(edit,0x000c,IntPtr.Zero,path)==IntPtr.Zero)return false;
  var ok=GetDlgItem(dialog,1);
  return ok!=IntPtr.Zero&&IsWindowEnabled(ok)&&PostMessage(ok,0x00f5,IntPtr.Zero,IntPtr.Zero);
 }
 public static bool Confirm(IntPtr dialog,string requiredText){
  var present=false;EnumChildWindows(dialog,(h,d)=>{if(Class(h).Equals("Static",StringComparison.OrdinalIgnoreCase)&&Text(h).Contains(requiredText))present=true;return true;},IntPtr.Zero);
  var yes=GetDlgItem(dialog,6);
  return present&&yes!=IntPtr.Zero&&IsWindowEnabled(yes)&&PostMessage(yes,0x00f5,IntPtr.Zero,IntPtr.Zero);
 }
 public static IntPtr[] VisibleWidgets(uint pid){
  var result=new List<IntPtr>();
  EnumWindows((h,d)=>{Rect b;if(Pid(h)==pid&&Class(h)=="OuzenPanel"&&IsWindowVisible(h)&&GetWindowRect(h,out b)&&b.Right>b.Left&&b.Bottom>b.Top)result.Add(h);return true;},IntPtr.Zero);
  return result.ToArray();
 }
 public static IntPtr[] LiveSurfaces(uint pid){
  var unique=new HashSet<IntPtr>();
  EnumWindows((w,d)=>{EnumChildWindows(w,(h,p)=>{if(Pid(h)==pid&&Class(h).Equals("Static",StringComparison.OrdinalIgnoreCase)&&IsWindowVisible(h))unique.Add(h);return true;},IntPtr.Zero);return true;},IntPtr.Zero);
  var result=new IntPtr[unique.Count];unique.CopyTo(result);return result;
 }
}
'@
function Wait-For([scriptblock]$Test,[string]$Reason,[int]$Seconds=25) {
 $end=[DateTime]::UtcNow.AddSeconds($Seconds)
 while([DateTime]::UtcNow-lt$end){if(&$Test){return};Start-Sleep -Milliseconds 200}
 throw $Reason
}
function Fixture-Bitmap([string]$Path,[System.Drawing.Color]$Color) {
 $b=[System.Drawing.Bitmap]::new(640,480)
 $g=[System.Drawing.Graphics]::FromImage($b)
 try{$g.Clear($Color);$b.Save($Path,[System.Drawing.Imaging.ImageFormat]::Bmp)}finally{$g.Dispose();$b.Dispose()}
}
function Exact-Core {
 $all=@(Get-Process Ouzen.Desktop.Core -ErrorAction SilentlyContinue|Where-Object {!$_.HasExited})
 if($all.Count-eq0){return $null}
 if($all.Count-ne1 -or $all[0].Path -ine (Join-Path $app 'Ouzen.Desktop.Core.exe')){throw 'Unexpected live core identity'}
 return $all[0]
}
function Start-Quick {
 $q=Start-Process (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--quick' -PassThru
 Wait-For {
  $q.Refresh()
  if($q.HasExited){throw 'Quick exited unexpectedly'}
  $q.MainWindowTitle -like 'Ouzen Desktop*Quick' -and $q.MainWindowHandle -and
    [WallQaNative]::IsWindowEnabled([WallQaNative]::GetDlgItem($q.MainWindowHandle,10)) -and
    (Exact-Core) -and (Test-Path "$profile\running.lock") -and
    (Test-Path "$profile\startup.log") -and (Get-Content "$profile\startup.log" -Tail 1) -match 'Engine connected'
 } 'Responsive Quick did not connect' 45
 return $q
}
function Click-Control($Quick,[int]$Id,[string]$Expected) {
 $Quick.Refresh();$h=[WallQaNative]::GetDlgItem($Quick.MainWindowHandle,$Id)
 if(!$h -or [WallQaNative]::Pid($h)-ne$Quick.Id -or ![WallQaNative]::IsWindowVisible($h) -or ![WallQaNative]::IsWindowEnabled($h) -or [WallQaNative]::Text($h)-cne$Expected -or ![WallQaNative]::PostMessage($h,245,0,0)){throw "Unavailable exact Quick button $Id ($Expected)"}
}
function Clock-Button-Wait($Quick,[string]$Expected) {
 Wait-For {
  $Quick.Refresh();$h=[WallQaNative]::GetDlgItem($Quick.MainWindowHandle,10)
  $h-and[WallQaNative]::IsWindowEnabled($h)-and[WallQaNative]::Text($h)-ceq$Expected
 } "Clock control not ready: $Expected"
}
function Confirm-Dialog($Quick,[string]$Text) {
 $script:dialog=[IntPtr]::Zero
 Wait-For { $script:dialog=[WallQaNative]::OwnedDialog([uint32]$Quick.Id,$Quick.MainWindowHandle);$script:dialog-ne[IntPtr]::Zero } 'Expected confirmation dialog did not open'
 if(![WallQaNative]::Confirm($script:dialog,$Text)){throw "Unexpected confirmation content or inaccessible Yes: $Text"}
 Wait-For { ![WallQaNative]::IsWindow($script:dialog) } 'Confirmation did not close'
}
function Apply-Quick($Quick,[string]$Path) {
 Click-Control $Quick 2 'Wallpapers'
 Start-Sleep -Milliseconds 300
 Click-Control $Quick 10 'Choose image or video'
 $script:dialog=[IntPtr]::Zero
 Wait-For { $script:dialog=[WallQaNative]::OwnedDialog([uint32]$Quick.Id,$Quick.MainWindowHandle);$script:dialog-ne[IntPtr]::Zero } 'File picker did not open'
 if(![WallQaNative]::ChooseFile($script:dialog,$Path)){throw 'Filename edit or Open button unavailable'}
 Wait-For { ![WallQaNative]::IsWindow($script:dialog) } 'File picker did not close'
 Confirm-Dialog $Quick 'Use on all displays?'
 Wait-For { (Test-Path $settings) -and ((Get-Content $settings -Raw|ConvertFrom-Json).walls.'*'.path -ieq $Path) -and [WallQaNative]::IsWindowEnabled([WallQaNative]::GetDlgItem($Quick.MainWindowHandle,14)) } 'Real Quick selection did not save'
}
function Quit-Quick($Quick) {
 $core=Exact-Core
 if(!$core){throw 'No exact core'}
 Click-Control $Quick 6 'Settings'
 Start-Sleep -Milliseconds 300
 Click-Control $Quick 14 'Exit Ouzen'
 Confirm-Dialog $Quick 'Still wallpapers will remain.'
 if(!$Quick.WaitForExit(15000)-or!$core.WaitForExit(15000)-or(Test-Path "$profile\running.lock")-or(Exact-Core)){throw 'True authenticated exit failed'}
}
$original=Join-Path $fixture 'Original.bmp'
$selected=Join-Path $fixture 'Applied.bmp'
Fixture-Bitmap $original ([Drawing.Color]::DarkBlue)
Fixture-Bitmap $selected ([Drawing.Color]::Coral)
# Controlled baseline is part of the disposable test; no existing user settings are read or modified.
[WallQaNative]::SetBaseline($original)
Wait-For {[WallQaNative]::All($original)-and[WallQaNative]::Position()-eq2} 'Windows wallpaper API baseline unavailable'
New-Item -ItemType Directory $profile | Out-Null
@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;confirmExit=$true;pauseFull=$false;pauseBattery=$false;walls=@{};widgets=@();docks=@();groups=@();rules=@()}|
 ConvertTo-Json -Depth 7 | Set-Content $settings -Encoding utf8NoBOM
$q=$null
try{
 $q=Start-Quick
 Apply-Quick $q $selected
 Wait-For {[WallQaNative]::All($selected)-and[WallQaNative]::Position()-eq4-and(Test-Path $backup)} 'Real static assignment not applied by Windows'
 $originalHash=(Get-FileHash $backup -Algorithm SHA256).Hash
 $snapshot=Get-Content $backup -Raw|ConvertFrom-Json
 if($snapshot.position-ne2 -or @($snapshot.screens).Count-ne@([WallQaNative]::Current()).Count -or @($snapshot.screens|Where-Object {$_.current-ine$original}).Count){throw 'Original snapshot incorrect'}
 # Simulate a normal Windows personalization change while the app keeps the
 # same selected path. Choosing that same image again must reapply it through
 # the ordinary Save command, never F5/Reload Desktop or a forced engine restart.
 [WallQaNative]::SetBaseline($original)
 Wait-For {[WallQaNative]::All($original)} 'External baseline change was not observed'
 Apply-Quick $q $selected
 Wait-For {[WallQaNative]::All($selected)-and[WallQaNative]::Position()-eq4} 'Same-image selection was ignored by stale apply cache' 12
 if((Get-FileHash $backup -Algorithm SHA256).Hash-ne$originalHash){throw 'Same-image application replaced the original backup'}
 Write-Host 'PASS same static image reselected after native personalization change, no desktop refresh/reload'
 # Exercise the actual native Quick add control, which goes through the same
 # save -> commit -> refresh -> layered QWidget placement as the full editor.
 $core=Exact-Core
 Click-Control $q 3 'Widgets'
 Start-Sleep -Milliseconds 300
 Click-Control $q 10 'Clock   ·   Off'
 Wait-For {
  (Test-Path $settings)-and @((Get-Content $settings -Raw|ConvertFrom-Json).widgets|Where-Object {$_.id-eq'quick-clock'-and$_.enabled}).Count-eq1 -and
  @([WallQaNative]::VisibleWidgets([uint32]$core.Id)).Count-eq1
 } 'Added clock did not immediately create a visible native panel' 12
 Clock-Button-Wait $q 'Clock   ·   On'
 Click-Control $q 10 'Clock   ·   On'
 Wait-For {
  @((Get-Content $settings -Raw|ConvertFrom-Json).widgets|Where-Object {$_.id-eq'quick-clock'-and!$_.enabled}).Count-eq1 -and
  @([WallQaNative]::VisibleWidgets([uint32]$core.Id)).Count-eq0
 } 'Disabled clock remained visible' 12
 if((Exact-Core).Id-ne$core.Id-or![WallQaNative]::All($selected)){throw 'Widget add/remove unexpectedly restarted the engine or changed wallpaper'}
 Clock-Button-Wait $q 'Clock   ·   Off'
 Write-Host 'PASS actual Quick clock creation/removal, native visible HWND and persisted settings; no desktop refresh or engine restart'
 Quit-Quick $q
 if(![WallQaNative]::All($selected)-or[WallQaNative]::Position()-ne4-or!(Test-Path $backup)-or(Get-FileHash $backup -Algorithm SHA256).Hash-ne$originalHash){throw 'Still wallpaper or original backup lost on full exit'}
 Write-Host 'PASS real Quick selection and authenticated true exit retain Windows static wallpaper and exact original backup'
 $q=Start-Quick
 if(![WallQaNative]::All($selected)-or(Get-FileHash $backup -Algorithm SHA256).Hash-ne$originalHash){throw 'Restart reverted the still image or replaced original backup'}
 Click-Control $q 2 'Wallpapers'
 Start-Sleep -Milliseconds 300
 Click-Control $q 14 'Restore Windows wallpaper'
 Confirm-Dialog $q 'Restore the original Windows wallpaper'
 Wait-For {[WallQaNative]::All($original)-and[WallQaNative]::Position()-eq2-and!(Test-Path $backup)-and@((Get-Content $settings -Raw|ConvertFrom-Json).walls.psobject.Properties).Count-eq0} 'Explicit restore failed'
 Quit-Quick $q
 if(![WallQaNative]::All($original)){throw 'Explicit restored image lost after exit'}
 Write-Host 'PASS restart retains applied image, restores original image and layout only on explicit wallpaper restore, clears original backup'
 if($CheckLive){
  $q=Start-Quick
  Apply-Quick $q $selected
  Wait-For {[WallQaNative]::All($selected)} 'Second static assignment failed'
  $gif=Join-Path $fixture 'Animated.gif'
  # Two generated solid-color frames, not a third-party recording.
  [IO.File]::WriteAllBytes($gif,[Convert]::FromBase64String('R0lGODlhEAAQAIEAAAAA/wAAAAAAAAAAACH/C05FVFNDQVBFMi4wAwEAAAAh+QQAGQAAACwAAAAAEAAQAAAIHQABCBxIsKDBgwgTKlzIsKHDhxAjSpxIsaLFgQEBACH5BAEZAAEALAAAAAAQABAAgf/AywAAAAAAAAAAAAgdAAEIHEiwoMGDCBMqXMiwocOHECNKnEixosWBAQEAOw=='))
  Apply-Quick $q $gif
  $core=Exact-Core
  Wait-For {@([WallQaNative]::LiveSurfaces([uint32]$core.Id)).Count-gt0} 'Hosted Explorer did not create an actual live GIF surface'
  $liveWindows=@([WallQaNative]::LiveSurfaces([uint32]$core.Id))
  if(![WallQaNative]::All($selected)){throw 'Live GIF replaced native underlying image'}
  Quit-Quick $q
  if(@($liveWindows|Where-Object {[WallQaNative]::IsWindow($_)}).Count-or![WallQaNative]::All($selected)){throw 'Live surface survived full exit or underlying static image was lost'}
  Write-Host 'PASS actual GIF background child windows removed on authenticated exit, persistent underlying static wallpaper retained'
 }
}finally{
 # If an assertion fails, avoid a forced exit of unrelated processes. Only exact tested Quick is closed.
 if($q -and !$q.HasExited){[void]$q.CloseMainWindow();[void]$q.WaitForExit(5000)}
 if(Test-Path "$profile\engine.log"){Get-Content "$profile\engine.log" -Tail 20}
}
