# Real uninstrumented Dashboard UI on a fresh disposable GitHub-hosted Windows account.
# Run pwsh -STA -File DashboardWindowsCheck.ps1 ...; workflow verifies whole portable ZIP first.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUiSha,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
      [Parameter(Mandatory)][string]$Output,
      [ValidateSet('en','ar')][string]$Language='en')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Run this UI fixture from STA PowerShell (pwsh -STA)'}
$app=[IO.Path]::GetFullPath($App);$output=[IO.Path]::GetFullPath($Output)
$runnerRoot=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([char]92,[char]47)+[IO.Path]::DirectorySeparatorChar
if(!$output.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase)){throw 'Screenshot output must be a separate child of disposable RUNNER_TEMP'}
foreach($p in @(@('Ouzen.Desktop.UI.exe',$ExpectedUiSha),@('Ouzen.Desktop.Core.exe',$ExpectedCoreSha))){
 $f=Join-Path $app $p[0];if(!(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ine $p[1]){throw "Exact production identity mismatch $($p[0])"}
}
if(!(Test-Path (Join-Path $app 'OuzenDesktop.exe'))){throw 'Missing production launcher'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $profile 'settings.json'
if((Test-Path $profile) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Expected fresh disposable profile and no running Ouzen/organizer process'}
if(Test-Path $output){if(@(Get-ChildItem -LiteralPath $output -Force).Count){throw 'Expected empty screenshot output directory'}}
else {New-Item -ItemType Directory -Path $output | Out-Null}
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms,System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class HomeQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc call,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int count);
 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}}public int Height{get{return Bottom-Top;}}}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out Rect r,int size);
 // Actual compositor-visible frame, excluding invisible resize-handle bounds.
 // Fails closed if DWM returns unsupported or inconsistent geometry.
 public static Rect VisibleFrame(IntPtr h,uint owner){
  if(Pid(h)!=owner)throw new InvalidOperationException("Refusing foreign frame");
  Rect outer=Bounds(h),visible;
  int hr=DwmGetWindowAttribute(h,9,out visible,Marshal.SizeOf(typeof(Rect)));
  if(hr!=0||visible.Width<96||visible.Height<52||visible.Left<outer.Left||
      visible.Top<outer.Top||visible.Right>outer.Right||visible.Bottom>outer.Bottom)
   throw new InvalidOperationException("DWM visible frame unavailable or inconsistent: "+hr);
  return visible;
 }
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 public static void Narrow(IntPtr h,uint pid){
  if(Pid(h)!=pid)throw new InvalidOperationException("Refusing resize outside exact UI");
  ShowWindow(h,9);var scale=GetDpiForWindow(h)/96d;
  if(scale<.5||scale>4||!SetWindowPos(h,IntPtr.Zero,30,30,(int)Math.Round(800*scale),(int)Math.Round(660*scale),0x14))
   throw new InvalidOperationException("Cannot set owned narrow candidate window");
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
 public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
$oldDpi=[HomeQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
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
 foreach($h in [HomeQaNative]::Owned([uint32]$p.Id)){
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
function Open-Program {
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-For {
  $u=Exact-Proc 'Ouzen.Desktop.UI'
  $u -and $u.MainWindowHandle -ne [IntPtr]::Zero -and (Test-Path -LiteralPath (Join-Path $profile 'ui.log')) -and (Select-String -LiteralPath (Join-Path $profile 'ui.log') -SimpleMatch 'Library ready,' -Quiet)
 } 'Actual launched UI not ready' 75
 Start-Sleep -Milliseconds 1600
}
function Exit-Owned{
 $core=Exact-Proc 'Ouzen.Desktop.Core';if(!$core){return}
 $u=Exact-Proc 'Ouzen.Desktop.UI'
 [HomeQaNative]::CloseOwnedEngine([uint32]$core.Id)
 Wait-For {$core.HasExited -and (!$u -or $u.HasExited) -and !(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))} 'Candidate did not shut down normally' 35
}
function Capture-Owned([string]$name,[IntPtr]$window,[uint32]$pidOwner,[bool]$requireExactHwnd=$false){
 $box=if($name -eq 'Dashboard-Narrow'){[HomeQaNative]::VisibleFrame($window,$pidOwner)}else{[HomeQaNative]::Bounds($window)}
 if($box.Width-lt 96-or $box.Height-lt 52-or $box.Width-gt 4096-or $box.Height-gt 4096){throw 'Invalid owned capture bounds'}
 foreach($fx in @(0.25,0.5,0.75)){foreach($fy in @(0.25,0.5,0.75)){
  $point=[HomeQaNative+Point]::new(($box.Left+[int]($box.Width*$fx)),($box.Top+[int]($box.Height*$fy)))
  $hit=[HomeQaNative]::WindowFromPoint($point)
  if([HomeQaNative]::Pid($hit)-ne $pidOwner-or ($requireExactHwnd-and $hit-ne $window)){throw 'Actual capture obscured by another window'}
 }}
 if($name -eq 'Dashboard-Narrow'){
  # Verify edges inside the DWM frame as well, not just the central grid.
  foreach($edge in @(8,-8)){
   $px=if($edge-gt 0){$box.Left+$edge}else{$box.Right+$edge}
   $py=$box.Top+[int]($box.Height*.5)
   if([HomeQaNative]::Pid([HomeQaNative]::WindowFromPoint([HomeQaNative+Point]::new($px,$py)))-ne $pidOwner){throw 'Foreign visible side edge'}
  }
  foreach($edge in @(8,-8)){
   $px=$box.Left+[int]($box.Width*.5);$py=if($edge-gt 0){$box.Top+$edge}else{$box.Bottom+$edge}
   if([HomeQaNative]::Pid([HomeQaNative]::WindowFromPoint([HomeQaNative+Point]::new($px,$py)))-ne $pidOwner){throw 'Foreign visible horizontal edge'}
  }
 }
 $bmp=[Drawing.Bitmap]::new($box.Width,$box.Height);$gfx=[Drawing.Graphics]::FromImage($bmp)
 try{
  $gfx.CopyFromScreen($box.Left,$box.Top,0,0,$bmp.Size)
  $pixels=[Collections.Generic.HashSet[int]]::new()
  for($x=8;$x-lt $bmp.Width;$x+=9){for($y=8;$y-lt $bmp.Height;$y+=9){[void]$pixels.Add($bmp.GetPixel($x,$y).ToArgb())}}
  if($pixels.Count-lt 12){throw 'Empty/flat screenshot not accepted'}
  $file=Join-Path $output "$name-$Language.png"
  $bmp.Save($file,[Drawing.Imaging.ImageFormat]::Png)
 }finally{$gfx.Dispose();$bmp.Dispose()}
 Write-Host "CAPTURE $name-$Language.png actual candidate pixels"
}
function Bounds([string]$id,[string]$control='Button'){
 (Get-One $id $true $control).Current.BoundingRectangle
}
function Route([string]$name){
 $nav=Get-One "Ouzen.Nav.$name" $true 'Button'
 if($nav.Current.ItemStatus-ne (L 'Current page' 'الصفحة الحالية')){throw "Wrong actual selected route $name"}
}
try{
 New-Item -ItemType Directory -Path $profile|Out-Null
 # Do not set a fake wallpaper or any demonstration widgets/data.
 $seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$false;hideIcons=$false;organizerStartup=$false;automatic=$false;githubUpdates=$false;walls=@{};widgets=@();docks=@();groups=@();rules=@()}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Open-Program
 $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh();[HomeQaNative]::Focus($u.MainWindowHandle)
 Start-Sleep -Milliseconds 1100
 Route 'home'
 $preview=Get-One 'Ouzen.Home.PreviewLabel' $true 'Text'
 if($preview.Current.Name-ne (L 'No wallpaper selected in Ouzen' 'لم تُحدّد خلفية في أوزن')){throw 'Unexpected default wallpaper preview; fixture seeded none'}
 $previewBounds=$preview.Current.BoundingRectangle
 $widget=Bounds 'Ouzen.Home.AddWidget';$wall=Bounds 'Ouzen.Home.ChangeWallpaper';$org=Bounds 'Ouzen.Home.Organize'
 if(($Language-eq'ar'-and$previewBounds.Left-le$widget.Left)-or($Language-eq'en'-and$previewBounds.Left-ge$widget.Left)-or
    $wall.Top-ge$widget.Top-or$widget.Top-ge$org.Top){throw 'Expected mirrored actual desktop preview and wallpaper/widgets/organize quick actions'}
 $customize=Get-One 'Ouzen.Home.Customize' $true 'Button'
 if(!$customize.Current.IsEnabled){throw 'Actual desktop preview customization unavailable'}
 Capture-Owned 'Dashboard-Wide' $u.MainWindowHandle ([uint32]$u.Id)
 Write-Host 'PASS actual wide Minimal dashboard ordering and honest empty preview'
 foreach($key in @('Wallpaper','Widgets','Dock')){
  $action=Get-One ("Ouzen.Home.Status."+$key+".Open") $true 'Button'
  if(!$action.Current.IsEnabled){throw "Actual workspace status action unavailable: $key"}
 }
 foreach($state in @((L 'Not selected in Ouzen' 'لم تُحدّد في أوزن'),(L 'None active' 'لا توجد مفعّلة'),(L 'Not active' 'غير مفعّل'))){
  Get-One $state $false 'Text'|Out-Null
 }
 Write-Host 'PASS genuine empty configuration status and all three enabled actions'
 $cpu=Get-One 'Ouzen.Home.CpuReading' $true 'Text'
 Wait-For {
  try{(Get-One 'Ouzen.Home.CpuReading' $true 'Text').Current.Name -match '^(100|[0-9]{1,2})%$'}catch{$false}
 } 'No valid actual CPU reading reached dashboard' 30
 $ram=Get-One 'Ouzen.Home.RamReading' $true 'Text';$disk=Get-One 'Ouzen.Home.DiskReading' $true 'Text'
 if($ram.Current.Name -notmatch '^[\d.,\s]+ / [\d.,\s]+ GiB$' -or $disk.Current.Name -notmatch '^[\d.,\s]+ / [\d.,\s]+ GiB$'){throw 'Actual RAM/storage capacity unavailable or invalid'}
 $cpuBox=Bounds 'Ouzen.Home.CPU';$ramBox=Bounds 'Ouzen.Home.RAM';$diskBox=Bounds 'Ouzen.Home.Storage';$themeBox=Bounds 'Ouzen.Home.Theme'
 if($Language-eq 'ar'){
  if(!($cpuBox.Left-gt $ramBox.Left-and $ramBox.Left-gt $diskBox.Left-and $diskBox.Left-gt $themeBox.Left)){throw 'Actual resource tile direction not RTL'}
 }else{
  if(!($cpuBox.Left-lt $ramBox.Left-and $ramBox.Left-lt $diskBox.Left-and $diskBox.Left-lt $themeBox.Left)){throw 'Actual resource tile direction not LTR'}
 }
 Write-Host 'PASS actual Windows CPU, RAM, storage and theme card arrangement'
 Invoke-Button 'Ouzen.Home.AddWidget' $true
 Get-One 'Ouzen.Widgets.Studio' $true 'Button'|Out-Null
 Invoke-Button 'Ouzen.Nav.home' $true
 Invoke-Button 'Ouzen.Home.ChangeWallpaper' $true
 Route 'walls'
 Invoke-Button 'Ouzen.Nav.home' $true
 Invoke-Button 'Ouzen.Home.Organize' $true
 Route 'groups'
 Invoke-Button 'Ouzen.Nav.home' $true
 Invoke-Button 'Ouzen.Home.CPU' $true
 # Monitor can be under More; the dashboard button itself is the actual route entry.
 # Independent actual process readouts must become available after two samples.
 foreach($key in @('ouzenCore','ouzenUi')){
  Wait-For {try{
   $e=Get-One ("Ouzen.Performance."+$key) $true 'Text'
   $e.Current.Name -match '^\d{1,3}([.,٫]\d+)?%\s*·\s*\d+\s*MB$'
  }catch{$false}} "No actual process CPU/RAM reading: $key" 35
 }
 $mode=Get-One 'Ouzen.Performance.adaptiveMode' $true 'Text'
 if($mode.Current.Name-cne(L 'Normal selected mode' 'الوضع المختار المعتاد')){throw 'Adaptive performance unexpectedly activated with settings off'}
 Write-Host 'PASS actual Ouzen core and interface process CPU/RAM readings and opted-out mode'
 Get-One (L 'Hardware and activity' 'العتاد والنشاط') $false 'Text'|Out-Null
 Invoke-Button 'Ouzen.Nav.home' $true
 Write-Host 'PASS real dashboard quick actions reach widgets, wallpapers, organizer and monitor'
 $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh();[HomeQaNative]::Narrow($u.MainWindowHandle,[uint32]$u.Id)
 Start-Sleep -Milliseconds 1400
 $narrowPreview=Bounds 'Ouzen.Home.PreviewLabel' 'Text'
 $narrowAction=Bounds 'Ouzen.Home.AddWidget'
 if($narrowAction.Top-le $narrowPreview.Top){throw 'Expected responsive stacked preview and actions on narrow window'}
 Capture-Owned 'Dashboard-Narrow' $u.MainWindowHandle ([uint32]$u.Id)
 Write-Host 'PASS real narrow dashboard stacks the preview and actions'
 Write-Host "PASS DashboardWindowsCheck $Language"
}finally{
 try{Exit-Owned}
 finally{
  if(!(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue)-and(Test-Path $settings)){
    $saved=Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json
    if($saved.lang-eq $Language-and @($saved.widgets).Count-eq 0-and @($saved.groups).Count-eq 0-and @($saved.docks).Count-eq 0){
      Remove-Item -LiteralPath $profile -Recurse -Force
    }
  }
  [void][HomeQaNative]::SetThreadDpiAwarenessContext($oldDpi)
 }
}
