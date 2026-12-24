# Actual product UI, not the opt-in in-process test. Fresh disposable Windows runner only.
# Run separate fresh runner for each language using Windows PowerShell 5.1 or pwsh on Windows.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[ValidateSet('en','ar')][string]$Language='en',[string]$EvidenceDir='')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Hosted interactive runner only'}
$app=[IO.Path]::GetFullPath($App)
if($EvidenceDir){
 $EvidenceDir=[IO.Path]::GetFullPath($EvidenceDir)
 $runnerRoot=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([IO.Path]::DirectorySeparatorChar)+[IO.Path]::DirectorySeparatorChar
 if(!$EvidenceDir.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase)){throw 'Evidence must be a disposable RUNNER_TEMP child'}
 # No arbitrary redirected output or overwrite. Allow a precreated empty
 # output directory, but refuse reparse points along the complete child path.
 $cursor=$EvidenceDir
 while($cursor.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase)){
  if(Test-Path -LiteralPath $cursor){
   $item=Get-Item -LiteralPath $cursor -Force
   if(!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Evidence output has a non-directory or linked component'}
  }
  $cursor=[IO.Path]::GetDirectoryName($cursor)
 }
 if(!(Test-Path -LiteralPath $EvidenceDir)){New-Item -ItemType Directory -Path $EvidenceDir|Out-Null}
 Add-Type -AssemblyName System.Drawing
 Add-Type -AssemblyName System.Windows.Forms
}
$state=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
if((Test-Path -LiteralPath $state) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,pecofence -ErrorAction SilentlyContinue)){throw 'Expected fresh dedicated test profile and no existing process'}
$fixture=Join-Path $env:RUNNER_TEMP ('Ouzen-ui-files-'+[Guid]::NewGuid().ToString('N'))
$left=Join-Path $fixture 'left'
$right=Join-Path $fixture 'right'
$first='batch-alpha.txt'
$second='batch-beta.txt'
$excluded='exclude.txt'
$utf8=[Text.UTF8Encoding]::new($false)
New-Item -ItemType Directory -Path $left,$state|Out-Null
[IO.File]::WriteAllText((Join-Path $left $first),'first batch data',$utf8)
[IO.File]::WriteAllText((Join-Path $left $second),'second batch data',$utf8)
[IO.File]::WriteAllText((Join-Path $left $excluded),'unselected original',$utf8)
$settings=Join-Path $state 'settings.json'
$seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$true;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@();docks=@();groups=@();rules=@()}
[IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 10),$utf8)
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class FileQaWindows {
  [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width {get{return Right-Left;}} public int Height {get{return Bottom-Top;}}}
  [StructLayout(LayoutKind.Sequential)] public struct Point {public int X,Y;public Point(int x,int y){X=x;Y=y;}}
  delegate bool EnumProc(IntPtr h,IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out Rect r,int size);
  public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
  public static Rect Bounds(IntPtr h){Rect r;
    if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(Rect)))==0&&r.Width>0&&r.Height>0)return r;
    if(!GetWindowRect(h,out r))throw new InvalidOperationException("Window bounds unavailable");return r;
  }
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr lp);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int n);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  public static IntPtr[] Owned(uint pid){
    var windows=new List<IntPtr>();EnumWindows((h,l)=>{uint id;GetWindowThreadProcessId(h,out id);if(id==pid&&IsWindowVisible(h))windows.Add(h);return true;},IntPtr.Zero);
    return windows.ToArray();
  }
  public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
