# Only disposable hosted CI accounts. Never test against a real user's profile.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$FixtureRoot)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted'){throw 'Requires a fresh disposable GitHub-hosted Windows runner'}
$App=[IO.Path]::GetFullPath($App)
$FixtureRoot=[IO.Path]::GetFullPath($FixtureRoot)
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd('\')+'\'
if(!$FixtureRoot.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $FixtureRoot) -or
    $App.StartsWith($FixtureRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Expected an unused isolated fixture directory'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$settings=Join-Path $profile 'settings.json'
if((Test-Path -LiteralPath $profile) -or (Get-Process OuzenDesktop,Ouzen.Desktop.UI,Ouzen.Desktop.Core,pecofence -ErrorAction SilentlyContinue)){
    throw 'Expected an unused isolated Ouzen profile and no prior process'
}
foreach($name in @('OuzenDesktop.exe','Ouzen.Desktop.UI.exe','Ouzen.Desktop.Core.exe')){
    if(!(Test-Path -LiteralPath (Join-Path $App $name) -PathType Leaf)){throw "Exact packaged application missing $name"}
}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class SmartDockQa{
 [StructLayout(LayoutKind.Sequential)] public struct Point{public int X,Y; public Point(int x,int y){X=x;Y=y;}}
 [StructLayout(LayoutKind.Sequential)] public struct Rect{public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}} public int Height{get{return Bottom-Top;}}}
 [StructLayout(LayoutKind.Sequential)] struct MonitorInfo{public uint Size;public Rect Display,Work;public uint Flags;}
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr p);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint flags);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr h,ref MonitorInfo i);
 [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
 [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls,string title);
 [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int value);
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr gdi);
 [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr source,int sx,int sy,uint rop);
 [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr gdi);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 public static int[] Pixel(int x,int y){
  IntPtr screen=GetDC(IntPtr.Zero),memory=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero;
  if(screen==IntPtr.Zero)throw new InvalidOperationException("No composited screen DC");
  try{
   memory=CreateCompatibleDC(screen);bitmap=CreateCompatibleBitmap(screen,1,1);
   if(memory==IntPtr.Zero||bitmap==IntPtr.Zero)throw new InvalidOperationException("No pixel capture buffer");
   old=SelectObject(memory,bitmap);
   if(old==IntPtr.Zero||old==new IntPtr(-1)||!BitBlt(memory,0,0,1,1,screen,x,y,0x40CC0020u))
    throw new InvalidOperationException("Composited screen capture failed");
   uint c=GetPixel(memory,0,0);if(c==UInt32.MaxValue)throw new InvalidOperationException("Pixel read failed");
   return new[]{(int)(c&255),(int)((c>>8)&255),(int)((c>>16)&255)};
  }finally{
    if(old!=IntPtr.Zero&&old!=new IntPtr(-1))SelectObject(memory,old);
    if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);if(memory!=IntPtr.Zero)DeleteDC(memory);
    ReleaseDC(IntPtr.Zero,screen);
  }
 }
 public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static string Class(IntPtr h){var b=new StringBuilder(128);GetClassNameW(h,b,128);return b.ToString();}
 public static IntPtr[] Owned(uint pid,string cls,bool visible){
  var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&(cls==""||Class(h)==cls)&&(!visible||IsWindowVisible(h)))list.Add(h);return true;},IntPtr.Zero);return list.ToArray();
 }
 public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("GetWindowRect failed");return r;}
 public static bool Topmost(IntPtr h){return (GetWindowLong(h,-20)&8)!=0;}
 public static Rect Work(){
  var i=new MonitorInfo();i.Size=(uint)Marshal.SizeOf(typeof(MonitorInfo));
  var m=MonitorFromPoint(new Point(0,0),1);if(m==IntPtr.Zero||!GetMonitorInfoW(m,ref i))throw new InvalidOperationException("Primary work area unavailable");
  return i.Work;
 }
 public static bool ClickOwned(IntPtr h){
  var r=Bounds(h);var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
  if(GetAncestor(WindowFromPoint(p),2)!=h||!SetCursorPos(p.X,p.Y))return false;
  mouse_event(2,0,0,0,UIntPtr.Zero);mouse_event(4,0,0,0,UIntPtr.Zero);return true;
 }
}
'@
$priorDpi=[SmartDockQa]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($priorDpi-eq [IntPtr]::Zero){throw 'Cannot use physical pixels'}
$cursor=[SmartDockQa+Point]::new()
$null=[SmartDockQa]::GetCursorPos([ref]$cursor)
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=25){
    $end=[DateTime]::UtcNow.AddSeconds($seconds)
    while([DateTime]::UtcNow-lt $end){if(&$test){return};Start-Sleep -Milliseconds 200}
    throw $reason
}
function State { Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json -AsHashtable -Depth 40 }
function Exact([string]$name){
    $p=@(Get-Process $name -ErrorAction SilentlyContinue)
    if(!$p.Count){return $null}
    if($p.Count-ne 1 -or $p[0].Path -ine (Join-Path $App ($name+'.exe'))){throw "Unexpected process $name"}
    return $p[0]
}
function Find-Control([string]$value,[bool]$byId,[string]$type=''){
    $p=Exact 'Ouzen.Desktop.UI';if(!$p){return}
    $property=if($byId){[System.Windows.Automation.AutomationElement]::AutomationIdProperty}else{[System.Windows.Automation.AutomationElement]::NameProperty}
    $condition=[System.Windows.Automation.PropertyCondition]::new($property,$value)
    $walker=[System.Windows.Automation.TreeWalker]::ControlViewWalker
    $seen=[Collections.Generic.HashSet[string]]::new()
    foreach($handle in [SmartDockQa]::Owned([uint32]$p.Id,'',$true)){
        try{
            $window=[System.Windows.Automation.AutomationElement]::FromHandle($handle)
            foreach($hit in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
                $e=$hit
                if(!$byId -and $type -eq 'Button'){
                    for($i=0;$i-lt 5 -and $e -and $e.Current.ControlType.ProgrammaticName-ne 'ControlType.Button';$i++){$e=$walker.GetParent($e)}
                }
                if(!$e -or $e.Current.ProcessId-ne $p.Id -or ($type -and $e.Current.ControlType.ProgrammaticName-ne "ControlType.$type")){continue}
                if($seen.Add(($e.GetRuntimeId()-join ':'))){$e}
            }
        }catch{}
    }
}
function Actual([string]$name,[bool]$id=$true,[string]$type=''){
    $script:found=$null
    Wait-For {
        $matches=@(Find-Control $name $id $type)
        if(!$matches.Count){return $false};if($matches.Count-ne 1){throw "Ambiguous owned control: $name"}
        $script:found=$matches[0];return $true
    } "No actual owned control $name"
    return $script:found
}
function Invoke-Button([string]$name,[bool]$id=$false){
    $e=Actual $name $id 'Button'
    $scroll=$null;if($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)){try{$scroll.ScrollIntoView()}catch{}}
    $pattern=$null;if(!$e.Current.IsEnabled -or !$e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pattern)){throw "No enabled invocation $name"}
    $pattern.Invoke();Start-Sleep -Milliseconds 450
}
function Enable-Actual([string]$id){
    $e=Actual $id
    $scroll=$null;if($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)){try{$scroll.ScrollIntoView()}catch{}}
    $pattern=$null;if(!$e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pattern)){throw "No actual toggle $id"}
    if($pattern.Current.ToggleState-ne [System.Windows.Automation.ToggleState]::Off){throw "Opt-in unexpectedly enabled $id"}
    $pattern.Toggle()
    if($pattern.Current.ToggleState-ne [System.Windows.Automation.ToggleState]::On){throw "Toggle failed $id"}
}
function Open-UI([string]$page){
    Start-Process (Join-Path $App 'OuzenDesktop.exe') -ArgumentList '--full',$page
    Wait-For {$p=Exact 'Ouzen.Desktop.UI';if($p){$p.Refresh();return $p.MainWindowHandle-ne 0 -and $p.Responding};return $false} "UI did not open $page" 45
}
function Close-UI {
    $p=Exact 'Ouzen.Desktop.UI'
    if($p -and (!$p.CloseMainWindow() -or !$p.WaitForExit(15000))){throw 'UI close-to-tray failed'}
}
function Focus-App($p){
    $p.Refresh();$handle=$p.MainWindowHandle
    if(!$handle){throw 'Fixture app window unavailable'}
    $null=[SmartDockQa]::ShowWindowAsync($handle,5)
    for($i=0;$i-lt 8;$i++){
        $null=[SmartDockQa]::SetForegroundWindow($handle)
        Start-Sleep -Milliseconds 150
        if([SmartDockQa]::GetForegroundWindow()-eq $handle){break}
        $null=[SmartDockQa]::ClickOwned($handle)
        Start-Sleep -Milliseconds 250
        if([SmartDockQa]::GetForegroundWindow()-eq $handle){break}
    }
    if([SmartDockQa]::GetForegroundWindow()-ne $handle){throw 'Hosted desktop cannot establish actual foreground fixture'}
    $r=[SmartDockQa]::Bounds($handle)
    $null=[SmartDockQa]::SetCursorPos(($r.Left+[int]($r.Width/2)),($r.Top+[int]($r.Height/2)))
}
function Panels([bool]$dock){
    $p=Exact 'Ouzen.Desktop.Core';if(!$p){return}
    [SmartDockQa]::Owned([uint32]$p.Id,'OuzenPanel',$false)|Where-Object {[SmartDockQa]::Topmost($_)-eq $dock}
}
function Dock {
    $all=@(Panels $true);if($all.Count-ne 1){throw "Expected the sole floating dock, got $($all.Count)"}
    return $all[0]
}
function Read-Counters {
    Invoke-Button 'Ouzen.Performance.Smart.Counters' $true
    $get={param($suffix) (Actual ('Ouzen.Performance.Smart.'+$suffix)).Current.Name}
    $stateName=&$get 'State'
    $views=&$get 'Widgets'
    $skips=&$get 'Skipped'
    $gameWidgets=&$get 'GameWidget';$gameMetrics=&$get 'GameMetrics'
    if($views -notmatch '(\d+)\s*/\s*(\d+)\s*$' -or $skips-notmatch '\d+\s*$'){throw 'Engine counter UI did not expose numerical values'}
    $visible=[int]([regex]::Match($views,'(\d+)\s*/\s*(\d+)\s*$').Groups[1].Value)
    $omitted=[int]([regex]::Match($views,'(\d+)\s*/\s*(\d+)\s*$').Groups[2].Value)
    [pscustomobject]@{Enabled=$stateName -match 'Yes$';Visible=$visible;Omitted=$omitted;
        Skipped=[long]([regex]::Match($skips,'\d+\s*$').Value);GameWidget=[long]([regex]::Match($gameWidgets,'\d+\s*$').Value);
        GameMetric=[long]([regex]::Match($gameMetrics,'\d+\s*$').Value)}
}
function Dock-Brightness([IntPtr]$h){
    $r=[SmartDockQa]::Bounds($h)
    # Solid white, squared static fixture, isolated black foreground app;
    # avoid text/icon center. Validate background independently.
    $outside=[SmartDockQa]::Pixel(($r.Left-5),($r.Top+8))
    if($outside[0]-gt 20 -or $outside[1]-gt 20 -or $outside[2]-gt 20){throw 'Hosted background obstruction prevented composited dock alpha check'}
    $inside=[SmartDockQa]::Pixel(($r.Left+5),($r.Top+5))
    return [int]$inside[0]
}
$engine=$null;$one=$null;$two=$null
try{
    New-Item -ItemType Directory -Path $FixtureRoot,$profile|Out-Null
    $src=Join-Path $FixtureRoot 'Blank.cs'
    @'
using System;
using System.Drawing;
using System.Windows.Forms;
public sealed class Blank:Form{
 public Blank(){Text="Ouzen QA foreground fixture"; BackColor=Color.Black; FormBorderStyle=FormBorderStyle.None;
   StartPosition=FormStartPosition.Manual; Bounds=Screen.PrimaryScreen.Bounds; ShowInTaskbar=true;}
 [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new Blank());}
}
'@ |Set-Content -LiteralPath $src -Encoding UTF8
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if(!(Test-Path -LiteralPath $csc)){throw 'Expected Windows fixture C# compiler'}
    $a=Join-Path $FixtureRoot 'FixtureA.exe';$b=Join-Path $FixtureRoot 'FixtureB.exe'
    & $csc '/nologo' '/target:winexe' '/reference:System.Windows.Forms.dll' '/reference:System.Drawing.dll' "/out:$a" $src
    if($LASTEXITCODE-ne 0 -or !(Test-Path -LiteralPath $a)){throw 'Could not build local foreground fixture'}
    Copy-Item -LiteralPath $a -Destination $b
    $fixture=@{
        schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;smartPerformance=$false
        hideDock=$false;pauseWidgets=$false;walls=@{};rules=@();groups=@()
        widgets=@(
          @{id='smart-clock';type='clock';name='Clock QA';enabled=$true;x=35;y=44;width=160;height=88;seconds=$true;refresh=1}
          @{id='smart-cpu';type='cpu';name='CPU QA';enabled=$true;x=235;y=44;width=160;height=88;refresh=1}
        )
        docks=@(@{
          id='adaptive-fixture';name='Adaptive QA';type='dock';desktopOnly=$false;enabled=$true;side='bottom';icon=46;spacing=12;edge=12;radius=0
          opacity=95;style='solid';bg='#FFFFFF';fg='#FFFFFF';indicator=$false;running=$false;autohide=$false;adaptiveDock=$false;items=@()
          adaptiveRules=@(@{app=$a;side='top';icon=24;opacity=22;enabled=$true})
        })
    }
    $fixture|ConvertTo-Json -Depth 12|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
    $engine=Start-Process (Join-Path $App 'Ouzen.Desktop.Core.exe') -ArgumentList '--background' -PassThru
    Wait-For {@(Panels $true).Count-eq 1 -and @(Panels $false).Count-eq 2} 'Actual desktop fixture panels did not appear'
    $one=Start-Process $a -PassThru
    Wait-For {$one.Refresh();$one.MainWindowHandle-ne 0} 'First foreground app unavailable'
    Focus-App $one;Start-Sleep -Seconds 2
    $work=[SmartDockQa]::Work()
    $dock=Dock;$before=[SmartDockQa]::Bounds($dock);$scale=[SmartDockQa]::GetDpiForWindow($dock)/96.0
    if([Math]::Abs(($work.Bottom-$before.Bottom)-[Math]::Round(12*$scale))-gt 3){throw 'Default bottom position missing with opt-in disabled'}
    $hash=(Get-FileHash -LiteralPath $settings).Hash
    if((State).docks[0].adaptiveDock){throw 'Rules activated without opt-in'}
    Write-Host 'PASS saved matching rule does not change dock until opted in'
    Open-UI 'dock'
    Invoke-Button 'Behavior'
    Enable-Actual 'Ouzen.Dock.Adaptive.Enabled'
    $null=Actual 'Ouzen.Dock.Adaptive.Rule.0'
    Invoke-Button 'Apply changes'
    Wait-For {(State).docks[0].adaptiveDock} 'Actual dock UI did not save opt-in'
    Close-UI
    $dock=Dock
    $baseline=[SmartDockQa]::Bounds($dock)
    Focus-App $one
    Wait-For {$r=[SmartDockQa]::Bounds($dock);[Math]::Abs(($r.Top-$work.Top)-[Math]::Round(12*$scale))-le 3} 'Matching actual foreground app did not move dock to top'
    $active=[SmartDockQa]::Bounds($dock)
    if($active.Height-ge $before.Height -or (Dock)-ne $dock){throw 'Icon-size override absent or whole dock window recreated'}
    $lowAlpha=Dock-Brightness $dock
    if($lowAlpha-lt 32 -or $lowAlpha-gt 90){throw "Unexpected composited adaptive opacity $lowAlpha"}
    $hash=(Get-FileHash -LiteralPath $settings).Hash
    $two=Start-Process $b -PassThru
    Wait-For {$two.Refresh();$two.MainWindowHandle-ne 0} 'Second foreground app unavailable'
    Focus-App $two
    Wait-For {$r=[SmartDockQa]::Bounds($dock);[Math]::Abs($r.Bottom-$before.Bottom)-le 3 -and [Math]::Abs($r.Height-$before.Height)-le 3} 'Unmatched foreground app did not restore saved dock position and size'
    $restoredAlpha=Dock-Brightness $dock
    if($restoredAlpha-lt 180 -or $restoredAlpha-le $lowAlpha+100){throw "Base opacity did not recover $restoredAlpha"}
    if((Dock)-ne $dock -or (Get-FileHash -LiteralPath $settings).Hash-ne $hash){throw 'Transient style switch rewrote identity or base settings'}
    Write-Host "PASS real app foreground, same HWND, top/bottom, size and composited opacity $lowAlpha -> $restoredAlpha, unchanged settings"
    Open-UI 'settings'
    Invoke-Button 'Performance'
    Enable-Actual 'Ouzen.Performance.Smart.Enable'
    Invoke-Button 'Save settings'
    Wait-For {(State).smartPerformance} 'Actual settings did not persist smart performance'
    $counter=Read-Counters
    if(!$counter.Enabled -or $counter.Omitted-ne 0 -or $counter.Visible-ne 2){throw 'Unexpected engine counters after opt-in'}
    $widgets=@(Panels $false|Sort-Object {([SmartDockQa]::Bounds($_)).Left})
    if($widgets.Count-ne 2){throw 'Unexpected widget fixture count'}
    $original=[SmartDockQa]::Bounds($widgets[1])
    $null=[SmartDockQa]::ShowWindowAsync($widgets[0],0)
    # Virtual screen right plus margin guarantees the second actual window is
    # wholly outside every attached physical display (not just occluded).
    $outside=[SmartDockQa]::GetSystemMetrics(76)+[SmartDockQa]::GetSystemMetrics(78)+400
    if(![SmartDockQa]::SetWindowPos($widgets[1],[IntPtr]::Zero,$outside,$original.Top,0,0,0x15)){throw 'Cannot relocate fixture widget off-screen'}
    Start-Sleep -Seconds 4
    $after=Read-Counters
    if($after.Omitted-ne 2 -or $after.Visible-ne 0 -or $after.Skipped-lt $counter.Skipped+2){throw 'Hidden and truly offscreen widgets did not stop periodic work'}
    if(![SmartDockQa]::SetWindowPos($widgets[1],[IntPtr]::Zero,$original.Left,$original.Top,0,0,0x15)){throw 'Cannot restore moved fixture widget'}
    $null=[SmartDockQa]::ShowWindowAsync($widgets[0],4)
    Start-Sleep -Seconds 3
    $return=Read-Counters
    if($return.Omitted-ne 0 -or $return.Visible-ne 2 -or $return.Skipped-lt $after.Skipped){throw 'Visible widget work did not recover after restoring fixture'}
    # A timer may have fired between the last read and restoring the window;
    # prove the cumulative counter stops only after both windows are restored.
    Start-Sleep -Seconds 3
    $settled=Read-Counters
    if($settled.Omitted-ne 0 -or $settled.Visible-ne 2 -or $settled.Skipped-ne $return.Skipped){throw 'Visible widgets continued to be skipped after recovery'}
    Write-Host "PASS actual metrics UI, hidden+offscreen skip counters $($counter.Skipped) -> $($after.Skipped), resumed visible widgets"
    Close-UI
    # Genuine full-screen ordinary window. It must not stand in as a D3D
    # game; only actual Windows SHQueryUserNotificationState can prove that.
    Focus-App $two
    $n=0;$hr=[SmartDockQa]::SHQueryUserNotificationState([ref]$n)
    Start-Sleep -Seconds 9
    $n2=0;$hr2=[SmartDockQa]::SHQueryUserNotificationState([ref]$n2)
    $gameForeground=[SmartDockQa]::GetForegroundWindow()-eq $two.MainWindowHandle
    Open-UI 'settings';Invoke-Button 'Performance'
    $game=Read-Counters
    if($hr-eq 0 -and $hr2-eq 0 -and $n-eq 3 -and $n2-eq 3 -and $gameForeground){
        if($game.GameWidget-le $return.GameWidget -or $game.GameMetric-le $return.GameMetric){throw 'Actual Windows Direct3D game signal did not throttle periodic work'}
        Write-Host 'PASS actual OS-confirmed Direct3D game throttling'
    }else{
        Write-Host "HOST LIMIT: actual fullscreen fixture, Windows did not consistently report QUNS_RUNNING_D3D_FULL_SCREEN (states $n/$n2); positive game detection not claimed. Deterministic game policy is covered by native unit tests."
    }
    Close-UI
    Write-Host 'PASS adaptive dock + smart performance integrated production UI/core acceptance'
}finally{
    if($one -and !$one.HasExited){$null=$one.CloseMainWindow();if(!$one.WaitForExit(3000)){Stop-Process -Id $one.Id -ErrorAction SilentlyContinue}}
    if($two -and !$two.HasExited){$null=$two.CloseMainWindow();if(!$two.WaitForExit(3000)){Stop-Process -Id $two.Id -ErrorAction SilentlyContinue}}
    $ui=Exact 'Ouzen.Desktop.UI'
    if($ui){$null=$ui.CloseMainWindow();$null=$ui.WaitForExit(10000)}
    if($engine -and !$engine.HasExited){
        $h=[SmartDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
        if($h -and [SmartDockQa]::Pid($h)-eq $engine.Id){$null=[SmartDockQa]::PostMessageW($h,16,[IntPtr]::Zero,[IntPtr]::Zero)}
        if(!$engine.WaitForExit(15000)){throw 'Exact fixture engine graceful shutdown failed'}
    }
    $null=[SmartDockQa]::SetCursorPos($cursor.X,$cursor.Y)
    $null=[SmartDockQa]::SetThreadDpiAwarenessContext($priorDpi)
    # Profile retained for CI diagnostic artifacts, removed by the parent
    # workflow's isolated fixture lifecycle after collecting logs.
}
