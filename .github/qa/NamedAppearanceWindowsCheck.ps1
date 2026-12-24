# Real named-appearance UI fixture; isolated synthetic GitHub hosted account.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
 [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUiSha,
 [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
 [ValidateSet('en','ar')][string]$Language='en')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Requires pwsh -STA'}
$app=[IO.Path]::GetFullPath($App)
foreach($p in @(@('Ouzen.Desktop.UI.exe',$ExpectedUiSha),@('Ouzen.Desktop.Core.exe',$ExpectedCoreSha))){
 $f=Join-Path $app $p[0];if(!(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ine $p[1]){throw "Exact production identity mismatch $($p[0])"}
}
if(!(Test-Path (Join-Path $app 'OuzenDesktop.exe'))){throw 'Missing production launcher'}
$fixtureProfile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $fixtureProfile 'settings.json'
if((Test-Path $fixtureProfile) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Expected fresh disposable profile and no running Ouzen/organizer process'}
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms,System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
public static class AppearanceQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc call,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls,string title);
 [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
 public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static IntPtr[] Owned(uint pid){var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);return list.ToArray();}
 public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
$oldDpi=[AppearanceQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($oldDpi -eq [IntPtr]::Zero){throw 'Cannot establish screen pixel DPI context'}
function L([string]$en,[string]$ar){if($Language -eq 'ar'){$ar}else{$en}}
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=25){
 $end=[DateTime]::UtcNow.AddSeconds($seconds)
 while([DateTime]::UtcNow -lt $end){if(&$test){return};Start-Sleep -Milliseconds 200}
 throw $reason
}
function Exact-Proc([string]$name){
 $p=@(Get-Process -Name $name -ErrorAction SilentlyContinue)
 if(!$p.Count){return $null}
 if($p.Count -ne 1 -or !$p[0].Path -or ![string]::Equals($p[0].Path,(Join-Path $app "$name.exe"),[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected $name process"}
 return $p[0]
}
function Find-Owned([string]$value,[bool]$id=$false,[string]$control=''){
 $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){return}
 $property=if($id){[System.Windows.Automation.AutomationElement]::AutomationIdProperty}else{[System.Windows.Automation.AutomationElement]::NameProperty}
 $condition=[System.Windows.Automation.PropertyCondition]::new($property,$value)
 $found=[Collections.Generic.HashSet[string]]::new()
 foreach($h in [AppearanceQaNative]::Owned([uint32]$p.Id)){
  try{
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   $walker=[System.Windows.Automation.TreeWalker]::ControlViewWalker
   foreach($hit in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
    $e=$hit
    # WinUI text inside a button can carry the localized accessible name.
    # Resolve only name-based Button queries to their exact owned ancestor.
    if(!$id -and $control -eq 'Button'){
     for($depth=0;$depth -lt 5 -and $e -and $e.Current.ControlType.ProgrammaticName -ne 'ControlType.Button';$depth++){$e=$walker.GetParent($e)}
    }
    if(!$e -or $e.Current.ProcessId -ne $p.Id -or ($control -and $e.Current.ControlType.ProgrammaticName -ne "ControlType.$control")){continue}
    if(!$id -and $control -eq 'Button'){
     $belongs=$false;$check=$e
     for($depth=0;$depth -lt 30 -and $check;$depth++){if($check.Equals($root)){$belongs=$true;break};$check=$walker.GetParent($check)}
     if(!$belongs){continue}
    }
    $key=($e.GetRuntimeId() -join ':')
    if($found.Add($key)){$e}
   }
  }catch{}
 }
}
function Get-One([string]$name,[bool]$id=$false,[string]$type=''){
 $script:qae=$null
 Wait-For {
  $hits=@(Find-Owned $name $id $type | Where-Object {!$_.Current.IsOffscreen})
  if(!$hits.Count){return $false};if($hits.Count -ne 1){throw "Ambiguous actual control $name ($($hits.Count))"}
  $script:qae=$hits[0];return $true
 } "Actual owned control unavailable: $name"
 return $script:qae
}
function Invoke-Button([string]$name,[bool]$id=$false){
 # The expanded center offers actual persistent jump buttons. Use the same
 # navigation as a person instead of assuming an offscreen element can invoke.
 if($id){
  if($name -like 'Ouzen.Appearance.Preset.*'){Invoke-Button 'Ouzen.Appearance.Jump.Saved' $true}
  elseif($name -like 'Ouzen.Appearance.Accent.*' -or $name -like 'Ouzen.Appearance.Mode.*'){Invoke-Button 'Ouzen.Appearance.Jump.Theme' $true}
  elseif($name -in @('Ouzen.Appearance.Apply','Ouzen.Appearance.Cancel','Ouzen.Appearance.Restore')){Invoke-Button 'Ouzen.Appearance.Jump.Preview' $true}
 }
 $script:qap=$null
 Wait-For {
  $hits=@(Find-Owned $name $id 'Button')
  $usable=@(foreach($e in $hits){
   try{
    $pat=$null
    if($e.Current.IsEnabled -and $e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pat)){
     $scroll=$null;if($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)){try{$scroll.ScrollIntoView()}catch{}}
     [pscustomobject]@{Element=$e;Pattern=$pat}
    }
   }catch{}
  })
  if(!$usable.Count){return $false};if($usable.Count -ne 1){throw "Ambiguous enabled button $name"}
  $script:qap=$usable[0].Pattern;return $true
 } "No enabled actual owned InvokePattern: $name"
 $script:qap.Invoke();Start-Sleep -Milliseconds 350
}
function Exists([string]$name,[bool]$id=$false,[string]$type=''){return @(Find-Owned $name $id $type).Count -gt 0}
function New-Note([string]$id,[string]$type,[string]$name,[string]$text){
 return @{id=$id;type=$type;name=$name;text=$text;enabled=$false;x=32;y=40;size=15;width=292;height=246;items=@();face='studio';night=$false;radius=22;font='Harmattan';opacity=100;title=$true}
}
function Select-Actual([string]$id,[string]$label){
 if($id -eq 'Ouzen.Appearance.Palette'){Invoke-Button 'Ouzen.Appearance.Jump.Theme' $true}
 elseif($id -eq 'Ouzen.Appearance.ArabicFont'){Invoke-Button 'Ouzen.Appearance.Jump.Typography' $true}
 elseif($id -eq 'Ouzen.Appearance.Preset.Selector'){Invoke-Button 'Ouzen.Appearance.Jump.Saved' $true}
 $e=@(Find-Owned $id $true 'ComboBox')
 if($e.Count -ne 1){throw "Ambiguous or missing combo $id"}
 $s=$null
 if($e[0].TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$s)){try{$s.ScrollIntoView()}catch{}}
 $pat=$null
 if(!$e[0].TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$pat)){throw "No actual dropdown $id"}
 $pat.Expand()
 $script:choice=$null
 Wait-For {
  $usable=@(foreach($item in @(Find-Owned $label $false)){
   try{$sel=$null;if(!$item.Current.IsOffscreen -and $item.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sel)){$sel}}catch{}
  })
  if($usable.Count -eq 0){return $false};if($usable.Count -ne 1){throw "Ambiguous selection $label"}
  $script:choice=$usable[0];return $true
 } "No actual selection $label"
 $script:choice.Select();Start-Sleep -Milliseconds 500
}
function Combo-Has([string]$id,[string]$label){
 $e=@(Find-Owned $id $true 'ComboBox');if($e.Count -ne 1){return $false}
 $pat=$null
 if(!$e[0].TryGetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern,[ref]$pat)){return $false}
 return @($pat.Current.GetSelection()|Where-Object {$_.Current.Name -ceq $label}).Count -eq 1
}
function Name-Dialog([string]$value) {
 $e=Get-One 'Ouzen.Appearance.Preset.Name' $true 'Edit';$pat=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pat)){throw 'No actual name edit'}
 $pat.SetValue($value);if($pat.Current.Value -cne $value){throw 'Name entry failed'}
 Invoke-Button (L 'Save' 'حفظ')
}
# Read only the exact isolated fixture state that the genuine UI persists.
# Direct QA clients are deliberately excluded by the engine IPC policy.
function State {
 if(!(Exact-Proc 'Ouzen.Desktop.Core') -or !(Exact-Proc 'Ouzen.Desktop.UI')){throw 'Exact running candidate required for state read'}
 $expected=Join-Path $env:LOCALAPPDATA 'OuzenDesktop/settings.json'
 if([IO.Path]::GetFullPath($settings) -ine [IO.Path]::GetFullPath($expected)){throw 'Unexpected synthetic settings path'}
 foreach($p in @($fixtureProfile,$settings)){
  if(((Get-Item -LiteralPath $p).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Refusing redirected synthetic settings'}
 }
 $last=$null
 for($i=0;$i -lt 12;$i++){
  try{
   $raw=[IO.File]::ReadAllText($settings)
   $obj=$raw|ConvertFrom-Json -AsHashtable -Depth 50
   if($obj.schema -ne 1 -or $obj.lang -cne $Language){throw 'Unexpected synthetic settings schema or locale'}
   return $obj
  }catch{$last=$_;Start-Sleep -Milliseconds 120}
 }
 throw "Unable to read exact synthetic state after bounded atomic-write retries: $last"
}
function Stable-Scope {
 $s=State;$scope=[ordered]@{}
 foreach($k in @('widgets','docks','groups','walls','startup','githubUpdates','autoUpdates','organizerStartup','workspaceHotkeys','profile','automatic','timeAppearance','appShortcuts')){
  if($s.Contains($k)){$scope[$k]=$s[$k]}
 }
 # Core nlohmann::json writes object keys in sorted order, while the initial
 # PowerShell synthetic seed writes nested hashtable keys in arbitrary order.
 # Canonicalize object order only; array order and typed values remain exact.
 $canonical=($scope|ConvertTo-Json -Depth 40 -Compress)|python -c 'import json,sys; print(json.dumps(json.load(sys.stdin),sort_keys=True,separators=(",",":"),ensure_ascii=True,allow_nan=False))'
 if($LASTEXITCODE -ne 0){throw 'Could not canonicalize synthetic state scope'}
 return ($canonical -join "")
}
function Start-Candidate{
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-For {$u=Exact-Proc 'Ouzen.Desktop.UI';$u -and $u.MainWindowHandle -ne [IntPtr]::Zero -and (Exists 'Ouzen.Nav.settings' $true 'Button')} 'Actual settings navigation not ready' 75
 [AppearanceQaNative]::Focus((Exact-Proc 'Ouzen.Desktop.UI').MainWindowHandle)
 Invoke-Button 'Ouzen.Nav.settings' $true
 Invoke-Button (L 'Appearance' 'المظهر')
 Wait-For {Exists 'Ouzen.Appearance.Preset.Create' $true 'Button'} 'Named preset UI absent'
}
function Stop-Candidate{
 # Prove each original process before posting normal shutdown; while exits
 # are in flight Windows can still return a PID but no readable image path.
 $owned=@{}
 foreach($name in @('Ouzen.Desktop.Core','Ouzen.Desktop.UI')){
  $p=Exact-Proc $name
  if($p){$owned[$name]=@{Id=$p.Id;Path=(Join-Path $app "$name.exe");Started=$p.StartTime.ToUniversalTime().Ticks}}
 }
 $core=$owned['Ouzen.Desktop.Core']
 if($core){
  $h=[AppearanceQaNative]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
  if($h -eq [IntPtr]::Zero -or [AppearanceQaNative]::Pid($h) -ne $core.Id){throw 'Refusing foreign engine window'}
  if(![AppearanceQaNative]::PostMessageW($h,0x0010,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Normal owned core close failed'}
 }
 Wait-For {
  $remaining=$false
  foreach($name in @('Ouzen.Desktop.Core','Ouzen.Desktop.UI')){
   foreach($p in @(Get-Process -Name $name -ErrorAction SilentlyContinue)){
    $remaining=$true;$known=$owned[$name]
    if(!$known -or $p.Id -ne $known.Id){throw "Unexpected $name PID during shutdown"}
    $observedPath=$null;$observedStart=$null
    try{$observedPath=$p.Path}catch{}
    try{$observedStart=$p.StartTime.ToUniversalTime().Ticks}catch{}
    if($observedPath -and ![string]::Equals($observedPath,$known.Path,[StringComparison]::OrdinalIgnoreCase)){throw "Foreign $name path during shutdown"}
    if($null -ne $observedStart -and $observedStart -ne $known.Started){throw "Unexpected $name process replacement during shutdown"}
   }
  }
  # An original PID with a disappearing path is still present, NEVER success.
  !$remaining -and !(Test-Path -LiteralPath (Join-Path $fixtureProfile 'running.lock'))
 } 'Normal candidate exit timed out' 35
}
$db=Join-Path $fixtureProfile 'library.db'
function Assert-Db{
 if(!(Exact-Proc 'Ouzen.Desktop.UI') -or !(Exact-Proc 'Ouzen.Desktop.Core')){throw 'Exact running candidate required'}
 if(!(Test-Path -LiteralPath $db -PathType Leaf)){throw 'Fixture library missing'}
 foreach($p in @($fixtureProfile,$db)){if(((Get-Item -LiteralPath $p).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Refusing redirected fixture library'}}
}
function Presets{
 Assert-Db
 $code=@'
import sqlite3,sys,json,pathlib
p=pathlib.Path(sys.argv[1]).resolve(strict=True)
assert p.name=="library.db" and p.parent.name=="OuzenDesktop"
with sqlite3.connect(p.as_uri()+"?mode=ro",uri=True,timeout=3) as c:
 print(json.dumps({n:json.loads(v) for n,v in c.execute("SELECT name,content FROM saved WHERE kind='appearancePresets'")}))
'@
 $r=python -c $code $db;if($LASTEXITCODE){throw 'Fixture read failed'}
 return ($r|ConvertFrom-Json -AsHashtable)
}
function Modify-Synthetic([string]$key){
 Assert-Db
 if($key -cne $a){throw 'Only exact fixture record may be changed'}
 $code=@'
import sqlite3,json,pathlib,sys
p=pathlib.Path(sys.argv[1]).resolve(strict=True);name=sys.argv[2]
assert p.name=="library.db" and p.parent.name=="OuzenDesktop" and name.startswith("QA-")
with sqlite3.connect(p.as_uri()+"?mode=rw",uri=True,timeout=3) as c:
 row=c.execute("SELECT content FROM saved WHERE kind='appearancePresets' AND name=?",(name,)).fetchone()
 assert row is not None
 data=json.loads(row[0]);data["values"]["workspaceGlass"]=80 if data["values"].get("workspaceGlass")==88 else 88
 cur=c.execute("UPDATE saved SET content=? WHERE kind='appearancePresets' AND name=? AND content=?",(json.dumps(data,separators=(",",":")),name,row[0]))
 assert cur.rowcount==1
'@
 python -c $code $db $key
 if($LASTEXITCODE){throw 'Synthetic stale-record fixture failed'}
}
$palette='Ouzen.Appearance.Palette';$selector='Ouzen.Appearance.Preset.Selector';$create='Ouzen.Appearance.Preset.Create';$stage='Ouzen.Appearance.Preset.Stage';$rename='Ouzen.Appearance.Preset.Rename';$delete='Ouzen.Appearance.Preset.Delete';$cancel='Ouzen.Appearance.Cancel';$apply='Ouzen.Appearance.Apply';$restore='Ouzen.Appearance.Restore'
$g=L 'Graphite & Lime' 'جرافيت وليموني';$r=L 'Garnet' 'عنّابي';$c=L 'Cocoa' 'كاكاو'
$a='QA-A-'+[Guid]::NewGuid().ToString('N');$b='QA-B-'+[Guid]::NewGuid().ToString('N');$renamed='QA-R-'+[Guid]::NewGuid().ToString('N')
try{
 New-Item -ItemType Directory -Path $fixtureProfile|Out-Null
 $seed=@{schema=1;lang=$Language;theme='light';workspacePalette='graphite';profile='desktop';tray=$true;confirmExit=$true;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@((New-Note 'qa-note' 'notes' 'Synthetic note' 'fixture text'));docks=@();groups=@();rules=@();autoUpdates=$false;githubUpdates=$false}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Start-Candidate;$baseline=Stable-Scope
 foreach($pair in @(@($r,$a,'garnet'),@($c,$b,'cocoa'))){
  Select-Actual $palette $pair[0]
  Wait-For {Combo-Has $palette $pair[0]} 'Actual palette preview missing'
  Invoke-Button $create $true;Name-Dialog $pair[1]
  Wait-For {(Presets).Contains($pair[1])} 'Named preview not saved'
  if((Presets)[$pair[1]].values.workspacePalette -cne $pair[2] -or (State).workspacePalette -cne 'graphite'){throw 'Saved name must capture draft without applying'}
 }
 Invoke-Button $cancel $true
 Select-Actual $selector $a;Invoke-Button $stage $true
 Wait-For {Combo-Has $palette $r} 'Named preset did not stage visible palette'
 if((State).workspacePalette -cne 'graphite'){throw 'Stage changed persisted state'}
 Invoke-Button $cancel $true;Wait-For {Combo-Has $palette $g} 'Cancel failed to restore visible original'
 Select-Actual $selector $a;Invoke-Button $stage $true;Invoke-Button $apply $true
 Wait-For {(State).workspacePalette -ceq 'garnet'} 'Apply did not commit named appearance'
 Stop-Candidate;Start-Candidate
 Wait-For {Combo-Has $palette $r} 'Applied palette missing after restart'
 if((-not (Presets).Contains($a)) -or (-not (Presets).Contains($b))){throw 'Named presets unavailable after restart'}
 Select-Actual $selector $a;Invoke-Button $rename $true;Name-Dialog $b
 Wait-For {Exists (L 'Choose an unused name, up to 48 visible characters.' 'اختر اسمًا غير مستخدم وبحد أقصى ٤٨ حرفًا ظاهرًا.')} 'Collision warning not rendered'
 if((Presets).Count -ne 2){throw 'Collision changed records'}
 Invoke-Button $rename $true;Modify-Synthetic $a;$latestGlass=(Presets)[$a].values.workspaceGlass;Name-Dialog $renamed
 Wait-For {Exists (L 'The saved appearance changed. Select it again.' 'تغيّر المظهر المحفوظ. اختره مجددًا.')} 'Stale rename not reported'
 if((-not (Presets).Contains($a)) -or (Presets).Contains($renamed)){throw 'Stale rename changed identity'}
 Select-Actual $selector $a;Invoke-Button $rename $true;Name-Dialog $renamed
 Wait-For {(Presets).Contains($renamed)} 'Valid rename was not stored'
 if((Presets)[$renamed].values.workspaceGlass -ne $latestGlass){throw 'Rename discarded the latest stored appearance'}
 Select-Actual $selector $renamed;Invoke-Button $delete $true;Invoke-Button (L 'Cancel' 'إلغاء')
 if((-not (Presets).Contains($renamed))){throw 'Cancel deleted a preset'}
 Invoke-Button $delete $true;Invoke-Button (L 'Continue' 'متابعة')
 Wait-For {(-not (Presets).Contains($renamed))} 'Explicit delete did not remove selected preset'
 if((Presets).Count -ne 1 -or (-not (Presets).Contains($b)) -or (State).workspacePalette -cne 'garnet'){throw 'Delete affected current look or unrelated preset'}
 Invoke-Button $restore $true;Wait-For {(State).workspacePalette -ceq 'graphite'} 'Restore previous committed look failed'
 $afterScope=Stable-Scope
 if($afterScope -cne $baseline){
  # Emit exact changed JSON paths only, never field values.
  $diffCode=@'
import json,sys
a,b=map(json.loads,json.load(sys.stdin))
def diff(a,b,p):
 if type(a)!=type(b):
  yield p
 elif isinstance(a,dict):
  for k in sorted(set(a)|set(b)):
   q=p+"/"+k.replace("~","~0").replace("/","~1")
   if k not in a or k not in b: yield q
   else: yield from diff(a[k],b[k],q)
 elif isinstance(a,list):
  if len(a)!=len(b): yield p
  for i,(x,y) in enumerate(zip(a,b)): yield from diff(x,y,p+"/"+str(i))
 elif a!=b: yield p
print(",".join(diff(a,b,"")))
'@
  $changed=(ConvertTo-Json -InputObject @($baseline,$afterScope) -Compress)|python -c $diffCode
  if($LASTEXITCODE -ne 0){throw 'Named appearance mutated unrelated state; diagnostic failed'}
  throw "Named appearance mutated unrelated state paths: $changed"
 }
 Write-Host "PASS named appearance create/stage/cancel/apply/restart/collision/stale/rename/delete/restore and untouched scopes ($Language)"
}finally{
 try{Stop-Candidate}finally{[AppearanceQaNative]::SetThreadDpiAwarenessContext($oldDpi)|Out-Null}
}
