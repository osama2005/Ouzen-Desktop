# Actual uninstrumented advanced widget UI and immediate native placement verification.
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
public static class AdvancedWidgetQaNative {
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
 public static void DragOwned(uint pid,int x,int y,int dx,int dy){
  if(pid==0||Pid(WindowFromPoint(new Point(x,y)))!=pid||Pid(WindowFromPoint(new Point(dx,dy)))!=pid||!SetCursorPos(x,y))
    throw new InvalidOperationException("Refusing foreign drag endpoints");
  mouse_event(2,0,0,0,UIntPtr.Zero);
  try{
   for(int i=1;i<=15;i++){SetCursorPos(x+(dx-x)*i/15,y+(dy-y)*i/15);System.Threading.Thread.Sleep(65);}
   if(Pid(WindowFromPoint(new Point(dx,dy)))!=pid)throw new InvalidOperationException("Drag target ownership changed");
   System.Threading.Thread.Sleep(200);
  }finally{mouse_event(4,0,0,0,UIntPtr.Zero);}
 }
}
'@
$oldDpi=[AdvancedWidgetQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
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
 foreach($h in [AdvancedWidgetQaNative]::Owned([uint32]$p.Id)){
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

function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable -Depth 40}
function Set-Value([string]$id,[string]$text) {
 $item=Get-One $id $true 'Edit';$pat=$null
 if(!$item.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pat)){throw "No exact ValuePattern $id"}
 $pat.SetValue($text);Start-Sleep -Milliseconds 400
}
function Expand-Section([string]$id) {
 $element=Get-One $id $true
 $pat=$null
 if(!$element.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$pat)){throw "No exact ExpandCollapsePattern $id"}
 if($pat.Current.ExpandCollapseState-ne [System.Windows.Automation.ExpandCollapseState]::Expanded){$pat.Expand();Start-Sleep -Milliseconds 350}
}
function Placement([string]$type){
 $script:placed=$null
 Wait-For {
  $found=@((State).widgets|Where-Object {$_.type-ceq$type})
  if($found.Count-ne 1){return $false}
  $script:placed=$found[0]
  $placed.enabled-and $placed.id-and $placed.width-ge 96-and $placed.height-ge 52
 } "Immediate widget add not saved: $type" 15
 Wait-For {
  $panels=@([AdvancedWidgetQaNative]::Panels([uint32]$core.Id))
  $wanted=@((State).widgets|Where-Object {$_.enabled}).Count
  if($panels.Count-ne $wanted){return $false}
  foreach($h in $panels){
    $r=[AdvancedWidgetQaNative]::Bounds($h);$d=[AdvancedWidgetQaNative]::GetDpiForWindow($h)
    if($d-ge 48-and [Math]::Abs($r.Width-$placed.width*$d/96)-le 2-and [Math]::Abs($r.Height-$placed.height*$d/96)-le 2){return $true}
  }
  return $false
 } "No visible native panel immediately after adding $type" 15
 return $script:placed
}
$legacy=@{type='clock';id='advanced-legacy';name='Legacy fixture';enabled=$false;x=32;y=40;width=310;height=153;items=@();face='studio';night=$false;title=$false}
$core=$null;$ui=$null
try{
 New-Item -ItemType Directory -Path $profile,$output|Out-Null
 $seed=@{schema=1;lang=$Language;profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;closeToTray=$true;theme='Ouzen Lime';appearance='dark';walls=@{};rules=@();groups=@();docks=@();widgets=@($legacy)}
 $seed|ConvertTo-Json -Depth 24|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
 Start-Process (Join-Path $App 'OuzenDesktop.exe') -ArgumentList '--full','widgets'|Out-Null
 Wait-For {$p=Exact-Proc 'Ouzen.Desktop.UI';if($p){$p.Refresh();return $p.MainWindowHandle-ne 0-and $p.Responding};$false} 'Exact UI startup missing' 60
 Wait-For { $p=Exact-Proc 'Ouzen.Desktop.Core';$p-and (Test-Path -LiteralPath (Join-Path $profile 'running.lock')) } 'Exact core startup missing' 45
 $ui=Exact-Proc 'Ouzen.Desktop.UI';$core=Exact-Proc 'Ouzen.Desktop.Core'
 $ui.Refresh();[AdvancedWidgetQaNative]::Focus($ui.MainWindowHandle)
 Invoke-Button 'Ouzen.Nav.widgets' $true
 $added=[Collections.Generic.List[string]]::new()
 foreach($type in @('weeklyweather','appointments','worldcities','powerdetail','launchergroup')){
  if($added.Count){Invoke-Button 'Ouzen.Widgets.Library' $true}
  Invoke-Button ("Ouzen.Widget.Advanced."+$type) $true
  $v=Placement $type
  $added.Add([string]$v.id)
  Write-Host "PASS immediate actual native placement $type"
  if($type-eq 'weeklyweather'){
   if($v.ContainsKey('weeklyLines')-or $v.ContainsKey('weeklyFetched')){throw 'Unexpected forecast without user opt-in'}
   Expand-Section 'Ouzen.Widget.Edit.Content'
   Invoke-Button 'Ouzen.Widget.Weekly.Fetch' $true
   Invoke-Button (L 'Cancel' 'إلغاء')
   if(@((State).widgets|Where-Object {$_.id-eq$v.id})[0].ContainsKey('weeklyLines')){throw 'Canceled weather dialog wrote forecast'}
   Write-Host 'PASS offline unknown and explicit fetch cancel stays empty'
  }elseif($type-eq 'appointments'){
   Expand-Section 'Ouzen.Widget.Edit.Content'
   $future=[DateTime]::Now.AddDays(2).ToString('yyyy-MM-dd HH:mm',[Globalization.CultureInfo]::InvariantCulture)+' | '+(L 'Fixture appointment' 'موعد تجريبي')
   Set-Value 'Ouzen.Widget.Appointments.Items' $future
   Invoke-Button 'Ouzen.Widgets.ApplyInstance' $true
   Wait-For {@((State).widgets|Where-Object {$_.id-eq$v.id})[0].appointments-ceq$future} 'Local appointment not saved to same instance'
   Write-Host 'PASS local appointment actual editor persistence'
  }elseif($type-eq 'worldcities'){
   Expand-Section 'Ouzen.Widget.Edit.Content'
   Invoke-Button 'Ouzen.Widget.Cities.Configure' $true
   Get-One 'Ouzen.Widget.Cities.Zone' $true 'ComboBox'|Out-Null
   Invoke-Button 'Ouzen.Widget.Cities.Add' $true
   Invoke-Button (L 'Apply' 'تطبيق')
   Wait-For {@((State).widgets|Where-Object {$_.id-eq$v.id})[0].cityZones.Length-gt 0} 'Selected Windows zone not saved'
   Write-Host 'PASS actual installed Windows time zone selection'
  }elseif($type-eq 'powerdetail'){
   Expand-Section 'Ouzen.Widget.Edit.Advanced'
   $mode=Get-One 'Ouzen.Widget.Adaptive.Mode' $true 'ComboBox';$pat=$null
   if(!$mode.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$pat)){throw 'Missing adaptive mode picker'}
   $pat.Expand()
   $choice=Get-One (L 'Local time' 'حسب الساعة المحلية') $false 'ListItem';$selection=$null
   if(!$choice.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$selection)){throw 'Missing actual mode selection'}
   $selection.Select();Start-Sleep -Milliseconds 300
   Invoke-Button 'Ouzen.Widgets.ApplyInstance' $true
   Wait-For {@((State).widgets|Where-Object {$_.id-eq$v.id})[0].adaptiveWidget-ceq'time'} 'Adaptive widget setting not saved'
   Write-Host 'PASS per-widget adaptive appearance opt-in'
  }elseif($type-eq 'launchergroup'){
   Expand-Section 'Ouzen.Widget.Edit.Content'
   Get-One 'Ouzen.Widget.Launchers.Choose' $true 'Button'|Out-Null
   Get-One 'Ouzen.Widget.Pack.Export' $true 'Button'|Out-Null
   Get-One 'Ouzen.Widget.Pack.Import' $true 'Button'|Out-Null
   Write-Host 'PASS actual grouped launch and local pack user entry controls'
  }
 }
 $old=@((State).widgets|Where-Object {$_.id-ceq'advanced-legacy'})
 if($old.Count-ne 1-or $old[0].enabled-or $old[0].width-ne 310-or $old[0].name-cne'Legacy fixture'){throw 'Legacy fixture overwritten'}
 if(@((State).widgets).Count-ne 6){throw 'Widget add replaced or duplicated instances'}
 # Actual existing Studio dialog and drag/drop UI entry; physical gesture is
 # deliberately only sent when both handles belong to this exact UI window.
 Invoke-Button 'Ouzen.Widgets.Library' $true
 Invoke-Button 'Ouzen.Widgets.Studio' $true
 # Verify actual initial UI draft and unchanged persisted state. The visible
 # draft-order label is the genuine editor state, not fixture instrumentation.
 $prior=@((State).widgets|Where-Object {$_.type-eq'composition'}).Count
 Wait-For {@(Find-Owned 'Ouzen.Studio.DraftOrder' $true 'Text'|Where-Object {$_.Current.ItemStatus-ceq'clock,battery'}).Count-eq 1} 'Actual initial Studio draft order missing' 10
 $drag=Get-One 'Ouzen.Studio.DragHandle.clock' $true 'Button'
 $drop=Get-One 'Ouzen.Studio.DragHandle.battery' $true 'Button'
 # Reveal both adjacent rows and then reacquire their actual current peers.
 # Do not send a drag unless both are visible at the same time.
 $script:actualHandles=$null
 Wait-For {
    $from=@(Find-Owned 'Ouzen.Studio.DragHandle.clock' $true 'Button'|Where-Object {!$_.Current.IsOffscreen})
    $to=@(Find-Owned 'Ouzen.Studio.DragHandle.battery' $true 'Button'|Where-Object {!$_.Current.IsOffscreen})
    if($from.Count-ne 1-or $to.Count-ne 1){if($from.Count-eq 0){$null=Reveal-Owned $drag}elseif($to.Count-eq 0){$null=Reveal-Owned $drop};return $false}
    $script:actualHandles=@($from[0],$to[0]);return $true
 } 'Both real Studio handles are not simultaneously visible' 10
 $a=$actualHandles[0].Current.BoundingRectangle;$b=$actualHandles[1].Current.BoundingRectangle
 if($a.IsEmpty-or $b.IsEmpty){throw 'Actual drag UI bounds empty'}
 Write-Host ('Actual Studio drag handle rectangles: '+$a+' -> '+$b)
 [AdvancedWidgetQaNative]::DragOwned([uint32]$ui.Id,[int]($a.Left+$a.Width/2),[int]($a.Top+$a.Height/2),[int]($b.Left+$b.Width/2),[int]($b.Top+$b.Height/2))
 Wait-For {@(Find-Owned 'Ouzen.Studio.DraftOrder' $true 'Text'|Where-Object {$_.Current.ItemStatus-ceq'battery,clock'}).Count-eq 1} 'Physical Studio drag did not change actual unsaved draft order' 10
 if(@((State).widgets|Where-Object {$_.type-eq'composition'}).Count-ne $prior){throw 'Studio drag persisted before Save'}
 Write-Host 'PASS physical owned-pointer drag changed actual draft order; no premature persistence'
 Invoke-Button (L 'Save widget' 'حفظ الويدجت')
 Wait-For {@((State).widgets|Where-Object {$_.type-eq'composition'-and $_.studioParts-ceq'battery,clock'}).Count-eq 1} 'Actual Studio drag/drop order not saved' 15
 Write-Host 'PASS real Studio drag/drop and same dialog save'
 $summary=@{schema=1;language=$Language;widgets=$added;legacyPreserved=$true;offlineWeatherCancel=$true;localAppointments=$true;windowsZoneSelection=$true;adaptiveOptIn=$true;studioDrag=$true;note='Pack and grouped launcher entry controls verified; pure fixtures validate schema and hit mapping. Network forecast and file-picker/Open execution not exercised.'}
 $summary|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $output 'advanced-widget-evidence.json') -Encoding utf8NoBOM
}finally{
 if($core-and !$core.HasExited){try{[AdvancedWidgetQaNative]::CloseOwnedEngine([uint32]$core.Id);$null=$core.WaitForExit(20000)}catch{Write-Warning $_}}
 if($ui-and !$ui.HasExited){try{$null=$ui.CloseMainWindow();$null=$ui.WaitForExit(8000)}catch{}}
 $null=[AdvancedWidgetQaNative]::SetThreadDpiAwarenessContext($oldDpi)
}
