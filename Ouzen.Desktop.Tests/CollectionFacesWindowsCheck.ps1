# Actual uninstrumented product collection library, native preview and placement verification.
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
function Assert-OwnedRegion([IntPtr]$window,[uint32]$pidOwner,[int]$left,[int]$top,[int]$width,[int]$height,[bool]$requireExactHwnd){
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($pidOwner-eq 0-or [CollectionQaNative]::Pid($window)-ne $pidOwner-or $width-lt 1-or $height-lt 1-or
    $width-gt 4096-or $height-gt 4096-or $left-lt $virtual.Left-or $top-lt $virtual.Top-or
    $left+$width-gt $virtual.Right-or $top+$height-gt $virtual.Bottom){throw 'Invalid or offscreen owned capture bounds'}
 foreach($fx in @(0.25,0.5,0.75)){foreach($fy in @(0.25,0.5,0.75)){
  $point=[CollectionQaNative+Point]::new(($left+[int]($width*$fx)),($top+[int]($height*$fy)))
  $hit=[CollectionQaNative]::WindowFromPoint($point)
  if([CollectionQaNative]::Pid($hit)-ne $pidOwner-or ($requireExactHwnd-and $hit-ne $window)){throw 'Actual capture obscured by another window'}
 }}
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
function Expose-NativePanel([IntPtr]$window,[uint32]$pidOwner){
 if([CollectionQaNative]::Pid($window)-ne $pidOwner-or [CollectionQaNative]::Class($window)-cne 'OuzenPanel'-or
    ![CollectionQaNative]::IsWindowVisible($window)){throw 'Not a visible exact native widget'}
 $box=[CollectionQaNative]::Bounds($window)
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($box.Width-lt 96-or $box.Height-lt 52-or $box.Width-gt 4096-or $box.Height-gt 4096-or
    $box.Left-lt $virtual.Left-or $box.Top-lt $virtual.Top-or $box.Right-gt $virtual.Right-or $box.Bottom-gt $virtual.Bottom){throw 'Invalid native panel bounds'}
 $roots=[Collections.Generic.HashSet[IntPtr]]::new()
 foreach($fx in @(0.25,0.5,0.75)){foreach($fy in @(0.25,0.5,0.75)){
  $point=[CollectionQaNative+Point]::new(($box.Left+[int]($box.Width*$fx)),($box.Top+[int]($box.Height*$fy)))
  $hit=[CollectionQaNative]::WindowFromPoint($point)
  [void]$roots.Add([CollectionQaNative]::Root($hit))
 }}
 if($roots.Count-eq 1-and $roots.Contains($window)){return}
 $foreign=@($roots|Where-Object {$_-ne $window})
 $foreground=[CollectionQaNative]::Root([CollectionQaNative]::GetForegroundWindow())
 Write-Host ('Native capture target: '+[CollectionQaNative]::Describe($window))
 Write-Host ('Foreground: '+[CollectionQaNative]::Describe($foreground))
 foreach($ob in $foreign){Write-Host ('Capture obstruction: '+[CollectionQaNative]::Describe($ob))}
 if(!$script:terminalFixture-and $foreign.Count-eq 1){
  $obstruction=[IntPtr]$foreign[0]
  $identity=Terminal-Identity $obstruction
  $hiddenCore=($foreground-ne [IntPtr]::Zero-and [CollectionQaNative]::Pid($foreground)-eq $pidOwner-and
     [CollectionQaNative]::Class($foreground)-ceq 'Ouzen.Desktop.Engine'-and ![CollectionQaNative]::IsWindowVisible($foreground))
  if($identity-and ($obstruction-eq $foreground-or $hiddenCore)-and [CollectionQaNative]::IsWindowVisible($obstruction)-and
    ![CollectionQaNative]::IsIconic($obstruction)){
   $placement=[CollectionQaNative]::Position($obstruction)
   if($placement.ShowCmd-notin @(1,3)){throw 'Foreground terminal not normal/maximized; refusing minimize'}
   # Every sampled point is already proved to resolve to either the exact
   # candidate widget or this single known foreground terminal. An unknown
   # obstruction (including Explorer or the UI) never enters this branch.
   $script:terminalFixture=[pscustomobject]@{Identity=$identity;Placement=$placement}
   Write-Host ('Temporarily minimize verified hosted terminal HWND: '+[CollectionQaNative]::Describe($obstruction)+' image='+$identity.Image)
   if(![CollectionQaNative]::Minimize($obstruction)){throw 'Normal terminal minimize request not accepted'}
   Wait-For {[CollectionQaNative]::IsIconic($obstruction)} 'Exact terminal did not actually minimize' 5
   Wait-For {
     try{Assert-OwnedRegion $window $pidOwner $box.Left $box.Top $box.Width $box.Height $true;return $true}
     catch{return $false}
   } 'Actual native widget still obscured after verified terminal minimize' 6
   return
  }
 }
 throw 'Native panel obscured by unapproved or repeated obstruction; no foreign input performed'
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
 Write-Host "CAPTURE $name-$Language.png actual candidate pixels"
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
  $matches=@(Find-Owned ("Ouzen.Widgets.CollectionFace."+$id) $true 'Button')
  $matches.Count-eq 1 -and $matches[0].Current.ItemStatus-ceq (L 'Native preview ready' 'المعاينة الأصلية جاهزة')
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
$groups=@(
 @{en='Mono · modular';ar='أحادي ومعياري';ids=@('ref_mono_date','ref_split_clock','ref_mono_modular')},
 @{en='Geometric clocks';ar='ساعات هندسية';ids=@('ref_block_dial','ref_bead_clock','ref_type_clock')},
 @{en='Neon timers';ar='مؤقتات نيونية';ids=@('ref_neon_focus','ref_dot_stopwatch','ref_lcd_timer')},
 @{en='Color cards';ar='بطاقات ملوّنة';ids=@('ref_water_color','ref_weather_color','ref_breathe_square')},
 @{en='Compact islands';ar='جزر مدمجة';ids=@('ref_island_cpu','ref_island_media','ref_island_focus')},
 @{en='Week ribbon';ar='شريط الأسبوع';ids=@('ref_week_ribbon')},
 @{en='Resource grids';ar='شبكات الأداء';ids=@('ref_ram_grid','ref_net_grid','ref_focus_blocks')},
 @{en='Animated islands';ar='جزر متحرّكة';ids=@('ref_audio_island','ref_timer_island','ref_battery_island')}
)
$ids=@($groups|ForEach-Object {$_.ids})
if($ids.Count-ne 22 -or @($ids|Sort-Object -Unique).Count-ne 22){throw 'Fixture catalog incomplete'}
$legacy=@(
 @{type='clock';id='legacy-standard';name='QA standard widget retained';enabled=$false;x=32;y=40;width=310;height=153;items=@();face='studio';night=$false;title=$false},
 @{type='rings';id='legacy-live';name='QA live widget retained';enabled=$false;x=32;y=40;width=208;height=208;items=@();face='live';night=$true;title=$false},
 @{type='arabic_clock';id='legacy-arabic';name='QA Arabic widget retained';enabled=$false;x=32;y=40;width=320;height=136;items=@();face='live';night=$true;title=$false}
)
$core=$null;$ui=$null
try{
 New-Item -ItemType Directory -Path $profile,$output|Out-Null
 $data=@{schema=1;lang=$Language;profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;closeToTray=$true;
   theme='Ouzen Lime';appearance='dark';workspacePalette='lime';accent='#E8FF39';onboardingPending=$false;language=$Language;walls=@{};rules=@();groups=@();docks=@();widgets=$legacy}
 $data|ConvertTo-Json -Depth 24|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
 $launcher=Start-Process (Join-Path $App 'OuzenDesktop.exe') -ArgumentList '--full','widgets' -PassThru
 Wait-For {$u=Exact-Proc 'Ouzen.Desktop.UI';if($u){$u.Refresh();return $u.MainWindowHandle-ne 0 -and $u.Responding};return $false} 'Actual product widget editor unavailable' 60
 # The native engine connects asynchronously after the main window exists.
 Wait-For { $candidate=Exact-Proc 'Ouzen.Desktop.Core';$null-ne $candidate -and !$candidate.HasExited -and (Test-Path -LiteralPath (Join-Path $profile 'running.lock')) } 'Exact candidate engine startup missing' 45
 $ui=Exact-Proc 'Ouzen.Desktop.UI';$core=Exact-Proc 'Ouzen.Desktop.Core'
 if(!$core){throw 'Exact candidate engine disappeared during startup'}
 $ui.Refresh();[CollectionQaNative]::Focus($ui.MainWindowHandle)
 Invoke-Button 'Ouzen.Nav.widgets' $true
 Invoke-Button (L 'Collections' 'المجموعات')
 $before=Widget-Json (State).widgets
 for($index=0;$index-lt $groups.Count;$index++){
   $set=$groups[$index];$group=$index+1
   Invoke-Button (L $set.en $set.ar)
   foreach($appearance in @('Dark','Light')){
     $appearanceName=if($appearance-eq 'Dark'){L 'Dark' 'داكن'}else{L 'White' 'فاتح'}
     Invoke-Button $appearanceName
     foreach($id in $set.ids){Wait-Preview $id}
     foreach($id in $ids){if($id-notin $set.ids -and (Exists ("Ouzen.Widgets.CollectionFace."+$id) $true 'Button')){throw "Filter leaked other group: $id"}}
     $ui.Refresh();[CollectionQaNative]::Focus($ui.MainWindowHandle);Start-Sleep -Milliseconds 200
     Capture-Owned "Collection-$group-$appearance" $ui.MainWindowHandle ([uint32]$ui.Id)
   }
   Write-Host "PASS collection $group exact group filter and native-rendered previews in both themes ($($set.ids.Count) designs)"
   if((Widget-Json (State).widgets)-cne $before){throw 'Gallery preview mutated saved widgets'}
   # Place one genuine representative from each collection through the public
   # gallery control. The existing three disabled legacy entries stay intact.
   Invoke-Button (L 'Dark' 'داكن')
   $id=$set.ids[0];Invoke-Button ("Ouzen.Widgets.CollectionFace."+$id) $true
   Wait-For { $s=State;@($s.widgets|Where-Object {$_.type-eq$id}).Count-eq 1 -and $s.widgets.Count-eq ($legacy.Count+1) } "Actual placement not committed $id"
   $created=@((State).widgets|Where-Object {$_.type-eq$id})[0]
   if(!$created.enabled -or !$created.id -or $created.face-ne 'live' -or $created.width-lt 96 -or $created.height-lt 52){throw "Invalid saved instance $id"}
   $old=Widget-Json @((State).widgets|Where-Object {$_.id-like 'legacy-*'})
   if($old-cne $before){throw 'Placement changed legacy designs'}
   Wait-For {
    $panels=@([CollectionQaNative]::Panels([uint32]$core.Id));if($panels.Count-ne 1){return $false}
    $r=[CollectionQaNative]::Bounds($panels[0]);$d=[CollectionQaNative]::GetDpiForWindow($panels[0])
    $d-ge 48 -and [Math]::Abs($r.Width-$created.width*$d/96)-le 2 -and [Math]::Abs($r.Height-$created.height*$d/96)-le 2
   } "Native live panel missing or saved bounds mismatch $id"
   $panel=([CollectionQaNative]::Panels([uint32]$core.Id))[0]
   $ui.Refresh();$null=[CollectionQaNative]::ShowWindow($ui.MainWindowHandle,6)
   Wait-For {[CollectionQaNative]::IsIconic($ui.MainWindowHandle)} 'Actual UI did not minimize' 5
   Start-Sleep -Milliseconds 700
   Expose-NativePanel $panel ([uint32]$core.Id)
   Capture-Owned "Collection-$group-Native-$id" $panel ([uint32]$core.Id) $true
   if($id-eq 'ref_neon_focus'){
      $paused=Digest-Part $panel .24 .325 .52 .16
      Click-Panel $panel .25 .82
      Wait-For {(Digest-Part $panel .24 .325 .52 .16)-ne$paused} 'Actual countdown failed to advance' 10
      Click-Panel $panel .25 .82
      Start-Sleep -Milliseconds 350
      $stopped=Digest-Part $panel .24 .325 .52 .16
      Start-Sleep -Milliseconds 1400
      if((Digest-Part $panel .24 .325 .52 .16)-cne$stopped){throw 'Actual timer did not pause'}
      Click-Panel $panel .72 .82
      Wait-For {(Digest-Part $panel .24 .325 .52 .16)-ceq$paused} 'Actual timer reset did not return initial value' 6
      Write-Host 'PASS native focus countdown start, elapsed pixels, pause, reset'
   }
   if($id-eq 'ref_water_color'){
      Click-Panel $panel .72 .82
      Wait-For {(@((State).widgets|Where-Object {$_.id-eq$created.id})[0]).amount-eq 250} 'Native water +250 did not persist'
      Click-Panel $panel .25 .82
      Wait-For {(@((State).widgets|Where-Object {$_.id-eq$created.id})[0]).amount-eq 0} 'Native water -250 did not persist'
      Write-Host 'PASS real native manual water controls and saved amount'
   }
   if($id-eq 'ref_week_ribbon'){
      $r=[CollectionQaNative]::Bounds($panel);$x=$r.Left+[int]($r.Width/2);$y=$r.Top+[int]($r.Height/2)
      $today=Digest-Part $panel .12 .20 .76 .60
      [CollectionQaNative]::WheelOwned([uint32]$core.Id,$x,$y,-120)
      Wait-For {(Digest-Part $panel .12 .20 .76 .60)-cne$today} 'Actual week ribbon scroll did not change dates' 6
      Click-Panel $panel .5 .5
      Wait-For {(Digest-Part $panel .12 .20 .76 .60)-ceq$today} 'Actual week ribbon reset failed' 6
      Write-Host 'PASS native seven-day ribbon browse and return to local today'
   }
   # Native hydration controls persist changes while the active editor is minimized.
   # The public editor intentionally rejects stale settings revisions to avoid
   # overwriting changes made on the desktop. Exercise its documented recovery,
   # and prove the failed attempt did not overwrite either current or legacy values.
   $afterGesture=Widget-Json (State).widgets
   [CollectionQaNative]::Focus($ui.MainWindowHandle);Start-Sleep -Milliseconds 350
   Invoke-Button (L 'Undo' 'تراجع')
   if($id-eq 'ref_water_color'){
      $conflict=L 'Settings changed on the desktop. Refresh and try again.' 'تغيّرت الإعدادات من سطح المكتب. حدّث الصفحة ثم أعد المحاولة.'
      Wait-For {Visible-Conflict $conflict} 'Expected actual stale revision protection warning after native hydration edits' 10
      if((Widget-Json (State).widgets)-cne $afterGesture){throw 'Rejected stale Undo modified current or legacy widget state'}
      if(@([CollectionQaNative]::Panels([uint32]$core.Id)).Count-ne 1){throw 'Rejected stale Undo unexpectedly removed the native panel'}
      Write-Host 'PASS stale Undo rejected with visible protection warning; actual hydration and legacy widget state unchanged'
      # Refresh reads the latest revision and redraws the actual editor.
      # Engine lastError deliberately persists across GET; only the successful
      # commit clears it. Reacquire the real Undo control after the redraw rather
      # than waiting for the banner to vanish before the retry.
      Invoke-Button (L 'Refresh' 'تحديث')
      Start-Sleep -Milliseconds 1000
      Get-One (L 'Undo' 'تراجع') $false 'Button'|Out-Null
      if((Widget-Json (State).widgets)-cne $afterGesture){throw 'Public Refresh changed saved widgets'}
      Invoke-Button (L 'Undo' 'تراجع')
      Write-Host 'Retry Undo after supported public Refresh'
   }
   Wait-For {(Widget-Json (State).widgets)-ceq$before} 'Undo did not restore exact earlier widget list'
   Wait-For {@([CollectionQaNative]::Panels([uint32]$core.Id)).Count-eq 0} 'Removed fixture native widget remained visible'
   if($id-eq 'ref_water_color'){
      Wait-For {!(Visible-Conflict $conflict)} 'Successful retry commit did not clear stale revision warning' 10
      Write-Host 'PASS successful public Refresh and Undo retry; exact original list restored, panel removed and conflict warning cleared'
   }
   Invoke-Button 'Ouzen.Widgets.Library' $true
   # Library keeps the selected collection; controls are reacquired after draw.
   Write-Host "PASS group $group actual placement, owned native pixels, undo preserves old widgets"
 }
 Write-Host "PASS all 22 native previews × both appearances, eight actual placements, three native gestures, legacy widgets preserved ($Language)"
}finally{
 if($core -and !$core.HasExited){
  try{[CollectionQaNative]::CloseOwnedEngine([uint32]$core.Id);$null=$core.WaitForExit(20000)}catch{Write-Warning $_}
 }
 if($ui -and !$ui.HasExited){try{$null=$ui.CloseMainWindow();$null=$ui.WaitForExit(8000)}catch{}}
 try{Restore-TerminalFixture}
 finally{$null=[CollectionQaNative]::SetThreadDpiAwarenessContext($oldDpi)}
}
