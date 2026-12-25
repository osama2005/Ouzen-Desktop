# Actual uninstrumented reactive audio collection previews, placement, peak observation and volume controls.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$FixtureRoot,
      [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedCoreSHA256,
      [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedUiSHA256,
      [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedLauncherSHA256,
      [Parameter(Mandatory)][ValidateSet('en','ar')][string]$Language)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Run from pwsh -STA'}
$app=[IO.Path]::GetFullPath($App);$output=[IO.Path]::GetFullPath($FixtureRoot)
$runnerRoot=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([char]92,[char]47)+[IO.Path]::DirectorySeparatorChar
if(!$output.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase) -or (Test-Path $output) -or $app.StartsWith($output+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Expected unused fixture output below RUNNER_TEMP'}
$expected=@{'Ouzen.Desktop.UI.exe'=$ExpectedUiSHA256;'Ouzen.Desktop.Core.exe'=$ExpectedCoreSHA256;'OuzenDesktop.exe'=$ExpectedLauncherSHA256}
foreach($name in $expected.Keys){
 $f=Join-Path $app $name
 if(!(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ine $expected[$name]){throw "Exact candidate identity mismatch $name"}
}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $profile 'settings.json'
if((Test-Path $profile) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Unused disposable profile required'}
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms,System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class CollectionQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc call,IntPtr data);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 [StructLayout(LayoutKind.Sequential)] public struct Placement {public uint Length,Flags,ShowCmd;public Point Min,Max;public Rect Normal;}
 [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement placement);
 [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref Placement placement);
 public static IntPtr Root(IntPtr h){var root=GetAncestor(h,2);return root==IntPtr.Zero?h:root;}
 public static Placement Position(IntPtr h){
  var p=new Placement();p.Length=(uint)Marshal.SizeOf(typeof(Placement));
  if(!GetWindowPlacement(h,ref p))throw new InvalidOperationException("Cannot snapshot fixture window placement");
  return p;
 }
 public static bool Minimize(IntPtr h){return ShowWindowAsync(h,6);}
 public static bool Restore(IntPtr h,Placement p){return SetWindowPlacement(h,ref p);}
 public static string Describe(IntPtr h){
  if(h==IntPtr.Zero)return "HWND=0";
  Rect r;string bounds=GetWindowRect(h,out r)?String.Format("[{0},{1},{2},{3}]",r.Left,r.Top,r.Right,r.Bottom):"unavailable";
  return String.Format("HWND=0x{0:X} class={1} pid={2} visible={3} iconic={4} rect={5}",h.ToInt64(),Class(h),Pid(h),IsWindowVisible(h),IsIconic(h),bounds);
 }
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int count);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int count);
 public static string Caption(IntPtr h){var text=new System.Text.StringBuilder(192);GetWindowText(h,text,text.Capacity);return text.ToString();}

 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}}public int Height{get{return Bottom-Top;}}}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out Rect r,int size);
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll",SetLastError=true)] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr source,int sx,int sy,uint rop);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 public static Rect VisibleFrame(IntPtr h){
  Rect r;if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(Rect)))==0&&r.Width>0&&r.Height>0)return r;
  return Bounds(h);
 }
 // Copy the real composited desktop pixels into the caller's bitmap HDC.
 // GDI+ CopyFromScreen validates its enum and rejects the valid native
 // SRCCOPY | CAPTUREBLT rop; direct BitBlt retains layered-widget pixels.
 public static void CopyScreen(IntPtr destination,int left,int top,int width,int height){
  if(destination==IntPtr.Zero||width<1||height<1||width>4096||height>4096)
   throw new InvalidOperationException("Unbounded capture region");
  IntPtr source=GetDC(IntPtr.Zero);
  if(source==IntPtr.Zero)throw new InvalidOperationException("No composited desktop DC");
  try{
   if(!BitBlt(destination,0,0,width,height,source,left,top,0x40CC0020u))
    throw new InvalidOperationException("Actual composited screen capture failed");
  }finally{ReleaseDC(IntPtr.Zero,source);}
 }
 public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("Owned window bounds unavailable");return r;}
 public static string Class(IntPtr h){var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);return name.ToString();}
 public static IntPtr[] Panels(uint pid){var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&IsWindowVisible(h)&&Class(h)=="OuzenPanel")list.Add(h);return true;},IntPtr.Zero);return list.ToArray();}
 public static void CloseOwnedEngine(uint pid){
  var matches=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid){var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);if(name.ToString()=="Ouzen.Desktop.Engine")matches.Add(h);}return true;},IntPtr.Zero);
  if(matches.Count!=1||!PostMessage(matches[0],0x0010,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("Exact owned engine normal close unavailable");
 }
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 // Physical fallback is allowed only for a point the real UIA Button
 // reports clickable (checked again immediately before mouse down).
 public static void ClickOwned(uint pid,int x,int y){
  if(pid==0||Pid(WindowFromPoint(new Point(x,y)))!=pid||!SetCursorPos(x,y))
    throw new InvalidOperationException("Refusing a click outside exact owned UI");
  if(Pid(WindowFromPoint(new Point(x,y)))!=pid)
    throw new InvalidOperationException("Click point changed ownership");
  mouse_event(2,0,0,0,UIntPtr.Zero);
  mouse_event(4,0,0,0,UIntPtr.Zero);
 }
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static IntPtr[] Owned(uint pid){var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);return list.ToArray();}
 public static bool MoveOwned(uint pid,int x,int y){
  return Pid(WindowFromPoint(new Point(x,y)))==pid&&SetCursorPos(x,y);
 }
 public static void WheelOwned(uint pid,int x,int y,int delta){
  if(!MoveOwned(pid,x,y)||Pid(WindowFromPoint(new Point(x,y)))!=pid)throw new InvalidOperationException("Refusing wheel outside exact panel");
  mouse_event(0x800,0,0,unchecked((uint)delta),UIntPtr.Zero);
 }
 public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
