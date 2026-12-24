# Real uninstrumented QuickTools UI on a fresh disposable GitHub-hosted Windows account.
# Run pwsh -STA -File QuickToolsWindowsCheck.ps1 ...; workflow verifies whole portable ZIP first.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUiSha,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
      [Parameter(Mandatory)][string]$Source,
      [Parameter(Mandatory)][string]$Output,
      [ValidateSet('en','ar')][string]$Language='en')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Run this UI fixture from STA PowerShell (pwsh -STA)'}
$app=[IO.Path]::GetFullPath($App);$source=[IO.Path]::GetFullPath($Source);$output=[IO.Path]::GetFullPath($Output)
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
$proj=Join-Path $source 'Ouzen.Desktop.Tests/QuickToolsFixtures/QuickToolsFixtures.csproj'
$motion=Join-Path $source 'Ouzen.Desktop.UI/PageMotion.cs'
if(!(Select-String -LiteralPath $motion -Pattern 'QuickFocusQuiet' -Quiet)){throw 'Local focus quiet navigation guard absent from reviewed source'}
dotnet run --project $proj -c Release
if($LASTEXITCODE){throw 'QuickTools pure fixture failed'}
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms,System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class QuickQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc call,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetCursorPos(int x,int y);
 public static void ParkPointerOwned(uint pid,int x,int y){
  if(pid==0||Pid(WindowFromPoint(new Point(x,y)))!=pid||!SetCursorPos(x,y)||
      Pid(WindowFromPoint(new Point(x,y)))!=pid)
   throw new InvalidOperationException("Refusing pointer move outside exact owned panel title");
 }
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int count);
 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 public static void CloseOwnedEngine(uint pid){
  var matches=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid){var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);if(name.ToString()=="Ouzen.Desktop.Engine")matches.Add(h);}return true;},IntPtr.Zero);
  if(matches.Count!=1||!PostMessage(matches[0],0x0010,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("Exact owned engine normal close unavailable");
 }
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static IntPtr[] Owned(uint pid){var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);return list.ToArray();}
 public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
