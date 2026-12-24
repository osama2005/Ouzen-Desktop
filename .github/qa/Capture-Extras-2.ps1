# Actual screenshots of the exact immutable production portable payload.
# Disallow existing user state and any non-hosted Windows environment.
# This is a fresh-runner fixture, not a screenshot generator or QA-instrumented UI.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$PortableZip,
 [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{64}$')][string]$ExpectedPortableSha,
 [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{64}$')][string]$ExpectedUiSha,
 [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{64}$')][string]$ExpectedCoreSha,
 [Parameter(Mandatory)][ValidateSet('en','ar')][string]$Language,
 [Parameter(Mandatory)][string]$OutputDir,
 [switch]$Organizer
)
$ErrorActionPreference='Stop'
if($env:GITHUB_REPOSITORY -cne 'osama2005/Ouzen-Desktop' -or $env:GITHUB_REF -cne 'refs/heads/ouzen-190-supplement-r2' -or $env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Refuse non-disposable hosted runner'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'STA PowerShell required'}
$PortableZip=[IO.Path]::GetFullPath($PortableZip)
if((Get-FileHash -LiteralPath $PortableZip -Algorithm SHA256).Hash.ToLowerInvariant() -cne $ExpectedPortableSha){throw 'Portable archive differs from production SHA'}
$tag=$Language.ToUpperInvariant()
$root=Join-Path $env:RUNNER_TEMP ("ouzen190-docs-app-"+$tag+"-"+[Guid]::NewGuid().ToString('N'))
$state=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$OutputDir=[IO.Path]::GetFullPath($OutputDir)
$runnerRoot=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([IO.Path]::DirectorySeparatorChar)+[IO.Path]::DirectorySeparatorChar
if(!$OutputDir.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase)){throw 'Output must be disposable runner child'}
if((Test-Path -LiteralPath $root) -or (Test-Path -LiteralPath $state) -or (Test-Path -LiteralPath $OutputDir)){throw 'Fresh app, fixture and output paths required'}
if(Get-Process 'Ouzen.Desktop.Core','Ouzen.Desktop.UI','OuzenDesktop','pecofence','pecofence-watchdog' -ErrorAction SilentlyContinue){throw 'Existing app or organizer process; abort'}
# Ensure uninstrumented production behavior, even if surrounding job uses QA.
Get-ChildItem Env: | Where-Object {$_.Name -like 'OUZEN_CHECK_*'} | ForEach-Object {Remove-Item -LiteralPath ("Env:\"+$_.Name)}
Expand-Archive -LiteralPath $PortableZip -DestinationPath $root
$app=Join-Path $root 'OuzenDesktop.exe'
$corePath=Join-Path $root 'Ouzen.Desktop.Core.exe'
$uiPath=Join-Path $root 'Ouzen.Desktop.UI.exe'
$pecoPath=Join-Path $root 'OrganizerEngine/pecofence.exe'
$cli=Join-Path $root 'OrganizerEngine/pecofence-cli.exe'
foreach($p in @($app,$corePath,$uiPath,$pecoPath,$cli)){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing exact app component: $p"}}
if((Get-Item -LiteralPath $uiPath).VersionInfo.ProductVersion -notmatch '^1\.9\.0(?:$|[.+-])'){throw 'Unexpected UI version'}
if((Get-FileHash -LiteralPath $uiPath -Algorithm SHA256).Hash.ToLowerInvariant() -cne $ExpectedUiSha -or
 (Get-FileHash -LiteralPath $corePath -Algorithm SHA256).Hash.ToLowerInvariant() -cne $ExpectedCoreSha){throw 'Extracted production UI/core binary hash mismatch'}
$null=New-Item -ItemType Directory -Path $state,$OutputDir
# Only synthetic settings. No fixture includes user files or clipboard.
@{schema=1;lang=$Language;profile='desktop';theme='Ouzen Blue';appearance='light';workspacePalette='graphite';
  accent='#287EFF';compact=$false;expandSidebarOnNarrow=$true;scale=100;walls=@{};widgets=@();docks=@(@{id='docs-dock';type='dock';name='Ouzen';enabled=$true;side='bottom';edge=0;icon=28;spacing=8;running=$false;groupRunning=$false;labels=$false;replaceBar=$true;autohide=$false;opacity=100;items=@()});groups=@();rules=@();
  startup=$false;minimized=$true;tray=$true;confirmExit=$false;githubUpdates=$false;automatic=$false;
  organizerStartup=[bool]$Organizer;workspaceHotkeys='off'} |
  ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $state 'settings.json') -Encoding utf8NoBOM
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class OuzenCaptureWin {
  [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width {get{return Right-Left;}} public int Height {get{return Bottom-Top;}}}
  [StructLayout(LayoutKind.Sequential)] public struct Point {public int X,Y;public Point(int x,int y){X=x;Y=y;}}
  delegate bool EnumProc(IntPtr h,IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int cmd);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flags);
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowW(string c,string t);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr p,IntPtr a,string c,string t);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
  [DllImport("user32.dll")] static extern void mouse_event(uint f,uint x,uint y,uint d,UIntPtr e);
  [DllImport("user32.dll")] public static extern bool SystemParametersInfoW(uint a,uint p,out Rect r,uint f);
  public static IntPtr FindClass(string c){return FindWindowW(c,null);}
  public static IntPtr[] ChildClass(IntPtr root,string c){
    var list=new List<IntPtr>();
    var h=FindWindowExW(root,IntPtr.Zero,c,null);
    while(h!=IntPtr.Zero){list.Add(h);h=FindWindowExW(root,h,c,null);}
    return list.ToArray();
  }
  public static void ClickOwned(IntPtr h,int x,int y){
    if(!OwnsPoint(h,x,y)||!SetCursorPos(x,y))throw new InvalidOperationException("Refuse click outside exact dock");
    System.Threading.Thread.Sleep(350);
    if(!OwnsPoint(h,x,y))throw new InvalidOperationException("Dock hit ownership changed before input");
    mouse_event(2,0,0,0,UIntPtr.Zero);
    try{System.Threading.Thread.Sleep(110);}finally{mouse_event(4,0,0,0,UIntPtr.Zero);}
  }
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out Rect r,int size);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h,StringBuilder b,int c);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h,StringBuilder b,int c);
  [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string n);
  public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
  public static string Title(IntPtr h){var b=new StringBuilder(512);GetWindowTextW(h,b,b.Capacity);return b.ToString();}
  public static string Class(IntPtr h){var b=new StringBuilder(128);GetClassNameW(h,b,b.Capacity);return b.ToString();}
  public static IntPtr[] Owned(uint pid,bool visible){
    var list=new List<IntPtr>();
    EnumWindows((h,_)=>{if(Pid(h)==pid&&(!visible||IsWindowVisible(h)))list.Add(h);return true;},IntPtr.Zero);
    return list.ToArray();
  }
  public static Rect Bounds(IntPtr h){Rect r;
    if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(Rect)))==0&&r.Width>0&&r.Height>0)return r;
    if(!GetWindowRect(h,out r))throw new InvalidOperationException("Window bounds unavailable");return r;
  }
  public static bool OwnsPoint(IntPtr h,int x,int y){
    var w=WindowFromPoint(new Point(x,y));
    return w==h||GetAncestor(w,2)==h;
  }
}
'@
$oldDpi=[OuzenCaptureWin]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($oldDpi -eq [IntPtr]::Zero){throw 'Physical DPI context unavailable'}
function Wait-For([scriptblock]$Check,[string]$Reason,[int]$Seconds=15){
 $until=[DateTime]::UtcNow.AddSeconds($Seconds)
 while([DateTime]::UtcNow -lt $until){
  $v=& $Check
  if($v){return $v}
  Start-Sleep -Milliseconds 180
 }
 throw $Reason
}
function Candidate([string]$Name,[string]$Path){
 $p=@(Get-Process -Name $Name -ErrorAction SilentlyContinue)
 if($p.Count -eq 0){return $null}
 foreach($proc in $p){if([IO.Path]::GetFullPath($proc.Path) -ine [IO.Path]::GetFullPath($Path)){throw "Refuse unrelated process: $Name"}}
 if($Name -ceq 'Ouzen.Desktop.Core'){
   $engines=@($p|Where-Object {@([OuzenCaptureWin]::Owned([uint32]$_.Id,$false)|Where-Object{[OuzenCaptureWin]::Class($_) -ceq 'Ouzen.Desktop.Engine'}).Count -eq 1})
   if($engines.Count -ne 1){throw 'Engine HWND is not unique'}
   $engine=$engines[0]
   foreach($proc in $p){
     if($proc.Id -eq $engine.Id){continue}
     $cmd=Get-CimInstance -ClassName Win32_Process -Filter "ProcessId=$($proc.Id)"
     if(!$cmd -or $cmd.CommandLine -notmatch (" --watch-bar "+$engine.Id+" [0-9]+ [0-9]+ [0-9]+$")){throw 'Unexpected extra core process (not its exact package taskbar guard)'}
   }
   return $engine
 }
 if($p.Count -ne 1){throw "Unexpected duplicate $Name"}
 return $p[0]
}
function Check-Owner([IntPtr]$Hwnd,[int]$OwnerPid,[string]$Path){
 if($Hwnd -eq [IntPtr]::Zero -or [OuzenCaptureWin]::Pid($Hwnd) -ne $OwnerPid){throw 'Window ownership mismatch'}
 $p=Get-Process -Id $OwnerPid -ErrorAction Stop
 if([IO.Path]::GetFullPath($p.Path) -ine [IO.Path]::GetFullPath($Path) -or ![OuzenCaptureWin]::IsWindowVisible($Hwnd)){throw 'Refuse non-visible or unrelated current window'}
}
function Foreground([IntPtr]$Hwnd,[int]$OwnerPid,[string]$Path,[bool]$Maximize=$false){
 Check-Owner $Hwnd $OwnerPid $Path
 if($Maximize){$null=[OuzenCaptureWin]::ShowWindow($Hwnd,3)}
 elseif([OuzenCaptureWin]::IsIconic($Hwnd)){$null=[OuzenCaptureWin]::ShowWindow($Hwnd,9)}
 $null=[OuzenCaptureWin]::BringWindowToTop($Hwnd)
 $null=[OuzenCaptureWin]::SetForegroundWindow($Hwnd)
 $null=Wait-For { [OuzenCaptureWin]::GetForegroundWindow() -eq $Hwnd } 'Owned exact window is not foreground' 5
 Start-Sleep -Milliseconds 350
}
$evidence=[Collections.Generic.List[object]]::new()
$skipped=[Collections.Generic.List[object]]::new()
function Capture([string]$Name,[IntPtr]$Hwnd,[int]$OwnerPid,[string]$Path,[string]$State,[bool]$AllowFixturePopup=$false){
 Check-Owner $Hwnd $OwnerPid $Path
 if([OuzenCaptureWin]::GetForegroundWindow() -ne $Hwnd){
  if(!$AllowFixturePopup){throw 'Do not capture while owned target is background'}
  $fg=[OuzenCaptureWin]::GetForegroundWindow()
  if([OuzenCaptureWin]::Pid($fg) -ne $OwnerPid){throw 'Foreground is not the candidate popup'}
 }
 $r=[OuzenCaptureWin]::Bounds($Hwnd)
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($r.Width -lt 240 -or $r.Height -lt 180 -or $r.Left -lt $virtual.Left -or $r.Top -lt $virtual.Top -or
    $r.Right -gt $virtual.Right -or $r.Bottom -gt $virtual.Bottom){throw 'Owned frame does not fit completely inside desktop'}
 # Verify that no unrelated process occludes sampled owned content. Crop only
 # the exact extended frame, never capture the whole desktop.
 for($yy=1;$yy -le 5;$yy++){for($xx=1;$xx -le 5;$xx++){
   $x=$r.Left+[int]($r.Width*$xx/6.0);$y=$r.Top+[int]($r.Height*$yy/6.0)
   if(![OuzenCaptureWin]::OwnsPoint($Hwnd,$x,$y)){
     $hit=[OuzenCaptureWin]::WindowFromPoint([OuzenCaptureWin+Point]::new($x,$y))
     if(!$AllowFixturePopup -or [OuzenCaptureWin]::Pid($hit) -ne $OwnerPid){throw 'Capture region contains unrelated surface'}
   }
 }}
 $pathOut=Join-Path $OutputDir ("$Name-$tag.png")
 if(Test-Path -LiteralPath $pathOut){throw 'Refuse overwriting a prior capture'}
 $bitmap=[System.Drawing.Bitmap]::new($r.Width,$r.Height,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
 try{
  $graphics=[System.Drawing.Graphics]::FromImage($bitmap)
  try{$graphics.CopyFromScreen($r.Left,$r.Top,0,0,$bitmap.Size,[System.Drawing.CopyPixelOperation]::SourceCopy)}finally{$graphics.Dispose()}
  # This rejects monochrome/empty capture failures only. Real visual review
  # remains required before using any PNG in a public README.
  $colors=[Collections.Generic.HashSet[int]]::new()
  for($y=10;$y -lt $bitmap.Height-10;$y+=17){for($x=10;$x -lt $bitmap.Width-10;$x+=19){$null=$colors.Add($bitmap.GetPixel($x,$y).ToArgb())}}
  if($colors.Count -lt 30){throw 'Blank or implausible owned-window capture'}
  $bitmap.Save($pathOut,[System.Drawing.Imaging.ImageFormat]::Png)
 }finally{$bitmap.Dispose()}
 $evidence.Add([ordered]@{
   file=(Split-Path -Leaf $pathOut);sha256=(Get-FileHash -LiteralPath $pathOut -Algorithm SHA256).Hash.ToLowerInvariant();
   width=$r.Width;height=$r.Height;locale=$Language;page=$State;capture='physical pixels, candidate-owned window only';
   productPortableSha=$ExpectedPortableSha;exeSha=(Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant();
   ownedClass=[OuzenCaptureWin]::Class($Hwnd)
 })
 Write-Host "Captured actual $Name ($tag) $($r.Width)x$($r.Height), pending visual review"
}
function Find-Control([IntPtr]$Hwnd,[int]$OwnerPid,[string[]]$Labels,[string]$Id='',[bool]$Button=$false){
 # UIA may invalidate a provider during WinUI redraw. Discard the entire
 # lookup (including any partial ancestry) and let bounded Wait-For retry.
 try{
 $element=[System.Windows.Automation.AutomationElement]::FromHandle($Hwnd)
 if(!$element){return $null}
 $walker=[System.Windows.Automation.TreeWalker]::ControlViewWalker
 $scope=[System.Windows.Automation.TreeScope]::Descendants
 $conditions=[Collections.Generic.List[System.Windows.Automation.Condition]]::new()
 if($Id){$conditions.Add([System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$Id))}
 foreach($label in $Labels){if($label){$conditions.Add([System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$label))}}
 if(!$conditions.Count){return $null}
 $unique=[Collections.Generic.List[System.Windows.Automation.AutomationElement]]::new()
 foreach($condition in $conditions){
   foreach($hit in $element.FindAll($scope,$condition)){
     $node=$hit
     if($Button){
      for($depth=0;$depth -lt 5 -and $node -and $node.Current.ControlType -ne [System.Windows.Automation.ControlType]::Button;$depth++){$node=$walker.GetParent($node)}
      if(!$node -or $node.Current.ControlType -ne [System.Windows.Automation.ControlType]::Button){continue}
     }
     if($node.Current.ProcessId -ne $OwnerPid -or !$node.Current.IsEnabled){continue}
     $belongs=$false;$check=$node
     for($depth=0;$depth -lt 30 -and $check;$depth++){if($check.Equals($element)){$belongs=$true;break};$check=$walker.GetParent($check)}
     if(!$belongs){continue}
     if(!($unique | Where-Object {$_.Equals($node)})){$unique.Add($node)}
   }
 }
 if($unique.Count -eq 1){return $unique[0]}
 return $null
 }catch{
   Write-Verbose ("Transient UIA lookup rejected: "+$_.Exception.Message)
   return $null
 }
}
function Invoke-Owned([IntPtr]$Hwnd,[int]$OwnerPid,[string[]]$Labels,[string]$Id=''){
 $node=Wait-For {Find-Control $Hwnd $OwnerPid $Labels $Id $true} "Owned button unavailable: $Id / $($Labels -join ',')" 12
 $pattern=$node.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
 $pattern.Invoke()
 Start-Sleep -Milliseconds 650
}
$routes=@{'home'=0;'walls'=1;'widgets'=2;'dock'=3;'groups'=4;'themes'=5;'personal'=6;'profiles'=7;'monitor'=8;'settings'=9;'files'=11}
function Navigate([string]$Page){
 Check-Owner $uiHwnd $ui.Id $uiPath
 Foreground $uiHwnd $ui.Id $uiPath
 $message=[OuzenCaptureWin]::RegisterWindowMessageW('Ouzen.Desktop.Navigate.1')
 if(!$message -or ![OuzenCaptureWin]::PostMessageW($uiHwnd,$message,[IntPtr]($routes[$Page]),[IntPtr]::Zero)){throw 'Exact production navigation failed'}
 $null=Wait-For {
   $button=Find-Control $uiHwnd $ui.Id @() ("Ouzen.Nav."+$Page) $true
   $button -and $button.Current.ItemStatus -in @('Current page','الصفحة الحالية')
 } "Cannot prove actual selected route $Page" 12
 Start-Sleep -Milliseconds 600
}
function Capture-Optional([string]$Name,[scriptblock]$Action){
 try{&$Action}catch{$skipped.Add([ordered]@{name=$Name;reason=$_.Exception.Message});Write-Warning "Skipped $Name because exact capture was not verified: $($_.Exception.Message)"}
}
$stock=[OuzenCaptureWin]::FindClass('Shell_TrayWnd')
$stockWasVisible=$stock -ne [IntPtr]::Zero -and [OuzenCaptureWin]::IsWindowVisible($stock)
if($stockWasVisible){
  if((Get-Process -Id ([OuzenCaptureWin]::Pid($stock))).ProcessName -cne 'explorer'){throw 'Unexpected owner for original taskbar'}
  $stockRect=[OuzenCaptureWin]::Bounds($stock)
  $beforeWork=[OuzenCaptureWin+Rect]::new()
  if(![OuzenCaptureWin]::SystemParametersInfoW(48,0,[ref]$beforeWork,0)){throw 'Missing original work area'}
}
try{
 Start-Process -FilePath $app -WorkingDirectory $root -ArgumentList '--full' | Out-Null
 $ui=Wait-For {
   $p=Candidate 'Ouzen.Desktop.UI' $uiPath
   if($p){$p.Refresh();if($p.MainWindowTitle -ceq 'Ouzen Desktop' -and $p.MainWindowHandle -ne [IntPtr]::Zero -and $p.Responding -and
      (Test-Path -LiteralPath (Join-Path $state 'ui.log')) -and (Select-String -LiteralPath (Join-Path $state 'ui.log') -SimpleMatch 'Library ready,' -Quiet)){return $p}}
   return $null
 } 'Exact full production UI did not become ready' 70
 $uiHwnd=$ui.MainWindowHandle
 Foreground $uiHwnd $ui.Id $uiPath $true
 # Native chrome included; prove actual language from the rendered navigation element.
 $homeNav=$null;$homeVerified=$false
 try{$homeNav=Wait-For {Find-Control $uiHwnd $ui.Id @() 'Ouzen.Nav.home' $true} 'Rendered Home nav not accessible' 8}catch{}
 if($homeNav){
   $expectedHome=if($Language -eq 'ar'){'الرئيسية'}else{'Home'}
   if($homeNav.Current.Name -cne $expectedHome){throw 'Rendered UI language does not match fixture'}
   $homeVerified=$true
 }else{
   # Default startup route is Home; on hosted desktops UIA may be unavailable.
   # Keep the genuine owned-window pixels, but explicitly require visual locale
   # confirmation before using this capture in documentation.
   $seededLanguage=(Get-Content -LiteralPath (Join-Path $state 'settings.json') -Raw|ConvertFrom-Json).lang
   if($seededLanguage -cne $Language){throw 'Unexpected startup fixture language'}
   Write-Warning 'Home UIA unavailable; visually review genuine default-route pixels before use.'
 }
 foreach($route in @('walls','themes','personal','dock')){
   Capture-Optional $route {
     Navigate $route
     Capture $route $uiHwnd $ui.Id $uiPath ("actual rendered "+$route+" route")
   }
 }
 Capture-Optional 'native Start' {
   if($stock -eq [IntPtr]::Zero -or !$stockWasVisible){throw 'No original visible Explorer taskbar'}
   $core=Wait-For {Candidate 'Ouzen.Desktop.Core' $corePath} 'Core unavailable'
   $null=Wait-For {![OuzenCaptureWin]::IsWindowVisible($stock)} 'Exact replacement not activated' 10
   $dock=Wait-For {
     $matches=@([OuzenCaptureWin]::Owned([uint32]$core.Id,$true)|Where-Object{
       if([OuzenCaptureWin]::Class($_) -cne 'OuzenPanel'){return $false}
       $r=[OuzenCaptureWin]::Bounds($_)
       return [Math]::Abs($r.Left-$stockRect.Left) -le 4 -and [Math]::Abs($r.Right-$stockRect.Right) -le 4 -and [Math]::Abs($r.Bottom-$stockRect.Bottom) -le 4
     })
     if($matches.Count -eq 1){$matches[0]}
   } 'No exact owned replacement at original taskbar bounds' 10
   Check-Owner $dock $core.Id $corePath
   Start-Sleep -Milliseconds 1500
   $r=[OuzenCaptureWin]::Bounds($dock)
   [OuzenCaptureWin]::ClickOwned($dock,$r.Left+19,[int](($r.Top+$r.Bottom)/2))
   # Previous exact runner proved the Start popup became foreground, but the
   # nullable title search returned no HWND. Enumerate the actual owned window
   # class, then require exact identity, visibility, and foreground ownership.
   $start=Wait-For {
     $match=@([OuzenCaptureWin]::Owned([uint32]$core.Id,$true)|Where-Object{
       [OuzenCaptureWin]::Class($_) -ceq 'OuzenStartPanel' -and $_ -eq [OuzenCaptureWin]::GetForegroundWindow()
     })
     if($match.Count -eq 1){return $match[0]}
   } 'Actual owned foreground Ouzen Start popup not visible' 12
   Check-Owner $start $core.Id $corePath
   $searches=@([OuzenCaptureWin]::ChildClass($start,'Edit')|Where-Object{[OuzenCaptureWin]::Pid($_) -eq $core.Id -and [OuzenCaptureWin]::IsWindowVisible($_)})
   $lists=@([OuzenCaptureWin]::ChildClass($start,'ListBox')|Where-Object{[OuzenCaptureWin]::Pid($_) -eq $core.Id -and [OuzenCaptureWin]::IsWindowVisible($_)})
   if($searches.Count -ne 1 -or $lists.Count -ne 1){throw 'Native Start controls unavailable or ambiguous'}
   $search=$searches[0];$list=$lists[0]
   if($search -eq [IntPtr]::Zero -or $list -eq [IntPtr]::Zero -or [OuzenCaptureWin]::Pid($search) -ne $core.Id -or [OuzenCaptureWin]::Pid($list) -ne $core.Id -or [OuzenCaptureWin]::SendMessageW($list,395,[IntPtr]::Zero,[IntPtr]::Zero).ToInt64() -le 0){throw 'Real installed-app list unavailable'}
   Foreground $start $core.Id $corePath
   Capture 'native-start' $start $core.Id $corePath 'native Ouzen Start; actual installed-app listing on disposable Windows runner'
   $restore=[OuzenCaptureWin]::FindWindowExW($start,[IntPtr]::Zero,'Button',$(if($Language -eq 'ar'){'استعد شريط ويندوز'}else{'Restore Windows taskbar'}))
   if($restore -eq [IntPtr]::Zero -or [OuzenCaptureWin]::Pid($restore) -ne $core.Id -or ![OuzenCaptureWin]::PostMessageW($restore,245,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Cannot invoke owned Restore'}
   $null=Wait-For {[OuzenCaptureWin]::IsWindowVisible($stock)} 'Explorer taskbar not restored' 12
 }
}finally{
 # The same owned core receives the normal WM_CLOSE cleanup. Never kill
 # unrelated applications or modify existing state. A clean shutdown restores icons.
 $core=Candidate 'Ouzen.Desktop.Core' $corePath
 if($core){
  $owns=@([OuzenCaptureWin]::Owned([uint32]$core.Id,$false)|Where-Object{[OuzenCaptureWin]::Class($_) -ceq 'Ouzen.Desktop.Engine'})
  if($owns.Count -ne 1 -or ![OuzenCaptureWin]::PostMessageW($owns[0],0x0010,[IntPtr]::Zero,[IntPtr]::Zero) -or !$core.WaitForExit(25000)){throw 'Owned normal core shutdown failed (discard captures until reviewed)'}
 }
 $null=Wait-For {!(Get-Process Ouzen.Desktop.Core -ErrorAction SilentlyContinue) -and !(Candidate 'Ouzen.Desktop.UI' $uiPath) -and !(Candidate 'pecofence' $pecoPath) -and !(Test-Path -LiteralPath (Join-Path $state 'running.lock'))} 'Fixture shutdown did not restore owned processes' 45
 if($stockWasVisible){
  if(![OuzenCaptureWin]::IsWindowVisible($stock)){throw 'Original Explorer taskbar not restored'}
  $afterWork=[OuzenCaptureWin+Rect]::new()
  if(![OuzenCaptureWin]::SystemParametersInfoW(48,0,[ref]$afterWork,0) -or $beforeWork.Left -ne $afterWork.Left -or $beforeWork.Top -ne $afterWork.Top -or $beforeWork.Right -ne $afterWork.Right -or $beforeWork.Bottom -ne $afterWork.Bottom){throw 'Original work area not restored'}
 }
 $null=[OuzenCaptureWin]::SetThreadDpiAwarenessContext($oldDpi)
 [ordered]@{productPortableSha=$ExpectedPortableSha;locale=$Language;organizerFixture=[bool]$Organizer;
   captures=@($evidence);skipped=@($skipped);review='Captures require visual review before publishing'} |
   ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutputDir "capture-manifest-$tag.json") -Encoding utf8NoBOM
}
if($evidence.Count -eq 0){throw 'No genuine captures produced'}
foreach($page in @('walls','themes','personal','dock')){
 if(@($evidence|Where-Object{$_.file -ceq "$page-$tag.png"}).Count -ne 1){throw "Mandatory current route capture missing: $page"}
}
if($skipped.Count -ne 0){Write-Warning 'Optional native Start not proven; use only reviewed successful captures'}

