# Native widget acceptance on a disposable, interactive GitHub-hosted Windows account.
# Exercises the real Core process, real right-click popup, native editor, actual mouse
# capture and movement/guide surfaces, and measured diagnostic report. No real desktop
# library, user registry, external applications, media, device data, or account touched.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted'){
    throw 'Widget acceptance requires a disposable GitHub-hosted Windows runner.'
}
$App=[IO.Path]::GetFullPath($App)
$corePath=Join-Path $App 'Ouzen.Desktop.Core.exe'
if(!(Test-Path -LiteralPath $corePath -PathType Leaf)){throw 'Missing exact core executable'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
if(Test-Path -LiteralPath $profile){throw 'Expected an unused disposable OuzenDesktop profile; refusing to change it'}
if(Get-Process 'Ouzen.Desktop.Core','Ouzen.Desktop.UI','OuzenDesktop','pecofence' -ErrorAction SilentlyContinue){
    throw 'Expected no running Ouzen or organizer process'
}
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class WidgetWinCheck {
    [StructLayout(LayoutKind.Sequential)] public struct Point {public int X,Y; public Point(int x,int y){X=x;Y=y;}}
    [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom; public int Width{get{return Right-Left;}} public int Height{get{return Bottom-Top;}}}
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {public uint Size; public Rect Monitor,Work; public uint Flags;}
    [StructLayout(LayoutKind.Sequential)] public struct Placement {public uint Length,Flags,ShowCmd;public Point Min,Max;public Rect Normal;}
    [StructLayout(LayoutKind.Sequential)] struct GuiInfo {public uint Size,Flags;public IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;public Rect CaretRect;}
    [StructLayout(LayoutKind.Sequential)] struct Mouse {public int X,Y;public uint Data,Flags,Time;public IntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)] struct Key {public ushort Vk,Scan;public uint Flags,Time;public IntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)] struct InputData {[FieldOffset(0)]public Mouse Mouse;[FieldOffset(0)]public Key Key;}
    [StructLayout(LayoutKind.Sequential)] struct Input {public uint Type;public InputData Data;}
    delegate bool EnumProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr p);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement placement);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref Placement placement);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int n);
    [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] items,int size);
    [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr h,ref MonitorInfo data);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
    [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr MessageText(IntPtr h,uint m,IntPtr w,StringBuilder b,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr SetMessageText(IntPtr h,uint m,IntPtr w,string b,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr menu);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetMenuStringW(IntPtr menu,uint id,StringBuilder s,int n,uint flags);
    [DllImport("user32.dll")] static extern bool GetMenuItemRect(IntPtr h,IntPtr menu,uint index,out Rect r);
    public static string Class(IntPtr h){var b=new StringBuilder(128);GetClassNameW(h,b,b.Capacity);return b.ToString();}
    public static string Title(IntPtr h){var b=new StringBuilder(256);GetWindowTextW(h,b,b.Capacity);return b.ToString();}
    public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
    public static IntPtr[] Owned(uint pid,string cls,bool visible){
        var result=new List<IntPtr>();EnumWindows((h,_)=>{if(Pid(h)==pid&&Class(h)==cls&&(!visible||IsWindowVisible(h)))result.Add(h);return true;},IntPtr.Zero);
        return result.ToArray();
    }
    public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("GetWindowRect failed");return r;}
    public static Point ClientPoint(IntPtr h,int x,int y){var p=new Point(x,y);Rect r;if(!GetClientRect(h,out r)||x<0||y<0||x>=r.Width||y>=r.Height||!ClientToScreen(h,ref p))throw new InvalidOperationException("Invalid owned client point");return p;}
    public static Point HeaderPoint(IntPtr h){Rect r;if(!GetClientRect(h,out r))throw new InvalidOperationException("Cannot get panel client");int dpi=(int)Math.Max(96,GetDpiForWindow(h));return ClientPoint(h,r.Width/2,Math.Max(4,12*dpi/96));}
    public static Point Center(IntPtr h){var r=Bounds(h);return new Point(r.Left+r.Width/2,r.Top+r.Height/2);}
    public static IntPtr Root(IntPtr h){var root=GetAncestor(h,2);return root==IntPtr.Zero?h:root;}
    public static bool ExactOrChild(IntPtr h,IntPtr observed){
        return h!=IntPtr.Zero && observed!=IntPtr.Zero && Pid(h)==Pid(observed) && (h==observed || IsChild(h,observed));
    }
    public static string Describe(IntPtr h){
        if(h==IntPtr.Zero)return "HWND=0";
        Rect r;
        string bounds=GetWindowRect(h,out r)?String.Format("[{0},{1},{2},{3}]",r.Left,r.Top,r.Right,r.Bottom):"unavailable";
        return String.Format("HWND=0x{0:X} class={1} pid={2} visible={3} dpi={4} exStyle=0x{5:X} rect={6}",
            h.ToInt64(),Class(h),Pid(h),IsWindowVisible(h),GetDpiForWindow(h),unchecked((uint)GetWindowLong(h,-20)),bounds);
    }
    // Probe the actual native client rectangle, never send input unless the
    // chosen pixel resolves to the exact intended owned panel. Drag uses only
    // non-resize header coordinates; a context click may also use the interior.
    public static Placement Position(IntPtr h){
        var p=new Placement();p.Length=(uint)Marshal.SizeOf(typeof(Placement));
        if(!GetWindowPlacement(h,ref p))throw new InvalidOperationException("Cannot snapshot fixture window placement");
        return p;
    }
    public static bool Minimize(IntPtr h){return ShowWindowAsync(h,6);}
    public static bool Restore(IntPtr h,Placement p){return SetWindowPlacement(h,ref p);}
    // Verify that candidate free space is actual Explorer desktop, not another
    // normal window. This is a read-only selection of fixture coordinates.
    public static bool ShellRegion(int left,int top,int right,int bottom){
        var shell=GetShellWindow();if(shell==IntPtr.Zero||right<=left||bottom<=top)return false;
        uint shellPid=Pid(shell);int[] fractions={1,3,5};
        foreach(int y in fractions)foreach(int x in fractions){
            var hit=Root(WindowFromPoint(new Point(left+(right-left)*x/6,top+(bottom-top)*y/6)));
            string cls=Class(hit);
            if(hit==IntPtr.Zero||Pid(hit)!=shellPid||(hit!=shell&&cls!="Progman"&&cls!="WorkerW"))return false;
        }
        return true;
    }
    public static IntPtr[] PanelProbeRoots(IntPtr h,bool headerOnly){
        Rect r;var results=new HashSet<IntPtr>();
        if(!IsWindowVisible(h)||!GetClientRect(h,out r)||r.Width<3||r.Height<3)return new IntPtr[0];
        int dpi=(int)Math.Max(96,GetDpiForWindow(h));
        int[] xs={r.Width/2,r.Width/4,r.Width*3/4,r.Width/3,r.Width*2/3};
        int[] ys=headerOnly?new[]{12*dpi/96,18*dpi/96,8*dpi/96}:
            new[]{12*dpi/96,18*dpi/96,8*dpi/96,r.Height/2,r.Height/3,r.Height*2/3};
        foreach(int y in ys)foreach(int x in xs){
            if(x<1||x>=r.Width-1||y<1||y>=r.Height-1||y>=r.Height-19*dpi/96)continue;
            results.Add(Root(WindowFromPoint(ClientPoint(h,x,y))));
        }
        var output=new IntPtr[results.Count];results.CopyTo(output);return output;
    }
    public static Point? PanelPoint(IntPtr h,bool headerOnly){
        Rect r;
        if(!IsWindowVisible(h)||!GetClientRect(h,out r)||r.Width<3||r.Height<3)return null;
        int dpi=(int)Math.Max(96,GetDpiForWindow(h));
        int[] xs={r.Width/2,r.Width/4,r.Width*3/4,r.Width/3,r.Width*2/3};
        int[] ys=headerOnly?new[]{12*dpi/96,18*dpi/96,8*dpi/96}:
            new[]{12*dpi/96,18*dpi/96,8*dpi/96,r.Height/2,r.Height/3,r.Height*2/3};
        foreach(int y in ys)foreach(int x in xs){
            if(x<1||x>=r.Width-1||y<1||y>=r.Height-1)continue;
            if(y>=r.Height-19*dpi/96)continue; // never start in the resize grip
            var p=ClientPoint(h,x,y);
            if(WindowFromPoint(p)==h)return p;
        }
        return null;
    }
    public static Rect PrimaryWork(){var m=MonitorFromPoint(new Point(0,0),1);var i=new MonitorInfo();i.Size=(uint)Marshal.SizeOf(typeof(MonitorInfo));if(m==IntPtr.Zero||!GetMonitorInfoW(m,ref i))throw new InvalidOperationException("No primary monitor");return i.Work;}
    public static uint PrimaryDpi(){uint x,y;var m=MonitorFromPoint(new Point(0,0),1);if(GetDpiForMonitor(m,0,out x,out y)!=0||x==0)throw new InvalidOperationException("Primary monitor DPI unavailable");return x;}
    public static bool Captured(IntPtr h){uint p,t=GetWindowThreadProcessId(h,out p);var g=new GuiInfo();g.Size=(uint)Marshal.SizeOf(typeof(GuiInfo));return GetGUIThreadInfo(t,ref g)&&g.Capture==h;}
    public static bool Move(Point p){Point actual;return SetCursorPos(p.X,p.Y)&&GetCursorPos(out actual)&&actual.X==p.X&&actual.Y==p.Y;}
    public static void MouseEvent(uint flags){var i=new Input();i.Data.Mouse.Flags=flags;if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(Input)))!=1)throw new InvalidOperationException("Native mouse input unavailable");}
    public static void KeyEvent(ushort key,bool up){var i=new Input();i.Type=1;i.Data.Key.Vk=key;i.Data.Key.Flags=up?2u:0u;if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(Input)))!=1)throw new InvalidOperationException("Native keyboard input unavailable");}
    public static string EditText(IntPtr h){IntPtr ignored;var b=new StringBuilder(65536);if(MessageText(h,0x000d,(IntPtr)b.Capacity,b,2,3000,out ignored)==IntPtr.Zero)throw new InvalidOperationException("Native edit read timed out");return b.ToString();}
    public static void SetEdit(IntPtr h,string value){IntPtr ignored;if(SetMessageText(h,0x000c,IntPtr.Zero,value,2,3000,out ignored)==IntPtr.Zero||EditText(h)!=value)throw new InvalidOperationException("Native edit control did not receive fixture input");}
    public static Rect MenuItem(IntPtr popup,string label){
        IntPtr menu;if(SendMessageTimeoutW(popup,0x01e1,IntPtr.Zero,IntPtr.Zero,2,1500,out menu)==IntPtr.Zero||menu==IntPtr.Zero)
            throw new InvalidOperationException("Native popup menu handle unavailable");
        var hit=-1;
        for(int i=0;i<GetMenuItemCount(menu);i++){
            var text=new StringBuilder(256);GetMenuStringW(menu,(uint)i,text,text.Capacity,0x400);
            if(text.ToString()==label){if(hit!=-1)throw new InvalidOperationException("Ambiguous popup label");hit=i;}
        }
        Rect r;if(hit<0||!GetMenuItemRect(IntPtr.Zero,menu,(uint)hit,out r)||r.Width<1||r.Height<1)
            throw new InvalidOperationException("Missing actual popup item: "+label);
        return r;
    }
}
'@
$previousDpi=[WidgetWinCheck]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($previousDpi -eq [IntPtr]::Zero){throw 'Cannot establish physical per-monitor DPI context for interactive proof'}
$engine=$null
$seeded=$false
$complete=$false
$script:terminalFixture=$null
$stateFile=Join-Path $profile 'settings.json'
$clockA='Fixture clock Alpha';$clockB='Fixture clock Beta'
function Wait-Exact([scriptblock]$Check,[string]$Reason,[int]$Seconds=12){
    $until=[DateTime]::UtcNow.AddSeconds($Seconds)
    while([DateTime]::UtcNow -lt $until){
        $value=& $Check
        if($value){return $value}
        Start-Sleep -Milliseconds 150
    }
    throw $Reason
}
function Read-State {Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json -AsHashtable}
function Sorted-JsonValue($value){
    if($value -is [Collections.IDictionary]){
        $sorted=[ordered]@{}
        foreach($name in @($value.Keys | Sort-Object -CaseSensitive)){$sorted[$name]=Sorted-JsonValue $value[$name]}
        return ,$sorted
    }
    if($value -is [Array]){
        $items=foreach($item in $value){, (Sorted-JsonValue $item)}
        return ,@($items)
    }
    return $value
}
function Canonical($obj){ConvertTo-Json -InputObject (Sorted-JsonValue $obj) -Depth 30 -Compress}
function Read-Widget([string]$Name){
    $matches=@((Read-State).widgets | Where-Object {$_.id -ceq $Name})
    if($matches.Count -ne 1){throw "Fixture widget identity changed: $Name"}
    return $matches[0]
}
function Owned([string]$Class){return @([WidgetWinCheck]::Owned([uint32]$engine.Id,$Class,$true))}
function Dialog([string]$Title){
    $matches=@((Owned '#32770') | Where-Object {[WidgetWinCheck]::Title($_) -ceq $Title})
    if($matches.Count -gt 1){throw "Ambiguous candidate-owned dialog $Title"}
    if($matches.Count -eq 1){return $matches[0]}
}
function Panel([int]$LogicalX,[int]$LogicalY){
    $x=$work.Left+[int][Math]::Round($LogicalX*$dpi/96.0)
    $y=$work.Top+[int][Math]::Round($LogicalY*$dpi/96.0)
    $matches=@((Owned 'OuzenPanel') | Where-Object {
        $r=[WidgetWinCheck]::Bounds($_)
        [Math]::Abs($r.Left-$x)-le 3 -and [Math]::Abs($r.Top-$y)-le 3
    })
    if($matches.Count -gt 1){throw 'Two native widgets occupy the same expected fixture position'}
    if($matches.Count -eq 1){return $matches[0]}
}
function CurrentPanel([string]$Id){
    $item=Read-Widget $Id
    $lx=[int]$item.x;$ly=[int]$item.y
    return Wait-Exact {Panel $lx $ly} "Owned fixture panel unavailable: $Id (expected $lx,$ly)"
}
function Hit-Evidence([string]$Stage,[WidgetWinCheck+Point]$Point,[IntPtr]$Expected){
    $hit=[WidgetWinCheck]::WindowFromPoint($Point)
    $foreground=[WidgetWinCheck]::GetForegroundWindow()
    Write-Host ("INPUT OBSTRUCTION stage=$Stage point=($($Point.X),$($Point.Y)) expected="+[WidgetWinCheck]::Describe($Expected))
    Write-Host ("  hit="+[WidgetWinCheck]::Describe($hit)+" root="+[WidgetWinCheck]::Describe([WidgetWinCheck]::Root($hit)))
    Write-Host ("  foreground="+[WidgetWinCheck]::Describe($foreground)+" shell="+[WidgetWinCheck]::Describe([WidgetWinCheck]::GetShellWindow()))
}
function Move-Exact([WidgetWinCheck+Point]$Point,[IntPtr]$Expected=[IntPtr]::Zero,[string]$Stage='drag movement',[bool]$AllowChild=$false){
    if(![WidgetWinCheck]::Move($Point)){throw "No responsive interactive cursor on the disposable runner at $Stage"}
    if($Expected-ne [IntPtr]::Zero){
        $hit=[WidgetWinCheck]::WindowFromPoint($Point)
        if($hit-ne $Expected -and (!$AllowChild -or ![WidgetWinCheck]::ExactOrChild($Expected,$hit))){
            Hit-Evidence $Stage $Point $Expected
            throw "Interactive input obstructed at ${Stage}: WindowFromPoint did not identify the exact owned target"
        }
    }
}
function Terminal-Identity([IntPtr]$Window){
    # The disposable-host guard at the beginning of this test is mandatory.
    # This never controls arbitrary user windows. Accept only the known
    # Microsoft packaged WindowsTerminal executable and same-session root.
    if($Window-eq [IntPtr]::Zero -or [WidgetWinCheck]::Root($Window)-ne $Window -or
       [WidgetWinCheck]::Class($Window)-cne 'CASCADIA_HOSTING_WINDOW_CLASS'){return $null}
    $windowPid=[WidgetWinCheck]::Pid($Window)
    if(!$windowPid -or ($engine -and $windowPid-eq $engine.Id)){return $null}
    try{
        $p=Get-Process -Id ([int]$windowPid) -ErrorAction Stop
        if($p.ProcessName-ine 'WindowsTerminal' -or $p.SessionId-ne (Get-Process -Id $PID).SessionId -or !$p.Path){return $null}
        $image=[IO.Path]::GetFullPath($p.Path)
        $package=[IO.Path]::GetDirectoryName($image)
        $packageName=[IO.Path]::GetFileName($package)
        $windowsApps=Join-Path $env:ProgramFiles 'WindowsApps'
        if([IO.Path]::GetFileName($image)-ine 'WindowsTerminal.exe' -or
           [IO.Path]::GetDirectoryName($package)-ine $windowsApps -or
           $packageName -notmatch '^Microsoft\.WindowsTerminal(?:Preview)?_[0-9.]+_(?:x64|neutral)__8wekyb3d8bbwe$'){return $null}
        return [pscustomobject]@{Window=$Window;ProcessId=$windowPid;Image=$image;StartTicks=$p.StartTime.ToUniversalTime().Ticks}
    }catch{return $null}
}
function Choose-FixtureStrip {
    # Prefer unchanged fixture sizes on a sufficiently large, read-proven
    # Explorer desktop strip next to the runner terminal.
    $foreground=[WidgetWinCheck]::Root([WidgetWinCheck]::GetForegroundWindow())
    if(!(Terminal-Identity $foreground)){return $null}
    $terminal=[WidgetWinCheck]::Bounds($foreground)
    $scale=$dpi/96.0
    $strips=@(
        ,@($work.Left,$work.Top,$work.Right,[Math]::Min($work.Bottom,$terminal.Top))
        ,@($work.Left,[Math]::Max($work.Top,$terminal.Bottom),$work.Right,$work.Bottom)
        ,@($work.Left,$work.Top,[Math]::Min($work.Right,$terminal.Left),$work.Bottom)
        ,@([Math]::Max($work.Left,$terminal.Right),$work.Top,$work.Right,$work.Bottom)
    )
    foreach($strip in $strips){
        if($strip[2]-$strip[0]-lt [Math]::Ceiling(530*$scale) -or $strip[3]-$strip[1]-lt [Math]::Ceiling(190*$scale)){continue}
        $lx=[int][Math]::Ceiling(($strip[0]-$work.Left)/$scale)+18
        $ly=[int][Math]::Ceiling(($strip[1]-$work.Top)/$scale)+12
        $left=$work.Left+[int][Math]::Round($lx*$scale)
        $top=$work.Top+[int][Math]::Round($ly*$scale)
        $right=$left+[int][Math]::Ceiling(485*$scale)
        $bottom=$top+[int][Math]::Ceiling(168*$scale)
        if($right-gt $strip[2] -or $bottom-gt $strip[3] -or ![WidgetWinCheck]::ShellRegion($left,$top,$right,$bottom)){continue}
        Write-Host "Verified unobstructed native desktop strip for unchanged clock fixtures: [$left,$top,$right,$bottom]"
        return [pscustomobject]@{AlphaX=$lx;AlphaY=$ly;BetaX=$lx+270;BetaY=$ly+44}
    }
    return $null
}
function Restore-TerminalFixture {
    if(!$script:terminalFixture){return}
    $saved=$script:terminalFixture
    $fresh=Terminal-Identity $saved.Identity.Window
    if(!$fresh -or $fresh.ProcessId-ne $saved.Identity.ProcessId -or $fresh.Image-ine $saved.Identity.Image -or
       $fresh.StartTicks-ne $saved.Identity.StartTicks){
        Write-Host 'Original disposable terminal identity no longer exists; no replacement window touched.'
        return
    }
    if(![WidgetWinCheck]::Restore($fresh.Window,$saved.Placement)){throw 'Could not restore exact original disposable terminal placement'}
    [void](Wait-Exact {
        $actual=[WidgetWinCheck]::Position($fresh.Window)
        ![WidgetWinCheck]::IsIconic($fresh.Window) -and $actual.ShowCmd-eq $saved.Placement.ShowCmd -and
            $actual.Normal.Left-eq $saved.Placement.Normal.Left -and $actual.Normal.Top-eq $saved.Placement.Normal.Top -and
            $actual.Normal.Right-eq $saved.Placement.Normal.Right -and $actual.Normal.Bottom-eq $saved.Placement.Normal.Bottom
    } 'Original verified terminal did not restore to its saved normal placement and show state' 6)
    Write-Host ("Restored exact original terminal placement: "+[WidgetWinCheck]::Describe($fresh.Window))
}
function Panel-InputPoint([IntPtr]$Panel,[string]$Stage,[bool]$HeaderOnly=$true){
    if([WidgetWinCheck]::Class($Panel)-cne 'OuzenPanel' -or [WidgetWinCheck]::Pid($Panel)-ne $engine.Id -or ![WidgetWinCheck]::IsWindowVisible($Panel)){
        throw "Invalid native panel for $Stage"
    }
    $point=[WidgetWinCheck]::PanelPoint($Panel,$HeaderOnly)
    if($null-ne $point){return $point}
    $header=[WidgetWinCheck]::HeaderPoint($Panel)
    Hit-Evidence $Stage $header $Panel
    # R5 proved that the hosted foreground Windows Terminal covered the
    # native panel, and normal Win+D did not expose it. Do not repeat Win+D.
    # Minimize just that verified disposable fixture window once, only when
    # every actual probe of the candidate is obstructed by that same root.
    $obstruction=[WidgetWinCheck]::Root([WidgetWinCheck]::WindowFromPoint($header))
    $foreground=[WidgetWinCheck]::Root([WidgetWinCheck]::GetForegroundWindow())
    $identity=Terminal-Identity $obstruction
    $roots=@([WidgetWinCheck]::PanelProbeRoots($Panel,$HeaderOnly))
    if(!$script:terminalFixture -and $identity -and $obstruction-eq $foreground -and
       [WidgetWinCheck]::IsWindowVisible($obstruction) -and ![WidgetWinCheck]::IsIconic($obstruction) -and
       $roots.Count-eq 1 -and $roots[0]-eq $obstruction){
        $terminalRect=[WidgetWinCheck]::Bounds($obstruction)
        $panelRect=[WidgetWinCheck]::Bounds($Panel)
        if($terminalRect.Left-gt $panelRect.Left -or $terminalRect.Top-gt $panelRect.Top -or
           $terminalRect.Right-lt $panelRect.Right -or $terminalRect.Bottom-lt $panelRect.Bottom){
            throw "Verified terminal does not cover the whole panel at $Stage; refusing fixture minimize"
        }
        $placement=[WidgetWinCheck]::Position($obstruction)
        if($placement.ShowCmd-notin @(1,3)){throw 'Foreground terminal did not have a normal/maximized state; refusing minimize'}
        $script:terminalFixture=[pscustomobject]@{Identity=$identity;Placement=$placement}
        Write-Host ("Temporarily minimize only the verified hosted terminal HWND: "+[WidgetWinCheck]::Describe($obstruction)+" image="+$identity.Image)
        if(![WidgetWinCheck]::Minimize($obstruction)){throw 'Normal terminal minimize request was not accepted'}
        [void](Wait-Exact {[WidgetWinCheck]::IsIconic($obstruction)} 'Exact terminal did not actually minimize' 5)
        try{
            $point=Wait-Exact {
                if([WidgetWinCheck]::IsWindowVisible($Panel) -and [WidgetWinCheck]::Pid($Panel)-eq $engine.Id){
                    [WidgetWinCheck]::PanelPoint($Panel,$HeaderOnly)
                }
            } "Owned panel not accessible after verified terminal was minimized at $Stage" 5
        }catch{
            Hit-Evidence $Stage $header $Panel
            throw
        }
        Write-Host "Owned panel actual hit confirmed after verified terminal minimize at $Stage"
        return $point
    }
    throw "No exact owned interactive panel point at $Stage (diagnostic above); no foreign input was injected"
}
function Click-Owned([IntPtr]$Window){
    if(![WidgetWinCheck]::IsWindowVisible($Window) -or ![WidgetWinCheck]::IsWindowEnabled($Window) -or [WidgetWinCheck]::Pid($Window)-ne $engine.Id){
        throw 'Refusing input outside exact enabled candidate-owned control'
    }
    $stage="dialog control $([WidgetWinCheck]::Class($Window)) id=$([WidgetWinCheck]::GetDlgCtrlID($Window))"
    Move-Exact ([WidgetWinCheck]::Center($Window)) $Window $stage $true
    [WidgetWinCheck]::MouseEvent(2)
    try{Start-Sleep -Milliseconds 100}finally{[WidgetWinCheck]::MouseEvent(4)}
}
function Choose-Menu([IntPtr]$Panel,[string]$Label){
    if([WidgetWinCheck]::Class($Panel) -cne 'OuzenPanel' -or [WidgetWinCheck]::Pid($Panel)-ne $engine.Id){throw 'Invalid panel owner'}
    $stage="right-click panel for $Label"
    $point=Panel-InputPoint $Panel $stage $false
    Move-Exact $point $Panel $stage
    [WidgetWinCheck]::MouseEvent(8)
    try{Start-Sleep -Milliseconds 100}finally{[WidgetWinCheck]::MouseEvent(16)}
    $popup=Wait-Exact {
        $matches=@(Owned '#32768')
        if($matches.Count-gt 1){throw 'Ambiguous candidate-owned native menu'}
        if($matches.Count-eq 1){$matches[0]}
    } 'Actual native right-click menu did not appear'
    # Obtain the precise native menu item's geometry, not a guessed screen coordinate.
    try {
        $r=[WidgetWinCheck]::MenuItem($popup,$Label)
        $point=[WidgetWinCheck+Point]::new($r.Left+[int]($r.Width/2),$r.Top+[int]($r.Height/2))
    } catch {
        # The conventional UI Automation menu item provides the same exact geometry when the
        # Win32 menu implementation does not expose its HMENU. Reject ambiguity/occlusion.
        Add-Type -AssemblyName UIAutomationClient
        Add-Type -AssemblyName UIAutomationTypes
        $menu=[System.Windows.Automation.AutomationElement]::FromHandle($popup)
        $condition=[System.Windows.Automation.AndCondition]::new(
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$Label),
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::MenuItem))
        $hits=$menu.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)
        if($hits.Count-ne 1 -or $hits[0].Current.ProcessId-ne $engine.Id -or !$hits[0].Current.IsEnabled -or $hits[0].Current.IsOffscreen){throw "Exact accessible owned menu item unavailable: $Label"}
        $r=$hits[0].Current.BoundingRectangle
        if($r.IsEmpty){throw "Native menu item has no bounds: $Label"}
        $point=[WidgetWinCheck+Point]::new([int]($r.Left+$r.Width/2),[int]($r.Top+$r.Height/2))
    }
    Move-Exact $point $popup "native popup item $Label" $true
    [WidgetWinCheck]::MouseEvent(2)
    try{Start-Sleep -Milliseconds 100}finally{[WidgetWinCheck]::MouseEvent(4)}
    [void](Wait-Exact {!(Owned '#32768')} "Native menu did not close after choosing $Label")
}
function Open-Editor([IntPtr]$Panel,[string]$Name){
    Choose-Menu $Panel 'Customize this widget…'
    return Wait-Exact {Dialog "Customize: $Name"} "Exact native Customize dialog not found for $Name"
}
function Get-Child([IntPtr]$Dialog,[int]$Id,[string]$Class){
    $child=[WidgetWinCheck]::GetDlgItem($Dialog,$Id)
    if($child-eq [IntPtr]::Zero -or [WidgetWinCheck]::Pid($child)-ne $engine.Id -or [WidgetWinCheck]::Class($child)-cne $Class -or ![WidgetWinCheck]::IsWindowVisible($child)){
        throw "Missing visible exact owned $Class control id $Id"
    }
    return $child
}
function Close-Dialog([IntPtr]$Dialog,[bool]$Apply){
    $id=if($Apply){1}else{2}
    Click-Owned (Get-Child $Dialog $id 'Button')
    [void](Wait-Exact {![WidgetWinCheck]::IsWindow($Dialog)} 'Native editor did not close after exact Apply/Cancel control')
}
function Begin-Engine {
    $script:engine=Start-Process -FilePath $corePath -WorkingDirectory $App -ArgumentList '--background' -PassThru
    [void](Wait-Exact {
        $engine.Refresh()
        if($engine.HasExited){throw "Core exited: $($engine.ExitCode)"}
        $owned=@(Owned 'OuzenPanel')
        if($owned.Count-gt 2){throw 'Unexpected third widget in test profile'}
        $owned.Count-eq 2
    } 'Two actual native widget panels did not become visible' 45)
    if([IO.Path]::GetFullPath($engine.Path)-ine $corePath){throw 'Unexpected candidate core image'}
}
function End-Engine {
    if($null-eq $engine){return}
    $engine.Refresh();if($engine.HasExited){return}
    $owners=@([WidgetWinCheck]::Owned([uint32]$engine.Id,'Ouzen.Desktop.Engine',$false))
    if($owners.Count-ne 1){throw 'Cannot identify exact native engine window for graceful exit'}
    if(![WidgetWinCheck]::PostMessageW($owners[0],0x0010,0,0) -or !$engine.WaitForExit(18000)){throw 'Owned core did not gracefully exit'}
    if(Test-Path (Join-Path $profile 'running.lock')){throw 'Clean engine exit left running marker'}
}
try{
    if([WidgetWinCheck]::GetShellWindow()-eq [IntPtr]::Zero){throw 'Explorer interactive shell unavailable; native widget acceptance blocked'}
    $work=[WidgetWinCheck]::PrimaryWork()
    $dpi=[WidgetWinCheck]::PrimaryDpi()
    if($work.Width*96.0/$dpi -lt 760 -or $work.Height*96.0/$dpi -lt 480){throw 'Primary monitor too small for isolated two-widget fixture'}
    New-Item -ItemType Directory -Path $profile | Out-Null
    $seeded=$true
    $positions=Choose-FixtureStrip
    if(!$positions){$positions=[pscustomobject]@{AlphaX=48;AlphaY=70;BetaX=420;BetaY=224}}
    $fixture=[ordered]@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;organizerStartup=$false;startup=$false;hideIcons=$false;widgets=@(
      [ordered]@{id='widget-alpha';name=$clockA;type='clock';x=$positions.AlphaX;y=$positions.AlphaY;width=210;height=118;title=$true;seconds=$true;enabled=$true;smartSnap=$true;snap=$false;autoGrid=$false;locked=$false;through=$false;opacity=98;refresh=1},
      [ordered]@{id='widget-beta';name=$clockB;type='clock';x=$positions.BetaX;y=$positions.BetaY;width=210;height=118;title=$true;seconds=$true;enabled=$true;smartSnap=$true;snap=$false;autoGrid=$false;locked=$false;through=$false;opacity=90;refresh=1}
    );docks=@();groups=@();rules=@();custom=@();walls=@{}}
    [IO.File]::WriteAllText($stateFile,(ConvertTo-Json -InputObject $fixture -Depth 30 -Compress),[Text.UTF8Encoding]::new($false))
    Begin-Engine
    $alpha=CurrentPanel 'widget-alpha';$beta=CurrentPanel 'widget-beta'
    if($alpha-eq $beta){throw 'The two fixture panels are not distinct'}
    $beforeHash=(Get-FileHash -LiteralPath $stateFile -Algorithm SHA256).Hash
    $aBefore=Canonical (Read-Widget 'widget-alpha');$bBefore=Canonical (Read-Widget 'widget-beta')
    Write-Host 'STEP native initial widget editor (Cancel)'
    $dialog=Open-Editor $alpha $clockA
    # Control index 1003 is opacity for regular clock (theme, style, face, opacity).
    # Verify observed value before changing it; prevents writing to a wrong field if schema changes.
    $opacity=Get-Child $dialog 1003 'Edit'
    if([WidgetWinCheck]::EditText($opacity)-cne '98'){throw 'Opacity control has unexpected initial value'}
    [WidgetWinCheck]::SetEdit($opacity,'77')
    Close-Dialog $dialog $false
    if((Get-FileHash -LiteralPath $stateFile -Algorithm SHA256).Hash-cne $beforeHash -or (Canonical (Read-Widget 'widget-alpha'))-cne $aBefore -or (Canonical (Read-Widget 'widget-beta'))-cne $bBefore){
        throw 'Cancel mutated persisted widget data'
    }
    Write-Host 'STEP native widget editor Apply'
    $dialog=Open-Editor (CurrentPanel 'widget-alpha') $clockA
    $opacity=Get-Child $dialog 1003 'Edit'
    if([WidgetWinCheck]::EditText($opacity)-cne '98'){throw 'Cancel did not restore editor value on reopen'}
    [WidgetWinCheck]::SetEdit($opacity,'77')
    Close-Dialog $dialog $true
    [void](Wait-Exact {(Read-Widget 'widget-alpha').opacity-eq 77} 'Apply did not persist edited opacity')
    $expectedAlpha=$aBefore | ConvertFrom-Json -AsHashtable
    $expectedAlpha.opacity=77
    if((Canonical (Read-Widget 'widget-alpha'))-cne (Canonical $expectedAlpha) -or (Canonical (Read-Widget 'widget-beta'))-cne $bBefore){
        throw 'Applying one widget unexpectedly changed another field or widget'
    }
    End-Engine;Begin-Engine
    $dialog=Open-Editor (CurrentPanel 'widget-alpha') $clockA
    if([WidgetWinCheck]::EditText((Get-Child $dialog 1003 'Edit'))-cne '77'){throw 'Applied opacity did not survive actual engine reopen'}
    Close-Dialog $dialog $false
    $dialog=Open-Editor (CurrentPanel 'widget-beta') $clockB
    if([WidgetWinCheck]::EditText((Get-Child $dialog 1003 'Edit'))-cne '90'){throw 'Other widget opacity changed after reopen'}
    Close-Dialog $dialog $false
    Write-Host 'PASS two native independent widgets; real right-click customization, Cancel no mutation, Apply exact field and persistence after real engine reopen'
    $alpha=CurrentPanel 'widget-alpha';$beta=CurrentPanel 'widget-beta'
    $a=[WidgetWinCheck]::Bounds($alpha);$b=[WidgetWinCheck]::Bounds($beta)
    $start=Panel-InputPoint $alpha 'smart guide drag start' $true
    $end=[WidgetWinCheck+Point]::new($start.X+16,$start.Y+$b.Top-$a.Top+3)
    Move-Exact $start $alpha 'smart guide drag start'
    [WidgetWinCheck]::MouseEvent(2)
    try{
        [void](Wait-Exact {[WidgetWinCheck]::Captured($alpha)} 'Actual native drag could not obtain mouse capture')
        Move-Exact $end
        [void](Wait-Exact {(Owned 'Ouzen.Widget.AlignmentGuide.1').Count-gt 0} 'Smart alignment guide did not appear during same-monitor real drag')
        $moved=[WidgetWinCheck]::Bounds($alpha)
        if([Math]::Abs($moved.Top-$b.Top)-gt 1){throw 'Visible guide did not align the actual fixture widget to its neighbor'}
    }finally{[WidgetWinCheck]::MouseEvent(4)}
    [void](Wait-Exact {!(Owned 'Ouzen.Widget.AlignmentGuide.1')} 'Alignment guide did not hide on release')
    [void](Wait-Exact {(Read-Widget 'widget-alpha').y-ne $positions.AlphaY} 'Real drag position did not persist')
    if((Canonical (Read-Widget 'widget-beta'))-cne $bBefore){throw 'Moving one widget mutated the other'}
    $alpha=CurrentPanel 'widget-alpha'
    # Alt bypass: near the same neighbor alignment, but the real widget should follow raw movement.
    $a=[WidgetWinCheck]::Bounds($alpha);$start=Panel-InputPoint $alpha 'Alt-bypass drag start' $true
    $end=[WidgetWinCheck+Point]::new($start.X+15,$start.Y+4)
    Move-Exact $start $alpha 'Alt-bypass drag start'
    [WidgetWinCheck]::KeyEvent(0x12,$false)
    try{
        [WidgetWinCheck]::MouseEvent(2)
        try{
            [void](Wait-Exact {[WidgetWinCheck]::Captured($alpha)} 'Alt-bypass drag did not capture native mouse')
            Move-Exact $end
            [void](Wait-Exact {[Math]::Abs([WidgetWinCheck]::Bounds($alpha).Top-($a.Top+4))-le 1} 'Alt-bypass did not follow raw cursor movement')
            if((Owned 'Ouzen.Widget.AlignmentGuide.1').Count-ne 0){throw 'Alignment guide remained visible during Alt bypass'}
        }finally{[WidgetWinCheck]::MouseEvent(4)}
    }finally{[WidgetWinCheck]::KeyEvent(0x12,$true)}
    [void](Wait-Exact {!(Owned 'Ouzen.Widget.AlignmentGuide.1')} 'Guide remained visible after bypass drag release')
    Start-Sleep -Milliseconds 350
    if((Canonical (Read-Widget 'widget-beta'))-cne $bBefore){throw 'Bypass drag changed other widget'}
    Write-Host 'PASS real same-monitor captured drag, guide visible, neighbor alignment, guide release and Alt bypass'
    # First start/cancel a diagnostic before completion. Then independently start a full sample.
    Choose-Menu (CurrentPanel 'widget-alpha') 'Compare widget render costs (10 s)'
    $diagnostic=Wait-Exact {Dialog 'Widget render costs'} 'Exact native render measurement dialog missing'
    $reportControl=Get-Child $diagnostic 600 'Edit'
    $working=[WidgetWinCheck]::EditText($reportControl)
    if($working -notmatch 'Measuring widget rendering' -or $working -notmatch 'seconds left'){throw 'No live native ten-second measurement countdown'}
    Close-Dialog $diagnostic $false
    Choose-Menu (CurrentPanel 'widget-alpha') 'Compare widget render costs (10 s)'
    $diagnostic=Wait-Exact {Dialog 'Widget render costs'} 'Measurement dialog missing after cancel and reopen'
    $reportControl=Get-Child $diagnostic 600 'Edit'
    $sample = Wait-Exact {
        $text=[WidgetWinCheck]::EditText($reportControl)
        if($text -match 'Ranked by observed total render time \(10-second window\)'){return $text}
    } 'Native ten-second render sample did not complete' 16
    if($sample -notmatch 'not CPU%, RAM or shared engine costs'){throw 'Diagnostic report omits honest measurement scope'}
    foreach($name in @($clockA,$clockB)){
        $pattern='(?m)^\d+\. '+[regex]::Escape($name)+' \(-?\d+, -?\d+\)\r?\n\s+Render count: (\d+) · Total ms: ([0-9]+\.[0-9]+) · Mean ms: ([0-9]+\.[0-9]+) · Peak ms: ([0-9]+\.[0-9]+)'
        $hits=[regex]::Matches($sample,$pattern)
        if($hits.Count-ne 1){throw "No unique observed render metrics for animated fixture $name"}
        $match=$hits[0];$count=[int]$match.Groups[1].Value
        $inv=[Globalization.CultureInfo]::InvariantCulture
        $total=[double]::Parse($match.Groups[2].Value,$inv);$mean=[double]::Parse($match.Groups[3].Value,$inv);$peak=[double]::Parse($match.Groups[4].Value,$inv)
        if($count-lt 1-or $total-lt 0-or $mean-lt 0-or $peak-lt 0-or $total+0.02-lt $peak-or $mean-gt $peak+0.02-or [Math]::Abs($total/$count-$mean)-gt 0.03){throw "Inconsistent observed render counts/time for $name"}
    }
    if([regex]::Matches($sample,'(?m)^\d+\. ').Count-ne 2 -or [regex]::Matches($sample,'(?m)^\s+Render count:').Count-ne 2){
        throw 'Diagnostic includes unexpected/non-visible widget rows'
    }
    Close-Dialog $diagnostic $false
    Write-Host 'PASS native render diagnostic countdown, Cancel and restart, complete 10-second sample, two observed render-count/total/mean/peak rows and scope disclaimer (not per-widget CPU or RAM)'
    End-Engine
    $complete=$true
}catch{
    Write-Host ("WIDGET ACCEPTANCE FAILED: "+$_.Exception.Message)
    throw
}finally{
    # Release actual input even if a test assertion failed. Never kill any process by name.
    try{[WidgetWinCheck]::MouseEvent(4)}catch{}
    try{[WidgetWinCheck]::MouseEvent(16)}catch{}
    try{[WidgetWinCheck]::KeyEvent(0x12,$true)}catch{}
    try{
    if($engine -and !$engine.HasExited){
        # Dismiss a candidate native popup/dialog to allow synchronous graceful exit;
        # if interactive input/desktop is unavailable, preserve logs and fail.
        foreach($h in @([WidgetWinCheck]::Owned([uint32]$engine.Id,'#32770',$true))){[void][WidgetWinCheck]::PostMessageW($h,0x0010,0,0)}
        if(@([WidgetWinCheck]::Owned([uint32]$engine.Id,'#32768',$true)).Count -and [WidgetWinCheck]::Pid([WidgetWinCheck]::GetForegroundWindow())-eq $engine.Id){try{[WidgetWinCheck]::KeyEvent(0x1b,$false);[WidgetWinCheck]::KeyEvent(0x1b,$true)}catch{}}
        Start-Sleep -Milliseconds 200
        End-Engine
    }
    if($complete -and $seeded -and $engine -and $engine.HasExited -and !(Test-Path (Join-Path $profile 'running.lock'))){
        # The account/profile was proven absent before this script created it.
        Remove-Item -LiteralPath $profile -Recurse -Force
    }
    if(!$complete -and $seeded){Write-Host "Retained isolated test profile for failure diagnostics: $profile"}
    }finally{
        try{Restore-TerminalFixture}
        finally{[void][WidgetWinCheck]::SetThreadDpiAwarenessContext($previousDpi)}
    }
}
