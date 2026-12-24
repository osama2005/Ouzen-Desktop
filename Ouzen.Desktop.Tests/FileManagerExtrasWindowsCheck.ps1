# Actual product UI, not the opt-in in-process test. Fresh disposable Windows runner only.
# Run separate fresh runner for each language using Windows PowerShell 5.1 or pwsh on Windows.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$ExpectedUiSha,[Parameter(Mandatory)][string]$ExpectedCoreSha,[Parameter(Mandatory)][string]$ExpectedLauncherSha,[ValidateSet('en','ar')][string]$Language='en')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Hosted interactive runner only'}
$app=[IO.Path]::GetFullPath($App)
foreach($pair in @(@('Ouzen.Desktop.UI.exe',$ExpectedUiSha),@('Ouzen.Desktop.Core.exe',$ExpectedCoreSha),@('OuzenDesktop.exe',$ExpectedLauncherSha))){
 if($pair[1] -cnotmatch '^[a-f0-9]{64}$' -or (Get-FileHash -LiteralPath (Join-Path $app $pair[0])).Hash.ToLowerInvariant() -cne $pair[1]){throw 'Exact candidate binary identity differs'}
}
$state=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
if((Test-Path -LiteralPath $state) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,pecofence -ErrorAction SilentlyContinue)){throw 'Expected fresh dedicated test profile and no existing process'}
$fixture=Join-Path $env:RUNNER_TEMP ('Ouzen-ui-files-'+[Guid]::NewGuid().ToString('N'))
$left=Join-Path $fixture 'left'
$right=Join-Path $fixture 'right'
$copyName='Ouzen-copy-'+[Guid]::NewGuid().ToString('N')+'.txt'
$moveName='Ouzen-move-'+[Guid]::NewGuid().ToString('N')+'.txt'
$recycleName='Ouzen-recycle-'+[Guid]::NewGuid().ToString('N')+'.txt'
$utf8=[Text.UTF8Encoding]::new($false)
New-Item -ItemType Directory -Path $left,$right,$state|Out-Null
[IO.File]::WriteAllText((Join-Path $left $copyName),'copy original',$utf8)
[IO.File]::WriteAllText((Join-Path $left $moveName),'move original',$utf8)
[IO.File]::WriteAllText((Join-Path $left $recycleName),'recycle fixture',$utf8)
$settings=Join-Path $state 'settings.json'
$seed=@{schema=1;lang=$Language;profile='desktop';tray=$false;confirmExit=$false;githubUpdates=$false;automatic=$false;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@();docks=@();groups=@();rules=@()}
[IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 10),$utf8)
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class FileQaWindows {
  delegate bool EnumProc(IntPtr h,IntPtr l);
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
function Exact-Ui {
 $p=@(Get-Process -Name Ouzen.Desktop.UI -ErrorAction SilentlyContinue)
 if(!$p.Count){return $null}
 if($p.Count -ne 1 -or !$p[0].Path -or ![string]::Equals($p[0].Path,(Join-Path $app 'Ouzen.Desktop.UI.exe'),[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected UI executable'}
 return $p[0]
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
function Press-Qa([string]$Value,[bool]$ById=$true,[int]$Delay=500){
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
 $script:qaPattern.Invoke();Write-Host "UIA invoke $Value";if($Delay -gt 0){Start-Sleep -Milliseconds $Delay}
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
function Assert-FixturePanes {
 foreach($pair in @(@(1,$left),@(2,$right))){
  Wait-Qa {$e=@(Find-Owned "Ouzen.Files.Pane$($pair[0])")|Select-Object -First 1;$e -and $e.Current.IsEnabled -and [string]::Equals($e.Current.HelpText,$pair[1],[StringComparison]::OrdinalIgnoreCase)} "Refusing to run a file action outside the exact synthetic folder in pane $($pair[0])"
 }
}
function Select-QaFile([int]$Pane,[string]$Name){
 $script:qaSelection=$null
 Wait-Qa {
  $list=Wait-Element "Ouzen.Files.Pane$Pane"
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
 } "No actual selection peer for $Name"
 $script:qaSelection.Select()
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

# Additional invented synthetic fixtures; the tiny H.264 clip is a six-second
# solid blue visual, no audio stream, created locally for this test.
Add-Type -AssemblyName System.Drawing
$imageName='Ouzen-preview.png';$videoName='Ouzen-preview.mp4'
$dupKeep='Ouzen-keep-'+[Guid]::NewGuid().ToString('N')+'.txt'
$dupRemove='Ouzen-remove-'+[Guid]::NewGuid().ToString('N')+'.txt'
$dupDifferent='Ouzen-diff-'+[Guid]::NewGuid().ToString('N')+'.txt'
$bmp=New-Object Drawing.Bitmap(32,24)
$g=[Drawing.Graphics]::FromImage($bmp)
try{$g.Clear([Drawing.Color]::Orange);$bmp.Save((Join-Path $left $imageName),[Drawing.Imaging.ImageFormat]::Png)}finally{$g.Dispose();$bmp.Dispose()}
[IO.File]::WriteAllBytes((Join-Path $left $videoName),[Convert]::FromBase64String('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wzAAAAAGQZqgP8MwAAAABkGawD/DMAAAAAZBmuA/wzAAAAAGQZsAP8MwAAAABkGbID/DMAAAAAZBm0A/wzAAAAAGQZtgP8MwAAAABkGbgD/DMAAAAAZBm6A/wzAAAAAGQZvAP8MwAAAABkGb4D/DMAAAAAZBmgA/wzAAAAAGQZogP8MwAAAABkGaQD/DMAAAAAZBmmA/wzAAAAAGQZqAP8MwAAAABkGaoD/DMAAAAAZBmsA/wzAAAAAGQZrgP8MwAAAABkGbAD/DMAAAAAZBmyA/wzAAAAAGQZtAP8MwAAAABkGbYD/DMAAAAAZBm4A/wzAAAAAGQZugP8MwAAAABkGbwD/DMAAAAAZBm+A/wzAAAAAGQZoAP8MwAAAABkGaID/DMAAAAAZBmkA/wzAAAAAGQZpgP8MwAAAABkGagD/DMAAAAAZBmqA/wzAAAAAGQZrAP8MwAAAABkGa4D/DMAAAAAZBmwA/wzAAAAAGQZsgP8MwAAAABkGbQD/DMAAAAAZBm2A/wzAAAAAGQZuAP8MwAAAABkGboD/DMAAAAAZBm8A/wzAAAAAGQZvgP8MwAAAABkGaAD/DMAAAAAZBmiA/wzAAAAAGQZpAP8MwAAAABkGaYD/DMAAAAAZBmoA/wzAAAAAGQZqgP8MwAAAABkGawD/DMAAAAAZBmuA/wzAAAAAGQZsAP8MwAAAABkGbID/DMAAAAAZBm0A7wzAAAAAGQZtgN8Mw'))
if((Get-FileHash -LiteralPath (Join-Path $left $videoName)).Hash.ToLowerInvariant() -cne '8a88a023b3a0794515030c98bd251f7e5d18115df7b8a2d315f35491d7b63646'){throw 'Synthetic video fixture mismatch'}
[IO.File]::WriteAllText((Join-Path $left $dupKeep),'duplicate fixture synthetic',$utf8)
[IO.File]::WriteAllText((Join-Path $left $dupRemove),'duplicate fixture synthetic',$utf8)
[IO.File]::WriteAllText((Join-Path $left $dupDifferent),'different fixture synthetic',$utf8)
function L([string]$en,[string]$ar){if($Language -eq 'ar'){$ar}else{$en}}
function Exact-Core {
 $p=@(Get-Process -Name Ouzen.Desktop.Core -ErrorAction SilentlyContinue)
 if(!$p.Count){return $null}
 if($p.Count -ne 1 -or !$p[0].Path -or ![string]::Equals($p[0].Path,(Join-Path $app 'Ouzen.Desktop.Core.exe'),[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected core executable'}
 $p[0]
}
function Start-Exact {
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-Qa {$u=Exact-Ui;$null -ne $u -and $u.MainWindowHandle -ne 0 -and @(Find-Owned 'Ouzen.Nav.files').Count -gt 0} 'Actual file manager nav unavailable' 75
 if(!(Exact-Core)){throw 'Expected exact running engine'}
 [FileQaWindows]::Focus((Exact-Ui).MainWindowHandle);Press-Qa 'Ouzen.Nav.files'
}
function Stop-Exact {
 $p=Exact-Ui
 if($p){$p.CloseMainWindow()|Out-Null;Wait-Qa {!(Exact-Ui) -and !(Exact-Core) -and !(Test-Path -LiteralPath (Join-Path $state 'running.lock'))} 'Normal exact application exit incomplete' 60}
}
function Wait-PreviewStatus([string]$Name){
 Wait-Qa {$e=@(Find-Owned 'Ouzen.Files.InlinePreviewStatus')|Select-Object -First 1;$e -and $e.Current.Name -ceq $Name} "Actual inline preview status missing: $Name"
}
try{
 Start-Exact
 Open-QaFolder 1 $left $copyName
 Select-QaFile 1 $copyName;Press-Qa 'Ouzen.Files.Preview1'
 Wait-PreviewStatus (L 'Read-only text preview.' 'معاينة نصية للقراءة فقط.')
 $text=Wait-Element 'Ouzen.Files.InlineText';$v=$null
 if(!$text.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$v) -or $v.Current.Value -cne 'copy original' -or !$v.Current.IsReadOnly){throw 'Actual inline text is not exact and read-only'}
 Press-Qa 'Ouzen.Files.CloseInlinePreview'
 Select-QaFile 1 $imageName;Press-Qa 'Ouzen.Files.Preview1'
 Wait-PreviewStatus (L 'Local image preview.' 'معاينة صورة محلية.')
 $image=Wait-Element 'Ouzen.Files.InlineImage'
 if($image.Current.Name -cne $imageName){throw 'Actual inline image ownership/name mismatch'}
 Press-Qa 'Ouzen.Files.CloseInlinePreview'
 Select-QaFile 1 $imageName;Press-Qa 'Ouzen.Files.Preview1'
 Wait-PreviewStatus (L 'Local image preview.' 'معاينة صورة محلية.')
 Press-Qa 'Ouzen.Files.CloseInlinePreview'
 Select-QaFile 1 $videoName;Press-Qa 'Ouzen.Files.Preview1'
 Wait-PreviewStatus (L 'Local video preview is silent. Press Play to start.' 'معاينة فيديو محلية صامتة. اضغط تشغيل للبدء.')
 Press-Qa 'Ouzen.Files.VideoPlay' $true 0
 Wait-PreviewStatus (L 'Playing silently.' 'جارٍ التشغيل الصامت.')
 Press-Qa 'Ouzen.Files.VideoPause';Press-Qa 'Ouzen.Files.CloseInlinePreview'
 Write-Host 'PASS actual inline text, local image, reopened cached image, and native silent video playback'
 Select-QaFile 1 $copyName;Press-Qa 'Ouzen.Files.Label1'
 $combo=Wait-Element 'Ouzen.Files.LabelChoice';$expand=$null
 if(!$combo.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$expand)){throw 'Color list cannot expand'}
 $expand.Expand();$blue=Wait-Element (L 'Blue' 'أزرق') $false;$sp=$null
 if(!$blue.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sp)){throw 'Color has no actual selection peer'}
 $sp.Select();Press-Qa (L 'Save' 'حفظ') $false
 Wait-Status (L 'Local color label saved.' 'تم حفظ التصنيف اللوني المحلي.')
 $labelsPath=Join-Path $state 'FileManager/labels.json'
 $labels=Get-Content -LiteralPath $labelsPath -Raw|ConvertFrom-Json
 if(@($labels|Where-Object {$_.Path -ieq (Join-Path $left $copyName) -and $_.Color -ceq 'blue'}).Count -ne 1){throw 'Exact local label not persisted'}
 if([IO.File]::ReadAllText((Join-Path $left $copyName)) -cne 'copy original'){throw 'Label modified source content'}
 Press-Qa 'Ouzen.Files.Duplicates1'
 $list=Wait-Element 'Ouzen.Files.DuplicateReviewList'
 $owner=Exact-Ui;$item=$null;$sp=$null
 $cond=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::ListItem)
 Wait-Qa {
   $list=@(Find-Owned 'Ouzen.Files.DuplicateReviewList')|Select-Object -First 1
   if(!$list){return $false}
   foreach($x in $list.FindAll([System.Windows.Automation.TreeScope]::Descendants,$cond)){
      if($x.Current.ProcessId -eq $owner.Id -and $x.Current.Name.StartsWith((L 'Recycle: ' 'للسلة: ')+$dupRemove) -and $x.Current.Name.Contains($dupKeep)){
       $script:item=$x;return $true
      }
   }
   return $false
 } 'Exact duplicate pair not visible in actual review'
 if(!(Test-Path -LiteralPath (Join-Path $left $dupRemove)) -or !(Test-Path -LiteralPath (Join-Path $left $dupKeep))){throw 'Review modified originals'}
 if(!$item.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sp)){throw 'Duplicate item selection peer unavailable'}
 $sp.Select()
 Press-Qa (L 'Review selected pair' 'مراجعة النسختين') $false
 Confirm-Qa (Join-Path $left $dupKeep) (Join-Path $left $dupRemove)
 Wait-Qa {!(Test-Path -LiteralPath (Join-Path $left $dupRemove))} 'Confirmed reviewed duplicate did not reach Windows Recycle Bin' 60
 if([IO.File]::ReadAllText((Join-Path $left $dupKeep)) -cne 'duplicate fixture synthetic' -or [IO.File]::ReadAllText((Join-Path $left $dupDifferent)) -cne 'different fixture synthetic'){throw 'Retained duplicate or unrelated file changed'}
 $bin=(New-Object -ComObject Shell.Application).Namespace(10)
 if(@($bin.Items()|Where-Object {$_.Name -eq $dupRemove -or $_.Name -eq [IO.Path]::GetFileNameWithoutExtension($dupRemove)}).Count -ne 1){throw 'Exact reviewed duplicate absent from native Recycle Bin'}
 Wait-Status (L 'Reviewed duplicate recycled' 'أُرسلت النسخة المكررة المحددة للسلة')
 Write-Host 'PASS actual local color label and reviewed exact duplicate recycle with retained matching copy'
 Press-Qa 'Ouzen.Files.NewTab1';Open-QaFolder 1 $right
 Press-Qa (L 'Dual pane' 'جزءان') $false
 Open-QaFolder 2 $left $copyName
 # persist 2 actual tabs and dual pane, not a synthetic settings injection.
 $sessionPath=Join-Path $state 'FileManager/session.json'
 Wait-Qa {
  if(!(Test-Path -LiteralPath $sessionPath)){return $false}
  $s=Get-Content -LiteralPath $sessionPath -Raw|ConvertFrom-Json
  $s.Dual -eq $true -and $s.Panes[0].Tabs.Count -eq 2 -and $s.Panes[0].Index -eq 1 -and $s.Panes[0].Tabs[1].Path -ieq $right -and $s.Panes[1].Tabs[$s.Panes[1].Index].Path -ieq $left
 } 'Actual session state did not persist'
 Stop-Exact
 Start-Exact
 Wait-Qa {
   $a=@(Find-Owned 'Ouzen.Files.Pane1')|Select-Object -First 1;$b=@(Find-Owned 'Ouzen.Files.Pane2')|Select-Object -First 1;
   $a -and $b -and $a.Current.IsEnabled -and $b.Current.IsEnabled -and $a.Current.HelpText -ieq $right -and $b.Current.HelpText -ieq $left
 } 'Reopened actual session panes and selected tab not restored' 60
 $s=Get-Content -LiteralPath $sessionPath -Raw|ConvertFrom-Json
 if($s.Panes[0].Tabs.Count -ne 2 -or $s.Panes[0].Tabs[0].Path -ine $left){throw 'Previous tab not retained on restart'}
 $labels=Get-Content -LiteralPath $labelsPath -Raw|ConvertFrom-Json
 if(@($labels|Where-Object {$_.Path -ieq (Join-Path $left $copyName) -and $_.Color -ceq 'blue'}).Count -ne 1){throw 'Color label lost on restart'}
 Write-Host "PASS actual $Language session restores dual panes, active tab, other tab and local tag after normal full exit"
}finally{
 Stop-Exact
 if(Test-Path -LiteralPath $fixture){Remove-Item -LiteralPath $fixture -Recurse -Force}
 $log=Join-Path $state 'ui.log';if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 35}
}
