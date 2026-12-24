# Real uninstrumented Widget Studio UI on a fresh disposable GitHub-hosted Windows account.
# Run pwsh -STA -File StudioWindowsCheck.ps1 ...; workflow verifies whole portable ZIP first.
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
public static class StudioQaNative {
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
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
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
$oldDpi=[StudioQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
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
 foreach($h in [StudioQaNative]::Owned([uint32]$p.Id)){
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
 try{$script:qap.Invoke()}catch{throw "Actual Invoke failed for ${name}: $($_.Exception.Message)"};Start-Sleep -Milliseconds 350
}
function Exists([string]$name,[bool]$id=$false,[string]$type=''){return @(Find-Owned $name $id $type).Count -gt 0}
function Find-ExistingEditorButton([string]$label){
 # Gallery action is a glyph+text Button without AutomationId. Exact label
 # search must also consider composed accessible names and child Text peers.
 $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){return}
 $buttonKind=[System.Windows.Automation.ControlType]::Button
 $buttonCondition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,$buttonKind)
 $textCondition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$label)
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $seen=[Collections.Generic.HashSet[string]]::new()
 foreach($h in [StudioQaNative]::Owned([uint32]$p.Id)){
  try{
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   foreach($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$buttonCondition)){
    if($b.Current.ProcessId -ne $p.Id){continue}
    $named=$b.Current.Name -clike ('*'+$label+'*')
    if(!$named){$named=$null -ne $b.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$textCondition)}
    if($named -and $seen.Add(($b.GetRuntimeId() -join ':'))){$b}
   }
   foreach($text in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$textCondition)){
    $b=$text
    for($i=0;$b -and $i -lt 12;$i++){
     if($b.Current.ProcessId -ne $p.Id){break}
     if($b.Current.ControlType -eq $buttonKind){
      if($seen.Add(($b.GetRuntimeId() -join ':'))){$b};break
     }
     $b=$walker.GetParent($b)
    }
   }
  }catch{}
 }
}
function Open-RestartRoute([string]$sourceId,[string]$destinationId,[string]$destinationType){
 # Only idempotent route transitions qualify; never retry save/edit/cancel.
 if(Exists $destinationId $true $destinationType){return}
 try{Invoke-Button $sourceId $true}
 catch{
  Write-Warning "Restart route UIA Invoke failed for ${sourceId}: $($_.Exception.Message)"
  # Invoke may have dispatched despite the error. Observe the destination first.
  Start-Sleep -Milliseconds 850
  if(!(Exists $destinationId $true $destinationType)){
   $u=Exact-Proc 'Ouzen.Desktop.UI';if(!$u){throw 'Exact restarted UI vanished'}
   $u.Refresh();[StudioQaNative]::Focus($u.MainWindowHandle)
   $e=Get-One $sourceId $true 'Button'
   if($e.Current.ProcessId-ne $u.Id -or !$e.Current.IsEnabled -or $e.Current.IsOffscreen){throw 'Restart route button not usable'}
   $point=[System.Windows.Point]::new()
   if(!$e.TryGetClickablePoint([ref]$point)){throw 'Restart route has no real clickable point'}
   $hit=[System.Windows.Automation.AutomationElement]::FromPoint($point)
   $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
   $match=$false
   for($i=0;$hit -and $i-lt 12;$i++){
    if($hit.Current.ProcessId-ne $u.Id){break}
    if(($hit.GetRuntimeId() -join ':') -ceq ($e.GetRuntimeId() -join ':')){$match=$true;break}
    $hit=$walker.GetParent($hit)
   }
   if(!$match){throw 'Clickable point does not resolve to exact restart route button'}
   [StudioQaNative]::ClickOwned([uint32]$u.Id,[int]$point.X,[int]$point.Y)
   Write-Host "Actual owned physical fallback for restart route $sourceId"
  }
 }
 Wait-For {Exists $destinationId $true $destinationType} "Actual restart route $sourceId did not open $destinationId"
}
function Open-PersistedEditor {
 $u=Exact-Proc 'Ouzen.Desktop.UI';if(!$u){throw 'Restarted UI absent'}
 $u.Refresh();[StudioQaNative]::Focus($u.MainWindowHandle)
 if(!(Exists 'Ouzen.Widgets.ActivePanel' $true 'ComboBox')){
  if(!(Exists 'Ouzen.Widgets.Installed' $true 'Button')){Open-RestartRoute 'Ouzen.Nav.widgets' 'Ouzen.Widgets.Installed' 'Button'}
  Open-RestartRoute 'Ouzen.Widgets.Installed' 'Ouzen.Widgets.ActivePanel' 'ComboBox'
 }
 Get-One 'Ouzen.Widgets.ActivePanel' $true 'ComboBox'|Out-Null
 Write-Host 'PASS actual persisted editor route opened'
}
function Set-Name([string]$text){
 $e=Get-One 'Ouzen.Studio.Name' $true 'Edit';$p=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$p)){throw 'No owned widget name ValuePattern'}
 $p.SetValue($text)
}
function Read-Name {
 $e=Get-One 'Ouzen.Studio.Name' $true 'Edit';$p=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$p)){throw 'No owned widget name ValuePattern'}
 return [string]$p.Current.Value
}
function Toggle-Part([string]$part,[bool]$enabled){
 $key="Ouzen.Studio.Part.$part"
 $e=Get-One $key $true 'CheckBox';$p=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$p)){throw "No owned component TogglePattern $part"}
 $wanted=if($enabled){[System.Windows.Automation.ToggleState]::On}else{[System.Windows.Automation.ToggleState]::Off}
 if($p.Current.ToggleState -ne $wanted){$p.Toggle()}
 # The view reorders itself after selection; reacquire the new checkbox.
 Wait-For {
  try{
   $next=Get-One $key $true 'CheckBox';$nextPattern=$null
   return $next.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$nextPattern)-and $nextPattern.Current.ToggleState -eq $wanted
  }catch{return $false}
 } "Component selection not confirmed: $part"
}
function Assert-Part([string]$part,[bool]$enabled){
 $key="Ouzen.Studio.Part.$part"
 $e=Get-One $key $true 'CheckBox';$p=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$p)){throw "No owned component TogglePattern $part"}
 $wanted=if($enabled){[System.Windows.Automation.ToggleState]::On}else{[System.Windows.Automation.ToggleState]::Off}
 if($p.Current.ToggleState -ne $wanted){throw "Restart editor lost actual component state: $part"}
}
function Select-PersistedWidget([string]$name){
 # An exact unique owned selector and real named ListItem, never a coordinate or
 # synthesized state update. UIA sometimes normalizes whitespace around the dot.
 $combo=Get-One 'Ouzen.Widgets.ActivePanel' $true 'ComboBox'
 $expand=$null
 if(!$combo.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$expand)){throw 'No widget selector expand pattern'}
 $expand.Expand()
 $pattern='^\s*2\s*·\s*'+[regex]::Escape($name)+'\s*$'
 $script:selectedStudioItem=$null
 Wait-For {
  $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){return $false}
  $want=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::ListItem)
  $seen=[Collections.Generic.HashSet[string]]::new()
  $items=@(foreach($h in [StudioQaNative]::Owned([uint32]$p.Id)){
   try{
    $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
    foreach($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$want)){
     if($e.Current.ProcessId -eq $p.Id -and !$e.Current.IsOffscreen -and $e.Current.Name -match $pattern -and $seen.Add(($e.GetRuntimeId() -join ':'))){$e}
    }
   }catch{}
  })
  if($items.Count -gt 1){throw 'Ambiguous actual matching widget list items'}
  if($items.Count -eq 1){$script:selectedStudioItem=$items[0];return $true}
  return $false
 } 'Actual persisted composition option unavailable'
 $selection=$null
 if(!$script:selectedStudioItem.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$selection)){throw 'No matching selection item'}
 $selection.Select();Start-Sleep -Milliseconds 500
}
function State{
 return Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable
}
function Composition {
 $all=@((State).widgets|Where-Object {$_.type -ceq 'composition'})
 if($all.Count-ne 1){throw "Expected one saved composition, found $($all.Count)"}
 return $all[0]
}
function Open-Studio([bool]$editing=$false){
 $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){throw 'Actual UI process absent'}
 $p.Refresh();[StudioQaNative]::Focus($p.MainWindowHandle)
 if(!$editing){Invoke-Button 'Ouzen.Nav.widgets' $true;Invoke-Button 'Ouzen.Widgets.Studio' $true}
 else{Invoke-Button 'Ouzen.Widgets.EditStudio' $true}
 Get-One 'Ouzen.Studio.Name' $true 'Edit'|Out-Null
}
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
 [StudioQaNative]::CloseOwnedEngine([uint32]$core.Id)
 Wait-For {$core.HasExited -and (!$u -or $u.HasExited) -and !(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))} 'Candidate did not shut down normally' 35
}
function Capture-Owned([string]$name,[IntPtr]$window,[uint32]$pidOwner,[bool]$requireExactHwnd=$false){
 $box=[StudioQaNative]::Bounds($window)
 if($box.Width-lt 96-or $box.Height-lt 52-or $box.Width-gt 4096-or $box.Height-gt 4096){throw 'Invalid owned capture bounds'}
 foreach($fx in @(0.25,0.5,0.75)){foreach($fy in @(0.25,0.5,0.75)){
  $point=[StudioQaNative+Point]::new(($box.Left+[int]($box.Width*$fx)),($box.Top+[int]($box.Height*$fy)))
  $hit=[StudioQaNative]::WindowFromPoint($point)
  if([StudioQaNative]::Pid($hit)-ne $pidOwner-or ($requireExactHwnd-and $hit-ne $window)){throw 'Actual capture obscured by another window'}
 }}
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
function Native-Instance([bool]$capture){
 $core=Exact-Proc 'Ouzen.Desktop.Core'
 if(!$core){throw 'Actual engine absent'}
 $expected=Composition
 Wait-For {
  $matches=@([StudioQaNative]::Panels([uint32]$core.Id));if($matches.Count-ne 1){return $false}
  $rect=[StudioQaNative]::Bounds($matches[0]);$d=[StudioQaNative]::GetDpiForWindow($matches[0])
  if($d-lt 48){return $false}
  return [Math]::Abs($rect.Width-$expected.width*$d/96)-le 2-and [Math]::Abs($rect.Height-$expected.height*$d/96)-le 2
 } 'Actual composition native panel missing or bounds mismatch'
 $panel=([StudioQaNative]::Panels([uint32]$core.Id))[0]
 Write-Host "PASS exact native composition panel exists at persisted size"
 if($capture){
  $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh()
  [void][StudioQaNative]::ShowWindow($u.MainWindowHandle,6);Start-Sleep -Milliseconds 800
  try{Capture-Owned 'Studio-Native' $panel ([uint32]$core.Id) $true}
  catch{Write-Warning "Native pixel capture unavailable: $($_.Exception.Message). HWND and persistence verified separately."}
  finally{[StudioQaNative]::Focus($u.MainWindowHandle);Start-Sleep -Milliseconds 300}
 }
}
$legacy=@{type='clock';id='ouzen19-legacy-fixture';name='Synthetic legacy fixture';enabled=$false;x=32;y=40;width=310;height=153;items=@();face='studio';night=$false;title=$false}
$identity=$null
try{
 New-Item -ItemType Directory -Path $profile|Out-Null
 $seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$false;hideIcons=$false;organizerStartup=$false;automatic=$false;githubUpdates=$false;walls=@{};widgets=@($legacy);docks=@();groups=@();rules=@()}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Open-Program;Open-Studio
 Get-One (L 'Live preview' 'معاينة مباشرة') $false 'Text'|Out-Null
 Toggle-Part 'weather' $true;Toggle-Part 'media' $true
 Set-Name (L 'Verified studio composition' 'ويدجت التركيب المختبر')
 Get-One (L 'No saved reading' 'لا توجد قراءة محفوظة') $false 'Text'|Out-Null
 $clock=Get-One 'Ouzen.Studio.Value.clock' $true 'Text'
 if($clock.Current.Name-notmatch '^\d{2}:\d{2}$'){throw 'Actual clock preview not a local time'}
 $battery=Get-One 'Ouzen.Studio.Value.battery' $true 'Text'
 if($battery.Current.Name-notmatch '^(—|\d{1,3}%)$'){throw 'Actual battery preview absent or invalid'}
 $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh()
 Capture-Owned 'Studio-Create' $u.MainWindowHandle ([uint32]$u.Id)
 Invoke-Button (L 'Save widget' 'حفظ الويدجت')
 Wait-For {try{(Composition).studioParts-ceq 'clock,battery,weather,media'}catch{$false}} 'Studio selection/order not saved'
 $first=Composition;$identity=$first.id
 if($first.studioLayout -ne 'grid' -or $first.studioWeather -ne '' -or $first.width -ne 340 -or @((State).widgets|Where-Object {$_.id -eq $legacy.id -and !$_.enabled}).Count -ne 1){throw 'Stored grid, honest no-data, size, or legacy retention mismatch'}
 Native-Instance $true
 Open-Studio $true
 Toggle-Part 'battery' $false
 Invoke-Button (L 'Cancel' 'إلغاء')
 if((Composition).studioParts-ne $first.studioParts){throw 'Cancel persisted a composition change'}
 Native-Instance $false
 Open-Studio $true
 Toggle-Part 'battery' $false
 Invoke-Button 'Ouzen.Studio.Up.media' $true
 Set-Name (L 'Edited studio composition' 'الويدجت بعد التعديل')
 Invoke-Button (L 'Save widget' 'حفظ الويدجت')
 Wait-For {try{(Composition).studioParts-ceq 'clock,media,weather'}catch{$false}} 'Studio reordered composition not saved'
 $changed=Composition
 foreach($k in @('id','width','height','x','y','opacity','face','font','night')){if($changed[$k]-cne $first[$k]){throw "Unrelated widget property changed: $k"}}
 if($changed.name-ne (L 'Edited studio composition' 'الويدجت بعد التعديل')){throw 'Edited name not saved'}
 Native-Instance $false
 Write-Host 'PASS real create, cancel, edit/reorder, same widget identity and placement'
 Exit-Owned;Open-Program
 Native-Instance $false
 $again=Composition
 if($again.id-ne $identity-or $again.name-ne $changed.name-or $again.studioParts-ne 'clock,media,weather'-or $again.studioLayout-ne 'grid'){throw 'Composition failed cold restart'}
 try{Open-PersistedEditor}
 catch{
  $u=Exact-Proc 'Ouzen.Desktop.UI'
  if($u){$u.Refresh();try{Capture-Owned 'Studio-Restart-Route-Diagnostic' $u.MainWindowHandle ([uint32]$u.Id)}catch{}}
  throw
 }
 # The disabled fixture clock is first in the editor by design. Select the
 # persisted composition through the normal desktop preview card/selector.
 # Capture the actual installed list in the exact candidate-owned window.
 $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh()
 try{Capture-Owned 'Studio-Widgets-Installed' $u.MainWindowHandle ([uint32]$u.Id)}
 catch{
  if($_.Exception.Message -notmatch 'Actual capture obscured by another window'){throw}
  Write-Warning "Installed-list screenshot obscured; functional checks continue."
 }
 # Exercise the actual dedicated section, including a hidden widget already in the profile.
 $search=Get-One 'Ouzen.Widgets.InstalledSearch' $true 'Edit';$searchVal=$null
 if(!$search.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$searchVal)){throw 'Installed widget search unavailable'}
 $searchVal.SetValue('Synthetic legacy fixture')
 Wait-For {Exists ("Ouzen.Widgets.Instance."+$legacy.id) $true 'Button'} 'Hidden widget absent in installed search'
 if(Exists ("Ouzen.Widgets.Instance."+$changed.id) $true 'Button'){throw 'Installed search did not filter other instance'}
 Invoke-Button ("Ouzen.Widgets.Instance."+$legacy.id) $true
 $beforeEdit=State
 $name=Get-One 'Ouzen.Widgets.InstanceName' $true 'Edit';$nameVal=$null
 if(!$name.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$nameVal)){throw 'Actual instance name not editable'}
 $editedTitle=L 'My edited clock' 'ساعتي المعدلة'
 $nameVal.SetValue($editedTitle)
 $design=Get-One 'Ouzen.Widgets.InstanceDesign' $true 'ComboBox';$designExpand=$null
 if(!$design.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$designExpand)){throw 'Actual face selector cannot expand'}
 $designExpand.Expand()
 $designItem=Get-One (L 'Dots' 'منقّط') $false 'ListItem';$designSelection=$null
 if(!$designItem.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$designSelection)){throw 'Actual face option cannot select'}
 $designSelection.Select()
 Wait-For {try{(Get-One 'Ouzen.Widgets.InstancePreviewName' $true 'Text').Current.Name -eq $editedTitle}catch{$false}} 'Draft preview did not update'
 $untouched=@((State).widgets|Where-Object {$_.id-eq $legacy.id})[0]
 if($untouched.name-ne $legacy.name-or $untouched.face-ne $legacy.face){throw 'Draft was persisted before Apply'}
 # Capture the real draft preview prior to saving; the core profile still
 # contains the old name and face as asserted above.
 $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh()
 try{Capture-Owned 'Studio-Widget-Instance-Editor' $u.MainWindowHandle ([uint32]$u.Id)}
 catch{
  if($_.Exception.Message -notmatch 'Actual capture obscured by another window'){throw}
  Write-Warning "Instance-editor screenshot obscured; functional checks continue."
 }
 Invoke-Button 'Ouzen.Widgets.ApplyInstance' $true
 Wait-For {
  $current=@((State).widgets|Where-Object {$_.id-eq $legacy.id})
  $current.Count-eq 1-and $current[0].name-eq $editedTitle-and $current[0].face-eq 'dots'
 } 'Existing hidden widget edit not saved'
 $edited=@((State).widgets|Where-Object {$_.id-eq $legacy.id})[0]
 if($edited.enabled -or $edited.x-ne $legacy.x -or $edited.width-ne $legacy.width -or @((State).widgets).Count-ne @($beforeEdit.widgets).Count){throw 'Existing widget identity, placement, hidden status, or count changed'}
 if((Composition).studioParts-ne $changed.studioParts-or (Composition).id-ne $changed.id-or (Composition).name-ne $changed.name){throw 'Other widget was altered'}
 $search=Get-One 'Ouzen.Widgets.InstalledSearch' $true 'Edit';$searchVal=$null
 if(!$search.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$searchVal)){throw 'Installed search lost after edit'}
 $searchVal.SetValue('')
 Write-Host 'PASS installed-widget search, live draft indication, face edit, exact saved identity and no duplication'
 Select-PersistedWidget $changed.name
 Open-Studio $true
 if((Read-Name)-ne $changed.name){throw 'Restart editor lost saved name'}
 Assert-Part 'clock' $true;Assert-Part 'media' $true;Assert-Part 'weather' $true;Assert-Part 'battery' $false
 $u=Exact-Proc 'Ouzen.Desktop.UI';$u.Refresh()
 Capture-Owned 'Studio-Restart' $u.MainWindowHandle ([uint32]$u.Id)
 Invoke-Button (L 'Cancel' 'إلغاء')
 Write-Host 'PASS native composition and editor persist through cold restart'
 Write-Host "PASS StudioWindowsCheck $Language"
}finally{
 try{Exit-Owned}
 finally{
  if(!(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue)-and(Test-Path $settings)){
   $check=State
   if(@($check.widgets|Where-Object {$_.id-eq $legacy.id}).Count-eq 1){Remove-Item -LiteralPath $profile -Recurse -Force}
  }
  [void][StudioQaNative]::SetThreadDpiAwarenessContext($oldDpi)
 }
}
