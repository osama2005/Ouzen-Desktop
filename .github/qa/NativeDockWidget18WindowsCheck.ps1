# Ouzen 1.8 native dock/widget acceptance on an isolated interactive hosted runner.
# Exercises the real Core process, real right-click popup, native editor, actual mouse
# capture and movement/guide surfaces, and measured diagnostic report. No real desktop
# library, user registry, external applications, media, device data, or account touched.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$FixtureRoot)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted'){
    throw 'Widget acceptance requires a disposable GitHub-hosted Windows runner.'
}
$App=[IO.Path]::GetFullPath($App)
$FixtureRoot=[IO.Path]::GetFullPath($FixtureRoot)
$runnerRoot=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([IO.Path]::DirectorySeparatorChar)+[IO.Path]::DirectorySeparatorChar
if(!$FixtureRoot.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $FixtureRoot)){
    throw 'FixtureRoot must be an unused directory below RUNNER_TEMP'
}
if($App.StartsWith($FixtureRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Bundle cannot be inside the fixture root'}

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
    public static string[] ComboItems(IntPtr h){
        IntPtr count; if(SendMessageTimeoutW(h,0x0146,IntPtr.Zero,IntPtr.Zero,2,1500,out count)==IntPtr.Zero)throw new InvalidOperationException("Combo count unavailable");
        if(count.ToInt64()<1 || count.ToInt64()>40)throw new InvalidOperationException("Unexpected combo count");
        var result=new string[(int)count.ToInt64()];
        for(int i=0;i<result.Length;i++){
            IntPtr ignored; var b=new StringBuilder(256);
            if(MessageText(h,0x0148,(IntPtr)i,b,2,1500,out ignored)==IntPtr.Zero)throw new InvalidOperationException("Combo item unavailable");
            result[i]=b.ToString();
        }
        return result;
    }
    public static string ComboSelected(IntPtr h){
        IntPtr index; if(SendMessageTimeoutW(h,0x0147,IntPtr.Zero,IntPtr.Zero,2,1500,out index)==IntPtr.Zero)throw new InvalidOperationException("Combo selection read failed");
        var values=ComboItems(h);int i=(int)index.ToInt64();return i>=0&&i<values.Length?values[i]:"";
    }
    public static void SelectCombo(IntPtr h,string expected){
        var values=ComboItems(h);int index=Array.IndexOf(values,expected);
        if(index<0||Array.LastIndexOf(values,expected)!=index)throw new InvalidOperationException("Ambiguous combo selection");
        IntPtr ignored;
        if(SendMessageTimeoutW(h,0x014e,(IntPtr)index,IntPtr.Zero,2,1500,out ignored)==IntPtr.Zero||ComboSelected(h)!=expected)
            throw new InvalidOperationException("Native combo selection did not change");
    }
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
    # WM_TRACKPOPUP teardown can leave the exact candidate's hidden host
    # as foreground, even while the same verified terminal physically covers
    # every target pixel. Accept that observed case; never permit an unrelated
    # foreground application to be manipulated.
    $candidateHiddenHost=($foreground-ne [IntPtr]::Zero -and [WidgetWinCheck]::Pid($foreground)-eq $engine.Id -and
        [WidgetWinCheck]::Class($foreground)-ceq 'Ouzen.Desktop.Engine' -and ![WidgetWinCheck]::IsWindowVisible($foreground))
    if(!$script:terminalFixture -and $identity -and ($obstruction-eq $foreground -or $candidateHiddenHost) -and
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
        if($owned.Count-gt 3){throw 'Unexpected extra native panel in test profile'}
        $owned.Count-eq 3
    } 'Three actual fixture panels did not become visible' 45)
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

$script:fixtureProcesses=@()
$script:fixtureCreated=$false
$script:profileCreated=$false
function Save-Fixture($s) {
    if(!$script:profileCreated -or ($engine -and !$engine.HasExited)){throw 'Fixture seed may be changed only while the owned engine is stopped'}
    [IO.File]::WriteAllText($stateFile,(ConvertTo-Json -InputObject $s -Depth 30 -Compress),[Text.UTF8Encoding]::new($false))
}
function Launch-Fixture([string]$Exe,[string]$Title) {
    $p=Start-Process -FilePath $Exe -WorkingDirectory $FixtureRoot -ArgumentList @($Title) -PassThru
    $script:fixtureProcesses+=,$p
    $w=Wait-Exact {
        $p.Refresh();if($p.HasExited){throw "Synthetic fixture exited early: $Title"}
        if($p.MainWindowHandle -ne [IntPtr]::Zero -and [WidgetWinCheck]::Title($p.MainWindowHandle)-ceq $Title -and
           [WidgetWinCheck]::Pid($p.MainWindowHandle)-eq $p.Id -and [IO.Path]::GetFullPath($p.Path)-ieq $Exe){$p.MainWindowHandle}
    } "Synthetic window was not available: $Title" 15
    return [pscustomobject]@{Process=$p;Window=$w;Title=$Title;Path=$Exe}
}
function Close-Fixture($f){
    $f.Process.Refresh();if($f.Process.HasExited){return}
    if([WidgetWinCheck]::Pid($f.Window)-ne $f.Process.Id -or [WidgetWinCheck]::Title($f.Window)-cne $f.Title -or [IO.Path]::GetFullPath($f.Process.Path)-ine $f.Path){throw 'Fixture identity changed; refusing to close it'}
    if(![WidgetWinCheck]::PostMessageW($f.Window,0x10,[IntPtr]::Zero,[IntPtr]::Zero)-or !$f.Process.WaitForExit(12000)){throw 'Owned window did not close'}
}
function Dock {
    $h=[int]([Math]::Round(40*$dpi/96.0)+[Math]::Round(22*$dpi/96.0))
    $edge=[int][Math]::Round(12*$dpi/96.0)
    $matches=@((Owned 'OuzenPanel') | Where-Object {
        $r=[WidgetWinCheck]::Bounds($_)
        [Math]::Abs($r.Bottom-($work.Bottom-$edge))-le 3 -and [Math]::Abs($r.Height-$h)-le 3
    })
    if($matches.Count-gt 1){throw 'Ambiguous owned dock'}
    if($matches.Count-eq 1){return $matches[0]}
}
function Slot-Point([IntPtr]$Dock,[int]$Slot) {
    $px=[Math]::Round(8*$dpi/96.0);$unit=[Math]::Round(40*$dpi/96.0)+[Math]::Round(12*$dpi/96.0)
    $r=[WidgetWinCheck]::Bounds($Dock)
    $point=[WidgetWinCheck]::ClientPoint($Dock,[int]($px+$unit*$Slot+$unit/2),[int]($r.Height/2))
    if([WidgetWinCheck]::WindowFromPoint($point)-ne $Dock){Hit-Evidence "dock slot $Slot" $point $Dock;throw 'Exact dock slot is obstructed'}
    return $point
}
function Click-Point([IntPtr]$Window,[WidgetWinCheck+Point]$Point,[bool]$Right=$false){
    Move-Exact $Point $Window 'exact fixture click'
    $down=if($Right){8}else{2};$up=if($Right){16}else{4}
    [WidgetWinCheck]::MouseEvent($down)
    try{Start-Sleep -Milliseconds 90}finally{[WidgetWinCheck]::MouseEvent($up)}
}
function Popup {
    return Wait-Exact {
        $matches=@(Owned '#32768')
        if($matches.Count-gt 1){throw 'Ambiguous exact native popup'}
        if($matches.Count-eq 1){$matches[0]}
    } 'Candidate native popup did not appear'
}
function Popup-Point([IntPtr]$Popup,[string]$Label){
    if([WidgetWinCheck]::Pid($Popup)-ne $engine.Id -or [WidgetWinCheck]::Class($Popup)-cne '#32768'){throw 'Unexpected popup ownership'}
    try {
        $r=[WidgetWinCheck]::MenuItem($Popup,$Label)
        return [WidgetWinCheck+Point]::new($r.Left+[int]($r.Width/2),$r.Top+[int]($r.Height/2))
    } catch {
        Add-Type -AssemblyName UIAutomationClient
        Add-Type -AssemblyName UIAutomationTypes
        $menu=[System.Windows.Automation.AutomationElement]::FromHandle($Popup)
        $condition=[System.Windows.Automation.AndCondition]::new(
          [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$Label),
          [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::MenuItem))
        $matches=$menu.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)
        if($matches.Count-ne 1 -or $matches[0].Current.ProcessId-ne $engine.Id -or !$matches[0].Current.IsEnabled -or $matches[0].Current.IsOffscreen){throw "Exact native menu item unavailable: $Label"}
        $r=$matches[0].Current.BoundingRectangle
        if($r.IsEmpty){throw 'Exact UIA menu item has no actual bounds'}
        return [WidgetWinCheck+Point]::new([int]($r.Left+$r.Width/2),[int]($r.Top+$r.Height/2))
    }
}
function Popup-Choose([IntPtr]$Popup,[string]$Label){
    $p=Popup-Point $Popup $Label
    Move-Exact $p $Popup "exact native popup item $Label" $true
    [WidgetWinCheck]::MouseEvent(2)
    try{Start-Sleep -Milliseconds 90}finally{[WidgetWinCheck]::MouseEvent(4)}
    [void](Wait-Exact {!(Owned '#32768')} "Native popup did not close after $Label")
}
function Find-Combo([IntPtr]$Dialog,[string[]]$Items) {
    $matches=@()
    for($id=1000;$id-lt 1120;$id++){
        $c=[WidgetWinCheck]::GetDlgItem($Dialog,$id)
        if($c-eq [IntPtr]::Zero -or ![WidgetWinCheck]::IsWindowVisible($c) -or [WidgetWinCheck]::Class($c)-cne 'ComboBox' -or [WidgetWinCheck]::Pid($c)-ne $engine.Id){continue}
        if((Canonical @([WidgetWinCheck]::ComboItems($c)))-ceq (Canonical $Items)){$matches+=,$c}
    }
    if($matches.Count-ne 1){throw "Native visible combo not uniquely identified by exact choices: $($Items -join ', ')"}
    return $matches[0]
}
function Edit-Styles([bool]$Apply,[string]$OldShape,[string]$OldLayout,[string]$Shape,[string]$Layout){
    $dialog=Open-Editor (CurrentPanel 'fixture-timer') 'Fixture timer only'
    $combo=Find-Combo $dialog @('Original','Rounded','Soft','Outline')
    if([WidgetWinCheck]::ComboSelected($combo)-cne $OldShape){throw 'Unexpected observed widget button shape'}
    [WidgetWinCheck]::SelectCombo($combo,$Shape)
    Click-Owned (Get-Child $dialog 101 'Button')
    $menu=Find-Combo $dialog @('Full','Compact','Grouped')
    if([WidgetWinCheck]::ComboSelected($menu)-cne $OldLayout){throw 'Unexpected observed widget menu style'}
    [WidgetWinCheck]::SelectCombo($menu,$Layout)
    Close-Dialog $dialog $Apply
}
try{
    if([WidgetWinCheck]::GetShellWindow()-eq [IntPtr]::Zero){throw 'Explorer interactive shell unavailable'}
    $work=[WidgetWinCheck]::PrimaryWork();$dpi=[WidgetWinCheck]::PrimaryDpi()
    if($work.Width*96.0/$dpi -lt 800 -or $work.Height*96.0/$dpi -lt 480){throw 'Insufficient desktop work area'}
    New-Item -ItemType Directory -Path $FixtureRoot | Out-Null
    $script:fixtureCreated=$true
    $fixtureSource=Join-Path $FixtureRoot 'OwnedFixture.cs'
    [IO.File]::WriteAllText($fixtureSource,@'
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
class Fixture {
    [STAThread] static void Main(string[] args){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        File.AppendAllText(Path.Combine(root,"launch.log"),DateTime.UtcNow.ToString("o")+"\n");
        var f=new Form();
        f.Text=args.Length==1?args[0]:"UnexpectedRelaunch";
        f.Size=new Size(225,110);
        var work=Screen.PrimaryScreen.WorkingArea;
        f.StartPosition=FormStartPosition.Manual;
        f.Location=new Point(work.Right-260,work.Top+45+(f.Text.EndsWith("Beta")?120:0));
        f.ShowInTaskbar=true;
        Application.Run(f);
    }
}
'@,[Text.UTF8Encoding]::new($false))
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if(!(Test-Path -LiteralPath $csc -PathType Leaf)){throw 'Hosted .NET Framework compiler unavailable; no download attempted'}
    $exe=Join-Path $FixtureRoot 'OuzenOwnedFixture.exe'
    & $csc /nologo /target:winexe "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll $fixtureSource
    if($LASTEXITCODE-ne 0-or !(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Synthetic fixture compilation failed'}
    $a=Launch-Fixture $exe 'OuzenOwnedAlpha';$b=Launch-Fixture $exe 'OuzenOwnedBeta'
    $first=$a;$second=$b;if($b.Window.ToInt64()-lt $a.Window.ToInt64()){$first=$b;$second=$a}
    New-Item -ItemType Directory -Path $profile | Out-Null
    $seeded=$true;$script:profileCreated=$true
    $fixture=[ordered]@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;organizerStartup=$false;startup=$false;hideIcons=$false;reduce=$false;reduceMotion=$false;widgets=@(
      [ordered]@{id='fixture-timer';name='Fixture timer only';type='pomodoro';x=45;y=70;width=230;height=160;title=$true;enabled=$true;autoGrid=$false;locked=$false;through=$false;opacity=98;refresh=1;controlStyle='original';menuStyle='full'},
      [ordered]@{id='fixture-cpu';name='Fixture CPU only';type='cpu';x=48;y=255;width=230;height=125;title=$true;enabled=$true;autoGrid=$false;locked=$false;through=$false;opacity=98;refresh=1}
    );docks=@([ordered]@{id='fixture-dock';name='Owned fixture dock';type='dock';enabled=$true;side='bottom';edge=12;icon=40;spacing=12;labels=$false;running=$false;groupRunning=$true;zoom=$true;capsule=$true;replaceBar=$false;opacity=98;autohide=$false;refresh=1;items=@($exe)});groups=@();rules=@();custom=@();walls=@{}}
    Save-Fixture $fixture
    Begin-Engine
    $dock=Wait-Exact {Dock} 'Exact floating dock geometry was not visible'
    # A favorite remains matched to its real running windows even while global running apps are hidden.
    Click-Point $dock (Slot-Point $dock 0)
    $menu=Popup
    Popup-Choose $menu ($second.Title+'  ·  2')
    [void](Wait-Exact {[WidgetWinCheck]::GetForegroundWindow()-eq $second.Window} 'Grouped chooser did not activate the exact second owned fixture' 8)
    Write-Host 'PASS group chooser activates exact real owned HWND (two windows, one executable)'
    $dock=Wait-Exact {Dock} 'Dock after activation'
    Click-Point $dock (Slot-Point $dock 0)
    $menu=Popup
    # Confirm the actual second menu row exists before closing the exact process.
    [void](Popup-Point $menu ($second.Title+'  ·  2'))
    Close-Fixture $second
    Popup-Choose $menu ($second.Title+'  ·  2')
    Start-Sleep -Milliseconds 1400
    if(@(Get-Content -LiteralPath (Join-Path $FixtureRoot 'launch.log')).Count-ne 2){throw 'Stale chooser unexpectedly relaunched the executable'}
    if($second.Process.HasExited-ne $true -or $first.Process.HasExited){throw 'Stale selection affected unexpected fixture'}
    Write-Host 'PASS stale menu HWND is rejected; no synthetic relaunch'
    # Minimize only the remaining owned synthetic normal window; never arbitrary apps.
    if([WidgetWinCheck]::Pid($first.Window)-ne $first.Process.Id){throw 'Fixture identity changed'}
    [void][WidgetWinCheck]::Minimize($first.Window)
    $beforeTimer=Canonical (Read-Widget 'fixture-timer');$beforeCpu=Canonical (Read-Widget 'fixture-cpu')
    Edit-Styles $false 'Original' 'Full' 'Rounded' 'Compact'
    if((Canonical (Read-Widget 'fixture-timer'))-cne $beforeTimer -or (Canonical (Read-Widget 'fixture-cpu'))-cne $beforeCpu){throw 'Native style cancel mutated fixture data'}
    Edit-Styles $true 'Original' 'Full' 'Rounded' 'Compact'
    [void](Wait-Exact {(Read-Widget 'fixture-timer').controlStyle-ceq 'round' -and (Read-Widget 'fixture-timer').menuStyle-ceq 'compact'} 'Native style Apply did not persist')
    $expected=$beforeTimer|ConvertFrom-Json -AsHashtable;$expected.controlStyle='round';$expected.menuStyle='compact'
    if((Canonical (Read-Widget 'fixture-timer'))-cne (Canonical $expected) -or (Canonical (Read-Widget 'fixture-cpu'))-cne $beforeCpu){throw 'Native style editor changed unrelated data'}
    End-Engine;Begin-Engine
    Edit-Styles $false 'Rounded' 'Compact' 'Outline' 'Grouped'
    Write-Host 'PASS actual native widget button/menu choices, Cancel, Apply, independent persistence and restart'
    # Read real candidate system samples via the genuine approved UI. The
    # engine correctly refuses all direct PowerShell pipe clients. UIA
    # readback of the actual CPU/RAM monitoring cards is the supported path.
    [void](CurrentPanel 'fixture-cpu')
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
    $uiPath=Join-Path $App 'Ouzen.Desktop.UI.exe'
    $launcherPath=Join-Path $App 'OuzenDesktop.exe'
    if(!(Test-Path -LiteralPath $uiPath -PathType Leaf) -or !(Test-Path -LiteralPath $launcherPath -PathType Leaf)){throw 'Missing exact candidate monitoring UI'}
    if(Get-Process -Name 'Ouzen.Desktop.UI' -ErrorAction SilentlyContinue){throw 'Unexpected preexisting UI'}
    Start-Process -FilePath $launcherPath -WorkingDirectory $App -ArgumentList '--full' | Out-Null
    $monitorUI=Wait-Exact {
        $processes=@(Get-Process -Name 'Ouzen.Desktop.UI' -ErrorAction SilentlyContinue)
        if($processes.Count-gt 1){throw 'Ambiguous monitor UI process'}
        if($processes.Count-eq 1){
            $p=$processes[0]
            if(!$p.Path -or [IO.Path]::GetFullPath($p.Path)-ine $uiPath){throw 'Unexpected monitor UI executable'}
            $p.Refresh()
            if($p.MainWindowHandle-ne [IntPtr]::Zero -and [WidgetWinCheck]::Pid($p.MainWindowHandle)-eq $p.Id){$p}
        }
    } 'Actual monitor UI did not initialize' 45
    $readCard={
        param([string]$Label)
        $monitorUI.Refresh()
        if($monitorUI.HasExited -or [WidgetWinCheck]::Pid($monitorUI.MainWindowHandle)-ne $monitorUI.Id){throw 'Monitor UI identity changed'}
        $root=[System.Windows.Automation.AutomationElement]::FromHandle($monitorUI.MainWindowHandle)
        $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$Label)
        $labels=@($root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition) | Where-Object {$_.Current.ProcessId-eq $monitorUI.Id -and !$_.Current.IsOffscreen})
        foreach($labelElement in $labels){
            $node=$labelElement
            for($depth=0;$depth-lt 5;$depth++){
                $node=[System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($node)
                if(!$node -or $node.Current.ProcessId-ne $monitorUI.Id){break}
                $values=@($node.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) | Where-Object {
                    $_.Current.ProcessId-eq $monitorUI.Id -and !$_.Current.IsOffscreen -and $_.Current.Name-match '^(100|[0-9]{1,2})%$'
                })
                if($values.Count-eq 1){return [int]($values[0].Current.Name.TrimEnd('%'))}
                if($values.Count-gt 1){break}
            }
            # WinUI may flatten layout-only StackPanels. Then prove the same
            # card geometrically: left alignment, within 85 DIP below the
            # exact heading, no ambiguous observed percent labels.
            $bounds=$labelElement.Current.BoundingRectangle
            $scale=[WidgetWinCheck]::GetDpiForWindow($monitorUI.MainWindowHandle)/96.0
            $aligned=@($root.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) | Where-Object {
                $c=$_.Current;$r=$c.BoundingRectangle
                $c.ProcessId-eq $monitorUI.Id -and !$c.IsOffscreen -and $c.Name-match '^(100|[0-9]{1,2})%$' -and
                !$r.IsEmpty -and [Math]::Abs($r.Left-$bounds.Left)-le 8*$scale -and $r.Top-ge $bounds.Bottom -and $r.Top-$bounds.Bottom-le 85*$scale
            })
            if($aligned.Count-eq 1){return [int]($aligned[0].Current.Name.TrimEnd('%'))}
        }
        return $null
    }
    # The native launcher only accepts six quick-page route names; "monitor"
    # is not one of them. Open the full editor, maximize its exact owned window,
    # then invoke its actual navigation button and verify active-page readback.
    [void][WidgetWinCheck]::PostMessageW($monitorUI.MainWindowHandle,0x112,[IntPtr]0xF030,[IntPtr]::Zero)
    $uiRoot={
        $monitorUI.Refresh()
        if($monitorUI.HasExited -or [WidgetWinCheck]::Pid($monitorUI.MainWindowHandle)-ne $monitorUI.Id){throw 'Exact monitor UI identity changed'}
        [System.Windows.Automation.AutomationElement]::FromHandle($monitorUI.MainWindowHandle)
    }
    $navNode={
        $root=&$uiRoot
        $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,'Ouzen.Nav.monitor')
        $nodes=@($root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)|Where-Object {
            $_.Current.ProcessId-eq $monitorUI.Id -and $_.Current.IsEnabled
        })
        if($nodes.Count-gt 1){throw 'Ambiguous exact candidate System Monitor navigation'}
        if($nodes.Count-eq 1){return $nodes[0]}
    }
    $nav=Wait-Exact {try{&$navNode}catch [System.Windows.Automation.ElementNotAvailableException]{}} 'Exact System Monitor navigation not found' 25
    if($nav.Current.IsOffscreen){
        $scrollItem=$null
        if($nav.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scrollItem)){$scrollItem.ScrollIntoView()}
    }
    [void](Wait-Exact {!$nav.Current.IsOffscreen} 'Exact System Monitor navigation remains inaccessible' 6)
    $invoke=$null
    if(!$nav.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$invoke)){throw 'Exact System Monitor navigation cannot be invoked'}
    $invoke.Invoke()
    [void](Wait-Exact {
        try{$n=&$navNode;if($n -and $n.Current.ItemStatus-ceq 'Current page'){return $true}}
        catch [System.Windows.Automation.ElementNotAvailableException]{}
    } 'Actual System Monitor page not selected' 15)
    $overview=Wait-Exact {
        try{
            $r=&$uiRoot
            $c=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,'Local system overview')
            $nodes=@($r.FindAll([System.Windows.Automation.TreeScope]::Descendants,$c)|Where-Object {$_.Current.ProcessId-eq $monitorUI.Id})
            if($nodes.Count-gt 1){throw 'Ambiguous actual monitor overview'}
            if($nodes.Count-eq 1){$nodes[0]}
        }catch [System.Windows.Automation.ElementNotAvailableException]{}
    } 'Actual selected monitor overview was not rendered' 15
    Write-Host 'Actual System Monitor route selected and its own overview rendered'
    # Discover the exact content scroller as the monitor overview's owned
    # ancestor, not a global scroll input or a sidebar scrollbar. When the
    # viewport is small, sweep this scroller to make actual cards visible.
    $scroller=$null
    $ancestor=$overview
    for($depth=0;$ancestor -and $depth-lt 20;$depth++){
        if($ancestor.Current.ProcessId-ne $monitorUI.Id){break}
        $pattern=$null
        if($ancestor.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$pattern)-and $pattern.Current.VerticallyScrollable){$scroller=$pattern;break}
        $ancestor=[System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($ancestor)
    }
    $script:cpuSample=$null;$script:ramSample=$null;$script:sweep=0
    $positions=@(0,15,30,45,60,75,90,100)
    $measure=Wait-Exact {
        try{
            $cpu=&$readCard 'Processor';$ram=&$readCard 'Memory'
            if($null-ne $cpu){$script:cpuSample=$cpu}
            if($null-ne $ram){$script:ramSample=$ram}
            if($null-ne $script:cpuSample -and $null-ne $script:ramSample){@{cpu=$script:cpuSample;ram=$script:ramSample};return}
            if($scroller){
                $scroller.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,[double]$positions[$script:sweep % $positions.Count])
                $script:sweep++
                Start-Sleep -Milliseconds 250
            }
        }catch [System.Windows.Automation.ElementNotAvailableException]{}
    } 'Actual native CPU/RAM card samples did not arrive on the selected approved monitor UI' 30
    if($measure.cpu-lt 0 -or $measure.cpu-gt 100 -or $measure.ram-lt 0 -or $measure.ram-gt 100){throw 'Candidate real metric out of range'}
    Write-Host "PASS exact native IPC through approved UI displays actual sampled CPU=$($measure.cpu)% RAM=$($measure.ram)%; CPU widget visible (pixel/value correspondence requires separate visual review)"
    # Engine stop below gracefully closes its same-installation UI; do not
    # leave it active during synthetic fixture reseeding.
    # Explicit saved profile fixture variations, each launched normally. This is
    # a smoke of runtime preference handling, not proof of managed settings UI.
    End-Engine
    if(!$monitorUI.WaitForExit(18000)){throw 'Owned monitor UI did not stop with engine'}
    $state=Read-State;$state.docks[0].running=$true;$state.docks[0].groupRunning=$false;$state.docks[0].capsule=$false;$state.reduce=$true
    Save-Fixture $state
    $third=Launch-Fixture $exe 'OuzenOwnedGamma'
    Begin-Engine
    $dock=Wait-Exact {Dock} 'Ungrouped dock geometry unavailable'
    $expectedFirst=if($first.Window.ToInt64()-lt $third.Window.ToInt64()){$first}else{$third}
    Click-Point $dock (Slot-Point $dock 0)
    [void](Wait-Exact {[WidgetWinCheck]::GetForegroundWindow()-eq $expectedFirst.Window -and !(Owned '#32768')} 'Ungrouped favorite did not activate exact first observed window without chooser' 8)
    if((Read-State).docks[0].groupRunning -ne $false -or (Read-State).docks[0].capsule-ne $false -or (Read-State).reduce-ne $true){throw 'Runtime did not preserve saved dock fixture preferences'}
    Write-Host 'PASS ungrouped exact window activation; capsule off and dock reduced-motion saved preference smoke'
    End-Engine
    $state=Read-State;$state.docks[0].groupRunning=$true;$state.docks[0].capsule=$true;$state.reduce=$false;$state.reduceMotion=$true
    Save-Fixture $state;Begin-Engine
    $dock=Wait-Exact {Dock} 'Capsule/reduced-motion restart failed'
    Move-Exact (Slot-Point $dock 0) $dock 'owned dock hover reduced-motion smoke'
    Start-Sleep -Milliseconds 250
    if((Read-State).reduceMotion-ne $true -or (Read-State).docks[0].capsule-ne $true){throw 'Runtime did not preserve global motion/capsule fixture preferences'}
    Write-Host 'PASS global reduced-motion/capsule enabled restart and actual hover input; animation trajectory/capsule pixels require manual review'
    End-Engine
    $complete=$true
} finally {
    # Only processes and data created by this disposable run are affected.
    try{[WidgetWinCheck]::MouseEvent(4)}catch{}
    try{[WidgetWinCheck]::MouseEvent(16)}catch{}
    try{
        if($engine -and !$engine.HasExited){
            foreach($h in @([WidgetWinCheck]::Owned([uint32]$engine.Id,'#32770',$true))){[void][WidgetWinCheck]::PostMessageW($h,0x10,0,0)}
            if(@(Owned '#32768').Count -and [WidgetWinCheck]::Pid([WidgetWinCheck]::GetForegroundWindow())-eq $engine.Id){
                [WidgetWinCheck]::KeyEvent(0x1b,$false);[WidgetWinCheck]::KeyEvent(0x1b,$true)
            }
            End-Engine
        }
    }finally{
        try{
            # An erroneous relaunch also owns the unique test executable. Close
            # only processes resolving to that exact fixture path, never by name alone.
            $allFixture=@($script:fixtureProcesses)
            if($script:fixtureCreated){
                $allFixture+=@(Get-Process -Name 'OuzenOwnedFixture' -ErrorAction SilentlyContinue | Where-Object {
                    $_.Path -and [IO.Path]::GetFullPath($_.Path)-ieq (Join-Path $FixtureRoot 'OuzenOwnedFixture.exe')
                })
            }
            foreach($p in ($allFixture|Sort-Object Id -Unique)){
                $p.Refresh()
                if(!$p.HasExited -and $p.Path -and [IO.Path]::GetFullPath($p.Path)-ieq (Join-Path $FixtureRoot 'OuzenOwnedFixture.exe')){
                    [void]$p.CloseMainWindow()
                    if(!$p.WaitForExit(8000)){throw 'Owned synthetic fixture failed to close; preserving evidence'}
                }
            }
            if($complete -and $seeded -and $engine.HasExited -and !(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))){
                Remove-Item -LiteralPath $profile -Recurse -Force
            }
            if(!$complete -and $seeded){Write-Host "Retained isolated fixture profile: $profile"}
            if($script:fixtureCreated){Write-Host "Synthetic fixture evidence: $FixtureRoot"}
        }finally{
            try{Restore-TerminalFixture}finally{[void][WidgetWinCheck]::SetThreadDpiAwarenessContext($previousDpi)}
        }
    }
}
