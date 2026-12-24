# Same-byte external test: production UI, real bundled native CLI, no private Ouzen IPC.
# Run under Windows PowerShell 5.1 on a clean, disposable interactive GitHub-hosted runner.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$RollCheck)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or
   !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted Windows runner only'}
$app=[IO.Path]::GetFullPath($App)
$launcherPath=Join-Path $app 'OuzenDesktop.exe'
$uiPath=Join-Path $app 'Ouzen.Desktop.UI.exe'
$corePath=Join-Path $app 'Ouzen.Desktop.Core.exe'
$enginePath=Join-Path $app 'OrganizerEngine\pecofence.exe'
$cliPath=Join-Path $app 'OrganizerEngine\pecofence-cli.exe'
$state=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$settings=Join-Path $state 'settings.json'
$profile=Join-Path $state 'OrganizerEngine'
$ownedMarker=Join-Path $profile 'icons-hidden.marker'
$sentinelMarkers=@('PecoFence','OpenFence')|ForEach-Object {Join-Path $env:LOCALAPPDATA ($_+'\icons-hidden.marker')}
$sentinelHashes=@{}
$script:fixtureUserHidden=$false
$log=Join-Path $state 'ui.log'
$desktop=[Environment]::GetFolderPath('DesktopDirectory')
$fixture=Join-Path $desktop ('Ouzen-R5-Organizer-'+[Guid]::NewGuid().ToString('N')+'.txt')
$fence='Ouzen-R5-Fence-'+[Guid]::NewGuid().ToString('N')
$snapshot='Ouzen-R5-Snapshot-'+[Guid]::NewGuid().ToString('N')
$stock=@('PecoFence','PecoFenceArabic','OpenFence')|ForEach-Object {Join-Path $env:APPDATA ($_+'\config.json')}
foreach($p in @($launcherPath,$uiPath,$corePath,$enginePath,$cliPath)){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing expected app component $p"}}
if((Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'OuzenOrganizer')) -or (Test-Path -LiteralPath $profile) -or (Test-Path -LiteralPath $settings) -or (Test-Path -LiteralPath (Join-Path $state 'running.lock'))){throw 'Expected unused Ouzen test profile'}
if(@($sentinelMarkers|Where-Object {Test-Path -LiteralPath $_}).Count){throw 'Refusing existing standalone icon ownership marker'}
if(@($stock|Where-Object {Test-Path -LiteralPath $_}).Count){throw 'Refusing to touch existing standalone organizer profile'}
if(Get-Process Ouzen.Desktop.UI,Ouzen.Desktop.Core,pecofence -ErrorAction SilentlyContinue){throw 'Unexpected pre-existing app process'}
# Do not run the embedded fixture from R4. Only actual production UIA entrypoints here.
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME,Env:\OUZEN_CHECK_NOTICE -ErrorAction SilentlyContinue
Remove-Item Env:\PECOFENCE_INSTANCE,Env:\OPENFENCE_INSTANCE -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public static class R5OrganizerNative {
 [DllImport("shell32.dll")] static extern void SHGetSetSettings(IntPtr s,uint mask,bool set);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr lp);
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int n);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,UIntPtr wp,IntPtr lp,uint flags,uint timeout,out UIntPtr result);
 public static bool ToggleFixtureDesktopIcons(){
  var views=new List<IntPtr>();
  EnumWindows((h,l)=>{var view=FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null);if(view!=IntPtr.Zero)views.Add(view);return true;},IntPtr.Zero);
  if(views.Count!=1)return false;
  UIntPtr ignored;
  return SendMessageTimeout(views[0],0x0111,new UIntPtr(0x7402),IntPtr.Zero,2,3000,out ignored)!=IntPtr.Zero;
 }
 public static IntPtr[] VisibleOwned(uint pid) {
  var windows=new List<IntPtr>();
  EnumWindows((h,l)=>{uint id;GetWindowThreadProcessId(h,out id);if(id==pid&&IsWindowVisible(h))windows.Add(h);return true;},IntPtr.Zero);
  return windows.ToArray();
 }
 public static void Focus(IntPtr h){ShowWindow(h,9);SetForegroundWindow(h);}
 public static bool Hidden(){
  IntPtr s=Marshal.AllocHGlobal(128);
  try{for(int i=0;i<128;i++)Marshal.WriteByte(s,i,0);SHGetSetSettings(s,0x4000,false);return (Marshal.ReadInt32(s)&(1<<12))!=0;}
  finally{Marshal.FreeHGlobal(s);}
 }
}
'@
function Wait-For([scriptblock]$Check,[string]$Why,[int]$Seconds=50){
 $until=(Get-Date).AddSeconds($Seconds)
 while((Get-Date)-lt $until){
  if(&$Check){return}
  Start-Sleep -Milliseconds 250
 }
 throw $Why
}
function Exact-Process([string]$Name,[string]$Path){
 $found=@(Get-Process -Name $Name -ErrorAction SilentlyContinue)
 if($found.Count -eq 0){return $null}
 if($found.Count -ne 1){throw "Unexpected duplicate $Name process"}
 if(![string]::Equals($found[0].Path,$Path,[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected executable for $Name"}
 return $found[0]
}
function Ui-Process {Exact-Process 'Ouzen.Desktop.UI' $uiPath}
function Core-Process {Exact-Process 'Ouzen.Desktop.Core' $corePath}
function Engine-Process {Exact-Process 'pecofence' $enginePath}
function Ui-Roots {
 $p=Ui-Process
 if(!$p){return @()}
 $roots=New-Object 'System.Collections.Generic.List[System.Windows.Automation.AutomationElement]'
 foreach($h in [R5OrganizerNative]::VisibleOwned([uint32]$p.Id)){
  try{
   $e=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   if($e -and $e.Current.ProcessId -eq $p.Id){$roots.Add($e)}
  }catch{}
 }
 return $roots.ToArray()
}
function Named-Elements([string]$Name,[bool]$AutomationId=$false){
 $property=if($AutomationId){[System.Windows.Automation.AutomationElement]::AutomationIdProperty}else{[System.Windows.Automation.AutomationElement]::NameProperty}
 $condition=[System.Windows.Automation.PropertyCondition]::new($property,$Name)
 $all=New-Object 'System.Collections.Generic.List[System.Windows.Automation.AutomationElement]'
 foreach($root in @(Ui-Roots)){
  try{
   foreach($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
    if($e.Current.ProcessId -eq (Ui-Process).Id){$all.Add($e)}
   }
  }catch{}
 }
 return $all.ToArray()
}
function Match-Control([string]$Name,[string]$Type='Button',[bool]$AutomationId=$false,[bool]$Enabled=$true){
 # First resolve exact named element; then climb its own UIA ancestors to the nearest
 # requested control, rather than invoking a glyph/text peer or guessing coordinates.
 $p=Ui-Process
 if(!$p){return $null}
 $expected=[System.Windows.Automation.ControlType]::Button
 foreach($e in @(Named-Elements $Name $AutomationId)){
  foreach($walker in @([System.Windows.Automation.TreeWalker]::ControlViewWalker,[System.Windows.Automation.TreeWalker]::RawViewWalker)){
   $node=$e
   for($i=0;$i -lt 8 -and $null -ne $node;$i++){
    try{
     if($node.Current.ProcessId -ne $p.Id){break}
     $pattern=$null
     $hasPattern=if($Type -eq 'Toggle'){$node.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pattern)}else{$node.Current.ControlType -eq $expected -and $node.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pattern)}
     if($hasPattern -or ($Type -eq 'Button' -and !$Enabled -and $node.Current.ControlType -eq $expected -and !$node.Current.IsEnabled)){
      if($node.Current.IsEnabled -eq $Enabled){return $node}
      break
     }
     if($node.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window){break}
     $node=$walker.GetParent($node)
    }catch{break}
   }
  }
 }
 return $null
}
function Invoke-Named([string]$Name,[bool]$AutomationId=$false,[int]$Seconds=40){
 $script:match=$null
 Wait-For {$script:match=Match-Control $Name 'Button' $AutomationId $true;return ($null -ne $script:match)} "Missing enabled owned UIA button: $Name" $Seconds
 $pat=$null
 if($script:match.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$pat)){try{$pat.ScrollIntoView()}catch{}}
 $pat=$null
 if(!$script:match.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pat)){throw "Button cannot Invoke: $Name"}
 Write-Host "UIA Invoke $Name"
 $pat.Invoke()
 Start-Sleep -Milliseconds 400
}
function Toggle-Startup([bool]$On){
 $script:match=$null
 Wait-For {$script:match=Match-Control 'Start organizer when Ouzen starts' 'Toggle' $false $true;return ($null -ne $script:match)} 'Missing startup toggle'
 $pat=$null
 if(!$script:match.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pat)){throw 'Startup toggle has no real TogglePattern'}
 $desired=if($On){[System.Windows.Automation.ToggleState]::On}else{[System.Windows.Automation.ToggleState]::Off}
 if($pat.Current.ToggleState -ne $desired){$pat.Toggle()}
 Wait-For { (Test-Path -LiteralPath $settings) -and (([bool](Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json).organizerStartup) -eq $On) } 'Startup preference did not persist' 25
 Start-Sleep -Milliseconds 900
}
function Confirm-Dialog([string]$ExpectedText){
 Wait-For {@(Named-Elements $ExpectedText).Count -gt 0} 'Expected real confirmation prompt not exposed' 25
 Invoke-Named 'Continue'
}
function Open-Ui {
 Start-Process -FilePath $launcherPath -ArgumentList '--full'|Out-Null
 Wait-For { $p=Ui-Process; $p -and $p.MainWindowHandle -ne 0 -and @(Named-Elements 'Ouzen.Nav.groups' $true).Count -gt 0 } 'Normal Ouzen interface unavailable' 60
 $p=Ui-Process
 [R5OrganizerNative]::Focus($p.MainWindowHandle)
}
function Groups {Invoke-Named 'Ouzen.Nav.groups' $true}
function Invoke-PecoCli([string[]]$Arguments){
 $output=& $cliPath --ascii --compact --timeout 12000 @Arguments
 if($LASTEXITCODE -ne 0){throw "Native Organizer CLI failed: $($Arguments -join ' ')"}
 if($null -eq $output){return $null}
 return ($output -join "`n"|ConvertFrom-Json)
}
# Read-only diagnostic capture for the exact unchanged R4 bytes. All original
# readiness/safety gates below remain mandatory; do not simulate the product.
$script:lastReadyDiagnostic=''
$script:diagnosticStart=Get-Date
function Ready-Diagnostic([string]$text) {
 if($script:lastReadyDiagnostic -ne $text){
  Write-Host ("R5.2 readiness: "+$text)
  $script:lastReadyDiagnostic=$text
 }
}
function Diagnostic-Status {
 $info=[Diagnostics.ProcessStartInfo]::new()
 $info.FileName=$cliPath
 $info.Arguments='--ascii --compact --timeout 12000 status'
 $info.WorkingDirectory=Split-Path -Parent $cliPath
 $info.UseShellExecute=$false
 $info.CreateNoWindow=$true
 $info.RedirectStandardOutput=$true
 $info.RedirectStandardError=$true
 $info.StandardOutputEncoding=[Text.Encoding]::UTF8
 $info.StandardErrorEncoding=[Text.Encoding]::UTF8
 $p=[Diagnostics.Process]::Start($info)
 try{
  $out=$p.StandardOutput.ReadToEndAsync()
  $err=$p.StandardError.ReadToEndAsync()
  if(!$p.WaitForExit(15000)){throw "Read-only CLI status request timed out (PID $($p.Id))"}
  return [pscustomobject]@{Code=$p.ExitCode;Stdout=$out.GetAwaiter().GetResult();Stderr=$err.GetAwaiter().GetResult()}
 }finally{$p.Dispose()}
}
function Check-Ready {
 $p=Engine-Process
 if(!$p){
  Ready-Diagnostic ("Engine absent; core="+[bool](Core-Process)+"; profile="+(Test-Path -LiteralPath $profile))
  return $false
 }
 try{
  $r=Diagnostic-Status
  if($r.Code -ne 0){Ready-Diagnostic "Exact engine PID $($p.Id), path=$($p.Path); CLI code=$($r.Code) stdout=$($r.Stdout) stderr=$($r.Stderr)";return $false}
  $s=$r.Stdout|ConvertFrom-Json
  $ready=($s.pid -eq $p.Id -and $s.appVersion -eq '0.5.7' -and
   [string]::Equals([IO.Path]::GetFullPath([string]$s.configPath),(Join-Path $profile 'config.json'),[StringComparison]::OrdinalIgnoreCase))
  $summary="Exact engine PID $($p.Id), path=$($p.Path); CLI code=$($r.Code) resultPid=$($s.pid) version=$($s.appVersion) path=$($s.configPath) expected=$(Join-Path $profile 'config.json'); ready=$ready"
  if($script:lastReadyDiagnostic -ne $summary){
   Write-Host "R5.2 raw status: $($r.Stdout) stderr=$($r.Stderr)"
   Ready-Diagnostic $summary
  }
  return $ready
 }catch{Ready-Diagnostic "Exact engine PID $($p.Id) diagnostic call failed: $($_.Exception.Message)";return $false}
}
function Write-OrganizerDiagnostics {
 # Scope to known test app executables, owned app UI states and new synthetic-profile logs.
 Write-Host "R5.2 expected executable=$enginePath expected profile=$profile expected owner=$corePath"
 foreach($name in @('Ouzen.Desktop.Core','Ouzen.Desktop.UI','pecofence','pecofence-watchdog')){
  try{Get-Process -Name $name -ErrorAction SilentlyContinue|ForEach-Object {Write-Host ("R5.2 process: name="+$_.Name+" PID="+$_.Id+" path="+$_.Path)}}catch{Write-Host "R5.2 process query failed: $_"}
 }
 try{
  foreach($root in @(Ui-Roots)){
   $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
   foreach($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
    $n=$e.Current.Name
    if($n -match 'Organizer|PecoFence|WebView2|Error|failed|transition|closed before'){Write-Host "R5.2 owned UI text: $n"}
   }
  }
 }catch{Write-Host "R5.2 owned UI diagnostic unavailable: $_"}
 $expectedLog=Join-Path $env:LOCALAPPDATA 'OuzenOrganizer\pecofence.log'
 if(Test-Path -LiteralPath $expectedLog -PathType Leaf){
  Write-Host 'R5.2 embedded engine log tail:'
  Get-Content -LiteralPath $expectedLog -Tail 60
 }else{Write-Host "R5.2 embedded log absent: $expectedLog"}
 try{
  $events=Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=$script:diagnosticStart;Id=@(1000,1001,1026)} -ErrorAction SilentlyContinue
  foreach($event in @($events|Where-Object {$_.Message -match '(?i)pecofence\.exe|pecofence-cli\.exe|Ouzen\.Desktop\.(Core|UI)\.exe'}|Select-Object -First 8)){
   Write-Host "R5.2 relevant Application event $($event.Id) $($event.TimeCreated): $($event.Message)"
  }
 }catch{Write-Host "R5.2 Application event query unavailable: $_"}
}
function Verify-StandaloneMarkers {
 foreach($m in $sentinelMarkers){
  if(!$sentinelHashes.ContainsKey($m) -or !(Test-Path -LiteralPath $m -PathType Leaf) -or (Get-FileHash -LiteralPath $m -Algorithm SHA256).Hash -ne $sentinelHashes[$m]){throw "Synthetic standalone marker changed: $m"}
 }
}
function Set-FixtureDesktopHidden([bool]$Hidden) {
 # Only when no organizer process exists, on the fresh disposable runner, and
 # the original desktop was verified visible. Real Explorer view command; never
 # directly write registry or manipulate other user state.
 if(Engine-Process){throw 'Refusing fixture desktop toggle while organizer owns the desktop'}
 if([R5OrganizerNative]::Hidden() -eq $Hidden){return}
 if(![R5OrganizerNative]::ToggleFixtureDesktopIcons()){throw 'Explorer fixture icon toggle unavailable'}
 Wait-For {[R5OrganizerNative]::Hidden() -eq $Hidden} 'Explorer did not change synthetic fixture visibility' 20
}
function Wait-RapidHide {
 $limit=(Get-Date).AddSeconds(50)
 while((Get-Date)-lt $limit){if([R5OrganizerNative]::Hidden()){return};Start-Sleep -Milliseconds 15}
 throw 'Native icons did not enter hidden state'
}
function Verify-Fixture{
 Verify-StandaloneMarkers
 if(!(Test-Path -LiteralPath $fixture) -or (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash -ne $script:fixtureHash){throw 'Original desktop fixture changed or moved'}
 if(@($stock|Where-Object {Test-Path -LiteralPath $_}).Count){throw 'Standalone config unexpectedly created'}
 $v=Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json
 $groups=@($v.groups)
 if($groups.Count -ne 1 -or $groups[0].id -ne 'organizer-r5-legacy' -or $groups[0].name -ne 'Prior QA group' -or $groups[0].enabled -ne $false -or @($groups[0].items).Count -ne 0){throw 'Existing legacy group changed'}
}
function Close-Ui-ToTray {
 $u=Ui-Process
 if(!$u -or !$u.CloseMainWindow()){throw 'Normal window close could not be invoked'}
 $until=(Get-Date).AddSeconds(25)
 while((Get-Date)-lt $until -and (Ui-Process)){
  $text='The notification icon is unavailable. Close the interface anyway? You can reopen Ouzen from the Start menu or shortcut.'
  if(@(Named-Elements $text).Count){Confirm-Dialog $text}
  Start-Sleep -Milliseconds 250
 }
 if(Ui-Process){throw 'UI did not close to tray'}
}
function True-Exit {
 Invoke-Named 'Ouzen.Nav.settings' $true
 Invoke-Named 'Exit Ouzen completely'
 Confirm-Dialog 'Exit and restore Windows?'
 Wait-For { !(Ui-Process) -and !(Core-Process) -and !(Engine-Process) -and ![R5OrganizerNative]::Hidden() } 'True Exit failed to restore real icons / stop processes' 60
 Start-Sleep -Seconds 7
 if(Engine-Process){throw 'Organizer independently respawned after true exit'}
}
if([R5OrganizerNative]::Hidden()){throw 'Expected visible Windows desktop icons'}
New-Item -ItemType Directory -Path $state -Force|Out-Null
@{schema=1;lang='en';profile='desktop';tray=$true;confirmExit=$true;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@();docks=@();rules=@();
 groups=@(@{id='organizer-r5-legacy';name='Prior QA group';type='group';enabled=$false;items=@()})}|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $settings -Encoding UTF8
# Windows PowerShell 5.1 -Encoding UTF8 writes BOM; write UTF8 without BOM explicitly for nlohmann parser.
[IO.File]::WriteAllText($settings,[IO.File]::ReadAllText($settings),(New-Object Text.UTF8Encoding($false)))
[IO.File]::WriteAllText($fixture,'R5 synthetic source file',(New-Object Text.UTF8Encoding($false)))
$script:fixtureHash=(Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash
try{
 # Synthetic markers on the legacy/standalone paths prove the new embedded
 # engine does not read, adopt, erase or migrate them. New-file creation only.
 foreach($m in $sentinelMarkers){
  New-Item -ItemType Directory -Force -Path (Split-Path -Parent $m)|Out-Null
  $bytes=[Text.Encoding]::UTF8.GetBytes("synthetic unrelated marker "+[Guid]::NewGuid().ToString('N'))
  $stream=[IO.File]::Open($m,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
  try{$stream.Write($bytes,0,$bytes.Length)}finally{$stream.Dispose()}
  $sentinelHashes[$m]=(Get-FileHash -LiteralPath $m -Algorithm SHA256).Hash
 }
 Open-Ui
 Groups
 if(Engine-Process){throw 'Organizer active without explicit user opt-in'}
 $made=$false
 $mutex=[Threading.Mutex]::new($true,'Local\PecoFence.SingleInstance',[ref]$made)
 try{
  if(!$made){throw 'Unexpected existing standalone mutex'}
  Invoke-Named 'Refresh status'
  Wait-For { @(Named-Elements 'Standalone PecoFence is open. Exit it first.').Count -gt 0 -and $null -ne (Match-Control 'Enable organizer' 'Button' $false $false) } 'Competing organizer not refused in actual UI' 40
  if(Engine-Process){throw 'Competing organizer unexpectedly started'}
 }finally{if($made){$mutex.ReleaseMutex()};$mutex.Dispose()}
 # First use a real user-hidden desktop, while neither engine nor private marker exists.
 # This deliberately simulates a user's prior Explorer setting in disposable CI.
 Set-FixtureDesktopHidden $true
 $script:fixtureUserHidden=$true
 Invoke-Named 'Refresh status'
 Invoke-Named 'Enable organizer'
 Confirm-Dialog 'Enable PecoFence organization? The existing Ouzen groups remain saved but are temporarily hidden. Windows icons are managed by the organizer until it stops. Automatic grouping does not move files.'
 Wait-For {Check-Ready} 'User-hidden fixture organizer did not become ready' 75
 Wait-For {@(Named-Elements 'Organizer active').Count -gt 0} 'Actual user-hidden organizer UI not active' 40
 Start-Sleep -Milliseconds 1200
 if(![R5OrganizerNative]::Hidden() -or (Test-Path -LiteralPath $ownedMarker)){throw 'Initially user-hidden icons were adopted or shown'}
 Verify-StandaloneMarkers
 Invoke-PecoCli @('windows-desktop','start')|Out-Null
 Start-Sleep -Milliseconds 1250
 if(![R5OrganizerNative]::Hidden() -or (Test-Path -LiteralPath $ownedMarker)){throw 'Temporary mode modified user-hidden icons'}
 Invoke-PecoCli @('windows-desktop','end')|Out-Null
 $u=Ui-Process;[R5OrganizerNative]::Focus($u.MainWindowHandle)
 Groups
 Invoke-Named 'Refresh status'
 Invoke-Named 'Stop organizer'
 Wait-For {!(Engine-Process)} 'User-hidden fixture organizer did not stop' 60
 if(![R5OrganizerNative]::Hidden() -or (Test-Path -LiteralPath $ownedMarker)){throw 'Organizer stop modified user-hidden icon state'}
 Verify-StandaloneMarkers
 Set-FixtureDesktopHidden $false
 $script:fixtureUserHidden=$false
 Wait-For {@(Named-Elements 'Organizer off').Count -gt 0 -and $null -ne (Match-Control 'Enable organizer' 'Button' $false $true)} 'User-state fixture stop UI did not settle' 35
 Write-Host 'PASS initially user-hidden desktop and standalone/legacy markers untouched'
 Invoke-Named 'Refresh status'
 Invoke-Named 'Enable organizer'
 Confirm-Dialog 'Enable PecoFence organization? The existing Ouzen groups remain saved but are temporarily hidden. Windows icons are managed by the organizer until it stops. Automatic grouping does not move files.'
 Wait-For {Check-Ready} 'Real embedded 0.5.7 engine did not become ready in owned profile' 75
 Write-Host 'PASS real UI activation and exact bundled native process/profile'
 foreach($key in @('autostart','autoCheckUpdates','usageStats','keepIconsHidden')){
  if((Invoke-PecoCli @('settings','get',$key)) -ne $false){throw "Forbidden independent setting enabled: $key"}
 }
 # While embedded engine runs, its shared mutex prevents a competing stock copy.
 $wasCreated=$false
 $check=[Threading.Mutex]::new($false,'Local\PecoFence.SingleInstance',[ref]$wasCreated)
 try{if($wasCreated){throw 'Embedded engine does not hold stock coexistence mutex'}}finally{$check.Dispose()}
 Invoke-PecoCli @('fence','create','--title',$fence)|Out-Null
 if(@(Invoke-PecoCli @('fence','list')|Where-Object title -eq $fence).Count -ne 1){throw 'Native fence creation/list failed'}
 & $RollCheck -App $app -FenceTitle $fence
 Invoke-PecoCli @('snapshot','save',$snapshot)|Out-Null
 if(@(Invoke-PecoCli @('snapshot','list')|Where-Object name -eq $snapshot).Count -ne 1){throw 'Native layout snapshot failed'}
 Verify-Fixture
 Wait-RapidHide
 Wait-For {Test-Path -LiteralPath $ownedMarker -PathType Leaf} 'Expected exact private marker for native hidden icons' 20
 # Repeat the real shell transition without waiting for the periodic adoption retry.
 # Deterministic source predicate covers timing combinations; the real CI sample
 # records the quick window but does not require scheduler-dependent log wording.
 foreach($i in 1..4){
  Invoke-PecoCli @('windows-desktop','start')|Out-Null
  Wait-For {![R5OrganizerNative]::Hidden()} "Rapid native Windows-desktop restore $i failed"
  Wait-For {!(Test-Path -LiteralPath $ownedMarker)} "Private marker not cleaned after visible restore $i" 20
  Verify-StandaloneMarkers
  Invoke-PecoCli @('windows-desktop','end')|Out-Null
  Wait-RapidHide
  Write-Host "PASS rapid native hide/restore cycle $i"
 }
 Write-Host 'PASS native CLI fence/snapshot, real icon visibility and private recovery marker lifecycle'
 # Re-enter group page normally if Peco settings were foreground. Refresh after native controls.
 $u=Ui-Process;[R5OrganizerNative]::Focus($u.MainWindowHandle)
 Groups
 Invoke-Named 'Refresh status'
 Wait-For {@(Named-Elements $fence).Count -gt 0} 'Actual organizer list did not render the native fixture' 40
 Start-Sleep -Milliseconds 900
 Invoke-Named 'Stop organizer'
 Wait-For {!(Engine-Process) -and ![R5OrganizerNative]::Hidden() -and !(Test-Path -LiteralPath $ownedMarker)} 'Actual Stop did not stop organizer / restore icons / clean marker' 60
 Wait-For {@(Named-Elements 'Organizer off').Count -gt 0 -and $null -ne (Match-Control 'Enable organizer' 'Button' $false $true)} 'Organizer Stop UI did not settle' 35
 Start-Sleep -Milliseconds 700
 Verify-Fixture
 if(!(Test-Path -LiteralPath (Join-Path $profile 'config.json'))){throw 'Separate organizer config not saved'}
 Invoke-Named 'Refresh status'
 Start-Sleep -Milliseconds 900
 Toggle-Startup $true
 Invoke-Named 'Enable organizer'
 Confirm-Dialog 'Enable PecoFence organization? The existing Ouzen groups remain saved but are temporarily hidden. Windows icons are managed by the organizer until it stops. Automatic grouping does not move files.'
 Wait-For {Check-Ready} 'Organizer did not restart' 75
 if(@(Invoke-PecoCli @('fence','list')|Where-Object title -eq $fence).Count -ne 1){throw 'Fence was not persisted'}
 Wait-For {@(Named-Elements $fence).Count -gt 0} 'Restarted organizer panel list did not settle' 45
 Start-Sleep -Milliseconds 900
 $firstCore=(Core-Process).Id
 $firstEngine=(Engine-Process).Id
 Close-Ui-ToTray
 if((Core-Process).Id -ne $firstCore -or (Engine-Process).Id -ne $firstEngine -or ![R5OrganizerNative]::Hidden()){throw 'Close-to-tray did not preserve owned processes and real desktop state'}
 Open-Ui
 if((Core-Process).Id -ne $firstCore -or (Engine-Process).Id -ne $firstEngine){throw 'Reopening created duplicate runtime'}
 True-Exit
 Verify-Fixture
 Open-Ui
 Wait-For {Check-Ready} 'Opt-in startup did not restore organizer automatically' 75
 if(@(Invoke-PecoCli @('fence','list')|Where-Object title -eq $fence).Count -ne 1){throw 'Opt-in startup lost persisted fence'}
 Wait-For {[R5OrganizerNative]::Hidden()} 'Opt-in startup did not manage real desktop icons'
 Groups
 Toggle-Startup $false
 Verify-Fixture
 $owner=Core-Process
 if(!$owner){throw 'Expected exact disposable core process before controlled failure'}
 Write-Host "Controlled disposable owner failure: PID $($owner.Id)"
 Stop-Process -Id $owner.Id -Force
 if(!$owner.WaitForExit(10000)){throw 'Disposable owner process did not terminate'}
 Wait-For {!(Engine-Process) -and ![R5OrganizerNative]::Hidden() -and !(Test-Path -LiteralPath $ownedMarker)} 'Owner failure did not restore Windows icons / clean marker' 75
 Start-Sleep -Seconds 7
 if(Engine-Process){throw 'Organizer independently respawned after owner failure'}
 Verify-Fixture
 Write-Host 'PASS R5 same-byte native organizer: normal UIA activation/stop/confirmation, exclusive mutex, profile isolation, fence/snapshot persistence, close-to-tray, true exit, opt-in startup and controlled crash restoration; original file and legacy groups unchanged.'
}finally{
 # Never kill unrelated processes or delete an existing profile. Only remove the unique
 # synthetic fixture that this dedicated hosted runner test created.
 try{Write-OrganizerDiagnostics}catch{Write-Host "R5.2 diagnostic collection failed: $_"}
 if($script:fixtureUserHidden -and !(Engine-Process)){
  try{Set-FixtureDesktopHidden $false}catch{Write-Warning "Synthetic desktop visibility could not be restored: $_"}
 }
 foreach($m in $sentinelMarkers){
  # Only our newly created byte-exact sentinel, never a changed third-party marker.
  if($sentinelHashes.ContainsKey($m) -and (Test-Path -LiteralPath $m) -and (Get-FileHash -LiteralPath $m -Algorithm SHA256).Hash -eq $sentinelHashes[$m]){Remove-Item -LiteralPath $m}
 }
 if(Test-Path -LiteralPath $fixture){Remove-Item -LiteralPath $fixture}
 if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 35}
}
