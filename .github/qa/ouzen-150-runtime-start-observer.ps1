# Automated Windows probe, to be run only on the ephemeral hosted candidate job.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Evidence)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or $env:GITHUB_REPOSITORY -cne 'osama2005/Ouzen-Desktop' -or $env:GITHUB_REF -cne 'refs/heads/ouzen-150-tutorial-capture-only'){throw 'Rejected non-disposable test target'}
if(-not [Environment]::UserInteractive){ 'NOT RUN: hosted runner has no interactive Windows input desktop'; return }
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing.Common
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class OuzenSmoke {
  [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string name,string title);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out Rect r);
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [StructLayout(LayoutKind.Sequential)] struct Point { public int X,Y; }
  [StructLayout(LayoutKind.Sequential)] struct Gui { public uint cbSize,flags; public IntPtr active,focus,capture,menuOwner,moveSize,caret; public Rect caretRect; }
  [StructLayout(LayoutKind.Sequential)] struct Mouse { public int dx,dy; public uint data,flags,time; public UIntPtr extra; }
  [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public Mouse mouse; }
  [StructLayout(LayoutKind.Sequential)] struct Input { public uint type; public InputUnion data; }
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
  [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
  [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint id,ref Gui value);
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action,uint param,out Rect rect,uint flags);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
  [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count, [In] Input[] inputs,int size);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int max);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder title,int max);
  static string NativeClass(IntPtr h) {
    var value=new System.Text.StringBuilder(128);
    return GetClassName(h,value,value.Capacity)>0?value.ToString():"";
  }
  static IntPtr OwnedStartByClass(uint owner,bool requireVisible) {
    IntPtr h=IntPtr.Zero,found=IntPtr.Zero;
    for(int attempts=0;attempts<32;attempts++){
      h=FindWindowEx(IntPtr.Zero,h,"OuzenStartPanel",null);
      if(h==IntPtr.Zero)return found;
      if(OwnThread(h,owner)==0||(requireVisible&&!IsWindowVisible(h)))continue;
      var title=new System.Text.StringBuilder(128);
      if(GetWindowText(h,title,title.Capacity)<=0)continue;
      string value=title.ToString();
      if(value!="Ouzen Start"&&value!="قائمة أوزن")continue;
      if(found!=IntPtr.Zero)throw new Exception("Ambiguous exact app-owned Start window");
      found=h;
    }
    throw new Exception("Too many same-class Start window candidates");
  }
  public static IntPtr OwnedStart(uint owner){return OwnedStartByClass(owner,true);}
  public static string StartObservation(uint owner) {
    var popup=OwnedStartByClass(owner,false);
    var fg=GetForegroundWindow();
    return "owned Start popup "+(popup==IntPtr.Zero?"missing":IsWindowVisible(popup)?"visible":"prepared but hidden")+
      "; foreground owned class "+(OwnThread(fg,owner)==0?"not owned":NativeClass(fg));
  }
  public static IntPtr OwnedStartChild(IntPtr parent,uint owner,string type) {
    if(OwnThread(parent,owner)==0||NativeClass(parent)!="OuzenStartPanel"||(type!="Edit"&&type!="ListBox"))
      return IntPtr.Zero;
    var child=FindWindowEx(parent,IntPtr.Zero,type,null);
    return OwnThread(child,owner)!=0&&IsWindowVisible(child)&&String.Equals(NativeClass(child),type,StringComparison.OrdinalIgnoreCase)
      ?child:IntPtr.Zero;
  }
  static uint OwnThread(IntPtr h,uint wanted){uint actual;uint thread=GetWindowThreadProcessId(h,out actual);return h!=IntPtr.Zero&&actual==wanted?thread:0;}
  static IntPtr CaptureByGui(uint thread){
    var info=new Gui{cbSize=(uint)Marshal.SizeOf(typeof(Gui))};
    if(!GetGUIThreadInfo(thread,ref info))throw new Exception("Cannot read the exact owned Dock GUI thread capture");
    return info.capture;
  }
  static void MouseButton(uint flags){
    var input=new Input{type=0,data=new InputUnion{mouse=new Mouse{flags=flags}}};
    if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(Input)))!=1)
      throw new Exception("Windows did not queue the scoped Dock input; error="+Marshal.GetLastWin32Error());
  }
  public static string ClickVerifiedStart(IntPtr dock,uint owner) {
    var thread=OwnThread(dock,owner);
    if(thread==0||!IsWindowVisible(dock))throw new Exception("Dock Start target no longer belongs to intended Core PID");
    var priorDpi=SetThreadDpiAwarenessContext(new IntPtr(-4));
    if(priorDpi==IntPtr.Zero)throw new Exception("Cannot use exact physical monitor coordinates");
    try{
      Rect client;
      var dpi=GetDpiForWindow(dock);
      if(dpi<48||dpi>768||!GetClientRect(dock,out client))throw new Exception("Cannot read exact Dock start client geometry");
      int startRight=(int)(53*dpi+48)/96; // matches native round(53*displayDpi/96)
      if(startRight<12||client.R<startRight||client.B<12)throw new Exception("Dock native Start hit region is invalid");
      var point=new Point{X=startRight/2,Y=client.B/2};
      if(!ClientToScreen(dock,ref point))throw new Exception("Cannot convert known owned client hit point");
      if(WindowFromPoint(point)!=dock||OwnThread(dock,owner)!=thread)throw new Exception("Known Start hit point is not physically mapped to exact owned Dock");
      Point current;
      if(!SetCursorPos(point.X,point.Y)||!GetCursorPos(out current)||current.X!=point.X||current.Y!=point.Y||WindowFromPoint(current)!=dock)
        throw new Exception("Physical cursor did not arrive on the verified owned Start hit target");
      if(CaptureByGui(thread)!=IntPtr.Zero)throw new Exception("Existing mouse capture on intended Core UI thread");
      bool down=false;
      try{
        MouseButton(0x0002);down=true;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(CaptureByGui(thread)!=dock){
          if(watch.ElapsedMilliseconds>=1100||OwnThread(dock,owner)!=thread)
            throw new Exception("Exact Dock never acquired native mouse capture after real Start-button down");
          System.Threading.Thread.Sleep(20);
        }
        if(!GetCursorPos(out current)||current.X!=point.X||current.Y!=point.Y||OwnThread(dock,owner)!=thread)
          throw new Exception("Physical cursor or candidate changed during scoped Start input");
      }finally{if(down)MouseButton(0x0004);}
      var release=System.Diagnostics.Stopwatch.StartNew();
      while(CaptureByGui(thread)==dock){
        if(release.ElapsedMilliseconds>=1100)throw new Exception("Exact Dock never released native capture after the actual Start-button up");
        System.Threading.Thread.Sleep(20);
      }
      return "exact Dock PID "+owner+" GUI thread "+thread+", "+dpi+" DPI, verified OS hit "+point.X+","+point.Y+
             ", real mouse down confirmed by native owned capture, and real mouse up cleared the owned Dock capture";
    }finally{SetThreadDpiAwarenessContext(priorDpi);}
  }
}
'@
$root=[System.Windows.Automation.TreeScope]::Descendants
$managed=Join-Path $App 'Ouzen.Desktop.UI.exe'
$corePath=Join-Path $App 'Ouzen.Desktop.Core.exe'
$launcher=Join-Path $App 'OuzenDesktop.exe'
function Wait-True([scriptblock]$PollCondition,[string]$FailureMessage,[int]$Seconds=12) {
    $stop=[DateTime]::UtcNow.AddSeconds($Seconds)
    do { $v=& $PollCondition; if($v){return $v}; Start-Sleep -Milliseconds 250 } while([DateTime]::UtcNow -lt $stop)
    throw $FailureMessage
}
function ExactProcess([string]$name,[string]$file) {
    Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object Path -eq $file | Select-Object -First 1
}
function OwnedUiWindow([int]$ExcludePid=0) {
  $p=ExactProcess 'Ouzen.Desktop.UI' $managed
  if($null -eq $p -or $p.Id -eq $ExcludePid){return $null}
  try {
    $p.Refresh()
    if($p.HasExited){return $null}
    $h=[IntPtr]$p.MainWindowHandle
  } catch [System.InvalidOperationException] {
    if($p.HasExited){return $null}
    throw
  }
  if($h -eq [IntPtr]::Zero -or !(Owns $h $p.Id) -or ![OuzenSmoke]::IsWindowVisible($h)){return $null}
  [pscustomobject]@{ Process=$p; Id=$p.Id; Handle=$h }
}
function Ui([string[]]$Names,[string]$Type='') {
  $target=OwnedUiWindow
  if($null -eq $target){return $null}
  try {
    $w=[System.Windows.Automation.AutomationElement]::FromHandle($target.Handle)
  } catch [System.ArgumentException] {
    if(!(Owns $target.Handle $target.Id) -or ![OuzenSmoke]::IsWindowVisible($target.Handle)){return $null}
    throw
  } catch [System.Windows.Automation.ElementNotAvailableException] {
    return $null
  }
  try {
    foreach($n in $Names) {
       $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$n)
       foreach($e in $w.FindAll($root,$condition)){
         if(!$e.Current.IsEnabled -or $e.Current.ProcessId -ne $target.Id){continue}
         if($Type -and $e.Current.ControlType.ProgrammaticName -cne "ControlType.$Type"){continue}
         return $e
       }
    }
  } catch [System.Windows.Automation.ElementNotAvailableException] {
    return $null
  }
  return $null
}
function NamedToggle([string[]]$Names) {
  $target=OwnedUiWindow
  if($null -eq $target){return $null}
  try {
    $w=[System.Windows.Automation.AutomationElement]::FromHandle($target.Handle)
    foreach($n in $Names){
      $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$n)
      foreach($e in $w.FindAll($root,$condition)){
        if(!$e.Current.IsEnabled -or $e.Current.ProcessId -ne $target.Id){continue}
        $pattern=$null
        if($e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pattern)){
          return [pscustomobject]@{ Element=$e; Toggle=$pattern; Name=$n; Id=$target.Id; Type=$e.Current.ControlType.ProgrammaticName }
        }
      }
    }
  } catch [System.ArgumentException] {
    if(!(Owns $target.Handle $target.Id) -or ![OuzenSmoke]::IsWindowVisible($target.Handle)){return $null}
    throw
  } catch [System.Windows.Automation.ElementNotAvailableException] {
    return $null
  }
  return $null
}
function Set-UserToggleOn([string[]]$BeforeNames,[string[]]$AfterNames,[string]$Feature) {
    $peer=Wait-True {NamedToggle $BeforeNames} "No owned Toggle-pattern peer for $Feature"
    if($peer.Toggle.Current.ToggleState -ne [System.Windows.Automation.ToggleState]::Off){throw "Expected $Feature initially off"}
    $scroll=$null
    if($peer.Element.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)){$scroll.ScrollIntoView()}
    $peer.Toggle.Toggle()
    $on=Wait-True {
      $candidate=NamedToggle $AfterNames
      if($candidate -and $candidate.Id -eq $peer.Id -and
         $candidate.Toggle.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On){$candidate}
    } "Owned $Feature switch did not transition Off to On" 14
    "QA: actual Toggle-pattern $Feature changed Off to On on owned PID $($on.Id) ($($on.Type))"
}
function Use-UI([string[]]$Names,[string]$Type='Button') {
    $e=Wait-True {Ui $Names $Type} "Missing user-facing control: $($Names -join ' | ')"
    $s=$null
    if($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$s)){ $s.ScrollIntoView() }
    $p=$null
    if(!$e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$p)){throw 'Button not invokable'}
    $p.Invoke()
}
function OwnedDockCreateButton([string[]]$ExactTitles) {
  $owner=OwnedUiWindow
  if(!$owner){return $null}
  $uia=[System.Windows.Automation.AutomationElement]
  $walk=[System.Windows.Automation.TreeWalker]::RawViewWalker
  $seen=@{}
  try {
    $within=$uia::FromHandle($owner.Handle)
    foreach($title in $ExactTitles){
      $name=[System.Windows.Automation.PropertyCondition]::new($uia::NameProperty,$title)
      foreach($match in $within.FindAll($root,$name)){
        if($match.Current.ProcessId -ne $owner.Id -or $match.Current.Name -cne $title){continue}
        $peer=$match
        $chain=[Collections.Generic.List[string]]::new()
        $pattern=$null
        for($depth=0;$peer -and $depth -le 5;$depth++){
          $c=$peer.Current
          if($c.ProcessId -ne $owner.Id){break}
          $chain.Add($c.ControlType.ProgrammaticName)
          if($c.ControlType.ProgrammaticName -ceq 'ControlType.Window'){break}
          if($c.ControlType.ProgrammaticName -ceq 'ControlType.Button'){
            if($c.IsEnabled -and $peer.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pattern)){
              $id=$peer.GetRuntimeId() -join '.'
              if(!$id){throw 'Cannot identify exact Dock action UIA peer'}
              if(!$seen.ContainsKey($id)){
                $seen[$id]=[pscustomobject]@{ Element=$peer; Pattern=$pattern; Title=$title; Id=$owner.Id; Route=($chain -join ' > ') }
              }
            }
            break
          }
          $peer=$walk.GetParent($peer)
        }
      }
    }
  } catch [System.ArgumentException] {
    if(!(Owns $owner.Handle $owner.Id) -or ![OuzenSmoke]::IsWindowVisible($owner.Handle)){return $null}
    throw
  } catch [System.Windows.Automation.ElementNotAvailableException] {
    return $null
  }
  if($seen.Count -gt 1){throw 'Ambiguous exact Dock creation UIA actions'}
  if($seen.Count -eq 1){return @($seen.Values)[0]}
}
function DockCreateAction([string[]]$ExactTitles) {
  $action=Wait-True {OwnedDockCreateButton $ExactTitles} 'No exact owned Dock creation label or corresponding Invoke ancestor' 14
  $scrollItem=$null
  if($action.Element.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scrollItem)){
    $scrollItem.ScrollIntoView()
  }
  $candidate=Wait-True {
    $button=OwnedDockCreateButton $ExactTitles
    if($button -and $button.Id -eq $action.Id -and $button.Element.Current.IsEnabled){$button}
  } 'Exact Dock creation Button became stale or disabled'
  "QA: invoking exact own Dock action '$($candidate.Title)' via $($candidate.Route), PID $($candidate.Id)"
  $candidate.Pattern.Invoke()
}
function Owns([IntPtr]$h,[uint32]$id) { $x=[uint32]0; $null=[OuzenSmoke]::GetWindowThreadProcessId($h,[ref]$x); $h -ne [IntPtr]::Zero -and $x -eq $id }
function Capture([IntPtr]$h,[uint32]$id,[string]$Name) {
   if(!(Owns $h $id) -or ![OuzenSmoke]::IsWindowVisible($h)){throw 'Screenshot target is not the known candidate window'}
   $null=[OuzenSmoke]::SetForegroundWindow($h)
   if([OuzenSmoke]::GetForegroundWindow() -ne $h){throw 'Refuse desktop screenshot without candidate foreground'}
   $r=[OuzenSmoke+Rect]::new(); if(![OuzenSmoke]::GetWindowRect($h,[ref]$r)){throw 'Cannot resolve candidate window bounds'}
   $width=$r.R-$r.L; $height=$r.B-$r.T
   if($width -lt 160 -or $height -lt 100 -or $width -gt 5000 -or $height -gt 3000){throw 'Invalid capture bounds'}
   $bmp=[Drawing.Bitmap]::new($width,$height)
   $g=[Drawing.Graphics]::FromImage($bmp)
   try { $g.CopyFromScreen($r.L,$r.T,0,0,$bmp.Size); $bmp.Save((Join-Path $Evidence $Name),[Drawing.Imaging.ImageFormat]::Png) }
   finally { $g.Dispose(); $bmp.Dispose() }
}
function WorkArea { $r=[OuzenSmoke+Rect]::new(); if(![OuzenSmoke]::SystemParametersInfo(48,0,[ref]$r,0)){throw 'Primary work area unavailable'}; "$($r.L),$($r.T),$($r.R),$($r.B)" }
$nl=@('Collapse sidebar','طي القائمة'); $ns=@('Expand sidebar','توسيع القائمة')
$widgets=@('Widgets','الويدجت'); $dock=@('Dock','شريط التطبيقات')
$settings=Join-Path $env:LOCALAPPDATA 'OuzenDesktop\settings.json'
function Read-SidebarPreference {
  # The prior workflow required a fresh disposable account. Read only these two booleans.
  if(!(Test-Path -LiteralPath $settings -PathType Leaf)){return $null}
  $j=Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json -AsHashtable
  if($null -eq $j){throw 'Candidate settings JSON did not contain an object'}
  foreach($key in @('compact','expandSidebarOnNarrow')){
    if($j.ContainsKey($key) -and $j[$key] -isnot [bool]){throw "Sidebar record $key did not store a boolean"}
  }
  [pscustomobject]@{
    CompactPresent=$j.ContainsKey('compact')
    NarrowExpandPresent=$j.ContainsKey('expandSidebarOnNarrow')
    Compact=($j['compact'] -ceq $true)
    NarrowExpand=($j['expandSidebarOnNarrow'] -ceq $true)
  }
}
function ClientWidth([pscustomobject]$view) {
  $r=[OuzenSmoke+Rect]::new()
  if(!(Owns $view.Handle $view.Id) -or ![OuzenSmoke]::GetClientRect($view.Handle,[ref]$r)){return $null}
  $dpi=[OuzenSmoke]::GetDpiForWindow($view.Handle)
  if($dpi -eq 0 -or $r.R -le $r.L){return $null}
  [pscustomobject]@{ Dips=($r.R-$r.L)*96.0/$dpi; Pixels=$r.R-$r.L; Dpi=$dpi }
}
function Fit-Narrow([pscustomobject]$view) {
  $width=Wait-True {ClientWidth $view} 'Could not measure exact owned WinUI client width'
  if($width.Dips -ge 1010){
    $outer=[OuzenSmoke+Rect]::new()
    if(!(Owns $view.Handle $view.Id) -or ![OuzenSmoke]::GetWindowRect($view.Handle,[ref]$outer)){
      throw 'Cannot resolve own WinUI outer bounds for the narrow fixture'
    }
    $target=[int]([Math]::Round(940.0*$width.Dpi/96.0)+($outer.R-$outer.L)-$width.Pixels)
    # Only the confirmed owned candidate, no system-wide resolution/Explorer changes.
    if(!(Owns $view.Handle $view.Id) -or ![OuzenSmoke]::SetWindowPos($view.Handle,[IntPtr]::Zero,0,0,$target,($outer.B-$outer.T),22)){
      throw 'Could not resize owned candidate window for narrow fixture'
    }
  }
  Wait-True {
    $w=ClientWidth $view
    if($w -and $w.Dips -lt 1010 -and $w.Dips -ge 760){$w}
  } 'Owned candidate client area did not meet 760–1010 DIP guarded narrow range'
}
function Await-State([pscustomobject]$view,[string[]]$ExpectedRailNames,[bool]$ExpectedCompact,[bool]$ExpectedNarrowExpand,[string]$Stage) {
  # UIA and disk are tested independently and then rechecked together against the same process.
  # Distinct variables prevent the poll helper's diagnostics from shadowing the UIA labels.
  try {
    $null=Wait-True {
      $e=Ui $ExpectedRailNames 'Button'
      if($e -and $e.Current.ProcessId -eq $view.Id){$true}
    } "UIA expected sidebar control missing at $Stage" 14
    "QA: observed owned PID $($view.Id) expected UIA sidebar state at $Stage"
    $null=Wait-True {
      $flag=Read-SidebarPreference
      if($flag -and $flag.CompactPresent -and $flag.NarrowExpandPresent -and
         $flag.Compact -ceq $ExpectedCompact -and $flag.NarrowExpand -ceq $ExpectedNarrowExpand){$true}
    } "Persisted boolean flags missing/mismatched at $Stage" 14
    $e=Ui $ExpectedRailNames 'Button'
    if(!$e -or $e.Current.ProcessId -ne $view.Id){throw "Owned UIA sidebar state changed after observing disk preference at $Stage"}
  } catch {
    $expected=Ui $ExpectedRailNames 'Button'
    $visibleExpected=$null -ne $expected -and $expected.Current.ProcessId -eq $view.Id
    $flag=Read-SidebarPreference
    "QA diagnostic: $Stage, expected visible control=$visibleExpected, stateFile=$($null -ne $flag), compact present=$($flag.CompactPresent) value=$($flag.Compact), expandSidebarOnNarrow present=$($flag.NarrowExpandPresent) value=$($flag.NarrowExpand)"
    throw
  }
  $w=ClientWidth $view
  if($null -eq $w -or $w.Dips -ge 1010){throw "Reflowed outside narrow test range at $Stage"}
  "QA: $Stage at $([Math]::Round($w.Dips)) DIP, disk compact=$ExpectedCompact narrowExpand=$ExpectedNarrowExpand, owned PID $($view.Id)"
}
function Reopen-Ui([pscustomobject]$view) {
  if(!(Owns $view.Handle $view.Id) -or
     ![OuzenSmoke]::PostMessage($view.Handle,16,[IntPtr]::Zero,[IntPtr]::Zero) -or
     !$view.Process.WaitForExit(12000)){throw 'Managed UI did not close normally; persistence cannot be verified'}
  Write-Host "QA: original managed PID $($view.Id) exited after WM_CLOSE"
  $null=Start-Process -FilePath $launcher -WorkingDirectory $App -ArgumentList '--full','walls' -PassThru
  $next=Wait-True {OwnedUiWindow $view.Id} 'Launcher did not produce a new visible candidate UI' 20
  $w=Fit-Narrow $next
  Write-Host "QA: reopened new PID $($next.Id), HWND $($next.Handle.ToInt64()), $([Math]::Round($w.Dips)) DIP"
  return $next
}
$view=Wait-True { OwnedUiWindow } 'Prior FullSmoke did not leave a visible, candidate-owned native WinUI entry point active'
$width=Fit-Narrow $view
"QA: initialized owned WinUI PID $($view.Id), HWND $($view.Handle.ToInt64()), $([Math]::Round($width.Dips)) DIP"
$e=ExactProcess 'Ouzen.Desktop.Core' $corePath
if(-not $e){throw 'Missing tied Core process'}
$before=Read-SidebarPreference
if($before -and ($before.Compact -or $before.NarrowExpand)){throw 'Expected no explicit preference in the fresh hosted profile'}
$null=Wait-True {Ui $ns 'Button'} 'An untouched narrow sidebar should automatically collapse'
Use-UI $ns
Await-State $view $nl $false $true 'manually expanded the narrow sidebar'
Use-UI $widgets
$null=Wait-True {Ui @('Productivity','الإنتاجية') 'Button'} 'Prominent real widget categories missing'
Use-UI @('Productivity','الإنتاجية')
$null=Wait-True {Ui @('Time','الوقت والتاريخ') 'Button'} 'Widget filter controls disappeared after selecting'
'QA: actual widget categories present after category selection'
$capture=Wait-True {
  $w=OwnedUiWindow; if($w -and $w.Id -eq $view.Id){$w}
} 'Cannot resolve the same owned candidate window for widget evidence'
Capture $capture.Handle $capture.Id '01-widgets.png'
'QA: captured widget evidence from owned window'
$view=Reopen-Ui $capture
Await-State $view $nl $false $true 'explicit narrow expansion persisted in the new window'
Use-UI $nl
Await-State $view $ns $true $false 'manually collapsed and removed narrow expansion override'
$view=Reopen-Ui $view
Await-State $view $ns $true $false 'manual collapse persisted in a second new window'
'PASS: Sidebar accessibility, widget category navigation, and both explicit narrow preferences survived actual process reopen'
$e=ExactProcess 'Ouzen.Desktop.Core' $corePath
if(!$e){throw 'Missing tied Core after launcher reopen'}
$stock=[OuzenSmoke]::FindWindow('Shell_TrayWnd',$null)
if($stock -eq [IntPtr]::Zero -or ![OuzenSmoke]::IsWindowVisible($stock)){ 'NOT RUN: hosted runner has no visible native Explorer taskbar'; return }
$stockPid=[uint32]0; $null=[OuzenSmoke]::GetWindowThreadProcessId($stock,[ref]$stockPid)
if((Get-Process -Id $stockPid -ErrorAction Stop).ProcessName -cne 'explorer'){ throw 'Taskbar class owned by unexpected process' }
$work=WorkArea
$engineLog=Join-Path $env:LOCALAPPDATA 'OuzenDesktop\engine.log'
$refusalPattern='Windows taskbar replacement unavailable|تعذر استبدال شريط المهام، تم إبقاء شريط ويندوز.'
function RefusalCount {
  if(Test-Path -LiteralPath $engineLog){
    return @(Select-String -LiteralPath $engineLog -Pattern $refusalPattern).Count
  }
  return 0
}
function Read-DockFlags {
  if(!(Test-Path -LiteralPath $settings -PathType Leaf)){return $null}
  $j=Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json -AsHashtable
  if($null -eq $j -or !$j.ContainsKey('docks') -or $j['docks'] -isnot [System.Collections.IList]){
    throw 'Disposable profile did not contain the native Dock array'
  }
  $n=0; $on=0
  foreach($d in $j['docks']){
    if($d -isnot [System.Collections.IDictionary]){throw 'Malformed native Dock record'}
    $n++
    if($d['enabled'] -is [bool] -and $d['enabled'] -eq $true -and
       $d['replaceBar'] -is [bool] -and $d['replaceBar'] -eq $true){$on++}
  }
  [pscustomobject]@{DockCount=$n;ActiveReplacements=$on}
}
function StartFallbackCount {
  if(Test-Path -LiteralPath $engineLog){
    return @(Select-String -LiteralPath $engineLog -Pattern 'Ouzen Start unavailable; restored Windows taskbar[.]|تعذر فتح قائمة ابدأ، تم استعادة شريط ويندوز[.]').Count
  }
  return 0
}
$beforeRefusal=RefusalCount
"QA: confirmed native Explorer taskbar PID $stockPid before opt-in"
try {
  Use-UI $dock
  $create=@('Create dock','إنشاء الشريط')
  $createPeer=Wait-True {OwnedDockCreateButton $create} 'Fresh profile does not expose an exact Dock creation label with owned Invoke ancestor'
  $baseline=Read-DockFlags
  if($null -eq $baseline -or $baseline.DockCount -ne 0 -or $baseline.ActiveReplacements -ne 0){
    throw 'Expected a genuinely empty Dock state before opt-in'
  }
  "QA: fresh profile has zero Dock entries; found exact '$($createPeer.Title)' via $($createPeer.Route), PID $($createPeer.Id)"
  $replace=@('Use Ouzen instead of the main Windows taskbar','استخدام أوزن بدل شريط مهام ويندوز الرئيسي')
  # The empty-dock draft already has enabled=true; separately toggling Enable runs its own asynchronous create/redraw.
  Set-UserToggleOn $replace $replace 'replace main taskbar in the uncommitted creation draft'
  $pins=@('Bring compatible Windows taskbar pins','إظهار اختصارات شريط ويندوز المتوافقة')
  $null=Wait-True {
    $pinSwitch=NamedToggle $pins
    if($pinSwitch -and !$pinSwitch.Element.Current.IsOffscreen -and
       $pinSwitch.Element.Current.BoundingRectangle.Width -gt 0){$pinSwitch}
  } 'Replacement-specific compatible Windows pins control did not visibly appear'
  'QA: the replacement-only compatible Windows pins control is visibly rendered'
  $beforeApply=Read-DockFlags
  if($null -eq $beforeApply -or $beforeApply.DockCount -ne 0 -or
     !(Owns $stock $stockPid) -or ![OuzenSmoke]::IsWindowVisible($stock)){
    throw 'Draft-only opt-in unexpectedly modified saved Dock or Explorer before Create'
  }
  'QA: draft switch On, saved Dock still empty, original Explorer still visible before Create'
  DockCreateAction $create
  $savedDock=Wait-True {
    $f=Read-DockFlags
    if($f -and $f.DockCount -eq 1 -and $f.ActiveReplacements -eq 1){$f}
  } 'Create dock did not commit one enabled replacement in the real profile' 14
  "QA: Create dock committed $($savedDock.DockCount) Dock and $($savedDock.ActiveReplacements) enabled replacement flag"
  $resolution=Wait-True {
    if(![OuzenSmoke]::IsWindowVisible($stock)){return 'replaced'}
    if((RefusalCount) -gt $beforeRefusal){return 'refused'}
  } 'Replacement neither activated nor visibly refused'
  if($resolution -eq 'refused'){
    if((WorkArea) -cne $work){throw 'Refused replacement altered work area'}
    'PASS: Safe visible refusal; NOT RUN: installed-app Start/restore needs an eligible, interactive stock taskbar'
    return
  }
  'QA: the original Explorer taskbar became hidden after explicit Create'
  $r=[OuzenSmoke+Rect]::new()
  if(!(Owns $stock $stockPid) -or ![OuzenSmoke]::GetWindowRect($stock,[ref]$r)){throw 'Cannot verify original Explorer taskbar identity and bounds after replacement'}
  $dockWin=Wait-True {
    $h=[IntPtr]::Zero
    do {
      $h=[OuzenSmoke]::FindWindowEx([IntPtr]::Zero,$h,'OuzenPanel','Ouzen Panel')
      if((Owns $h $e.Id) -and [OuzenSmoke]::IsWindowVisible($h)) {
        $b=[OuzenSmoke+Rect]::new()
        if([OuzenSmoke]::GetWindowRect($h,[ref]$b) -and [Math]::Abs($b.L-$r.L) -le 4 -and [Math]::Abs($b.R-$r.R) -le 4 -and [Math]::Abs($b.B-$r.B) -le 4){return $h}
      }
    } while ($h -ne [IntPtr]::Zero)
  } 'No visible replacement owned by candidate Core at native taskbar bounds'
  $r=[OuzenSmoke+Rect]::new()
  if(![OuzenSmoke]::GetWindowRect($dockWin,[ref]$r)){throw 'Replacement geometry unavailable'}
  'QA: painted replacement is visible, owned by candidate Core and aligned to the original taskbar'
  $beforeStartFallback=StartFallbackCount
  $startInput=[OuzenSmoke]::ClickVerifiedStart($dockWin,$e.Id)
  "QA: $startInput"
  try {
    $start=Wait-True {
      $h=[OuzenSmoke]::OwnedStart($e.Id)
      if((Owns $h $e.Id) -and [OuzenSmoke]::IsWindowVisible($h)){return $h}
      if((Owns $stock $stockPid) -and [OuzenSmoke]::IsWindowVisible($stock) -and (StartFallbackCount) -gt $beforeStartFallback){return 'fallback'}
    } 'No actual app-owned Start window or visible safe fallback after actual native Start hit'
  } catch {
    "QA: Start observer after verified input: $([OuzenSmoke]::StartObservation($e.Id))"
    throw
  }
  "QA: Start observer after verified input: $([OuzenSmoke]::StartObservation($e.Id))"
  if($start -is [string] -and $start -ceq 'fallback') {
    $flags=Read-DockFlags
    if((WorkArea) -cne $work -or !$flags -or $flags.ActiveReplacements -ne 0){
      throw 'App Start fallback did not restore the work area and clear its opt-in'
    }
    'PASS: Real Start failure restored native Explorer; NOT RUN: successful Start listing on this host'
    return
  }
  $search=[OuzenSmoke]::OwnedStartChild($start,$e.Id,'Edit')
  $list=[OuzenSmoke]::OwnedStartChild($start,$e.Id,'ListBox')
  # LB_GETCOUNT checks that the real AppsFolder data path populated the visible native control.
  if(!(Owns $search $e.Id) -or !(Owns $list $e.Id) -or [OuzenSmoke]::SendMessage($list,395,[IntPtr]::Zero,[IntPtr]::Zero).ToInt64() -le 0){throw 'Native Start did not surface installed-app results'}
  'QA: app-owned native Start displayed at least one real installed-app row'
  Capture $start $e.Id '02-native-start.png'
  $restore=Wait-True {
    $button=[OuzenSmoke]::FindWindowEx($start,[IntPtr]::Zero,'Button','Restore Windows taskbar')
    if(!$button.ToInt64()){$button=[OuzenSmoke]::FindWindowEx($start,[IntPtr]::Zero,'Button','استعد شريط ويندوز')}
    if(Owns $button $e.Id){$button}
  } 'Native Start has no actual Restore control'
  if(![OuzenSmoke]::PostMessage($restore,245,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Unable to invoke candidate Restore'}
  $null=Wait-True {
    $flags=Read-DockFlags
    (Owns $stock $stockPid) -and [OuzenSmoke]::IsWindowVisible($stock) -and ((WorkArea) -ceq $work) -and
      $flags -and $flags.DockCount -eq 1 -and $flags.ActiveReplacements -eq 0
  } 'Native Explorer/work area and stored replacement flag were not restored'
  'PASS: Real native Start + installed-app list + Restore returned same visible Explorer/work area'
} finally {
  if((Owns $stock $stockPid) -and ![OuzenSmoke]::IsWindowVisible($stock)){
    # Clean WM_CLOSE sends the product through its actual bounded restoration path.
    $w=[IntPtr]::Zero
    do {
      $w=[OuzenSmoke]::FindWindowEx([IntPtr]::Zero,$w,'Ouzen.Desktop.Engine','Ouzen Engine')
      if(Owns $w $e.Id){$null=[OuzenSmoke]::PostMessage($w,16,[IntPtr]::Zero,[IntPtr]::Zero); break}
    } while($w -ne [IntPtr]::Zero)
    $null=Wait-True {(Owns $stock $stockPid) -and [OuzenSmoke]::IsWindowVisible($stock)} 'Cleanup: restoration was not proven'
  }
}