function Wait-Qa([scriptblock]$Check,[string]$Why,[int]$Seconds=45){
 $until=(Get-Date).AddSeconds($Seconds)
 while((Get-Date)-lt $until){if(&$Check){return};Start-Sleep -Milliseconds 300}
 throw $Why
}
$script:exactUiPid=$null
function Exact-Ui {
 $p=@(Get-Process -Name Ouzen.Desktop.UI -ErrorAction SilentlyContinue)
 if(!$p.Count){return $null}
 if($p.Count -ne 1){throw 'Unexpected duplicate UI processes'}
 $process=$p[0]
 if($null -ne $script:exactUiPid -and $process.Id -ne $script:exactUiPid){throw 'Unexpected replacement UI PID'}
 # A process can be enumerated before its executable path becomes readable.
 # Pending startup is not evidence of a matching process: no UIA or capture
 # until both the exact path and PID are confirmed by this guard.
 try{$process.Refresh();if($process.HasExited){return $null};$path=$process.Path}catch{return $null}
 if([string]::IsNullOrWhiteSpace($path)){return $null}
 if(![string]::Equals([IO.Path]::GetFullPath($path),(Join-Path $app 'Ouzen.Desktop.UI.exe'),[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected UI executable path'}
 if($null -eq $script:exactUiPid){$script:exactUiPid=$process.Id;Write-Host ('Verified exact UI PID '+$process.Id+' at '+$path)}
 return $process
}
function Find-Owned([string]$Value,[bool]$ById=$true){
 $p=Exact-Ui;if(!$p){return @()}
 $property=if($ById){[System.Windows.Automation.AutomationElement]::AutomationIdProperty}else{[System.Windows.Automation.AutomationElement]::NameProperty}
 $condition=[System.Windows.Automation.PropertyCondition]::new($property,$Value)
 foreach($h in [FileQaWindows]::Owned([uint32]$p.Id)){
  try{
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   foreach($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){if($e.Current.ProcessId -eq $p.Id){$e}}
  }catch{}
 }
}
function Wait-Element([string]$Value,[bool]$ById=$true){
 $script:qaElement=$null
 Wait-Qa {$script:qaElement=@(Find-Owned $Value $ById)|Select-Object -First 1;return ($null -ne $script:qaElement)} "Unavailable actual UI control $Value"
 return $script:qaElement
}
function Press-Qa([string]$Value,[bool]$ById=$true){
 $script:qaPattern=$null
 Wait-Qa {
  foreach($e in @(Find-Owned $Value $ById)){
   try{
    if($e.Current.IsEnabled -and $e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$script:qaPattern)){
      $scroll=$null
      if($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)){try{$scroll.ScrollIntoView()}catch{}}
      return $true
    }
   }catch{}
  }
  return $false
 } "No enabled actual InvokePattern: $Value"
 $script:qaPattern.Invoke();Write-Host "UIA invoke $Value";Start-Sleep -Milliseconds 500
}
function Set-QaText([string]$Value,[string]$Text){
 $e=Wait-Element $Value
 $pattern=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pattern)){throw "No ValuePattern: $Value"}
 $pattern.SetValue($Text)
}
function Open-QaFolder([int]$Pane,[string]$Folder,[string]$ExpectedFile=''){
 Set-QaText "Ouzen.Files.Address$Pane" $Folder
 Press-Qa "Ouzen.Files.Go$Pane"
 Wait-Qa {
  $list=@(Find-Owned "Ouzen.Files.Pane$Pane")|Select-Object -First 1
  $null -ne $list -and $list.Current.IsEnabled -and [string]::Equals($list.Current.HelpText,$Folder,[StringComparison]::OrdinalIgnoreCase)
 } "Fixture directory did not complete actual folder load in pane $Pane"
 if($ExpectedFile){
  Wait-Qa { $list=@(Find-Owned "Ouzen.Files.Pane$Pane")|Select-Object -First 1;if(!$list){return $false};$c=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$ExpectedFile);$null -ne $list.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$c) } "Fixture not listed in pane $Pane"
 }
}
function Confirm-Qa([string]$ExpectedPath,[string]$ExpectedDestination=""){
 # Match the fixture path in the confirmation body before accepting (never another shell warning).
 $script:confirmText=$null
 Wait-Qa {
  $p=Exact-Ui;if(!$p){return $false}
  $cond=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
  foreach($h in [FileQaWindows]::Owned([uint32]$p.Id)){
   try{foreach($e in [System.Windows.Automation.AutomationElement]::FromHandle($h).FindAll([System.Windows.Automation.TreeScope]::Descendants,$cond)){
    $n=$e.Current.Name
    if($n.Contains($ExpectedPath) -and (!$ExpectedDestination -or $n.Contains($ExpectedDestination)) -and ($n.Contains("?") -or $n.Contains("؟"))){$script:confirmText=$n;return $true}
   }}catch{}
  }
  return $false
 } 'Expected file confirmation did not appear'
 Press-Qa $(if($Language -eq 'ar'){'متابعة'}else{'Continue'}) $false
}
function Wait-Status([string]$Prefix){
 Wait-Qa { $e=@(Find-Owned 'Ouzen.Files.Status')|Select-Object -First 1; $null -ne $e -and $e.Current.Name.StartsWith($Prefix,[StringComparison]::Ordinal) } "Missing expected operation result $Prefix"
}

