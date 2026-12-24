# Actual unified personalization center fixture, exact production UI/core, disposable hosted account.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
 [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUiSha,
 [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
 [ValidateSet('en','ar')][string]$Language='en', [string]$EvidenceDir='')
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
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom; }
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out Rect rect,int size);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 public static Rect Bounds(IntPtr h) {Rect r;if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(Rect)))==0&&r.Right>r.Left&&r.Bottom>r.Top)return r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("Window bounds unavailable");return r;}
 public static bool OwnsPoint(IntPtr h,int x,int y){var leaf=WindowFromPoint(new Point(x,y));return leaf==h||GetAncestor(leaf,2)==h;}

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
 Wait-For {Exists 'Ouzen.Appearance.Center' $true} 'Unified personalization center absent'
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

function Capture-Center([string]$name){
 if(!$EvidenceDir){return}
 $path=[IO.Path]::GetFullPath($EvidenceDir)
 $root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([IO.Path]::DirectorySeparatorChar)+[IO.Path]::DirectorySeparatorChar
 if(!$path.StartsWith($root,[StringComparison]::OrdinalIgnoreCase)){throw 'Evidence path must be a child of disposable runner temp'}
 if(!(Test-Path -LiteralPath $path)){New-Item -ItemType Directory -Path $path|Out-Null}
 if(((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Redirected evidence path refused'}
 $p=Exact-Proc 'Ouzen.Desktop.UI';$h=$p.MainWindowHandle
 [AppearanceQaNative]::Focus($h)
 Wait-For {[AppearanceQaNative]::GetForegroundWindow() -eq $h} 'Evidence target not foreground'
 Wait-For { @(Find-Owned 'Ouzen.Appearance.Center' $true |Where-Object {!$_.Current.IsOffscreen}).Count -eq 1} 'Actual appearance center not visible'
 Start-Sleep -Milliseconds 350
 $r=[AppearanceQaNative]::Bounds($h)
 $width=$r.Right-$r.Left;$height=$r.Bottom-$r.Top
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($width -lt 240 -or $height -lt 180 -or $r.Left -lt $virtual.Left -or $r.Top -lt $virtual.Top -or $r.Right -gt $virtual.Right -or $r.Bottom -gt $virtual.Bottom){throw 'Owned application frame outside disposable virtual screen'}
 for($y=1;$y -le 5;$y++){for($x=1;$x -le 5;$x++){
  if(![AppearanceQaNative]::OwnsPoint($h,($r.Left+[int]($width*$x/6.0)),($r.Top+[int]($height*$y/6.0)))){throw 'Evidence region is occluded'}
 }}
 $output=Join-Path $path ("$name-"+$Language.ToUpperInvariant()+".png")
 if(Test-Path -LiteralPath $output){throw 'Refuse replacing evidence'}
 $bitmap=[System.Drawing.Bitmap]::new($width,$height,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
 try{
  $g=[System.Drawing.Graphics]::FromImage($bitmap)
  try{$g.CopyFromScreen($r.Left,$r.Top,0,0,$bitmap.Size,[System.Drawing.CopyPixelOperation]::SourceCopy)}finally{$g.Dispose()}
  $colors=[Collections.Generic.HashSet[int]]::new()
  for($y=10;$y -lt $height-10;$y+=17){for($x=10;$x -lt $width-10;$x+=19){$null=$colors.Add($bitmap.GetPixel($x,$y).ToArgb())}}
  if($colors.Count -lt 30){throw 'Blank or implausible application evidence'}
  $bitmap.Save($output,[System.Drawing.Imaging.ImageFormat]::Png)
 }finally{$bitmap.Dispose()}
 Write-Host "Captured real appearance center $name ($Language), SHA256 $((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash)"
}
function Center {
 (Exists 'Ouzen.Appearance.Center' $true) -and (Exists 'Ouzen.Appearance.WidgetsUnchanged' $true) -and
 (Exists 'Ouzen.Appearance.FontSpecimen' $true) -and (Exists 'Ouzen.Appearance.PreviewAccent' $true) -and
 (Exists 'Ouzen.Appearance.WidgetMock.Clock' $true) -and (Exists 'Ouzen.Appearance.WidgetMock.Focus' $true)
}
function Accent-Is([string]$value){
 $hits=@(Find-Owned 'Ouzen.Appearance.PreviewAccent' $true)
 return $hits.Count -eq 1 -and $hits[0].Current.Name -ceq $value
}
function Toggle-Actual([string]$id){
 if($id -eq 'Ouzen.Appearance.ReduceMotion'){Invoke-Button 'Ouzen.Appearance.Jump.Layout' $true}
 $hits=@(Find-Owned $id $true)
 $usable=@(foreach($e in $hits){
  try{$t=$null;if($e.Current.IsEnabled -and $e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$t)){$t}}catch{}
 })
 if($usable.Count -ne 1){throw "Expected one real toggle: $id"}
 $usable[0].Toggle()
 Start-Sleep -Milliseconds 450
}
function Assert-Unchanged([string]$baseline){
 if((Stable-Scope) -cne $baseline){throw 'Appearance center changed independent native widget, dock or other unrelated settings'}
}
$palette='Ouzen.Appearance.Palette';$cancel='Ouzen.Appearance.Cancel';$apply='Ouzen.Appearance.Apply'
$font='Ouzen.Appearance.ArabicFont'
$sg=L 'Segoe UI (system)' 'Segoe UI (النظام)'
$g=L 'Graphite & Lime' 'جرافيت وليموني';$r=L 'Garnet' 'عنّابي'
$t=L 'Applied interface theme' 'ثيم الواجهة المطبّق'
try{
 New-Item -ItemType Directory -Path $fixtureProfile|Out-Null
 $note=New-Note 'qa-note' 'notes' 'Synthetic note' 'fixture text'
 $note.bg='#192433';$note.fg='#F1F2F3';$note.accent='#00AF88'
 $seed=@{schema=1;lang=$Language;theme='Ouzen Blue';appearance='light';workspacePalette='graphite';accent='#287EFF';arabicTypeface='harmattan';reduceMotion=$false;profile='desktop';tray=$true;confirmExit=$true;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@($note);docks=@();groups=@();rules=@();autoUpdates=$false;githubUpdates=$false}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Start-Candidate
 $baseline=Stable-Scope
 Wait-For {Center} 'Actual appearance preview controls missing'
 Capture-Center 'Personalization-Center'
 # The Personalization page is a second actual route to the same center.
 Invoke-Button 'Ouzen.Nav.personal' $true;Invoke-Button 'Ouzen.Personal.OpenAppearance' $true
 Wait-For {Center} 'Personalization shortcut did not open center'
 Select-Actual $palette $r
 Invoke-Button 'Ouzen.Appearance.Accent.#8244D5' $true
 Wait-For {Accent-Is '#8244D5'} 'Effective accent did not appear in actual mock preview'
 Select-Actual $font $sg
 Wait-For {Combo-Has $font $sg} 'Real selected font not represented in appearance center'
 if((State).workspacePalette -cne 'graphite' -or (State).accent -cne '#287EFF' -or (State).arabicTypeface -cne 'harmattan'){throw 'Preview persisted before Apply'}
 Assert-Unchanged $baseline
 Invoke-Button $cancel $true
 Wait-For {(Combo-Has $palette $g) -and (Accent-Is '#E9FF53')} 'Cancel did not restore actual preview'
 # Real apply, including reduced motion preference. This tests persisted settings,
 # not intermediate animation trajectories or physical monitor frame rate.
 Select-Actual $palette $r
 Invoke-Button 'Ouzen.Appearance.Accent.#8244D5' $true
 Select-Actual $font $sg
 Toggle-Actual 'Ouzen.Appearance.ReduceMotion'
 Invoke-Button $apply $true
 Wait-For {$s=State;$s.workspacePalette -ceq 'garnet' -and $s.accent -ceq '#8244D5' -and $s.arabicTypeface -ceq 'segoe' -and $s.reduceMotion} 'Appearance Apply did not persist exact choices'
 Assert-Unchanged $baseline
 # Theme gallery staging uses the same UI and does not recolor widgets.
 Invoke-Button 'Ouzen.Nav.themes' $true
 Invoke-Button 'Ouzen.Theme.OpenAppearance' $true
 Wait-For {(Center) -and (Combo-Has $palette $t)} 'Themes shortcut did not stage selected theme'
 if((State).workspacePalette -cne 'garnet'){throw 'Theme preview was committed early'}
 Assert-Unchanged $baseline
 Invoke-Button 'Ouzen.Nav.home' $true
 Invoke-Button 'Ouzen.Nav.settings' $true
 Invoke-Button (L 'Appearance' 'المظهر')
 Wait-For {(Combo-Has $palette $r) -and (Accent-Is '#8244D5')} 'Leaving preview did not restore saved appearance'
 Stop-Candidate;Start-Candidate
 Wait-For {(Combo-Has $palette $r) -and (Combo-Has $font $sg) -and (Accent-Is '#8244D5')} 'Applied personalization missing after restart'
 Assert-Unchanged $baseline
 Capture-Center 'Personalization-Center-Applied'
 Write-Host "PASS unified personalization routes, actual preview, cancel, apply, page-leave, restart and customized widget preservation ($Language)"
}finally{
 try{Stop-Candidate}finally{[AppearanceQaNative]::SetThreadDpiAwarenessContext($oldDpi)|Out-Null}
}
