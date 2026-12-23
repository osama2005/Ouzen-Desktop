# Actual product UI, not the opt-in in-process test. Fresh disposable Windows runner only.
# Run separate fresh runner for each language using Windows PowerShell 5.1 or pwsh on Windows.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[ValidateSet('en','ar')][string]$Language='en')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Hosted interactive runner only'}
$app=[IO.Path]::GetFullPath($App)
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
$seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$true;hideIcons=$false;organizerStartup=$false;walls=@{};widgets=@();docks=@();groups=@();rules=@()}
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
function Get-QaText([string]$Value){
 $e=Wait-Element $Value
 $pattern=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pattern)){throw "No ValuePattern: $Value"}
 return [string]$pattern.Current.Value
}
function Set-QaText([string]$Value,[string]$Text){
 $e=Wait-Element $Value
 $pattern=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$pattern)){throw "No ValuePattern: $Value"}
 try{$pattern.SetValue($Text)}catch{Write-Host "UIA SetValue exception for $Value : $($_.Exception.Message)"}
 Start-Sleep -Milliseconds 250
 if((Get-QaText $Value) -cne $Text -and $Text.Length -eq 0){
  # Exercise the real keyboard clear only when the actual owned textbox is focused.
  # No direct app state, clipboard or simulated data override.
  Add-Type -AssemblyName System.Windows.Forms
  $e=Wait-Element $Value
  $ui=Exact-Ui
  [FileQaWindows]::Focus($ui.MainWindowHandle)
  $e.SetFocus()
  $focus=[System.Windows.Automation.AutomationElement]::FocusedElement
  if(!$focus -or $focus.Current.ProcessId -ne $ui.Id -or $focus.Current.AutomationId -ne $Value){throw "Refusing keyboard clear outside exact owned textbox $Value"}
  [System.Windows.Forms.SendKeys]::SendWait('^a{BACKSPACE}')
 }
 Wait-Qa { (Get-QaText $Value) -ceq $Text } "Actual textbox $Value did not accept requested value" 12
 Write-Host "UIA ValuePattern verified $Value length=$($Text.Length)"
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
function Write-PaneDiagnostics([int]$Pane){
 try{
  $list=@(Find-Owned "Ouzen.Files.Pane$Pane")|Select-Object -First 1
  if(!$list){Write-Host "No actual pane $Pane";return}
  $actual=Get-QaText "Ouzen.Files.FilterText$Pane"
  $load=@(Find-Owned "Ouzen.Files.ListStatus$Pane")|Select-Object -First 1
  Write-Host "Owned pane $Pane diagnostics: filter='$actual'; enabled=$($list.Current.IsEnabled); offscreen=$($list.Current.IsOffscreen); path=$($list.Current.HelpText); listStatus=$($load.Current.Name)"
  $rows=$list.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
  $permitted=@($copyName,$moveName,$recycleName)
  foreach($r in $rows){
   try{
    $n=$r.Current.Name
    if($permitted -contains $n){$patterns=@($r.GetSupportedPatterns()|ForEach-Object {$_.ProgrammaticName})-join ',';Write-Host "Owned synthetic row '$n': $($r.Current.ControlType.ProgrammaticName), enabled=$($r.Current.IsEnabled), offscreen=$($r.Current.IsOffscreen), patterns=$patterns"}
   }catch{}
  }
  foreach($q in @('1 shown','3 shown','عدد العناصر المعروضة 1','عدد العناصر المعروضة 3')){
   if(@(Find-Owned $q $false).Count){Write-Host "Observed result count peer: $q"}
  }
 }catch{Write-Host "Pane diagnostics unavailable: $($_.Exception.Message)"}
}
function Select-QaFile([int]$Pane,[string]$Name){
 $script:qaSelection=$null
 $script:qaSelectedElement=$null
 try{
  Wait-Qa {
   $list=@(Find-Owned "Ouzen.Files.Pane$Pane")|Select-Object -First 1
   if(!$list -or !$list.Current.IsEnabled){return $false}
   $ui=Exact-Ui
   if(!$ui -or $list.Current.ProcessId -ne $ui.Id){return $false}
   $c=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$Name)
   $candidates=@($list.FindAll([System.Windows.Automation.TreeScope]::Descendants,$c))
   if(!$candidates.Count){
    # Ask the actual list's UIA item container for this exact name, not a fabricated row.
    $container=$null
    if($list.TryGetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern,[ref]$container)){
     try{$virtual=$container.FindItemByProperty($null,[System.Windows.Automation.AutomationElement]::NameProperty,$Name);if($virtual){$candidates=@($virtual)}}catch{}
    }
   }
   foreach($item in $candidates){
    try{
     if($item.Current.ProcessId -ne $ui.Id){continue}
     $realize=$null
     if($item.TryGetCurrentPattern([System.Windows.Automation.VirtualizedItemPattern]::Pattern,[ref]$realize)){
      try{$realize.Realize();Start-Sleep -Milliseconds 100}catch{}
     }
     foreach($walker in @([System.Windows.Automation.TreeWalker]::RawViewWalker,[System.Windows.Automation.TreeWalker]::ControlViewWalker)){
      $e=$item
      for($i=0;$i -lt 6 -and $e;$i++){
       if($e.Current.ProcessId -ne $ui.Id){break}
       $selection=$null
       if($e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$selection)){
        # Selection peer must actually belong to the exact requested pane. The matched
        # item or its descendants must expose the exact name after realization.
        $owner=$selection.Current.SelectionContainer
        if(!$owner -or $owner.Current.AutomationId -ne "Ouzen.Files.Pane$Pane" -or $owner.Current.ProcessId -ne $ui.Id){break}
        if($e.Current.Name -ne $Name -and !$e.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$c)){break}
        $scrollItem=$null
        if($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scrollItem)){try{$scrollItem.ScrollIntoView()}catch{}}
        $script:qaSelection=$selection;$script:qaSelectedElement=$e;return $true
       }
       if($e.Current.AutomationId -eq "Ouzen.Files.Pane$Pane"){break}
       $e=$walker.GetParent($e)
      }
     }
    }catch{}
   }
   # If the realized row is offscreen, use the real list's own bounded scroll pattern.
   # Never send generic clicks or move other app windows.
   $scroll=$null
   try{
    if($list.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$scroll) -and $scroll.Current.VerticallyScrollable){
     if($scroll.Current.VerticalScrollPercent -ge 99){$scroll.SetScrollPercent(-1.0,0.0)}else{$scroll.Scroll([System.Windows.Automation.ScrollAmount]::NoAmount,[System.Windows.Automation.ScrollAmount]::SmallIncrement)}
    }else{
     $scrollItem=$null
     if($list.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scrollItem)){try{$scrollItem.ScrollIntoView()}catch{}}
    }
   }catch{}
   return $false
  } "No actual selection peer for $Name"
  $script:qaSelection.Select()
  if(!$script:qaSelection.Current.IsSelected){throw "Exact UIA selection did not become selected: $Name"}
  Write-Host "UIA exact synthetic row selected in pane $Pane : $Name"
 }catch{Write-PaneDiagnostics $Pane;throw}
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
try{
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
 Wait-Qa {$u=Exact-Ui;$null -ne $u -and $u.MainWindowHandle -ne 0 -and @(Find-Owned 'Ouzen.Nav.files').Count -gt 0} 'Actual file manager nav unavailable' 75
 [FileQaWindows]::Focus((Exact-Ui).MainWindowHandle)
 Press-Qa 'Ouzen.Nav.files'
 Open-QaFolder 1 $left $copyName
 $dual=if($Language -eq 'ar'){'جزءان'}else{'Dual pane'}
 Press-Qa $dual $false
 Open-QaFolder 2 $right
 Wait-Qa { @(Find-Owned 'Ouzen.Files.Pane2').Count -eq 1 } 'Dual pane unavailable'
 Press-Qa 'Ouzen.Files.NewTab1'
 Wait-Element 'Ouzen.Files.Address1'|Out-Null
 Open-QaFolder 1 $left $copyName
 # Real filter UI.
 Set-QaText 'Ouzen.Files.FilterText1' $copyName
 Press-Qa 'Ouzen.Files.Filter1'
 Assert-FixturePanes
 Wait-Qa { (Get-QaText 'Ouzen.Files.FilterText1') -ceq $copyName -and @(Find-Owned $(if($Language -eq 'ar'){'عدد العناصر المعروضة 1'}else{'1 shown'}) $false).Count -ge 1 } 'Actual filename filter did not yield one fixture result'
 Select-QaFile 1 $copyName
 Assert-FixturePanes
 Press-Qa 'Ouzen.Files.Copy1'
 Confirm-Qa (Join-Path $left $copyName) $right
 Wait-Qa {(Test-Path -LiteralPath (Join-Path $right $copyName))} 'Actual UI copy did not complete'
 Wait-Status $(if($Language -eq 'ar'){'تم النسخ إلى:'}else{'Copied to:'})
 if([IO.File]::ReadAllText((Join-Path $right $copyName)) -ne 'copy original' -or !(Test-Path -LiteralPath (Join-Path $left $copyName))){throw 'Copy changed original or copied bytes'}
 # Collision must never overwrite, even after real UI confirmation.
 [IO.File]::WriteAllText((Join-Path $right $copyName),'existing destination',$utf8)
 Select-QaFile 1 $copyName
 Assert-FixturePanes
 Press-Qa 'Ouzen.Files.Copy1'
 Confirm-Qa (Join-Path $left $copyName) $right
 Wait-Status $(if($Language -eq 'ar'){'لم تكتمل العملية:'}else{'Action not completed:'})
 if([IO.File]::ReadAllText((Join-Path $right $copyName)) -ne 'existing destination'){throw 'Collision overwritten'}
 # Wait for the copy-failure refresh, then verify that the actual reset succeeded.
 Assert-FixturePanes
 Set-QaText 'Ouzen.Files.FilterText1' ''
 Press-Qa 'Ouzen.Files.Filter1'
 try{
  Assert-FixturePanes
  $expectedCount=if($Language -eq 'ar'){'عدد العناصر المعروضة 3'}else{'3 shown'}
  Wait-Qa { (Get-QaText 'Ouzen.Files.FilterText1') -ceq '' -and @(Find-Owned $expectedCount $false).Count -eq 1 } 'Clearing the actual filter did not restore three left-fixture results' 25
  Write-Host 'PASS actual filter clear restored all three left-fixture files'
 }catch{Write-PaneDiagnostics 1;throw}
 Select-QaFile 1 $moveName
 Assert-FixturePanes
 Press-Qa 'Ouzen.Files.Move1'
 Confirm-Qa (Join-Path $left $moveName) $right
 Wait-Qa {!(Test-Path -LiteralPath (Join-Path $left $moveName)) -and (Test-Path -LiteralPath (Join-Path $right $moveName))} 'Actual UI move did not complete'
 Wait-Status $(if($Language -eq 'ar'){'تم النقل إلى:'}else{'Moved to:'})
 Assert-FixturePanes
 Press-Qa 'Ouzen.Files.Undo'
 Confirm-Qa (Join-Path $right $moveName) (Join-Path $left $moveName)
 Wait-Qa {(Test-Path -LiteralPath (Join-Path $left $moveName)) -and !(Test-Path -LiteralPath (Join-Path $right $moveName))} 'Actual undo did not restore'
 if([IO.File]::ReadAllText((Join-Path $left $moveName)) -ne 'move original'){throw 'Undo modified file'}
 Wait-Status $(if($Language -eq 'ar'){'تم التراجع عن النقل.'}else{'Move undone.'})
 Select-QaFile 1 $recycleName
 Assert-FixturePanes
 Press-Qa 'Ouzen.Files.Recycle1'
 Confirm-Qa (Join-Path $left $recycleName)
 # Deliberately never auto-accept any shell permanent-delete warning.
 Wait-Qa {!(Test-Path -LiteralPath (Join-Path $left $recycleName))} 'Actual native recycle did not finish; review shell warnings' 60
 $shell=New-Object -ComObject Shell.Application
 $bin=$shell.Namespace(10)
 if(!$bin){throw 'Windows Recycle Bin unavailable'}
 $match=@($bin.Items()|Where-Object {$_.Name -eq $recycleName -or $_.Name -eq [IO.Path]::GetFileNameWithoutExtension($recycleName)})
 if($match.Count -ne 1){throw 'Exact fixture not found in native Recycle Bin'}
 Write-Host "PASS actual $Language UI: navigation, dual panes, tab, filter, copy, no overwrite, move, verified undo, Windows Recycle Bin; original files and existing destination preserved"
}finally{
 $p=Exact-Ui
 if($p){$p.CloseMainWindow()|Out-Null}
 # Only the unique runner-created fixture; no other app settings, files, or Recycle bin items are removed.
 if(Test-Path -LiteralPath $fixture){Remove-Item -LiteralPath $fixture -Recurse -Force}
 $log=Join-Path $state 'ui.log'
 if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 35}
}
