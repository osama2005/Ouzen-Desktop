# Real uninstrumented desktop layout editor UI on a fresh disposable GitHub-hosted Windows account.
# Run pwsh -STA -File DesktopMapWindowsCheck.ps1 ...; workflow verifies whole portable ZIP first.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUiSha,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
      [Parameter(Mandatory)][string]$Source,
      [Parameter(Mandatory)][string]$Output,
      [ValidateSet('en','ar')][string]$Language='en',[switch]$CheckFence)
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
$proj=Join-Path $source 'Ouzen.Desktop.Tests/DesktopMapFixtures/DesktopMapFixtures.csproj'
dotnet run --project $proj -c Release
if($LASTEXITCODE){throw 'Desktop-map pure fixture failed'}
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms,System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class MapQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc call,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int count);
 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 public static void CloseOwnedEngine(uint pid){
  var matches=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid){var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);if(name.ToString()=="Ouzen.Desktop.Engine")matches.Add(h);}return true;},IntPtr.Zero);
  if(matches.Count!=1||!PostMessage(matches[0],0x0010,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("Exact owned engine normal close unavailable");
 }
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}}public int Height{get{return Bottom-Top;}}}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern int GetSystemMetrics(int metric);
 public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("Window rectangle unavailable");return r;}
 public static int Dpi(IntPtr h){return (int)GetDpiForWindow(h);}
 public static Rect[] PanelRects(uint pid){
  var result=new List<Rect>();foreach(var h in Owned(pid)){
   var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);
   if(name.ToString()=="OuzenPanel")result.Add(Bounds(h));
  }return result.ToArray();
 }
 public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static IntPtr[] Owned(uint pid){var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);return list.ToArray();}
 public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