function Assert-BatchFolder {
 Wait-Qa {
  $e=@(Find-Owned 'Ouzen.Files.Pane1')|Select-Object -First 1
  $e -and $e.Current.IsEnabled -and [string]::Equals($e.Current.HelpText,$left,[StringComparison]::OrdinalIgnoreCase)
 } 'Wrong live folder; no rename allowed'
}
function Select-BatchFile([string]$Name) {
 $script:qaSelection=$null
 Wait-Qa {
  $list=Wait-Element 'Ouzen.Files.BatchSelection'
  $c=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$Name)
  foreach($item in $list.FindAll([System.Windows.Automation.TreeScope]::Descendants,$c)){
   $e=$item
   for($i=0;$i -lt 4 -and $e;$i++){
    if($e.Current.ProcessId -ne (Exact-Ui).Id){break}
    if($e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$script:qaSelection)){return $true}
    $e=[System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($e)
   }
  }
  return $false
 } "Missing actual selection peer $Name"
 if(!$script:qaSelection.Current.IsSelected){$script:qaSelection.AddToSelection()}
}
function Wait-Preview([string]$Prefix){
 Wait-Qa {
  $e=@(Find-Owned 'Ouzen.Files.BatchPreviewStatus')|Select-Object -First 1
  $e -and $e.Current.Name.StartsWith($Prefix,[StringComparison]::Ordinal)
 } "Missing real preview status $Prefix"
}
# Show the actual generated preview by scrolling a normal UIA control,
# not by rendering an alternate or mocked screen. Capture only the owned app
# window when the ready preview and Apply button are visibly present.
function Visible-BatchElement($Element,$Window){
 if(!$Element -or $Element.Current.IsOffscreen){return $false}
 $r=$Element.Current.BoundingRectangle
 if($r.IsEmpty -or $r.Width -lt 10 -or $r.Height -lt 8 -or
    $r.Left -lt $Window.Left -or $r.Top -lt $Window.Top -or
    $r.Right -gt $Window.Right -or $r.Bottom -gt $Window.Bottom){return $false}
 if([FileQaWindows]::Pid([FileQaWindows]::WindowFromPoint([FileQaWindows+Point]::new([int]($r.Left+$r.Width/2),[int]($r.Top+$r.Height/2)))) -ne (Exact-Ui).Id){return $false}
 return $true
}
function Capture-BatchPreview {
 if(!$EvidenceDir){return}
 $oldDpi=[FileQaWindows]::SetThreadDpiAwarenessContext([IntPtr](-4))
 if($oldDpi -eq [IntPtr]::Zero){throw 'Physical DPI context unavailable'}
 try{
  $u=Exact-Ui
  if(!$u -or $u.MainWindowHandle -eq [IntPtr]::Zero){throw 'Exact app window not available'}
  $hwnd=$u.MainWindowHandle
  $p=(Wait-Element 'Ouzen.Files.BatchPreviewRows')
  # If the content dialog uses a scroll viewer, bring the result into
  # viewport through the actual ancestor ScrollPattern; leave the main
  # underlying file manager scroll alone.
  $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
  $node=$walker.GetParent($p)
  for($i=0;$node -and $i -lt 12;$i++){
   if($node.Current.ProcessId -ne $u.Id){break}
   $pattern=$null
   if($node.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$pattern) -and $pattern.Current.VerticallyScrollable){
    $pattern.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,100.0)
    break
   }
   $node=$walker.GetParent($node)
  }
  Start-Sleep -Milliseconds 500
  $r=[FileQaWindows]::Bounds($hwnd)
  $desktop=[System.Windows.Forms.SystemInformation]::VirtualScreen
  if($r.Width -lt 240 -or $r.Height -lt 180 -or $r.Left -lt $desktop.Left -or $r.Top -lt $desktop.Top -or
     $r.Right -gt $desktop.Right -or $r.Bottom -gt $desktop.Bottom){throw 'Candidate frame lies outside the desktop'}
  Wait-Qa {
   if([FileQaWindows]::Pid([FileQaWindows]::GetForegroundWindow()) -ne $u.Id){return $false}
   $states=@(Find-Owned 'Ouzen.Files.BatchPreviewStatus'|Where-Object {$_.Current.Name.StartsWith($ready,[StringComparison]::Ordinal) -and (Visible-BatchElement $_ $r)})
   $buttons=@(Find-Owned $apply $false|Where-Object {$_.Current.IsEnabled -and (Visible-BatchElement $_ $r)})
   $preview=Wait-Element 'Ouzen.Files.BatchPreviewRows'
   if(!$states.Count -or !$buttons.Count -or !(Visible-BatchElement $preview $r)){return $false}
   $children=@($preview.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition))
   return [bool](($children|Where-Object {$_.Current.Name.Contains($first) -and $_.Current.Name.Contains($after1) -and (Visible-BatchElement $_ $r)}) -and
                ($children|Where-Object {$_.Current.Name.Contains($second) -and $_.Current.Name.Contains($after2) -and (Visible-BatchElement $_ $r)}))
  } 'Ready preview rows and enabled Apply are not visibly foreground' 12
  # Refuse another process occluding any sampled part of the app.
  for($yy=1;$yy -le 5;$yy++){for($xx=1;$xx -le 5;$xx++){
   $x=$r.Left+[int]($r.Width*$xx/6.0);$y=$r.Top+[int]($r.Height*$yy/6.0)
   if([FileQaWindows]::Pid([FileQaWindows]::WindowFromPoint([FileQaWindows+Point]::new($x,$y))) -ne $u.Id){throw 'Capture includes unrelated surface'}
  }}
  $tag=$Language.ToUpperInvariant()
  $out=Join-Path $EvidenceDir "batch-rename-$tag.png"
  $json=Join-Path $EvidenceDir "batch-rename-$tag.json"
  if((Test-Path -LiteralPath $out) -or (Test-Path -LiteralPath $json)){throw 'Refuse overwriting prior evidence'}
  if([FileQaWindows]::Pid([FileQaWindows]::GetForegroundWindow()) -ne $u.Id){throw 'Candidate lost foreground before capture'}
  $bitmap=[System.Drawing.Bitmap]::new($r.Width,$r.Height,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
  try{
   $graphics=[System.Drawing.Graphics]::FromImage($bitmap)
   try{$graphics.CopyFromScreen($r.Left,$r.Top,0,0,$bitmap.Size,[System.Drawing.CopyPixelOperation]::SourceCopy)}finally{$graphics.Dispose()}
   if([FileQaWindows]::Pid([FileQaWindows]::GetForegroundWindow()) -ne $u.Id){throw 'Candidate lost foreground during capture'}
   $colors=[Collections.Generic.HashSet[int]]::new()
   for($y=10;$y -lt $bitmap.Height-10;$y+=17){for($x=10;$x -lt $bitmap.Width-10;$x+=19){$null=$colors.Add($bitmap.GetPixel($x,$y).ToArgb())}}
   if($colors.Count -lt 30){throw 'Blank or implausible candidate capture'}
   $bitmap.Save($out,[System.Drawing.Imaging.ImageFormat]::Png)
  }finally{$bitmap.Dispose()}
  $receipt=[ordered]@{file=(Split-Path -Leaf $out);sha256=(Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash.ToLowerInvariant();
   width=$r.Width;height=$r.Height;locale=$Language;page='batch rename / exact verified preview before Apply';
   capture='physical pixels, exact foreground candidate window only';productVersion=(Get-Item -LiteralPath $u.Path).VersionInfo.ProductVersion;
   exeSha=(Get-FileHash -LiteralPath $u.Path -Algorithm SHA256).Hash.ToLowerInvariant()}
  [IO.File]::WriteAllText($json,($receipt|ConvertTo-Json -Depth 3),$utf8)
  Write-Host "Captured actual batch rename preview, $tag, $($r.Width)x$($r.Height), pending visual review"
 }finally{$null=[FileQaWindows]::SetThreadDpiAwarenessContext($oldDpi)}
}
$apply=if($Language -eq 'ar'){'تطبيق المعاينة'}else{'Apply preview'}
$cancel=if($Language -eq 'ar'){'إلغاء'}else{'Cancel'}
$ready=if($Language -eq 'ar'){'جاهز:'}else{'Ready:'}
$refused=if($Language -eq 'ar'){'تعذرت المعاينة:'}else{'Preview refused:'}
$after1='new-'+$first
$after2='new-'+$second
try{
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-Qa {$u=Exact-Ui;$null -ne $u -and $u.MainWindowHandle -ne 0 -and @(Find-Owned 'Ouzen.Nav.files').Count -gt 0} 'Actual file manager nav unavailable' 75
 [FileQaWindows]::Focus((Exact-Ui).MainWindowHandle)
 Press-Qa 'Ouzen.Nav.files'
 Open-QaFolder 1 $left $first
 Assert-BatchFolder
 Press-Qa 'Ouzen.Files.BatchRename1'
 Select-BatchFile $first;Select-BatchFile $second
 Set-QaText 'Ouzen.Files.BatchPrefix' 'new-'
 Press-Qa 'Ouzen.Files.BatchPreview'
 Wait-Preview $ready
 if(!(Test-Path -LiteralPath (Join-Path $left $first)) -or !(Test-Path -LiteralPath (Join-Path $left $second)) -or
     (Test-Path -LiteralPath (Join-Path $left $after1)) -or (Test-Path -LiteralPath (Join-Path $left $after2))){throw 'Preview mutated fixture'}
 # Read the genuine preview content, not a label we injected in the test.
 $preview=Wait-Element 'Ouzen.Files.BatchPreviewRows'
 $names=@($preview.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)|ForEach-Object {$_.Current.Name})
 if(!($names|Where-Object {$_.Contains($first) -and $_.Contains($after1)}) -or
    !($names|Where-Object {$_.Contains($second) -and $_.Contains($after2)})){throw 'Exact preview pairs missing'}
 Capture-BatchPreview
 # Edits invalidate apply, then a collision is refused without changes.
 Set-QaText 'Ouzen.Files.BatchPrefix' 'collision-'
 Wait-Qa { $e=@(Find-Owned $apply $false)|Select-Object -First 1;$e -and !$e.Current.IsEnabled } 'Apply remained enabled for modified rule'
 $collision=Join-Path $left ('collision-'+$second)
 [IO.File]::WriteAllText($collision,'existing destination',$utf8)
 Press-Qa 'Ouzen.Files.BatchPreview';Wait-Preview $refused
 if([IO.File]::ReadAllText($collision) -ne 'existing destination' -or !(Test-Path -LiteralPath (Join-Path $left $first))){throw 'Refused preview lost data'}
 # Cancel must also be read-only.
 Press-Qa $cancel $false
 Wait-Qa { @(Find-Owned 'Ouzen.Files.BatchSelection').Count -eq 0 } 'Batch dialog did not close'
 Assert-BatchFolder
 Press-Qa 'Ouzen.Files.BatchRename1'
 Select-BatchFile $first;Select-BatchFile $second
 Set-QaText 'Ouzen.Files.BatchPrefix' 'new-'
 Press-Qa 'Ouzen.Files.BatchPreview';Wait-Preview $ready
 Press-Qa $apply $false
 Wait-Status $(if($Language -eq 'ar'){'تمت إعادة التسمية الجماعية:'}else{'Batch renamed:'})
 if((Test-Path -LiteralPath (Join-Path $left $first)) -or (Test-Path -LiteralPath (Join-Path $left $second)) -or
    [IO.File]::ReadAllText((Join-Path $left $after1)) -ne 'first batch data' -or
    [IO.File]::ReadAllText((Join-Path $left $after2)) -ne 'second batch data' -or
    [IO.File]::ReadAllText((Join-Path $left $excluded)) -ne 'unselected original'){throw 'Actual batch rename wrong result'}
 Assert-BatchFolder
 Press-Qa 'Ouzen.Files.BatchUndo';Confirm-Qa $left
 Wait-Status $(if($Language -eq 'ar'){'تم التراجع عن إعادة التسمية الجماعية'}else{'Batch rename undone'})
 if([IO.File]::ReadAllText((Join-Path $left $first)) -ne 'first batch data' -or
    [IO.File]::ReadAllText((Join-Path $left $second)) -ne 'second batch data' -or
    (Test-Path -LiteralPath (Join-Path $left $after1)) -or (Test-Path -LiteralPath (Join-Path $left $after2)) -or
    [IO.File]::ReadAllText($collision) -ne 'existing destination'){throw 'Actual batch undo wrong result'}
 Write-Host "PASS $Language real UI batch select, paired preview, edit invalidation, collision refusal, cancel, explicit apply, undo and preserved contents"
}finally{
 $p=Exact-Ui
 if($p){$p.CloseMainWindow()|Out-Null}
 if(Test-Path -LiteralPath $fixture){Remove-Item -LiteralPath $fixture -Recurse -Force}
 $log=Join-Path $state 'ui.log'
 if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 35}
}