$oldDpi=[CollectionQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($oldDpi -eq [IntPtr]::Zero){throw 'Cannot establish screen pixel DPI context'}
function L([string]$en,[string]$ar){if($Language -eq 'ar'){$ar}else{$en}}
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=25){
 $end=[DateTime]::UtcNow.AddSeconds($seconds)
 while([DateTime]::UtcNow -lt $end){if(&$test){return};Start-Sleep -Milliseconds 200}
 throw $reason
}
function Exact-Proc([string]$name){
 $p=@(Get-Process -Name $name -ErrorAction SilentlyContinue|Where-Object {!$_.HasExited})
 if(!$p.Count){return $null}
 if($p.Count -ne 1){throw "Unexpected $name process"}
 $actual=$p[0].Path
 if($p[0].HasExited){return $null} # benign shutdown race, never accept a live unknown process
 if(!$actual -or ![string]::Equals($actual,(Join-Path $app "$name.exe"),[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected $name process"}
 return $p[0]
}
function Find-Owned([string]$value,[bool]$id=$false,[string]$control=''){
 $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){return}
 $property=if($id){[System.Windows.Automation.AutomationElement]::AutomationIdProperty}else{[System.Windows.Automation.AutomationElement]::NameProperty}
 $condition=[System.Windows.Automation.PropertyCondition]::new($property,$value)
 $found=[Collections.Generic.HashSet[string]]::new()
 foreach($h in [CollectionQaNative]::Owned([uint32]$p.Id)){
  try{
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   foreach($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
    if($e.Current.ProcessId -ne $p.Id -or ($control -and $e.Current.ControlType.ProgrammaticName -ne "ControlType.$control")){continue}
    $key=($e.GetRuntimeId() -join ':')
    if($found.Add($key)){$e}
   }
  }catch{}
 }
}
function Reveal-Owned($element){
 $p=Exact-Proc 'Ouzen.Desktop.UI'
 if(!$p -or $element.Current.ProcessId -ne $p.Id){throw 'Refusing foreign reveal'}
 if(!$element.Current.IsOffscreen){return $true}
 $item=$null
 if($element.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$item)){
  $item.ScrollIntoView();Start-Sleep -Milliseconds 200
 }
 if(!$element.Current.IsOffscreen){return $true}
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $parent=$walker.GetParent($element)
 for($i=0;$parent -and $i -lt 15;$i++){
  if($parent.Current.ProcessId-ne$p.Id){break}
  $scroll=$null
  if($parent.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$scroll)){
   if($scroll.Current.VerticallyScrollable){
    foreach($percent in @(0,20,40,60,80,100)){
     $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,[double]$percent);Start-Sleep -Milliseconds 150
     if(!$element.Current.IsOffscreen){return $true}
    }
   }
   if($scroll.Current.HorizontallyScrollable){
    foreach($percent in @(0,25,50,75,100)){
     $scroll.SetScrollPercent([double]$percent,[System.Windows.Automation.ScrollPattern]::NoScroll);Start-Sleep -Milliseconds 150
     if(!$element.Current.IsOffscreen){return $true}
    }
   }
  }
  $parent=$walker.GetParent($parent)
 }
 return !$element.Current.IsOffscreen
}
function Get-One([string]$name,[bool]$id=$false,[string]$type=''){
 $script:qae=$null
 Wait-For {
  $all=@(Find-Owned $name $id $type)
  $hits=@($all | Where-Object {!$_.Current.IsOffscreen})
  if(!$hits.Count -and $all.Count-eq 1 -and (Reveal-Owned $all[0])){$hits=@($all[0])}
  if(!$hits.Count){return $false};if($hits.Count -ne 1){throw "Ambiguous actual control $name ($($hits.Count))"}
  $script:qae=$hits[0];return $true
 } "Actual owned control unavailable: $name"
 return $script:qae
}
function Invoke-Button([string]$name,[bool]$id=$false){
 $script:qap=$null
 Wait-For {
  $hits=@(Find-Owned $name $id 'Button')
  $usable=@(foreach($e in $hits){
   try{
    $pat=$null
    if($e.Current.IsEnabled -and $e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pat)){
     if(($hits.Count-eq 1 -and (Reveal-Owned $e)) -or !$e.Current.IsOffscreen){[pscustomobject]@{Element=$e;Pattern=$pat}}
    }
   }catch{}
  })
  if(!$usable.Count){return $false};if($usable.Count -ne 1){throw "Ambiguous enabled button $name"}
  $script:qap=$usable[0].Pattern;return $true
 } "No enabled actual owned InvokePattern: $name"
 $script:qap.Invoke();Start-Sleep -Milliseconds 350
}
function Exists([string]$name,[bool]$id=$false,[string]$type=''){return @(Find-Owned $name $id $type).Count -gt 0}
function Visible-Conflict([string]$message){
 # WinUI can expose the InfoBar message as a text child or as part of the
 # InfoBar's accessible name; require the exact message in the owned visible UI.
 if(@(Find-Owned $message $false|Where-Object {!$_.Current.IsOffscreen}).Count-gt 0){return $true}
 foreach($banner in @(Find-Owned 'Banner' $true)){
  if(!$banner.Current.IsOffscreen -and ($banner.Current.Name.Contains($message,[StringComparison]::Ordinal) -or
      $banner.Current.HelpText.Contains($message,[StringComparison]::Ordinal))){return $true}
 }
 return $false
}
# Dense real hit-testing includes the right/bottom straight edges and
# lower-right interior which the original 3x3 sample missed. Only the
# geometrically rounded outer corners are excluded from native full-card
# hits; every selected point must resolve to the identical HWND.
function Native-SamplePoints([IntPtr]$window,[int]$left,[int]$top,[int]$width,[int]$height){
 $box=[CollectionQaNative]::Bounds($window)
 $full=$left-eq$box.Left-and$top-eq$box.Top-and$width-eq$box.Width-and$height-eq$box.Height
 $dpi=[CollectionQaNative]::GetDpiForWindow($window)
 $corner=if($full){[Math]::Min([int][Math]::Ceiling(28*$dpi/96),[int]([Math]::Min($width,$height)/4))}else{0}
 $mx=[Math]::Min(2,[int](($width-1)/2));$my=[Math]::Min(2,[int](($height-1)/2))
 $xs=@($mx;for($i=$mx+12;$i-lt$width-1-$mx;$i+=12){$i};$width-1-$mx)|Sort-Object -Unique
 $ys=@($my;for($i=$my+12;$i-lt$height-1-$my;$i+=12){$i};$height-1-$my)|Sort-Object -Unique
 foreach($x in $xs){foreach($y in $ys){
  if($corner-gt0-and ($x-lt$corner-or$x-ge$width-$corner)-and($y-lt$corner-or$y-ge$height-$corner)){continue}
  [CollectionQaNative+Point]::new($left+[int]$x,$top+[int]$y)
 }}
}
function Assert-OwnedRegion([IntPtr]$window,[uint32]$pidOwner,[int]$left,[int]$top,[int]$width,[int]$height,[bool]$requireExactHwnd){
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($pidOwner-eq 0-or [CollectionQaNative]::Pid($window)-ne $pidOwner-or $width-lt 1-or $height-lt 1-or
    $width-gt 4096-or $height-gt 4096-or $left-lt $virtual.Left-or $top-lt $virtual.Top-or
    $left+$width-gt $virtual.Right-or $top+$height-gt $virtual.Bottom){throw 'Invalid or offscreen owned capture bounds'}
 $points=if($requireExactHwnd){@(Native-SamplePoints $window $left $top $width $height)}else{@(foreach($fx in @(0.10,0.25,0.5,0.75,0.90)){foreach($fy in @(0.10,0.25,0.5,0.75,0.90)){
  [CollectionQaNative+Point]::new(($left+[int]($width*$fx)),($top+[int]($height*$fy)))
 }})}
 if(!$points.Count){throw 'No actual owned capture test points'}
 foreach($point in $points){
  $hit=[CollectionQaNative]::WindowFromPoint($point)
  if([CollectionQaNative]::Pid($hit)-ne $pidOwner-or ($requireExactHwnd-and $hit-ne $window)){
   throw ('Actual capture obscured at '+$point.X+','+$point.Y+' by '+[CollectionQaNative]::Describe([CollectionQaNative]::Root($hit)))
  }
 }
}
# A proven disposable-host obstruction on GitHub is the packaged Windows Terminal.
# Do not move/raise the product widget, capture an offscreen surrogate, or hide arbitrary windows.
$script:terminalFixture=$null
function Terminal-Identity([IntPtr]$Window){
 if($Window-eq [IntPtr]::Zero-or [CollectionQaNative]::Root($Window)-ne $Window-or
    [CollectionQaNative]::Class($Window)-cne 'CASCADIA_HOSTING_WINDOW_CLASS'){return $null}
 $windowPid=[CollectionQaNative]::Pid($Window)
 if(!$windowPid){return $null}
 try{
  $p=Get-Process -Id ([int]$windowPid) -ErrorAction Stop
  if($p.ProcessName-ine 'WindowsTerminal'-or $p.SessionId-ne (Get-Process -Id $PID).SessionId-or !$p.Path){return $null}
  $image=[IO.Path]::GetFullPath($p.Path)
  $package=[IO.Path]::GetDirectoryName($image)
  if([IO.Path]::GetFileName($image)-ine 'WindowsTerminal.exe'-or [IO.Path]::GetDirectoryName($package)-ine (Join-Path $env:ProgramFiles 'WindowsApps')-or
     [IO.Path]::GetFileName($package)-notmatch '^Microsoft\.WindowsTerminal(?:Preview)?_[0-9.]+_(?:x64|neutral)__8wekyb3d8bbwe$'){return $null}
  return [pscustomobject]@{Window=$Window;ProcessId=$windowPid;Image=$image;StartTicks=$p.StartTime.ToUniversalTime().Ticks}
 }catch{return $null}
}
function Restore-TerminalFixture {
 if(!$script:terminalFixture){return}
 $saved=$script:terminalFixture
 $fresh=Terminal-Identity $saved.Identity.Window
 if(!$fresh-or $fresh.ProcessId-ne $saved.Identity.ProcessId-or $fresh.Image-ine $saved.Identity.Image-or
    $fresh.StartTicks-ne $saved.Identity.StartTicks){
  Write-Host 'Original disposable terminal identity no longer exists; no replacement window touched.'
  return
 }
 if(![CollectionQaNative]::Restore($fresh.Window,$saved.Placement)){throw 'Could not restore exact original disposable terminal placement'}
 Wait-For {
    $actual=[CollectionQaNative]::Position($fresh.Window)
    ![CollectionQaNative]::IsIconic($fresh.Window)-and $actual.ShowCmd-eq $saved.Placement.ShowCmd-and
      $actual.Normal.Left-eq $saved.Placement.Normal.Left-and $actual.Normal.Top-eq $saved.Placement.Normal.Top-and
      $actual.Normal.Right-eq $saved.Placement.Normal.Right-and $actual.Normal.Bottom-eq $saved.Placement.Normal.Bottom
 } 'Original verified terminal did not restore to its saved placement' 6
 Write-Host ('Restored exact original terminal placement: '+[CollectionQaNative]::Describe($fresh.Window))
}
# In the previous Arabic runner capture an exact Windows "System Properties"
# dialog appeared. Only a root HWND with that exact caption/class, signed
# Microsoft System32 SystemProperties executable, and same disposable
# runner session is eligible. A different or unidentified window fails closed.
$script:propertiesFixture=$null
function Properties-Identity([IntPtr]$Window){
 if($Window-eq [IntPtr]::Zero-or [CollectionQaNative]::Root($Window)-ne$Window-or
    [CollectionQaNative]::Class($Window)-cne '#32770'-or [CollectionQaNative]::Caption($Window)-cne 'System Properties'){return $null}
 $windowPid=[CollectionQaNative]::Pid($Window);if(!$windowPid){return $null}
 try{
  $p=Get-Process -Id ([int]$windowPid) -ErrorAction Stop
  if($p.SessionId-ne (Get-Process -Id $PID).SessionId-or !$p.Path){return $null}
  $image=[IO.Path]::GetFullPath($p.Path)
  $system=[IO.Path]::GetFullPath((Join-Path $env:SystemRoot 'System32'))
  if([IO.Path]::GetDirectoryName($image)-ine$system-or [IO.Path]::GetFileName($image)-notin @('SystemPropertiesAdvanced.exe','SystemPropertiesComputerName.exe','SystemPropertiesHardware.exe','SystemPropertiesProtection.exe','SystemPropertiesRemote.exe','SystemPropertiesPerformance.exe')){return $null}
  $sig=Get-AuthenticodeSignature -LiteralPath $image
  if($sig.Status-ne 'Valid'-or !$sig.SignerCertificate-or $sig.SignerCertificate.Subject-notmatch '(CN=Microsoft Windows|O=Microsoft Corporation)'){return $null}
  return [pscustomobject]@{Window=$Window;ProcessId=$windowPid;Image=$image;StartTicks=$p.StartTime.ToUniversalTime().Ticks}
 }catch{return $null}
}
function Restore-PropertiesFixture {
 if(!$script:propertiesFixture){return}
 $saved=$script:propertiesFixture;$fresh=Properties-Identity $saved.Identity.Window
 if(!$fresh-or$fresh.ProcessId-ne$saved.Identity.ProcessId-or$fresh.Image-ine$saved.Identity.Image-or$fresh.StartTicks-ne$saved.Identity.StartTicks){
  Write-Host 'Original disposable System Properties identity no longer exists; no replacement window touched.';return
 }
 if(![CollectionQaNative]::Restore($fresh.Window,$saved.Placement)){throw 'Could not restore exact System Properties placement'}
 Wait-For {
   $actual=[CollectionQaNative]::Position($fresh.Window)
   ![CollectionQaNative]::IsIconic($fresh.Window)-and$actual.ShowCmd-eq$saved.Placement.ShowCmd-and
   $actual.Normal.Left-eq$saved.Placement.Normal.Left-and$actual.Normal.Top-eq$saved.Placement.Normal.Top-and
   $actual.Normal.Right-eq$saved.Placement.Normal.Right-and$actual.Normal.Bottom-eq$saved.Placement.Normal.Bottom
 } 'Original verified System Properties did not restore' 6
 Write-Host ('Restored exact disposable System Properties placement: '+[CollectionQaNative]::Describe($fresh.Window))
}
function Expose-NativePanel([IntPtr]$window,[uint32]$pidOwner){
 if([CollectionQaNative]::Pid($window)-ne $pidOwner-or [CollectionQaNative]::Class($window)-cne 'OuzenPanel'-or
    ![CollectionQaNative]::IsWindowVisible($window)){throw 'Not a visible exact native widget'}
 $box=[CollectionQaNative]::Bounds($window)
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($box.Width-lt 96-or $box.Height-lt 52-or $box.Width-gt 4096-or $box.Height-gt 4096-or
    $box.Left-lt $virtual.Left-or $box.Top-lt $virtual.Top-or $box.Right-gt $virtual.Right-or $box.Bottom-gt $virtual.Bottom){throw 'Invalid native panel bounds'}
 # At most two independently identified disposable obstructions may
 # be minimized. Recheck actual candidate ownership after each normal
 # window action; no foreground/input is sent to an unknown target.
 for($attempt=0;$attempt-lt3;$attempt++){
  $roots=[Collections.Generic.HashSet[IntPtr]]::new()
  foreach($point in @(Native-SamplePoints $window $box.Left $box.Top $box.Width $box.Height)){
   $hit=[CollectionQaNative]::WindowFromPoint($point)
   [void]$roots.Add([CollectionQaNative]::Root($hit))
  }
  if($roots.Count-eq1-and$roots.Contains($window)){
   Assert-OwnedRegion $window $pidOwner $box.Left $box.Top $box.Width $box.Height $true
   Write-Host 'PASS dense actual native HWND region including lower-right and right edge'
   return
  }
  $foreign=@($roots|Where-Object {$_-ne $window})
  $foreground=[CollectionQaNative]::Root([CollectionQaNative]::GetForegroundWindow())
  Write-Host ('Native capture target: '+[CollectionQaNative]::Describe($window))
  Write-Host ('Foreground: '+[CollectionQaNative]::Describe($foreground))
  foreach($ob in $foreign){Write-Host ('Capture obstruction: '+[CollectionQaNative]::Describe($ob))}
  if($attempt-ge2-or !$foreign.Count-or $foreign.Count-gt2){break}
  $known=@()
  foreach($ob in $foreign){
   $terminal=Terminal-Identity $ob
   $properties=Properties-Identity $ob
   $hiddenCore=($foreground-ne [IntPtr]::Zero-and [CollectionQaNative]::Pid($foreground)-eq $pidOwner-and
      [CollectionQaNative]::Class($foreground)-ceq 'Ouzen.Desktop.Engine'-and ![CollectionQaNative]::IsWindowVisible($foreground))
   if($terminal-and !$script:terminalFixture-and ($ob-eq$foreground-or$hiddenCore)){$known+=@([pscustomobject]@{Identity=$terminal;Kind='terminal'})}
   elseif($properties-and !$script:propertiesFixture){$known+=@([pscustomobject]@{Identity=$properties;Kind='properties'})}
   else{break}
  }
  if($known.Count-ne$foreign.Count){break}
  $target=$known[0];$obstruction=$target.Identity.Window
  if(![CollectionQaNative]::IsWindowVisible($obstruction)-or[CollectionQaNative]::IsIconic($obstruction)){break}
  $placement=[CollectionQaNative]::Position($obstruction)
  if($placement.ShowCmd-notin @(1,3)){throw 'Verified disposable window not normal/maximized; refusing minimize'}
  $saved=[pscustomobject]@{Identity=$target.Identity;Placement=$placement}
  if($target.Kind-eq'terminal'){$script:terminalFixture=$saved}else{$script:propertiesFixture=$saved}
  Write-Host ('Temporarily minimize exact verified disposable '+$target.Kind+': '+[CollectionQaNative]::Describe($obstruction)+' image='+$target.Identity.Image)
  if(![CollectionQaNative]::Minimize($obstruction)){throw 'Normal disposable window minimize request not accepted'}
  Wait-For {[CollectionQaNative]::IsIconic($obstruction)} 'Exact verified disposable window did not minimize' 5
  Start-Sleep -Milliseconds 350
 }
 throw 'Native panel obscured by unknown/repeated window; no unverified foreign input performed'
}
function Copy-OwnedPixels([Drawing.Graphics]$gfx,[int]$left,[int]$top,[int]$width,[int]$height){
 $destination=$gfx.GetHdc()
 try{[CollectionQaNative]::CopyScreen($destination,$left,$top,$width,$height)}
 finally{$gfx.ReleaseHdc($destination)}
}
function Capture-Owned([string]$name,[IntPtr]$window,[uint32]$pidOwner,[bool]$requireExactHwnd=$false){
 # DWM extended frame excludes invisible resize borders of maximized WinUI.
 $box=if($requireExactHwnd){[CollectionQaNative]::Bounds($window)}else{[CollectionQaNative]::VisibleFrame($window)}
 if($box.Width-lt 96-or $box.Height-lt 52){throw 'Invalid owned capture bounds'}
 Assert-OwnedRegion $window $pidOwner $box.Left $box.Top $box.Width $box.Height $requireExactHwnd
 $bmp=[Drawing.Bitmap]::new($box.Width,$box.Height,[Drawing.Imaging.PixelFormat]::Format24bppRgb);$gfx=[Drawing.Graphics]::FromImage($bmp)
 try{
  Copy-OwnedPixels $gfx $box.Left $box.Top $box.Width $box.Height
  Assert-OwnedRegion $window $pidOwner $box.Left $box.Top $box.Width $box.Height $requireExactHwnd
  $after=if($requireExactHwnd){[CollectionQaNative]::Bounds($window)}else{[CollectionQaNative]::VisibleFrame($window)}
  if($after.Left-ne $box.Left-or $after.Top-ne $box.Top-or $after.Right-ne $box.Right-or $after.Bottom-ne $box.Bottom){throw 'Owned window moved during capture'}
  $pixels=[Collections.Generic.HashSet[int]]::new()
  for($x=8;$x-lt $bmp.Width;$x+=9){for($y=8;$y-lt $bmp.Height;$y+=9){[void]$pixels.Add($bmp.GetPixel($x,$y).ToArgb())}}
  if($pixels.Count-lt 12){throw 'Empty/flat screenshot not accepted'}
  $file=Join-Path $output "$name-$Language.png"
  $bmp.Save($file,[Drawing.Imaging.ImageFormat]::Png)
 }finally{$gfx.Dispose();$bmp.Dispose()}
 Write-Host "CAPTURE $name-$Language.png actual candidate pixels (dense ownership before/after for native captures)"
}