$oldDpi=[MapQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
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
 foreach($h in [MapQaNative]::Owned([uint32]$p.Id)){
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
function Exit-Owned {
 $c=Exact-Proc 'Ouzen.Desktop.Core';if(!$c){return}
 $u=Exact-Proc 'Ouzen.Desktop.UI'
 [MapQaNative]::CloseOwnedEngine([uint32]$c.Id)
 if(!$c.WaitForExit(20000)){throw 'Native engine did not close gracefully'}
 if($u -and !$u.WaitForExit(15000)){throw 'Actual UI did not close normally'}
}
function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable}
function Read-Item([string]$kind,[string]$id){
 $all=@((State)[$kind]|Where-Object {$_.id-ceq$id});if($all.Count-ne1){throw "Ambiguous fixture $id"};return $all[0]
}
function Native-Rects {
 return @([MapQaNative]::PanelRects([uint32](Exact-Proc 'Ouzen.Desktop.Core').Id))
}
function Geometry-Key($r) {return "$($r.Left),$($r.Top),$($r.Width),$($r.Height)"}
function Verify-NativeMove($before,[string]$label) {
 $now=@(Native-Rects)
 if($now.Count-ne$before.Count){throw "Visible native panel count changed $label"}
 $old=@($before|ForEach-Object {Geometry-Key $_}|Sort-Object)
 $new=@($now|ForEach-Object {Geometry-Key $_}|Sort-Object)
 if(($old-join ';')-ceq($new-join ';')){throw "Actual native HWND positions did not change $label"}
}
function Select-MapItem([string]$label) {
 $e=Get-One 'Ouzen.DesktopMap.Item' $true 'ComboBox'
 $pattern=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$pattern)){throw 'Actual item selector has no expand pattern'}
 $pattern.Expand()
 $row=Get-One $label $false 'ListItem'
 $select=$null
 if(!$row.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$select)){throw 'Actual item selector list has no selection pattern'}
 $select.Select()
 Start-Sleep -Milliseconds 250
 if($pattern.Current.ExpandCollapseState -eq [System.Windows.Automation.ExpandCollapseState]::Expanded){$pattern.Collapse()}
}
function Capture-Actual([string]$label){
 if(-not ('MapQaCaptureFocus' -as [type])){
  Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class MapQaCaptureFocus {
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 static void Verify(IntPtr h,uint expected){uint actual;GetWindowThreadProcessId(h,out actual);if(h==IntPtr.Zero||actual!=expected)throw new InvalidOperationException("Wrong capture HWND owner");}
 public static bool Raise(IntPtr h,uint expected){Verify(h,expected);if((GetWindowLong(h,-20)&8)!=0)return false;if(!SetWindowPos(h,new IntPtr(-1),0,0,0,0,0x13))throw new InvalidOperationException("Owned foreground raise failed");return true;}
 public static void Restore(IntPtr h,uint expected){Verify(h,expected);if(!SetWindowPos(h,new IntPtr(-2),0,0,0,0,0x13))throw new InvalidOperationException("Owned foreground restoration failed");}
}
'@
 }
 $p=Exact-Proc 'Ouzen.Desktop.UI';$p.Refresh();$main=$p.MainWindowHandle
 if($main-eq[IntPtr]::Zero-or[MapQaNative]::Pid($main)-ne$p.Id){throw 'Exact capture main HWND unavailable'}
 $raised=$false;$saved=$false;$last='no geometry';$path=Join-Path $output "$label-$Language.png"
 function Has-Rect($outer,$inner){return !$outer.IsEmpty-and!$inner.IsEmpty-and$inner.Left-ge($outer.Left-2)-and$inner.Top-ge($outer.Top-2)-and$inner.Right-le($outer.Right+2)-and$inner.Bottom-le($outer.Bottom+2)}
 function Owned-Pixels([int]$x,[int]$y,[int]$w,[int]$h){
  if([MapQaNative]::Pid([MapQaNative]::GetForegroundWindow())-ne$p.Id){return $false}
  foreach($fx in @(0.07,0.25,0.5,0.75,0.93)){foreach($fy in @(0.07,0.25,0.5,0.75,0.93)){
   $point=[MapQaNative+Point]::new(($x+[int]($fx*$w)),($y+[int]($fy*$h)))
   if([MapQaNative]::Pid([MapQaNative]::WindowFromPoint($point))-ne$p.Id){return $false}
  }}
  return $true
 }
 try{
  for($attempt=1;$attempt-le8-and!$saved;$attempt++){
   try{
    if($attempt-eq4){$raised=[MapQaCaptureFocus]::Raise($main,[uint32]$p.Id)}
    [MapQaNative]::Focus($main);Start-Sleep -Milliseconds 650
    $summary=Get-One 'Ouzen.DesktopMap.Summary' $true
    $apply=Get-One (L 'Apply layout' 'تطبيق التخطيط') $false 'Button'
    $close=Get-One (L 'Cancel' 'إلغاء') $false 'Button'
    foreach($el in @($summary,$apply,$close)){if($el.Current.ProcessId-ne$p.Id-or$el.Current.IsOffscreen-or$el.Current.BoundingRectangle.IsEmpty){throw 'Capture modal evidence not visible'}}
    $sr=$summary.Current.BoundingRectangle;$ar=$apply.Current.BoundingRectangle;$cr=$close.Current.BoundingRectangle
    $full=[MapQaNative]::Bounds($main);$rect=$null;$fallback=$null
    $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker;$e=$summary
    for($i=0;$i-lt20-and$e;$i++){
     if($e.Current.ProcessId-ne$p.Id){break};$r=$e.Current.BoundingRectangle
     if(!$r.IsEmpty-and$r.Width-ge300-and$r.Height-ge250-and$r.Width-lt($full.Width-12)-and(Has-Rect $r $sr)-and(Has-Rect $r $ar)-and(Has-Rect $r $cr)){
      if(!$fallback){$fallback=$r}
      if($e.Current.AutomationId-ceq'Ouzen.DesktopMap.Dialog'-or$e.Current.ClassName-match'ContentDialog'){$rect=$r;break}
     }
     $e=$walker.GetParent($e)
    }
    if(!$rect){$rect=$fallback}
    if(!$rect){
     $title=if($label-eq'desktop-map-manual'){L 'Desktop Layout Studio · Manual layout' 'استوديو ترتيب سطح المكتب · ترتيب يدوي'}else{L 'Desktop Layout Studio · Study' 'استوديو ترتيب سطح المكتب · الدراسة'}
     $titleEl=Get-One $title
     if($titleEl.Current.ProcessId-ne$p.Id-or$titleEl.Current.IsOffscreen){throw 'Exact modal title unavailable'}
     $tr=$titleEl.Current.BoundingRectangle
     $edges=@($sr,$ar,$cr,$tr)
     $left=($edges|ForEach-Object Left|Measure-Object -Minimum).Minimum-8;$top=($edges|ForEach-Object Top|Measure-Object -Minimum).Minimum-8
     $right=($edges|ForEach-Object Right|Measure-Object -Maximum).Maximum+8;$bottom=($edges|ForEach-Object Bottom|Measure-Object -Maximum).Maximum+8
     $rect=[System.Windows.Rect]::new($left,$top,$right-$left,$bottom-$top)
    }
    $work=[Windows.Forms.Screen]::FromHandle($main).WorkingArea
    $x=[int][Math]::Ceiling([Math]::Max($rect.Left,[Math]::Max($work.Left,$full.Left+3)))
    $y=[int][Math]::Ceiling([Math]::Max($rect.Top,[Math]::Max($work.Top,$full.Top+3)))
    $w=[int][Math]::Floor([Math]::Min($rect.Right,[Math]::Min($work.Right,$full.Right-3)))-$x
    $h=[int][Math]::Floor([Math]::Min($rect.Bottom,[Math]::Min($work.Bottom,$full.Bottom-3)))-$y
    if($w-lt300-or$h-lt250){throw "Actual modal capture geometry too small: $w x $h"}
    $crop=[System.Windows.Rect]::new($x,$y,$w,$h)
    if(!(Has-Rect $crop $sr)-or!(Has-Rect $crop $ar)-or!(Has-Rect $crop $cr)){throw 'Modal crop omits required on-screen evidence'}
    if(!(Owned-Pixels $x $y $w $h)){throw "Candidate modal obscured at $x,$y $w x $h (foreground $([MapQaNative]::Pid([MapQaNative]::GetForegroundWindow())))"}
    $bmp=[Drawing.Bitmap]::new($w,$h);$g=[Drawing.Graphics]::FromImage($bmp)
    try{
     $g.CopyFromScreen($x,$y,0,0,$bmp.Size)
     if(!(Owned-Pixels $x $y $w $h)-or!(Exists 'Ouzen.DesktopMap.Summary' $true)){throw 'Candidate modal changed during capture'}
     $bmp.Save($path,[Drawing.Imaging.ImageFormat]::Png)
    }finally{$g.Dispose();$bmp.Dispose()}
    if((Get-Item -LiteralPath $path).Length-lt5000){Remove-Item -LiteralPath $path;throw 'Actual modal capture too small'}
    $saved=$true;Write-Host "Captured actual candidate modal $label $Language ($w x $h)"
   }catch{$last=$_.Exception.Message;Write-Warning "Capture attempt $attempt : $last";Start-Sleep -Milliseconds 350}
  }
  if(!$saved){throw "Screenshot blocker: $last"}
 }finally{if($raised){[MapQaCaptureFocus]::Restore($main,[uint32]$p.Id)}}
}
function Open-Map([string]$id='Ouzen.DesktopMap.Open') {
 Invoke-Button $id $true
 Get-One 'Ouzen.DesktopMap.Summary' $true|Out-Null
}
function Cancel-Map {
 Invoke-Button (L 'Cancel' 'إلغاء')
 Wait-For {!(Exists 'Ouzen.DesktopMap.Summary' $true)} 'Layout preview did not close'
}
function Apply-Map {
 Invoke-Button (L 'Apply layout' 'تطبيق التخطيط')
 Wait-For {!(Exists 'Ouzen.DesktopMap.Summary' $true)} 'Layout preview did not close after apply'
}
function Undo-Map {
 Invoke-Button 'Ouzen.DesktopMap.Undo' $true
 Invoke-Button (L 'Continue' 'متابعة')
 Start-Sleep -Milliseconds 650
}
function Peco([string[]]$arguments) {
 $exe=Join-Path $app 'OrganizerEngine\pecofence-cli.exe'
 $actual=@(Get-Process pecofence -ErrorAction SilentlyContinue)
 if($actual.Count-ne1-or$actual[0].Path-ine(Join-Path $app 'OrganizerEngine\pecofence.exe')){throw 'Expected only exact embedded organizer process'}
 $statusRaw=& $exe --ascii --compact --timeout 12000 status
 if($LASTEXITCODE){throw 'Embedded organizer status failed'}
 $st=$statusRaw|ConvertFrom-Json
 if($st.pid-ne$actual[0].Id-or$st.configPath-ine(Join-Path $profile 'OrganizerEngine\config.json')){throw 'Unexpected organizer identity/configuration'}
 $raw=& $exe --ascii --compact --timeout 12000 @arguments
 if($LASTEXITCODE){throw "Organizer fixture command failed: $($arguments[0]) $($arguments[1])"}
 return ($raw-join "`n"|ConvertFrom-Json)
}
function Fence-Live([string]$title){
 $rows=@(Peco @('fence','list'))
 $f=@($rows|Where-Object title -eq $title)
 if($f.Count-ne1){throw 'Synthetic fence missing or ambiguous'}
 return $f[0]
}
$primaryError=$null
try{
 New-Item -ItemType Directory -Path $profile|Out-Null
 $fixtureGroup=@{id='map-group';type='group';name='Map Group';enabled=$true;x=50;y=244;width=205;height=120;items=@();locked=$false}
 $fixtureClock=@{id='map-clock';type='clock';name='Map Clock';enabled=$true;x=340;y=120;width=200;height=110;face='studio';autoGrid=$false}
 $fixtureLocked=@{id='map-locked';type='notes';name='Map Fixed';enabled=$true;x=40;y=40;width=190;height=110;locked=$true;face='studio';text="Synthetic only"}
 $fixtureDock=@{id='map-dock';type='dock';name='Map Dock';enabled=$true;side='bottom';edge=18;icon=32;spacing=12;items=@((Join-Path $env:WINDIR 'explorer.exe'));replaceBar=$false;autohide=$false}
 $seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$false;hideIcons=$false;organizerStartup=$false;
  githubUpdates=$false;autoUpdates=$false;startup=$false;automatic=$false;walls=@{};rules=@();widgets=@($fixtureClock,$fixtureLocked);docks=@($fixtureDock);groups=@($fixtureGroup)}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full','groups'|Out-Null
 Wait-For {(Exact-Proc 'Ouzen.Desktop.UI')-and(Test-Path (Join-Path $profile 'ui.log'))-and(Select-String -LiteralPath (Join-Path $profile 'ui.log') -SimpleMatch 'Library ready,' -Quiet)} 'Actual UI failed to start' 75
 $p=Exact-Proc 'Ouzen.Desktop.UI';$p.Refresh();[MapQaNative]::Focus($p.MainWindowHandle);Start-Sleep -Milliseconds 1000
 Invoke-Button 'Ouzen.Nav.groups' $true
 Get-One 'Ouzen.DesktopMap.Open' $true 'Button'|Out-Null
 Wait-For {@(Native-Rects).Count-eq4} 'Native synthetic card count mismatch'
 $original=@(Native-Rects)
 $originalHash=(Get-FileHash -LiteralPath $settings).Hash
 Open-Map
 Select-MapItem (L 'Widget · Map Clock' 'ويدجت · Map Clock')
 Invoke-Button 'Ouzen.DesktopMap.Right' $true
 if((Get-FileHash -LiteralPath $settings).Hash-ne$originalHash){throw 'Preview wrote settings'}
 Capture-Actual 'desktop-map-manual'
 Cancel-Map
 if((Get-FileHash -LiteralPath $settings).Hash-ne$originalHash){throw 'Cancel wrote settings'}
 if((@((Native-Rects)|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')-ne(@($original|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')){throw 'Cancel moved actual native windows'}
 Write-Host 'PASS actual manual preview and cancel; original file and native geometry unchanged'
 Open-Map;Select-MapItem (L 'Widget · Map Clock' 'ويدجت · Map Clock');Invoke-Button 'Ouzen.DesktopMap.Right' $true
 Apply-Map
 Wait-For {(Read-Item 'widgets' 'map-clock').x-eq364} 'Actual widget nudge not persisted'
 Verify-NativeMove $original 'manual widget apply'
 if((Read-Item 'widgets' 'map-locked').x-ne40-or(Read-Item 'widgets' 'map-locked').text-ne'Synthetic only'){throw 'Locked fixture changed'}
 Undo-Map
 Wait-For {(Read-Item 'widgets' 'map-clock').x-eq340} 'Guarded native undo did not restore prior widget placement'
 if((@((Native-Rects)|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')-ne(@($original|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')){throw 'Undo did not restore exact original native geometry'}
 Write-Host 'PASS actual UI widget placement and guarded undo; physical rectangle restored'
 Open-Map;Select-MapItem (L 'Panel · Map Group' 'مجموعة · Map Group');Invoke-Button 'Ouzen.DesktopMap.Right' $true;Apply-Map
 Wait-For {(Read-Item 'groups' 'map-group').x-eq74} 'Actual group placement not saved'
 Undo-Map;Wait-For {(Read-Item 'groups' 'map-group').x-eq50} 'Actual group undo not restored'
 Open-Map;Select-MapItem (L 'Dock · Map Dock' 'الشريط · Map Dock');Invoke-Button 'Ouzen.DesktopMap.Up' $true;Apply-Map
 Wait-For {(Read-Item 'docks' 'map-dock').side-eq'top'} 'Floating dock snap not persisted'
 Undo-Map;Wait-For {(Read-Item 'docks' 'map-dock').side-eq'bottom'} 'Floating dock undo not restored'
 Write-Host 'PASS actual UI legacy panel and floating dock placement plus guarded undo'
 foreach($mode in @('study','work','gaming','minimal')){
  $hash=(Get-FileHash -LiteralPath $settings).Hash
  Open-Map "Ouzen.DesktopMap.Template.$mode"
  if($mode-eq'study'){Capture-Actual 'desktop-map-template'}
  Cancel-Map
  if((Get-FileHash -LiteralPath $settings).Hash-ne$hash){throw "Preview of template $mode wrote settings"}
 }
 $before=@(Native-Rects)
 Open-Map 'Ouzen.DesktopMap.Template.work';Apply-Map
 Verify-NativeMove $before 'work template'
 if((Read-Item 'widgets' 'map-locked').x-ne40-or(Read-Item 'widgets' 'map-locked').text-ne'Synthetic only'-or
    (Read-Item 'docks' 'map-dock').items[0]-ine$fixtureDock.items[0]){throw 'Template changed locked widget or dock content'}
 Undo-Map
 Wait-For {(Read-Item 'widgets' 'map-clock').x-eq340-and(Read-Item 'groups' 'map-group').x-eq50-and(Read-Item 'docks' 'map-dock').side-eq'bottom'} 'Template undo incomplete'
 Write-Host 'PASS all four actual template previews cancel without writes; Work template applies physical placement, preserves contents and can undo'
 if($CheckFence){
  # Native map, snapshots, and four real templates passed above. Start the
  # embedded organizer by its ordinary saved startup option on the same
  # disposable profile. The old UIA activation label was inaccessible in
  # both languages; this uses no product test hooks or direct core IPC.
  Exit-Owned
  Wait-For {!(Exact-Proc 'Ouzen.Desktop.Core')-and!(Exact-Proc 'Ouzen.Desktop.UI')-and!(Get-Process pecofence -ErrorAction SilentlyContinue)-and!(Test-Path (Join-Path $profile 'running.lock'))} 'Synthetic candidate did not close before startup fixture' 25
  $next=State
  $next.organizerStartup=$true
  [IO.File]::WriteAllText($settings,($next|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
  Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full','groups'|Out-Null
  Wait-For {(Exact-Proc 'Ouzen.Desktop.UI')-and(Get-Process pecofence -ErrorAction SilentlyContinue)} 'Exact candidate did not start the embedded organizer from saved startup setting' 75
  Wait-For {try{$m=@(Peco @('monitor','list'));return @($m|Where-Object primary -eq $true).Count-eq1}catch{return $false}} 'Owned PecoFence startup/monitor status not ready' 60
  $p=Exact-Proc 'Ouzen.Desktop.UI';$p.Refresh();[MapQaNative]::Focus($p.MainWindowHandle)
  Invoke-Button 'Ouzen.Nav.groups' $true
  Get-One 'Ouzen.DesktopMap.Open' $true 'Button'|Out-Null
  Write-Host 'PASS actual embedded organizer loaded by ordinary saved startup option on synthetic profile; activation button not exercised in this lane'
  # The brand-new desktop-style inbox can cover the full work area. Choose
  # its supported ordinary panel presentation explicitly on the synthetic
  # profile; no files are deleted, no real user config is touched. Measure
  # free space against real visible Peco and Ouzen window rectangles.
  $inboxes=@((Peco @('fence','list'))|Where-Object kind -eq 'inbox')
  foreach($inbox in $inboxes){
   if($inbox.desktopLayout){$null=Peco @('fence','set',[string]$inbox.id,'desktopLayout','false')}
  }
  if(@((Peco @('fence','list'))|Where-Object {$_.kind-eq'inbox'-and$_.desktopLayout}).Count){throw 'Synthetic inbox did not switch to ordinary panel layout'}
  $title='Ouzen-Map-Fence-'+[Guid]::NewGuid().ToString('N')
  $null=Peco @('fence','create','--title',$title)
  $f=Fence-Live $title
  $fenceId=[string]$f.id
  $null=Peco @('fence','set',$fenceId,'autoHeight','false')
  $null=Peco @('fence','set',$fenceId,'locked','false')
  $null=Peco @('fence','set',$fenceId,'hideWhenEmpty','false')
  $null=Peco @('fence','set',$fenceId,'expandUpward','false')
  $mon=@((Peco @('monitor','list'))|Where-Object primary -eq $true)
  if($mon.Count-ne1-or!$mon[0].workArea-or[int]$mon[0].dpi-lt48-or[int]$mon[0].dpi-gt768){throw 'Exact Peco primary work area/DPI unavailable'}
  $work=$mon[0].workArea
  $step=[int][Math]::Round(24*[double]$mon[0].dpi/96,[MidpointRounding]::AwayFromZero)
  $width=[int][Math]::Round(240*[double]$mon[0].dpi/96,[MidpointRounding]::AwayFromZero)
  $height=[int][Math]::Round(160*[double]$mon[0].dpi/96,[MidpointRounding]::AwayFromZero)
  function Test-FreeFenceRect($r,$blocks,[int]$gap=8){
   if($r.x-lt$work.x-or$r.y-lt$work.y-or($r.x+$r.w)-gt($work.x+$work.w)-or($r.y+$r.h)-gt($work.y+$work.h)){return $false}
   foreach($b in $blocks){
    if($r.x-lt($b.x+$b.w+$gap)-and($r.x+$r.w+$gap)-gt$b.x-and$r.y-lt($b.y+$b.h+$gap)-and($r.y+$r.h+$gap)-gt$b.y){return $false}
   }
   return $true
  }
  function Read-FenceBlocks {
   foreach($r in @(Native-Rects)){[pscustomobject]@{x=$r.Left;y=$r.Top;w=$r.Width;h=$r.Height}}
   foreach($row in @(Peco @('fence','list'))){
    if($row.id-ne$fenceId-and!$row.tabHost-and$row.windowRect-and$row.windowRect.w-gt0-and$row.windowRect.h-gt0){$row.windowRect}
   }
  }
  $blocks=@(Read-FenceBlocks)
  $seededFence=$null
  :slots for($y=[int]$work.y+16;$y+$height+$step-le$work.y+$work.h-16;$y+=32){
   for($x=[int]$work.x+16;$x+$width-le$work.x+$work.w-16;$x+=32){
    $swept=[pscustomobject]@{x=$x;y=$y;w=$width;h=$height+$step}
    if(!(Test-FreeFenceRect $swept $blocks)){continue}
    $null=Peco @('fence','move',$fenceId,'--rect',"$x,$y,$width,$height")
    $probe=Fence-Live $title
    $r=$probe.windowRect
    if(!$r-or!$probe.rect-or$r.x-ne$probe.rect.x-or$r.y-ne$probe.rect.y-or$r.w-ne$probe.rect.w-or$r.h-ne$probe.rect.h){continue}
    $actualSweep=[pscustomobject]@{x=$r.x;y=$r.y;w=$r.w;h=$r.h+$step}
    if($probe.locked-or$probe.rolledUp-or$probe.autoHeight-or$probe.bottomAnchored-or$probe.expandUpward-or$probe.tabHost-or@($probe.tabs).Count-or!(Test-FreeFenceRect $actualSweep @(Read-FenceBlocks))){continue}
    $seededFence=$probe;break slots
   }
  }
  if(!$seededFence){throw 'No measured collision-free Peco panel position for exact down-nudge on this hosted display'}
  $origin=$seededFence.windowRect
  $expectedY=[int]$origin.y+$step
  Write-Host "Synthetic visible Peco panel verified at $($origin.x),$($origin.y),$($origin.w),$($origin.h); requested nudge $step physical px"
  Open-Map;Select-MapItem ((L 'Fence · ' 'لوحة PecoFence · ')+$title)
  Invoke-Button 'Ouzen.DesktopMap.Down' $true;Apply-Map
  Wait-For {$r=(Fence-Live $title).windowRect;return $r.x-eq$origin.x-and$r.y-eq$expectedY-and$r.w-eq$origin.w-and$r.h-eq$origin.h} 'Actual PecoFence map nudge did not achieve exact visible geometry'
  Undo-Map
  Wait-For {$r=(Fence-Live $title).windowRect;return $r.x-eq$origin.x-and$r.y-eq$origin.y-and$r.w-eq$origin.w-and$r.h-eq$origin.h} 'PecoFence guarded undo did not restore exact original geometry'
  Write-Host 'PASS single embedded real ordinary standalone fence movement through map and independent undo; default desktop-style inbox not moved'
 }
 Write-Host "PASS Desktop Map fixture ($Language). Multi-monitor mixed-DPI topology covered by pure fixtures; actual hosted display arrangement not changed. Keyboard alternative exercised; physical pointer drag not synthesized."
}catch{$primaryError=$_;throw}finally{
 try{if(Exact-Proc 'Ouzen.Desktop.Core'){Exit-Owned}}catch{Write-Warning "Candidate cleanup blocker: $($_.Exception.Message)";if(!$primaryError){throw}}
 [void][MapQaNative]::SetThreadDpiAwarenessContext($oldDpi)
}
