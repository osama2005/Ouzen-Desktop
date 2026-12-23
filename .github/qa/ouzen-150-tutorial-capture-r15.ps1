# Separate, review-only Ouzen Desktop 1.5.0 tutorial capture.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$App,
 [Parameter(Mandatory)][string]$Evidence,
 [Parameter(Mandatory)][string]$PortableDigest,
 [Parameter(Mandatory)][string]$SourceRun,
 [Parameter(Mandatory)][string]$SourceArtifact,
 [Parameter(Mandatory)][string]$SourceHead
)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or $env:GITHUB_REPOSITORY -cne 'osama2005/Ouzen-Desktop' -or
   $env:GITHUB_REF -cne 'refs/heads/ouzen-150-tutorial-capture-r15') { throw 'Wrong execution boundary' }
if($App -notlike "$env:RUNNER_TEMP\*" -or $Evidence -notlike "$env:RUNNER_TEMP\*" -or
   $PortableDigest -cnotmatch '^[0-9a-f]{64}$' -or $SourceHead -cnotmatch '^[0-9a-f]{40}$' -or
   $SourceRun -cnotmatch '^[0-9]+$' -or $SourceArtifact -cnotmatch '^[0-9]+$') { throw 'Wrong provenance or directory' }
if(Test-Path -LiteralPath "$env:LOCALAPPDATA\OuzenDesktop"){throw 'Profile was not disposable/fresh'}
if(Test-Path -LiteralPath $Evidence){throw 'Capture folder already exists'}
$null=New-Item -ItemType Directory -Path $Evidence
$manifest=[ordered]@{
 schema=1; repository=$env:GITHUB_REPOSITORY; version='1.5.0'; portable_sha256=$PortableDigest;
 source_run_id=$SourceRun; source_artifact_id=$SourceArtifact; source_head_sha=$SourceHead;
 capture_run_id=$env:GITHUB_RUN_ID; capture_method='PrintWindow: verified app PID, client only; no desktop fallback';
 ordered='sequence, elapsed_ms per clip; timing is observational';
 captures=[Collections.Generic.List[object]]::new()
}
function Write-Manifest {
 $manifest | ConvertTo-Json -Depth 14 | Set-Content -LiteralPath (Join-Path $Evidence 'capture-manifest.json') -Encoding utf8
}
if(-not [Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0){
 $manifest['status']='SKIPPED_NO_INTERACTIVE_SESSION'; Write-Manifest; return
}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing.Common
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TutorialCapture {
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int max);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumFn callback,IntPtr data);
 delegate bool EnumFn(IntPtr hwnd,IntPtr data);
 public static IntPtr MainWindow(uint id) {
   IntPtr match=IntPtr.Zero;
   EnumWindows((h,l) => {
     if(!Owns(h,id)||!IsWindowVisible(h))return true;
     var label=new System.Text.StringBuilder(160);
     GetWindowText(h,label,label.Capacity);
     if(label.ToString()!="Ouzen Desktop")return true;
     if(match!=IntPtr.Zero){match=IntPtr.Zero;return false;}
     match=h;return true;
   },IntPtr.Zero);
   return match;
 }
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
 [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
 public static bool HasInputDesktop() {
   IntPtr h=OpenInputDesktop(0,false,1); if(h==IntPtr.Zero)return false;
   CloseDesktop(h); return true;
 }
 public static bool Owns(IntPtr h,uint id) {
   uint pid; return h!=IntPtr.Zero && GetWindowThreadProcessId(h,out pid)!=0 && id==pid;
 }
 public static void Ready(IntPtr h,uint id) {
   if(!Owns(h,id)) throw new InvalidOperationException("WRONG_WINDOW");
   ShowWindowAsync(h,3); SetForegroundWindow(h);
 }
 public static Rect Client(IntPtr h,uint id) {
   Rect r;
   if(!Owns(h,id)||!IsWindowVisible(h)||IsIconic(h)||!GetClientRect(h,out r))throw new InvalidOperationException("UNAVAILABLE_WINDOW");
   return r;
 }
 public static bool Render(IntPtr h,uint id,IntPtr dc) {
   return Owns(h,id) && PrintWindow(h,dc,3) && Owns(h,id);
 }
}
'@
function TakePng([IntPtr]$h,[uint32]$id,[string]$Path) {
 $r=[TutorialCapture]::Client($h,$id);$w=$r.R-$r.L;$k=$r.B-$r.T
 if($w -lt 980 -or $k -lt 580 -or $w -gt 2560 -or $k -gt 1600){throw 'UNSUPPORTED_WINDOW_SIZE'}
 $b=[Drawing.Bitmap]::new($w,$k,[Drawing.Imaging.PixelFormat]::Format32bppRgb)
 try{
   $g=[Drawing.Graphics]::FromImage($b)
   try{
     $g.Clear([Drawing.Color]::Black);$dc=$g.GetHdc()
     try{$drawn=[TutorialCapture]::Render($h,$id,$dc)}
     finally{$g.ReleaseHdc($dc)}
   }finally{$g.Dispose()}
   if(!$drawn){throw 'WINDOW_RENDER_UNAVAILABLE'}
   $seen=[Collections.Generic.HashSet[int]]::new()
   for($j=1;$j -le 8;$j++){for($i=1;$i -le 8;$i++){
      $null=$seen.Add($b.GetPixel([int]($w*$i/9),[int]($k*$j/9)).ToArgb())
   }}
   if($seen.Count -lt 5){throw 'BLANK_OR_THROTTLED_FRAME'}
   $b.Save($Path,[Drawing.Imaging.ImageFormat]::Png)
   return "$($w)x$k"
 }finally{$b.Dispose()}
}
if(-not [TutorialCapture]::HasInputDesktop()){$manifest['status']='SKIPPED_NO_INPUT_DESKTOP';Write-Manifest;return}
$managed=Join-Path $App 'Ouzen.Desktop.UI.exe'
$launcher=Join-Path $App 'OuzenDesktop.exe'
$core=Join-Path $App 'Ouzen.Desktop.Core.exe'
# Exact embedded resources are checked independently before any execution.
foreach($f in @($managed,$launcher,$core)){
 $v=(Get-Item -LiteralPath $f).VersionInfo
 $fixed="$($v.ProductMajorPart).$($v.ProductMinorPart).$($v.ProductBuildPart).$($v.ProductPrivatePart)"
 if($fixed -cne '1.5.0.0'){throw 'Wrong fixed candidate PE version'}
 if($f -ceq $managed){
   if($v.ProductVersion -cnotmatch '^1\.5\.0(?:\+[a-fA-F0-9]{7,64})?$'){throw 'Wrong managed candidate version'}
 }elseif($v.ProductVersion -and $v.ProductVersion -cne '1.5.0'){throw 'Conflicting native candidate version'}
}
$desc=[System.Windows.Automation.TreeScope]::Descendants
$ae=[System.Windows.Automation.AutomationElement]
function Proc {
 foreach($p in (Get-Process -Name 'Ouzen.Desktop.UI' -ErrorAction SilentlyContinue | Where-Object { $_.Path -ceq $managed })){
   $h=[TutorialCapture]::MainWindow($p.Id)
   if($h -ne [IntPtr]::Zero -and [TutorialCapture]::Owns($h,$p.Id)){
      return [pscustomobject]@{Id=$p.Id; MainWindowHandle=$h; Process=$p}
   }
 }
}
function WaitFor([scriptblock]$PollCondition,[int]$Seconds=5){
 $timer=[Diagnostics.Stopwatch]::StartNew()
 do {
   try { $candidate=&$PollCondition; if($candidate){return $candidate} }
   catch [System.Windows.Automation.ElementNotAvailableException] {}
   Start-Sleep -Milliseconds 100
 } while($timer.Elapsed.TotalSeconds -lt $Seconds)
 return $null
}
function FindUi([string[]]$ExpectedNames,[string[]]$ControlTypes=@(),
    [System.Windows.Automation.AutomationPattern[]]$RequiredAny=@(), $SearchRoot=$null){
 $owned=Proc
 if(!$owned -or ![TutorialCapture]::Owns($owned.MainWindowHandle,$owned.Id)){return $null}
 if($null -eq $SearchRoot){
    $h=[IntPtr]$owned.MainWindowHandle
    if($h -eq [IntPtr]::Zero -or ![TutorialCapture]::Owns($h,$owned.Id)){return $null}
    try{$SearchRoot=$ae::FromHandle($h)}catch{return $null}
    if(!$SearchRoot){return $null}
 }
 $offscreen=$null
 foreach($peerLabel in $ExpectedNames){
   $condition=[System.Windows.Automation.PropertyCondition]::new($ae::NameProperty,$peerLabel)
   foreach($item in $SearchRoot.FindAll($desc,$condition)){
     if($item.Current.ProcessId -ne $owned.Id -or !$item.Current.IsEnabled){continue}
     if($ControlTypes.Count -and ($item.Current.ControlType.ProgrammaticName -replace '^ControlType\.','') -cnotin $ControlTypes){continue}
     if($RequiredAny.Count){
       $can=$false
       foreach($kind in $RequiredAny){
         $supported=$null
         if($item.TryGetCurrentPattern($kind,[ref]$supported)){$can=$true;break}
       }
       if(!$can){continue}
     }
     if(!$item.Current.IsOffscreen){return $item}
     if(!$offscreen){$offscreen=$item}
   }
 }
 return $offscreen
}
function Need([string[]]$WantedNames,[string[]]$WantedTypes=@(),
    [System.Windows.Automation.AutomationPattern[]]$WantedPatterns=@()){
 $peer=WaitFor {FindUi -ExpectedNames $WantedNames -ControlTypes $WantedTypes -RequiredAny $WantedPatterns}
 if($null -eq $peer){throw 'CONTROL_UNAVAILABLE'}
 return $peer
}
function Reveal($peer){
 $scroll=$null
 if($peer.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)){$scroll.ScrollIntoView()}
}
function OwnedInvokePeer([string[]]$WantedButtonNames) {
 $view=Proc
 if(!$view -or ![TutorialCapture]::Owns($view.MainWindowHandle,$view.Id)){return $null}
 $tree=$ae::FromHandle([IntPtr]$view.MainWindowHandle)
 $invokePattern=[System.Windows.Automation.InvokePattern]::Pattern
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $matches=@{}
 foreach($labelText in $WantedButtonNames){
   $matchExact=[System.Windows.Automation.PropertyCondition]::new($ae::NameProperty,$labelText)
   foreach($leaf in $tree.FindAll($desc,$matchExact)){
     if($leaf.Current.ProcessId -ne $view.Id -or !$leaf.Current.IsEnabled -or $leaf.Current.IsOffscreen){continue}
     $leafBounds=$leaf.Current.BoundingRectangle
     if($leafBounds.IsEmpty -or $leafBounds.Width -le 0 -or $leafBounds.Height -le 0){continue}
     if($leaf.Current.ControlType.ProgrammaticName -ceq 'ControlType.Button'){$ancestor=$leaf}
     elseif($leaf.Current.ControlType.ProgrammaticName -ceq 'ControlType.Text'){$ancestor=$walker.GetParent($leaf)}
     else{continue}
     for($distance=0;$ancestor -and $distance -lt 6;$distance++){
       $snapshot=$ancestor.Current
       if($snapshot.ProcessId -ne $view.Id -or $snapshot.ControlType.ProgrammaticName -ceq 'ControlType.Window'){break}
       if($snapshot.ControlType.ProgrammaticName -ceq 'ControlType.Button'){
         $bounds=$snapshot.BoundingRectangle
         $invokable=$null
         if($snapshot.IsEnabled -and !$snapshot.IsOffscreen -and !$bounds.IsEmpty -and
            $bounds.Contains($leafBounds) -and $ancestor.TryGetCurrentPattern($invokePattern,[ref]$invokable)){
           $key=$ancestor.GetRuntimeId() -join ','
           if($key){$matches[$key]=$ancestor}
         }
         break
       }
       $ancestor=$walker.GetParent($ancestor)
     }
   }
 }
 if($matches.Count -gt 1){throw 'AMBIGUOUS_OWNED_BUTTON'}
 if($matches.Count -eq 1){return @($matches.Values)[0]}
 return $null
}
function InvokeButton([string[]]$ButtonNames) {
 $invoke=[System.Windows.Automation.InvokePattern]::Pattern
 $peer=WaitFor {OwnedInvokePeer $ButtonNames}
 if(!$peer){throw 'CONTROL_UNAVAILABLE'}
 $view=Proc;$buttonAction=$null
 if(!$view -or ![TutorialCapture]::Owns($view.MainWindowHandle,$view.Id) -or
    $peer.Current.ProcessId -ne $view.Id -or $peer.Current.IsOffscreen -or
    !$peer.TryGetCurrentPattern($invoke,[ref]$buttonAction)){throw 'INVOKE_UNAVAILABLE'}
 $buttonAction.Invoke()
}
function ChooseLanguage([string[]]$LanguageNames){
 $invoke=[System.Windows.Automation.InvokePattern]::Pattern
 $selection=[System.Windows.Automation.SelectionItemPattern]::Pattern
 $toggle=[System.Windows.Automation.TogglePattern]::Pattern
 $peer=Need $LanguageNames @('Button','RadioButton') @($selection,$invoke,$toggle)
 Reveal $peer; $action=$null
 if($peer.TryGetCurrentPattern($selection,[ref]$action)){$action.Select();return}
 if($peer.TryGetCurrentPattern($invoke,[ref]$action)){$action.Invoke();return}
 if($peer.TryGetCurrentPattern($toggle,[ref]$action)){
   if($action.Current.ToggleState.ToString() -ne 'On'){$action.Toggle()}
   return
 }
 throw 'LANGUAGE_ACTION_UNAVAILABLE'
}
function PickCombo($comboPeer,[string[]]$ChoiceNames){
 $expandPattern=[System.Windows.Automation.ExpandCollapsePattern]::Pattern
 $selectionPattern=[System.Windows.Automation.SelectionItemPattern]::Pattern
 $expander=$null
 Reveal $comboPeer
 if(!$comboPeer.TryGetCurrentPattern($expandPattern,[ref]$expander)){throw 'COMBO_UNAVAILABLE'}
 $expander.Expand()
 # Prefer the exact palette combo's own descendants. WinUI may host the open list
 # elsewhere inside its app-owned window; still require owner PID and selection peer.
 $choice=WaitFor {FindUi -ExpectedNames $ChoiceNames -ControlTypes @('ListItem','DataItem') -RequiredAny @($selectionPattern) -SearchRoot $comboPeer}
 if($null -eq $choice){$choice=Need $ChoiceNames @('ListItem','DataItem') @($selectionPattern)}
 Reveal $choice;$selector=$null
 if(!$choice.TryGetCurrentPattern($selectionPattern,[ref]$selector)){throw 'COMBO_SELECTION_UNAVAILABLE'}
 $selector.Select()
}
function ToggleOn([string[]]$ToggleNames){
 $togglePattern=[System.Windows.Automation.TogglePattern]::Pattern
 $peer=Need $ToggleNames @() @($togglePattern)
 Reveal $peer; $action=$null
 if(!$peer.TryGetCurrentPattern($togglePattern,[ref]$action)){throw 'TOGGLE_UNAVAILABLE'}
 if($action.Current.ToggleState.ToString() -ne 'On'){$action.Toggle()}
 if(!(WaitFor {
      $fresh=FindUi -ExpectedNames $ToggleNames -RequiredAny @($togglePattern)
      $status=$null
      if($fresh -and $fresh.TryGetCurrentPattern($togglePattern,[ref]$status) -and $status.Current.ToggleState.ToString() -eq 'On'){$true}
   })){throw 'TOGGLE_NOT_OBSERVED'}
}
function GridValue($gridPeer,[string]$WantedSpacing){
 $val=$null
 $range=$null
 Reveal $gridPeer
 if($gridPeer.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$range) -and !$range.Current.IsReadOnly){
   $range.SetValue([double]$WantedSpacing); return
 }
 if($gridPeer.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$val) -and !$val.Current.IsReadOnly){
   $val.SetValue($WantedSpacing); return
 }
 throw 'NUMBERBOX_UNAVAILABLE'
}
function SavedPalette([string]$ExpectedPalette){
 $settingsFile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop\settings.json'
 try {
   if(!(Test-Path -LiteralPath $settingsFile -PathType Leaf)){return $false}
   $paletteReceipt=Get-Content -LiteralPath $settingsFile -Raw | ConvertFrom-Json -AsHashtable
   return ($paletteReceipt['workspacePalette'] -ceq $ExpectedPalette)
 }catch{return $false}
}
function WorkspaceBackground($p){
 # A consistent large region of candidate-rendered settings chrome differentiates palette changes.
 $f=Join-Path $env:RUNNER_TEMP ("palette-probe-"+[guid]::NewGuid().ToString('N')+".png")
 try{
   $null=(TakePng $p.MainWindowHandle $p.Id $f)
   $b=[Drawing.Bitmap]::new($f)
   try{return ('{0:x8}/{1:x8}/{2:x8}' -f $b.GetPixel([int]($b.Width*.53),67).ToArgb(),
       $b.GetPixel([int]($b.Width*.60),67).ToArgb(),$b.GetPixel([int]($b.Width*.85),67).ToArgb())}
   finally{$b.Dispose()}
 }finally{if(Test-Path -LiteralPath $f){Remove-Item -LiteralPath $f}}
}
function Take([string]$step,[int]$n=6){
 for($j=0;$j -lt $n;$j++){
   $pidWin=Proc
   if(!$pidWin -or $pidWin.Id -ne $subject.Id -or $pidWin.MainWindowHandle -ne $subject.MainWindowHandle){throw 'WINDOW_CHANGED'}
   $file='frame-{0:000}.png' -f $frames.Count
   $elapsed=$clipClock.ElapsedMilliseconds
   $path=Join-Path $temp $file
   $dim=(TakePng $pidWin.MainWindowHandle $pidWin.Id $path)
   if($frames.Count -gt 0 -and $frames[0].dimensions -cne $dim){throw 'GEOMETRY_CHANGED'}
   $frames.Add([ordered]@{file=$file;sequence=$frames.Count;elapsed_ms=$elapsed;step=$step;dimensions=$dim;
     sha256=(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant()})
   if($j+1 -lt $n){Start-Sleep -Milliseconds 48}
 }
}
function Clip([string]$Id,[string]$Lang,[scriptblock]$Execute){
 $temp=Join-Path $env:RUNNER_TEMP ('ouzen-capture-private-'+[guid]::NewGuid().ToString('N'))
 $null=New-Item -ItemType Directory -Path $temp
 $subject=Proc
 $clipClock=[Diagnostics.Stopwatch]::StartNew()
 $frames=[Collections.Generic.List[object]]::new()
 $result=[ordered]@{id=$Id;language=$Lang;status='SKIPPED_OR_UNPROVED'}
 try{
   if(!$subject){throw 'APP_UNAVAILABLE'}
   &$Execute
   if($frames.Count -lt 8 -or @($frames | Select-Object -ExpandProperty sha256 -Unique).Count -lt 2){throw 'INSUFFICIENT_REAL_FRAMES'}
   $loc=Join-Path $Evidence "$Id-$Lang"
   Move-Item -LiteralPath $temp -Destination $loc
   $result.status='CAPTURED_REVIEW_REQUIRED'
   $result['frames']=$frames
 }catch {
   $reason=$_.Exception.Message
   $result['reason']=if($reason -match '^[A-Z_]{4,38}$'){$reason}else{'UI_OR_CAPTURE_UNAVAILABLE'}
 }finally {
   if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp -Recurse -Force}
   $manifest.captures.Add($result)
 }
}
function StaticView([string]$Id,[string]$Lang){
 $p=Proc
 if(!$p){return}
 $f=Join-Path $Evidence "$Id-$Lang.png"
 try{
   $dim=(TakePng $p.MainWindowHandle $p.Id $f)
   $manifest.captures.Add([ordered]@{id=$Id;language=$Lang;status='CAPTURED_REVIEW_REQUIRED';file=[IO.Path]::GetFileName($f);dimensions=$dim;sha256=(Get-FileHash -LiteralPath $f).Hash.ToLowerInvariant()})
 }catch {if(Test-Path -LiteralPath $f){Remove-Item -LiteralPath $f}}
}
$settings=@('Settings','الإعدادات'); $appearance=@('Appearance','المظهر');$homeButtons=@('Home','الرئيسية')
$widgets=@('Widgets','الويدجت'); $save=@('Save settings','حفظ الإعدادات')
$fold=@('Collapse sidebar','طي القائمة');$open=@('Expand sidebar','توسيع القائمة')
try{
 # Original FullSmoke is pinned by the workflow; launch only this attested extracted archive.
 & "$env:GITHUB_WORKSPACE\Ouzen.Desktop.Tests\FullSmoke.ps1" -App $App | Out-Null
 $p=WaitFor {Proc} 10
 if(!$p){$manifest['status']='SKIPPED_NO_SCOPED_WINDOW';return}
 [TutorialCapture]::Ready($p.MainWindowHandle,$p.Id)
 Start-Sleep -Milliseconds 500
 # Prefer Arabic, switch via native language control if supported. No settings file edits.
 if(!(FindUi @('الإعدادات') 'Button')){
   try{InvokeButton $settings;ChooseLanguage @('العربية');InvokeButton $save;Start-Sleep -Milliseconds 400}catch{}
 }
 $lang=if(FindUi @('الإعدادات') 'Button'){'AR'}else{'EN'}
 try{InvokeButton $homeButtons; $null=Need $settings 'Button';StaticView 'home' $lang}catch{}
 Clip 'sidebar' $lang {
   if(FindUi $open 'Button'){InvokeButton $open}
   $null=Need $fold 'Button'
   Take 'expanded' 6
   InvokeButton $fold
   Take 'first-fold-window' 15
   $null=Need $open 'Button'
   Take 'collapsed' 5
   InvokeButton $open
   Take 'first-expand-window' 15
   $null=Need $fold 'Button'
   Take 'expanded-again' 6
 }
 Clip 'theme' $lang {
   InvokeButton $settings;InvokeButton $appearance
   $expandPattern=[System.Windows.Automation.ExpandCollapsePattern]::Pattern
   $combo=Need @('Interface palette','ألوان الواجهة') 'ComboBox' @($expandPattern)
   StaticView 'settings-appearance' $lang
   $p=Proc;$before=WorkspaceBackground $p
   Take 'before' 5
   PickCombo $combo @('Cocoa','كاكاو')
   Take 'cocoa-selected' 6
   InvokeButton $save
   if(!(WaitFor {SavedPalette 'cocoa'} 7)){throw 'PALETTE_SAVE_NOT_OBSERVED'}
   if(!(WaitFor { $candidateWindow=Proc; if($candidateWindow -and (WorkspaceBackground $candidateWindow) -cne $before){$true} } 7)){
      throw 'PALETTE_REDRAW_NOT_OBSERVED'
   }
   Take 'saved-palette' 10
   InvokeButton $widgets
   $null=Need @('Productivity','الإنتاجية') 'Button'
   Take 'widgets-after-save' 9
 }
 try{
   InvokeButton $widgets;$null=Need @('Productivity','الإنتاجية') 'Button';StaticView 'widgets' $lang
   # Record the actual editor only if it opens and durable setting/appearance changes
   # are accessible. This deliberately does not capture the desktop reflow.
   Clip 'widget-editor-settings' $lang {
     if(!(FindUi @('Edit widgets','تعديل الويدجت') 'Button')){
       InvokeButton @('Digital clock','ساعة رقمية')
       InvokeButton $widgets
     }
     InvokeButton @('Edit widgets','تعديل الويدجت')
     $names=@('Grid spacing (px at 100%)','تباعد الشبكة (بكسل عند 100٪)')
     $numericPatterns=@([System.Windows.Automation.RangeValuePattern]::Pattern,[System.Windows.Automation.ValuePattern]::Pattern)
     $grid=Need $names @('Spinner','Edit','Custom') $numericPatterns
     Take 'before' 4
     ToggleOn @('Arrange in desktop grid','الترتيب ضمن شبكة سطح المكتب')
     GridValue $grid '32'
     ToggleOn @('Pill / island shape','شكل كبسولة / جزيرة')
     Take 'changed-draft-settings' 7
     InvokeButton @('Apply changes','تطبيق التغييرات')
     $e=Need $names @('Spinner','Edit','Custom') $numericPatterns
     $range=$null;$value=$null
     $pill=Need @('Pill / island shape','شكل كبسولة / جزيرة') @() @([System.Windows.Automation.TogglePattern]::Pattern);$pstate=$null
     if(!$pill.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pstate) -or
        $pstate.Current.ToggleState.ToString() -ne 'On'){throw 'PILL_NOT_OBSERVED'}
     if($e.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$range)){
       if($range.Current.Value -ne 32){throw 'SPACING_NOT_OBSERVED'}
     }elseif($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$value)){
       if($value.Current.Value -notmatch '^(32|٣٢)$'){throw 'SPACING_NOT_OBSERVED'}
     }else{throw 'SPACING_NOT_OBSERVED'}
     Take 'after-apply-settings-only' 8
   }
 }catch{}
 # English static comparison only after an observed accessible locale change.
 if($lang -eq 'AR'){
   try{InvokeButton $settings;ChooseLanguage @('English');InvokeButton $save
      $null=Need @('Settings') 'Button';InvokeButton @('Widgets');$null=Need @('Productivity') 'Button';StaticView 'widgets' 'EN'
   }catch{}
 }
 $manifest['status']='DONE_CHECK_PER_CAPTURE'
 if($manifest.captures.Count -eq 0){$manifest['status']='SKIPPED_NO_ACCESSIBLE_CAPTURE'}
}finally{
 try{ $p=Proc; if($p){$null=$p.Process.CloseMainWindow()} }catch{}
 if(!$manifest.Contains('status')){$manifest['status']='PROBE_ERROR_OR_PARTIAL'}
 Write-Manifest
}