function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable -Depth 40}
function Canonical($v){
 if($v-is [Collections.IDictionary]){
   $map=[ordered]@{};foreach($key in @($v.Keys|Sort-Object)){$map[$key]=Canonical $v[$key]};return ,$map
 }
 if($v-is [Collections.IList]){
   $result=@(foreach($value in $v){Canonical $value});return ,$result
 }
 return ,$v
}
function Widget-Json($widgets){return (Canonical @($widgets))|ConvertTo-Json -Depth 20 -Compress}
function Tile([string]$id){return Get-One ("Ouzen.Widgets.CollectionFace."+$id) $true 'Button'}
function Wait-Preview([string]$id){
 Wait-For {
  $previewMatches=@(Find-Owned ("Ouzen.Widgets.CollectionFace."+$id) $true 'Button')
  $previewMatches.Count-eq 1 -and $previewMatches[0].Current.ItemStatus-ceq (L 'Native preview ready' 'المعاينة الأصلية جاهزة')
 } "No actual successful native preview for $id" 30
}
function Digest-Part([IntPtr]$panel,[double]$x,[double]$y,[double]$w,[double]$h){
 $r=[CollectionQaNative]::Bounds($panel)
 $left=$r.Left+[int]($r.Width*$x);$top=$r.Top+[int]($r.Height*$y)
 $ww=[Math]::Max(1,[int]($r.Width*$w));$hh=[Math]::Max(1,[int]($r.Height*$h))
 $expected=Exact-Proc 'Ouzen.Desktop.Core'
 $id=[CollectionQaNative]::Pid($panel)
 if(!$expected-or $id-ne $expected.Id-or [CollectionQaNative]::Class($panel)-cne 'OuzenPanel'){throw 'Native gesture panel identity changed'}
 Assert-OwnedRegion $panel $id $left $top $ww $hh $true
 $bmp=[Drawing.Bitmap]::new($ww,$hh,[Drawing.Imaging.PixelFormat]::Format24bppRgb);$gfx=[Drawing.Graphics]::FromImage($bmp);$stream=[IO.MemoryStream]::new()
 try{
  Copy-OwnedPixels $gfx $left $top $ww $hh
  Assert-OwnedRegion $panel $id $left $top $ww $hh $true
  $after=[CollectionQaNative]::Bounds($panel)
  if($after.Left-ne $r.Left-or $after.Top-ne $r.Top-or $after.Right-ne $r.Right-or $after.Bottom-ne $r.Bottom){throw 'Native panel moved during gesture capture'}
  $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
  return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream.ToArray()))
 }finally{$stream.Dispose();$gfx.Dispose();$bmp.Dispose()}
}
function Click-Panel([IntPtr]$panel,[double]$x,[double]$y){
 $r=[CollectionQaNative]::Bounds($panel);$px=$r.Left+[int]($r.Width*$x);$py=$r.Top+[int]($r.Height*$y)
 if([CollectionQaNative]::WindowFromPoint([CollectionQaNative+Point]::new($px,$py))-ne $panel){throw 'Native action target obscured'}
 [CollectionQaNative]::ClickOwned([CollectionQaNative]::Pid($panel),$px,$py)
}

Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ReactiveAudioQa {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum {
  [PreserveSig]int EnumAudioEndpoints(int flow,uint mask,out IntPtr collection);
  [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice {
  [PreserveSig]int Activate(ref Guid iid,uint clsctx,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object value);
 }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume {
  [PreserveSig]int RegisterControlChangeNotify(IntPtr p);
  [PreserveSig]int UnregisterControlChangeNotify(IntPtr p);
  [PreserveSig]int GetChannelCount(out uint count);
  [PreserveSig]int SetMasterVolumeLevel(float level,IntPtr context);
  [PreserveSig]int SetMasterVolumeLevelScalar(float level,IntPtr context);
  [PreserveSig]int GetMasterVolumeLevel(out float level);
  [PreserveSig]int GetMasterVolumeLevelScalar(out float level);
  [PreserveSig]int SetChannelVolumeLevel(uint channel,float level,IntPtr context);
  [PreserveSig]int SetChannelVolumeLevelScalar(uint channel,float level,IntPtr context);
  [PreserveSig]int GetChannelVolumeLevel(uint channel,out float level);
  [PreserveSig]int GetChannelVolumeLevelScalar(uint channel,out float level);
  [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);
  [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
 }
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPeak {
  [PreserveSig]int GetPeakValue(out float peak);
 }
 public static float? Peak(){
  IEnum e=null;IDevice d=null;object o=null;
  try{
   e=(IEnum)(new Enumerator());if(e.GetDefaultAudioEndpoint(0,1,out d)<0||d==null)return null;
   var iid=typeof(IPeak).GUID;if(d.Activate(ref iid,23,IntPtr.Zero,out o)<0||o==null)return null;
   float peak;if(((IPeak)o).GetPeakValue(out peak)<0||float.IsNaN(peak)||float.IsInfinity(peak))return null;
   return peak;
  }catch(COMException){return null;}finally{if(o!=null)Marshal.FinalReleaseComObject(o);if(d!=null)Marshal.FinalReleaseComObject(d);if(e!=null)Marshal.FinalReleaseComObject(e);}
 }
 public static float[] Read(){
  IEnum e=null;IDevice d=null;object o=null;
  try{
   e=(IEnum)(new Enumerator()); if(e.GetDefaultAudioEndpoint(0,1,out d)<0||d==null)return null;
   var iid=typeof(IVolume).GUID;if(d.Activate(ref iid,23,IntPtr.Zero,out o)<0||o==null)return null;
   var v=(IVolume)o;float level;bool mute;
   if(v.GetMasterVolumeLevelScalar(out level)<0||v.GetMute(out mute)<0)return null;
   return new[]{level,mute?1f:0f};
  }catch(COMException){return null;}finally{if(o!=null)Marshal.FinalReleaseComObject(o);if(d!=null)Marshal.FinalReleaseComObject(d);if(e!=null)Marshal.FinalReleaseComObject(e);}
 }
 public static void Restore(float level,bool mute){
  IEnum e=null;IDevice d=null;object o=null;
  try{e=(IEnum)(new Enumerator());Marshal.ThrowExceptionForHR(e.GetDefaultAudioEndpoint(0,1,out d));
   var iid=typeof(IVolume).GUID;Marshal.ThrowExceptionForHR(d.Activate(ref iid,23,IntPtr.Zero,out o));var v=(IVolume)o;
   Marshal.ThrowExceptionForHR(v.SetMasterVolumeLevelScalar(level,IntPtr.Zero));Marshal.ThrowExceptionForHR(v.SetMute(mute,IntPtr.Zero));
  }finally{if(o!=null)Marshal.FinalReleaseComObject(o);if(d!=null)Marshal.FinalReleaseComObject(d);if(e!=null)Marshal.FinalReleaseComObject(e);}
 }
}
'@

# This fixture NEVER starts playback, makes a signal, reads microphone data,
# changes the default audio device or consumes a music file. Actual peak
# observation is conditional on existing endpoint activity. Scalar attack,
# release, phase and reduced-motion tests remain independently mandatory.
$ids=@('ref_reactive_disc','ref_liquid_audio')
$core=$null;$ui=$null;$audioOriginal=$null
$rows=[Collections.Generic.List[object]]::new()
try{
 New-Item -ItemType Directory -Path $profile,$output|Out-Null
 $legacy=@(
  @{type='clock';id='legacy-standard';name='QA retained clock';enabled=$false;x=32;y=40;width=310;height=153;items=@();face='studio';night=$false;title=$false})
 $seed=@{schema=1;lang=$Language;profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;closeToTray=$true;
   theme='Ouzen Lime';appearance='dark';workspacePalette='lime';accent='#E8FF39';onboardingPending=$false;language=$Language;
   walls=@{};rules=@();groups=@();docks=@();widgets=$legacy}
 $seed|ConvertTo-Json -Depth 24|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
 $launcher=Start-Process (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full','widgets' -PassThru
 Wait-For {$u=Exact-Proc 'Ouzen.Desktop.UI';if($u){$u.Refresh();return $u.MainWindowHandle-ne 0 -and $u.Responding};return $false} 'Actual widget editor unavailable' 60
 Wait-For {$candidate=Exact-Proc 'Ouzen.Desktop.Core';$null-ne$candidate-and!$candidate.HasExited-and(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))} 'Exact candidate engine startup missing' 45
 $ui=Exact-Proc 'Ouzen.Desktop.UI';$core=Exact-Proc 'Ouzen.Desktop.Core'
 if(!$core){throw 'Exact candidate engine disappeared during startup'}
 [void]$core.Handle
 $ui.Refresh();[CollectionQaNative]::Focus($ui.MainWindowHandle)
 Invoke-Button 'Ouzen.Nav.widgets' $true
 Invoke-Button (L 'Collections' 'المجموعات')
 Invoke-Button (L 'Reactive audio' 'صوت تفاعلي')
 $before=Widget-Json (State).widgets
 foreach($appearance in @('Dark','Light')){
  Invoke-Button $(if($appearance-eq'Dark'){L 'Dark' 'داكن'}else{L 'White' 'فاتح'})
  foreach($id in $ids){Wait-Preview $id}
  if((Widget-Json (State).widgets)-cne$before){throw 'Actual native preview changed desktop widgets'}
  $ui.Refresh();[CollectionQaNative]::Focus($ui.MainWindowHandle)
  Capture-Owned "Reactive-Audio-Gallery-$appearance" $ui.MainWindowHandle ([uint32]$ui.Id)
 }
 foreach($id in $ids){
  Invoke-Button (L 'Dark' 'داكن')
  Invoke-Button ("Ouzen.Widgets.CollectionFace."+$id) $true
  Wait-For {$s=State;@($s.widgets|Where-Object {$_.type-ceq$id-and $_.enabled}).Count-eq1-and$s.widgets.Count-eq($legacy.Count+1)} "Actual placement not saved: $id"
  $created=@((State).widgets|Where-Object {$_.type-ceq$id})[0]
  if(!$created.id-or$created.face-cne'live'-or$created.width-le0-or$created.height-le0){throw 'Actual native widget configuration unavailable'}
  if((Widget-Json @((State).widgets|Where-Object {$_.id-ceq'legacy-standard'}))-cne$before){throw 'Placement altered retained legacy widget'}
  Wait-For {
   $panels=@([CollectionQaNative]::Panels([uint32]$core.Id));if($panels.Count-ne1){return $false}
   $bounds=[CollectionQaNative]::Bounds($panels[0]);$dpi=[CollectionQaNative]::GetDpiForWindow($panels[0])
   $dpi-ge48-and[Math]::Abs($bounds.Width-$created.width*$dpi/96)-le2-and[Math]::Abs($bounds.Height-$created.height*$dpi/96)-le2
  } "Actual native widget panel ID/geometry unavailable: $id"
  $panel=([CollectionQaNative]::Panels([uint32]$core.Id))[0]
  $ui.Refresh();$null=[CollectionQaNative]::ShowWindow($ui.MainWindowHandle,6)
  Wait-For {[CollectionQaNative]::IsIconic($ui.MainWindowHandle)} 'Actual editor did not minimize' 5
  Start-Sleep -Milliseconds 700
  Expose-NativePanel $panel ([uint32]$core.Id)
  Capture-Owned ("Reactive-Audio-Native-"+$id) $panel ([uint32]$core.Id) $true
  # Sample the exact owned metal disc/orb, not the label or desktop.
  $rect=if($id-ceq'ref_reactive_disc'){@(.38,.09,.55,.80)}else{@(.18,.10,.64,.43)}
  $samples=[Collections.Generic.List[object]]::new()
  for($j=0;$j-lt8;$j++){
   $peak=[ReactiveAudioQa]::Peak()
   $hash=Digest-Part $panel $rect[0] $rect[1] $rect[2] $rect[3]
   $samples.Add([ordered]@{peak=$peak;pixels=$hash})
   Start-Sleep -Milliseconds 300
  }
  $loud=@($samples|Where-Object {$null-ne$_.peak-and$_.peak-ge.01})
  $quiet=@($samples|Where-Object {$null-ne$_.peak-and$_.peak-lt.01})
  $changed=@($loud|ForEach-Object {$_.pixels}|Sort-Object -Unique).Count
  $mode='limited'
  if($loud.Count-ge3-and$changed-ge2){
   $mode='observed-natural-output'
   Write-Host "OBSERVED $id actual existing endpoint peak samples and distinct owned rotor/orb pixels; no playback initiated, no FPS claim"
  }elseif($quiet.Count-eq$samples.Count){
   # The actual existing scalar envelope may take a short time to settle.
   # Require steady quiet input and stable actual owned pixels, not a new
   # sound stimulus nor fabricated activity.
   $steady=0;$previous='';$allQuiet=$true
   for($j=0;$j-lt12;$j++){
    $peak=[ReactiveAudioQa]::Peak()
    if($null-eq$peak-or$peak-ge.01){$allQuiet=$false;break}
    $same=Digest-Part $panel $rect[0] $rect[1] $rect[2] $rect[3]
    if($same-ceq$previous){$steady++}else{$steady=0}
    $previous=$same;if($steady-ge2){break}
    Start-Sleep -Milliseconds 350
   }
   if($allQuiet-and$steady-lt2){throw "Quiet actual output did not settle native pixels: $id"}
   if($allQuiet){$mode='quiet-stable';Write-Host "PASS $id actual quiet output and stable owned rotor/orb pixels (no active-output motion claim)"}
   else{Write-Host "LIMITATION $id endpoint changed during quiet observation; no quiet/motion claim"}
  }else{
   Write-Host "LIMITATION $id no sustained naturally active endpoint or motion evidence; no audio played or generated"
  }
  $volumeProof='not-applicable'
  if($id-ceq'ref_liquid_audio'){
   $audioOriginal=[ReactiveAudioQa]::Read()
   if($null-eq$audioOriginal){
    $volumeProof='endpoint-unavailable'
    Write-Host 'LIMITATION native Liquid audio endpoint disabled/unavailable; volume-change not claimed'
   }else{
    try{
     Start-Sleep -Milliseconds 1200
     $downFirst=$audioOriginal[0]-gt.04
     Click-Panel $panel $(if($downFirst){.20}else{.80}) .88
     Wait-For {$v=[ReactiveAudioQa]::Read();$null-ne$v-and[Math]::Abs($v[0]-$audioOriginal[0])-gt.02-and(($downFirst-and$v[0]-lt$audioOriginal[0])-or(!$downFirst-and$v[0]-gt$audioOriginal[0]))} 'Real Liquid audio volume step not observed' 10
     $mid=[ReactiveAudioQa]::Read()
     Click-Panel $panel $(if($downFirst){.80}else{.20}) .88
     Wait-For {$v=[ReactiveAudioQa]::Read();$null-ne$v-and[Math]::Abs($v[0]-$mid[0])-gt.02-and(($downFirst-and$v[0]-gt$mid[0])-or(!$downFirst-and$v[0]-lt$mid[0]))} 'Real reverse volume step not observed' 10
     Click-Panel $panel .50 .88
     Wait-For {$v=[ReactiveAudioQa]::Read();$null-ne$v-and$v[1]-ne$audioOriginal[1]} 'Actual Liquid audio mute state did not toggle' 10
     $volumeProof='verified-down-up-mute'
     Write-Host 'PASS actual native Liquid audio up/down and mute through independent endpoint readback'
    }finally{
     [ReactiveAudioQa]::Restore($audioOriginal[0],[bool]$audioOriginal[1])
     $actual=[ReactiveAudioQa]::Read()
     if($null-eq$actual-or[Math]::Abs($actual[0]-$audioOriginal[0])-gt.01-or$actual[1]-ne$audioOriginal[1]){throw 'Original disposable endpoint volume/mute not restored'}
     $audioOriginal=$null
    }
   }
  }
  $rows.Add([ordered]@{id=$id;phaseObservation=$mode;samples=@($samples);volume=$volumeProof;nativeCapture="Reactive-Audio-Native-$id-$Language.png"})
  [CollectionQaNative]::Focus($ui.MainWindowHandle);Start-Sleep -Milliseconds 350
  Invoke-Button (L 'Undo' 'تراجع')
  Wait-For {(Widget-Json (State).widgets)-ceq$before} 'Actual Undo did not restore exact retained widget list'
  Wait-For {@([CollectionQaNative]::Panels([uint32]$core.Id)).Count-eq0} 'Removed actual widget panel remained'
  Invoke-Button 'Ouzen.Widgets.Library' $true
  Write-Host "PASS actual placement, owned native pixels and exact Undo: $id"
 }
 if($rows.Count-ne2){throw 'Missing actual audio face evidence'}
 [ordered]@{language=$Language;noPlaybackStarted=$true;uiSHA256=$ExpectedUiSHA256;coreSHA256=$ExpectedCoreSHA256;launcherSHA256=$ExpectedLauncherSHA256;widgets=@($rows)} |
  ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $output 'reactive-audio-evidence.json') -Encoding utf8NoBOM
 Write-Host "PASS both genuine reactive audio native previews in both themes, actual placement/capture/undo and honest conditional endpoint observations ($Language)"
}finally{
 try{
  if($null-ne$audioOriginal){
   [ReactiveAudioQa]::Restore($audioOriginal[0],[bool]$audioOriginal[1])
   $actual=[ReactiveAudioQa]::Read()
   if($null-eq$actual-or[Math]::Abs($actual[0]-$audioOriginal[0])-gt.01-or$actual[1]-ne$audioOriginal[1]){throw 'Restoration of exact endpoint state failed'}
  }
 }finally{
  try{
   if($core-and!$core.HasExited){
    [CollectionQaNative]::CloseOwnedEngine([uint32]$core.Id)
    if(!$core.WaitForExit(20000)){throw 'Exact native engine did not close normally'}
   }
   Wait-For {!(Get-Process 'Ouzen.Desktop.Core','Ouzen.Desktop.UI','OuzenDesktop','pecofence' -ErrorAction SilentlyContinue)-and!(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))} 'Actual candidate processes did not close normally' 35
  }finally{
   try{try{Restore-PropertiesFixture}finally{Restore-TerminalFixture}}
   finally{$null=[CollectionQaNative]::SetThreadDpiAwarenessContext($oldDpi)}
  }
 }
}