$oldDpi=[QuickQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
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
 foreach($h in [QuickQaNative]::Owned([uint32]$p.Id)){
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
  if($parent.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$scroll) -and $scroll.Current.VerticallyScrollable){
   foreach($percent in @(0,20,40,60,80,100)){
    $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,[double]$percent);Start-Sleep -Milliseconds 150
    if(!$element.Current.IsOffscreen){return $true}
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
function Owned-Type([string]$control){
 $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){return}
 $type=[System.Windows.Automation.ControlType].GetField($control).GetValue($null)
 $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,$type)
 $found=[Collections.Generic.HashSet[string]]::new()
 foreach($h in [QuickQaNative]::Owned([uint32]$p.Id)){
  try{
    foreach($e in [System.Windows.Automation.AutomationElement]::FromHandle($h).FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
      if($e.Current.ProcessId -eq $p.Id -and $found.Add(($e.GetRuntimeId() -join ':'))){$e}
    }
  }catch{}
 }
}
function Set-Value([string]$name,[string]$text){
 $e=Get-One $name $false 'Edit';$pat=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pat)){throw "No real ValuePattern $name"}
 $pat.SetValue($text)
}
function Read-EditorValue([string]$name){
 $e=Get-One $name $false 'Edit';$pat=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pat)){throw "No actual ValuePattern $name"}
 return [string]$pat.Current.Value
}
function Normalize-UiTask([string]$text){return $text.Replace("`r`n","`n").Replace("`r","`n")}
function Task-LineDiagnostics([string]$label,[string]$text){
 # Synthetic fixtures only: log lengths and character codes so a CR/LF or
 # stale-value discrepancy is observable rather than a generic timeout.
 $codes=($text.ToCharArray()|ForEach-Object {[int]$_})-join','
 Write-Host "$label fixture characters [$codes]"
}
function Assert-TaskUi([string]$expected,[string]$label){
 $element=Get-One $field $false 'Edit';$value=$null;$text=$null;$matched=$false
 if($element.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$value)){
  $v=[string]$value.Current.Value;Task-LineDiagnostics "$label ValuePattern" $v
  if((Normalize-UiTask $v)-ceq$expected){$matched=$true}
 }
 try{
  if($element.TryGetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern,[ref]$text)){
   $t=[string]$text.DocumentRange.GetText(-1);Task-LineDiagnostics "$label TextPattern" $t
   $n=Normalize-UiTask $t
   if($n-ceq$expected-or$n-ceq($expected+"`n")){$matched=$true}
  }
 }catch{Write-Warning "TextPattern document read unavailable: $($_.Exception.Message)"}
 if(!$matched){throw "Actual multiline editor content differs: $label"}
}
function Assert-TaskSaved([string]$expected,[string]$label){
 try{Wait-For { (Read-Widget $taskId).text -ceq $expected } "Exact LF task toggle not saved: $label"}
 catch{Task-LineDiagnostics "$label actual persisted" ([string](Read-Widget $taskId).text);throw}
 Task-LineDiagnostics "$label exact persisted" ([string](Read-Widget $taskId).text)
}
function Set-TaskLine([int]$value){
 $number=Get-One 'Ouzen.QuickTasks.Line' $true
 $range=$null
 if($number.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$range)){
  if($range.Current.Maximum-lt$value){throw 'Task line count does not include second row'}
  $range.SetValue($value)
  if($range.Current.Value-ne$value){throw 'Actual task line selection not applied'}
  return
 }
 $cond=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)
 $choices=@(foreach($item in $number.FindAll([System.Windows.Automation.TreeScope]::Descendants,$cond)){
  $pat=$null
  if($item.Current.ProcessId-eq(Exact-Proc 'Ouzen.Desktop.UI').Id -and $item.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pat) -and !$pat.Current.IsReadOnly){[pscustomobject]@{Element=$item;Pattern=$pat}}
 })
 if($choices.Count-ne 1){throw 'No unique owned task line range or nested number editor'}
 $choice=$choices[0]
 if(!(Reveal-Owned $choice.Element)){throw 'Task line editor is not visible'}
 $choice.Pattern.SetValue([string]$value);$choice.Element.SetFocus()
 if([QuickQaNative]::Pid([QuickQaNative]::GetForegroundWindow())-ne(Exact-Proc 'Ouzen.Desktop.UI').Id){throw 'Cannot commit task line: candidate is not foreground'}
 $focused=[System.Windows.Automation.AutomationElement]::FocusedElement
 if($focused.Current.ProcessId-ne(Exact-Proc 'Ouzen.Desktop.UI').Id -or ($focused.GetRuntimeId()-join ':')-ne($choice.Element.GetRuntimeId()-join ':')){throw 'Cannot commit task line: focus not exact'}
 [Windows.Forms.SendKeys]::SendWait('{ENTER}')
 if($choice.Pattern.Current.Value-cne[string]$value){throw 'Actual task line value not confirmed'}
}
function User-Toggle([string]$name,[bool]$expected){
 $e=Get-One $name $false 'CheckBox';$pat=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pat)){throw "No real TogglePattern $name"}
 $state=if($expected){[System.Windows.Automation.ToggleState]::On}else{[System.Windows.Automation.ToggleState]::Off}
 if($pat.Current.ToggleState -ne $state){$pat.Toggle()}
 if($pat.Current.ToggleState -ne $state){throw "Toggle not confirmed $name"}
}
function Snapshot-Panel([string]$name){
 # Crop only actual panel ancestor in candidate-owned pixels. No desktop/shell
 # screenshot, no arbitrary bounds. Fail explicitly if panel is obstructed/unsupported.
 $title=Get-One (L 'Quick tools' 'أدوات سريعة') $false 'Text'
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker;$ancestor=$title
 $rect=$null;$ownerPid=(Exact-Proc 'Ouzen.Desktop.UI').Id
 for($i=0;$i -lt 12 -and $ancestor;$i++){
  if($ancestor.Current.ProcessId -ne $ownerPid){break}
  if($ancestor.Current.ControlType.ProgrammaticName -eq 'ControlType.Pane' -or $ancestor.Current.ControlType.ProgrammaticName -eq 'ControlType.Custom' -or $ancestor.Current.ControlType.ProgrammaticName -eq 'ControlType.Group'){
   $r=$ancestor.Current.BoundingRectangle
   if(!$r.IsEmpty -and $r.Width -ge 260 -and $r.Width -le 540 -and $r.Height -ge 220 -and $r.Height -le 900){$rect=$r;break}
  }
  $ancestor=$walker.GetParent($ancestor)
 }
 if(!$rect){throw 'Screenshot blocker: no unambiguous candidate panel UIA rectangle'}
 $x=[int][Math]::Ceiling($rect.Left);$y=[int][Math]::Ceiling($rect.Top)
 $w=[int][Math]::Floor($rect.Right)-$x;$h=[int][Math]::Floor($rect.Bottom)-$y
 if($w -lt 250 -or $h -lt 200){throw 'Screenshot blocker: panel too small'}
 foreach($fx in @(0.1,0.5,0.9)){foreach($fy in @(0.1,0.5,0.9)){
  $pt=[QuickQaNative+Point]::new(($x+[int]($w*$fx)),($y+[int]($h*$fy)))
  if([QuickQaNative]::Pid([QuickQaNative]::WindowFromPoint($pt)) -ne $ownerPid){throw 'Screenshot blocker: actual panel obscured by foreign window'}
 }}
 $b=[Drawing.Bitmap]::new($w,$h);$g=[Drawing.Graphics]::FromImage($b)
 try{$g.CopyFromScreen($x,$y,0,0,$b.Size);$file=Join-Path $output "$name-$Language.png";$b.Save($file,[Drawing.Imaging.ImageFormat]::Png)}
 finally{$g.Dispose();$b.Dispose()}
 if((Get-Item $file).Length -lt 5000){throw 'Screenshot blocker: empty actual panel capture'}
 Write-Host "Captured actual candidate-owned panel $name $Language : $w x $h"
}
function New-Note([string]$id,[string]$type,[string]$name,[string]$text){
 return @{id=$id;type=$type;name=$name;text=$text;enabled=$false;x=32;y=40;size=15;width=292;height=246;items=@();face='studio';night=$false;radius=22;font='Harmattan';opacity=100;title=$true}
}
function Read-Widget([string]$id){
 # Normal candidate writes are atomically committed by the engine. Read only
 # the synthetic test profile, never masquerade as an authorized IPC client.
 $state=Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable
 $match=@($state.widgets|Where-Object {$_.id -ceq $id})
 if($match.Count -ne 1){throw "Unexpected fixture card identity $id"}
 return $match[0]
}
function Open-QuickTools{
 $p=Exact-Proc 'Ouzen.Desktop.UI'
 if(!$p){throw 'Actual owned editor unavailable'}
 $p.Refresh()
 [QuickQaNative]::Focus($p.MainWindowHandle)
 # Matching the actually successful screenshot fixture: wait both managed
 # library startup and resize settle before invoking the current toolbar.
 Wait-For { (Test-Path -LiteralPath (Join-Path $profile 'ui.log')) -and (Select-String -LiteralPath (Join-Path $profile 'ui.log') -SimpleMatch 'Library ready,' -Quiet) } 'Actual interface readiness not observed' 40
 Start-Sleep -Milliseconds 1800
 $action=L 'Read brightness' 'قراءة السطوع'
 for($attempt=1;$attempt-le 3;$attempt++){
  if(@(Find-Owned $action $false 'Button').Count-eq 1){return}
  Invoke-Button 'Ouzen.QuickTools.Open' $true
  Start-Sleep -Milliseconds 900
 }
 if(@(Find-Owned $action $false 'Button').Count-ne 1){throw 'Actual QuickTools system popup did not expose the exact owned brightness action'}
}
function Exit-Owned{
 # Existing actual capture fixture uses the native engine WM_CLOSE path,
 # which executes the program's normal Windows-restoration shutdown even if
 # a QA assertion failed with a popup open. No unauthorized IPC or force-kill.
 $core=Exact-Proc 'Ouzen.Desktop.Core'
 if(!$core){return}
 $ui=Exact-Proc 'Ouzen.Desktop.UI'
 Write-Host "Closing exact verified synthetic core PID $($core.Id) and UI PID $($ui.Id)"
 [QuickQaNative]::CloseOwnedEngine([uint32]$core.Id)
 Wait-For {
  if(!$core.HasExited-or($ui-and!$ui.HasExited)){return $false}
  $live=@(Get-Process -Name Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue|Where-Object {!$_.HasExited})
  return $live.Count-eq 0-and!(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))
 } 'Candidate did not perform normal shutdown' 35
}
function Assert-NoClipboardPersistence([string[]]$tokens){
 # Inspect only this disposable account after actual native shutdown. SQLite
 # deliberately locks library.db while the editor runs: do not bypass its locks.
 if((Exact-Proc 'Ouzen.Desktop.Core') -or (Exact-Proc 'Ouzen.Desktop.UI') -or (Test-Path -LiteralPath (Join-Path $profile 'running.lock'))){throw 'Clipboard persistence inspection requires closed exact candidate'}
 foreach($f in Get-ChildItem -LiteralPath $profile -File -Recurse -ErrorAction SilentlyContinue){
  if($f.Length -gt 16777216){throw "Cannot inspect oversized disposable profile file $($f.Name)"}
  $bytes=[IO.File]::ReadAllBytes($f.FullName)
  $strings=@([Text.Encoding]::UTF8.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes))
  foreach($token in $tokens){foreach($s in $strings){if($s.Contains($token)){throw "Synthetic clipboard token persisted in profile file $($f.Name)"}}}
 }
}
function Timer-Value {
 $p=Exact-Proc 'Ouzen.Desktop.UI';$all=@()
 foreach($h in [QuickQaNative]::Owned([uint32]$p.Id)){
  try{
   $c=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
   foreach($e in [System.Windows.Automation.AutomationElement]::FromHandle($h).FindAll([System.Windows.Automation.TreeScope]::Descendants,$c)){
    if($e.Current.ProcessId -eq $p.Id -and !$e.Current.IsOffscreen -and $e.Current.Name -match '^00:(00|01):[0-5][0-9]$'){$all+=$e.Current.Name}
   }
  }catch{}
 }
 $all=@($all|Select-Object -Unique);if($all.Count -ne 1){throw 'Unambiguous actual focus timer label not visible'}
 return [TimeSpan]::ParseExact($all[0],'hh\:mm\:ss',[Globalization.CultureInfo]::InvariantCulture)
}
$syntheticA='Ouzen-fixture-'+[Guid]::NewGuid().ToString('N');$syntheticB='Ouzen-fixture-'+[Guid]::NewGuid().ToString('N')
$noteId='qt-note-fixture';$taskId='qt-task-fixture'
$noteName='QA 01 Note';$taskName='QA 02 Tasks'
$noteBefore="synthetic original`nsecond note line";$taskBefore="task alpha`ntask beta"
$clipboardFixtureStarted=$false
$primaryError=$null
try {
 New-Item -ItemType Directory -Path $profile|Out-Null
 $seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$true;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@((New-Note $noteId 'notes' $noteName $noteBefore),(New-Note $taskId 'todo' $taskName $taskBefore));docks=@();groups=@();rules=@()}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-For { $u=Exact-Proc 'Ouzen.Desktop.UI';$u -and $u.MainWindowHandle -ne [IntPtr]::Zero -and (Exists 'Ouzen.QuickTools.Open' $true 'Button') } 'Actual QuickTools toolbar not available' 75
 Open-QuickTools
 # System reads only. Neither sound Apply nor brightness Apply nor network toggles are invoked.
 Get-One (L 'Default output volume' 'صوت مخرج التشغيل الافتراضي') $false 'Text'|Out-Null
 Get-One (L 'Windows sound settings' 'إعدادات الصوت في ويندوز') $false 'Button'|Out-Null
 $audioAvailable=@(Owned-Type 'Text' | Where-Object {$_.Current.Name -match '^(Volume [0-9]{1,3}% · (Muted|Not muted)|الصوت [0-9]{1,3}% · (صامت|غير صامت))$'})
 if(!$audioAvailable.Count -and !(Exists (L 'Default audio endpoint unavailable' 'مخرج الصوت الافتراضي غير متاح') $false 'Text')){throw 'Actual audio status not confirmed'}
 Get-One (L 'Windows display settings' 'إعدادات العرض في ويندوز') $false 'Button'|Out-Null
 Invoke-Button (L 'Read brightness' 'قراءة السطوع')
 Wait-For {
  (Exists (L 'Direct control unavailable for this display. Use Windows display settings.' 'التحكم المباشر غير متاح لهذه الشاشة. استخدم إعدادات العرض في ويندوز.') $false 'Text') -or
  @((Find-Owned (L 'Apply brightness' 'تطبيق السطوع') $false 'Button')|Where-Object {$_.Current.IsEnabled}).Count -eq 1
 } 'Brightness read neither produced supported readback nor honest fallback'
 Invoke-Button (L 'Refresh network status' 'تحديث حالة الشبكة')
 Get-One (L 'Windows network settings' 'إعدادات الشبكة في ويندوز') $false 'Button'|Out-Null
 $networkLabels=@((L 'Local network interface is available. Internet access is not tested.' 'توجد واجهة شبكة محلية؛ لم يُفحص اتصال الإنترنت.'),(L 'No available local network interface.' 'لا توجد واجهة شبكة محلية متاحة.'),(L 'Network status unavailable.' 'حالة الشبكة غير متاحة.'))
 if(!@($networkLabels|Where-Object {Exists $_ $false 'Text'}).Count){throw 'No actual local interface status was rendered'}
 Write-Host 'PASS system safe read and explicit fallback controls; no physical endpoint writes, no network changes'
 # Synthetic clipboard only. Do not read or preserve any pre-existing desktop clipboard.
 Invoke-Button (L 'Clipboard' 'الحافظة')
 Get-One (L 'Enable session clipboard' 'تفعيل حافظة الجلسة') $false 'Button'|Out-Null
 [Windows.Forms.Clipboard]::SetText($syntheticA);$clipboardFixtureStarted=$true
 Invoke-Button (L 'Enable session clipboard' 'تفعيل حافظة الجلسة')
 $captureName=L 'Capture current text' 'التقاط النص الحالي'
 $consent=L 'Current clipboard text is safe to keep in this session' 'نص الحافظة الحالي آمن للحفظ في هذه الجلسة'
 Wait-For { $e=@(Find-Owned $captureName $false 'Button');$e.Count -eq 1 -and !$e[0].Current.IsEnabled } 'Capture was not disabled before consent'
 User-Toggle $consent $true;Invoke-Button $captureName
 Get-One (L 'Pin for session' 'تثبيت للجلسة') $false 'Button'|Out-Null
 Invoke-Button (L 'Pin for session' 'تثبيت للجلسة')
 Get-One (L 'Unpin' 'إلغاء التثبيت') $false 'Button'|Out-Null
 Invoke-Button (L 'Reveal' 'إظهار')
 Get-One $syntheticA $false 'Text'|Out-Null
 [Windows.Forms.Clipboard]::SetText($syntheticB)
 Invoke-Button (L 'Copy back' 'نسخ مجددًا')
 if([Windows.Forms.Clipboard]::GetText() -cne $syntheticA){throw 'Actual explicit synthetic copy-back did not match fixture'}
 [Windows.Forms.Clipboard]::SetText($syntheticB)
 # No auto capture: one pin still, one reveal only before explicit second action.
 if(@(Find-Owned (L 'Reveal' 'إظهار') $false 'Button').Count -ne 1){throw 'Unexpected automatic clipboard capture'}
 User-Toggle $consent $true;Invoke-Button $captureName
 Wait-For { @(Find-Owned (L 'Reveal' 'إظهار') $false 'Button').Count -eq 2 } 'Second explicit clipboard item unavailable'
 Invoke-Button (L 'Clear all' 'مسح الكل')
 if(Exists (L 'Reveal' 'إظهار') $false 'Button'){throw 'Clipboard clear left entries'}
 Invoke-Button (L 'Disable & erase' 'تعطيل ومسح')
 Get-One (L 'Enable session clipboard' 'تفعيل حافظة الجلسة') $false 'Button'|Out-Null
 Write-Host 'PASS clipboard default disabled, explicit per-item consent, no auto-capture, pin and clear; closed-profile persistence scan pending normal shutdown'
 # Notes/tasks via existing exact IDs; fixture note list sorted by seed order.
 Invoke-Button (L 'Notes & tasks' 'ملاحظات ومهام')
 $field=L 'Saved note or tasks' 'الملاحظة أو المهام المحفوظة'
 $save=L 'Save this card' 'حفظ هذه البطاقة'
 Assert-TaskUi $noteBefore 'multiline note before edit'
 if((Read-Widget $noteId).text-cne$noteBefore){throw 'Independent raw multiline note seed differs'}
 $noteAfter="synthetic edited note`nsecond edited line"
 Set-Value $field $noteAfter;Assert-TaskUi $noteAfter 'multiline note after edit';Invoke-Button $save
 Wait-For { (Normalize-UiTask ([string](Read-Widget $noteId).text))-ceq$noteAfter } 'Exact multiline note edit not persisted'
 $notePersisted=[string](Read-Widget $noteId).text;Task-LineDiagnostics 'raw persisted multiline note' $notePersisted
 if((Read-Widget $taskId).text -cne $taskBefore){throw 'Other task widget modified'}
 # Stale-concurrency protection is source-reviewed, but would require a
 # second authorized live editor while this light-dismiss popup stays open.
 # The product intentionally rejects PowerShell IPC. Do not bypass it, modify
 # the live settings file, or claim physical stale-race verification.
 $guard=Join-Path $source 'Ouzen.Desktop.QuickTools/QuickToolsView.cs'
 if(!(Select-String -LiteralPath $guard -SimpleMatch 'await vm.Read();var fresh=S.Copy();' -Quiet) -or !(Select-String -LiteralPath $guard -SimpleMatch 'target is null||target.S("text")!=before' -Quiet)){throw 'Reviewed exact stale-card source guard absent'}
 Write-Host 'SCOPE stale concurrent editor revision guard source-reviewed; actual simultaneous stale-race not exercised on this uninstrumented runner'
 # Re-enter panel to rebuild current existing notes; select exact task option.
 function Select-TaskFixture{
 $comboCandidates=@(Find-Owned (L 'Choose a note or task list' 'اختر ملاحظة أو قائمة مهام') $false 'ComboBox')
 if($comboCandidates.Count -ne 1){
  # ComboBox peer may expose SelectedItem rather than PlaceholderText;
  # derive unique candidate by explicit selected note fixture text.
  $comboCandidates=@(Find-Owned ($noteName+(L ' (hidden)' ' (مخفية)')) $false 'ComboBox')
 }
 if($comboCandidates.Count -ne 1){
  $comboCandidates=@(foreach($e in Owned-Type 'ComboBox'){
   $selection=$null
   if($e.TryGetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern,[ref]$selection)){
    $selected=@($selection.Current.GetSelection()|Where-Object {$_.Current.Name -ceq ($noteName+(L ' (hidden)' ' (مخفية)'))})
    if($selected.Count -eq 1){$e}
   }
  })
 }
 if($comboCandidates.Count -ne 1){throw 'Actual task selector UIA peer unavailable'}
 $expand=$null;if(!$comboCandidates[0].TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$expand)){throw 'No task selector expand peer'}
 $expand.Expand();$taskOption=Get-One ($taskName+(L ' (hidden)' ' (مخفية)')) $false 'ListItem'
 $select=$null;if(!$taskOption.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$select)){throw 'No task selector selection peer'}
 $select.Select()
  Start-Sleep -Milliseconds 250
 }
 Invoke-Button (L 'System' 'النظام');Invoke-Button (L 'Notes & tasks' 'ملاحظات ومهام')
 Select-TaskFixture
 Assert-TaskUi $taskBefore 'first task before toggle'
 Invoke-Button (L 'Toggle selected task line' 'تبديل حالة سطر المهمة')
 $firstTaskExpected="[x] task alpha`ntask beta"
 Assert-TaskUi $firstTaskExpected 'first task after toggle'
 Invoke-Button $save
 Assert-TaskSaved $firstTaskExpected 'first task after explicit save'
 if((Read-Widget $noteId).text -cne $notePersisted){throw 'Task edit changed unrelated note'}
 # Saving reconstructs the selector; re-enter and explicitly toggle row 2.
 Invoke-Button (L 'System' 'النظام');Invoke-Button (L 'Notes & tasks' 'ملاحظات ومهام')
 Select-TaskFixture
 Assert-TaskUi $firstTaskExpected 'second task before toggle'
 Set-TaskLine 2
 Invoke-Button (L 'Toggle selected task line' 'تبديل حالة سطر المهمة')
 $bothTasksExpected="[x] task alpha`n[x] task beta"
 Assert-TaskUi $bothTasksExpected 'second task after toggle'
 Invoke-Button $save
 Assert-TaskSaved $bothTasksExpected 'second task after explicit save'
 if((Read-Widget $noteId).text -cne $notePersisted){throw 'Second task edit changed unrelated note'}
 Write-Host 'PASS existing exact note and first/second independent task widget persistence with canonical LF; other widget preserved'
 # UI quiet control & actual elapsed timer, local navigation quiet code path checked
 # separately by source guard; this host has no claim of audible OS suppression.
 Invoke-Button (L 'Focus' 'تركيز')
 # Reading the actual fresh panel ensures this is the idle Focus subject.
 Wait-For { (Timer-Value).TotalSeconds -eq 0 -and (Exists (L 'Start new' 'بدء جديد') $false 'Button') } 'Actual idle focus panel did not appear' 15
 # Screenshot-only: capture the real idle Focus panel BEFORE Start/Pause/Stop ever
 # runs. This avoids the later keyboard-focus-driven Stop tooltip. No clicks
 # or state edits.
 $titleForCapture=Get-One (L 'Quick tools' 'أدوات سريعة') $false 'Text'
 $captureOwner=Exact-Proc 'Ouzen.Desktop.UI'
 if(!$captureOwner-or $titleForCapture.Current.ProcessId-ne $captureOwner.Id-or $titleForCapture.Current.IsOffscreen){throw 'Exact capture title unavailable'}
 $captureTitleBounds=$titleForCapture.Current.BoundingRectangle
 if($captureTitleBounds.IsEmpty-or $captureTitleBounds.Width-lt 5-or $captureTitleBounds.Height-lt 5){throw 'Exact capture title bounds unavailable'}
 [QuickQaNative]::ParkPointerOwned([uint32]$captureOwner.Id,[int]($captureTitleBounds.Left+$captureTitleBounds.Width/2),[int]($captureTitleBounds.Top+$captureTitleBounds.Height/2))
 Start-Sleep -Milliseconds 2000
 Snapshot-Panel 'quick-focus'
 User-Toggle (L 'Quiet Ouzen navigation during focus' 'كتم أصوات تنقل أوزن أثناء التركيز') $true
 # NumberBox has localized Header. If provider does not expose editable peer, fail explicitly.
 $durationName=L 'Minutes' 'الدقائق'
 $number=@(Find-Owned $durationName $false)
 $ranges=@(foreach($item in $number){$pat=$null;if($item.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$pat)){$pat}})
 if($ranges.Count -eq 1){$ranges[0].SetValue(1);if($ranges[0].Current.Value -ne 1){throw 'Focus duration range not applied'}}
 else{
  $duration=Get-One $durationName $false 'Edit';$durationPattern=$null
  if(!$duration.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$durationPattern)){throw 'Focus duration edit not accessible'}
  $durationPattern.SetValue('1');$duration.SetFocus()
  if([QuickQaNative]::Pid([QuickQaNative]::GetForegroundWindow()) -ne (Exact-Proc 'Ouzen.Desktop.UI').Id){throw 'Cannot commit duration: candidate is not foreground'}
  $focused=[System.Windows.Automation.AutomationElement]::FocusedElement
  if($focused.Current.ProcessId -ne (Exact-Proc 'Ouzen.Desktop.UI').Id -or ($focused.GetRuntimeId() -join ':') -ne ($duration.GetRuntimeId() -join ':')){throw 'Cannot commit duration: unexpected focus'}
  [Windows.Forms.SendKeys]::SendWait('{ENTER}')
 }
 Invoke-Button (L 'Start new' 'بدء جديد')
 Start-Sleep -Seconds 2
 $v1=Timer-Value;Start-Sleep -Seconds 2;$v2=Timer-Value
 if($v1.TotalSeconds -gt 60 -or $v2.TotalSeconds -ge $v1.TotalSeconds -or $v2.TotalSeconds -le 0){throw 'Actual timer did not decrease'}
 Invoke-Button (L 'Pause / resume' 'إيقاف مؤقت / استئناف')
 $pause=Timer-Value;Start-Sleep -Seconds 3
 if((Timer-Value) -ne $pause){throw 'Actual paused timer changed'}
 Invoke-Button (L 'Pause / resume' 'إيقاف مؤقت / استئناف')
 Start-Sleep -Seconds 3;if((Timer-Value) -ge $pause){throw 'Actual resumed timer did not decrease'}
 # Rebuilding the panel on another tab should not reset the monotonic timer.
 $beforeTab=Timer-Value;Invoke-Button (L 'System' 'النظام');Start-Sleep -Seconds 2;Invoke-Button (L 'Focus' 'تركيز')
 $afterTab=Timer-Value;if($afterTab -ge $beforeTab -or $afterTab.TotalSeconds -le 0){throw 'Focus did not continue while another tab was shown'}
 Get-One (L 'Windows notification / Do Not Disturb settings' 'إعدادات الإشعارات وعدم الإزعاج في ويندوز') $false 'Button'|Out-Null
 Wait-For { (Timer-Value).TotalSeconds -eq 0 } 'Actual one-minute focus timer did not complete' 70
 Wait-For { Exists (L 'Focus session complete.' 'انتهت جلسة التركيز.') $false 'Text' } 'Actual focus completion status not rendered'
 Invoke-Button (L 'Stop' 'إيقاف');if((Timer-Value).TotalSeconds -ne 0){throw 'Actual stop not confirmed'}
 Write-Host 'PASS focus timer real elapsed/pause/resume/tab continuation/completion/stop; quiet option and explicit DND link visible; no OS DND writes'
 # Leave one explicitly captured synthetic entry active at normal shutdown,
 # with no Clear/Disable action. This verifies restart disposal independently
 # of the clear/disable assertions above; scan every closed fixture file.
 Invoke-Button (L 'Clipboard' 'الحافظة')
 Invoke-Button (L 'Enable session clipboard' 'تفعيل حافظة الجلسة')
 [Windows.Forms.Clipboard]::SetText($syntheticA)
 User-Toggle $consent $true;Invoke-Button $captureName
 Wait-For { @(Find-Owned (L 'Reveal' 'إظهار') $false 'Button').Count -eq 1 } 'Explicit active clipboard entry missing immediately before shutdown'
 # Exact normal engine exit and editor re-open with preserved fixture note/task data; no generic kills.
 Exit-Owned
 Assert-NoClipboardPersistence @($syntheticA,$syntheticB)
 Write-Host 'PASS closed disposable profile contains neither synthetic clipboard token after normal shutdown with active session entry'
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-For { (Exact-Proc 'Ouzen.Desktop.UI') -and (Exists 'Ouzen.QuickTools.Open' $true 'Button') } 'Actual editor did not reopen' 75
 Open-QuickTools
 Invoke-Button (L 'Clipboard' 'الحافظة')
 Get-One (L 'Enable session clipboard' 'تفعيل حافظة الجلسة') $false 'Button'|Out-Null
 if(Exists (L 'Reveal' 'إظهار') $false 'Button'){throw 'Clipboard session entries survived actual restart'}
 if((Read-Widget $taskId).text -cne $bothTasksExpected -or (Read-Widget $noteId).text -cne $notePersisted){throw 'Fixture persistence after reopening failed'}
 Write-Host 'PASS session clipboard reset at editor restart and note/task state persisted'
} catch { $primaryError=$_;throw } finally {
 if($clipboardFixtureStarted){[Windows.Forms.Clipboard]::Clear()}
 try{if(Exact-Proc 'Ouzen.Desktop.Core'){Exit-Owned}}catch{Write-Warning "Candidate cleanup blocker: $($_.Exception.Message)";if(!$primaryError){throw}}
 [void][QuickQaNative]::SetThreadDpiAwarenessContext($oldDpi)
}
