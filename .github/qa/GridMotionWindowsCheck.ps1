# External runtime geometry smoke. Never execute on an owner's PC.
# New isolated profile, exact candidate core IPC and exact owned visible panel,
# exact candidate native editor input only; no shell replacement or organizer,
# no unsupported PowerShell IPC, no unrelated application input.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS-cne 'true' -or $env:RUNNER_ENVIRONMENT-cne 'github-hosted'){
    throw 'Grid geometry acceptance requires an interactive disposable GitHub-hosted Windows runner'
}
$corePath=[IO.Path]::GetFullPath((Join-Path $App 'Ouzen.Desktop.Core.exe'))
if(!(Test-Path -LiteralPath $corePath -PathType Leaf)){throw 'Missing exact core executable'}
$App=[IO.Path]::GetDirectoryName($corePath)
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$stateFile=Join-Path $profile 'settings.json'
if(Test-Path -LiteralPath $profile){throw 'Expected unused disposable Ouzen profile'}
if(Get-Process 'Ouzen.Desktop.Core','Ouzen.Desktop.UI','OuzenDesktop','pecofence' -ErrorAction SilentlyContinue){throw 'Unexpected running product/organizer'}
Add-Type @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
public static class GridWin18{
    [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}}public int Height{get{return Bottom-Top;}}}
    [StructLayout(LayoutKind.Sequential)] public struct Point {public int X,Y;public Point(int x,int y){X=x;Y=y;}}
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {public uint Size;public Rect Monitor,Work;public uint Flags;}
    delegate bool EnumProc(IntPtr h,IntPtr data);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc callback,IntPtr data);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h,StringBuilder b,int size);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32")] public static extern IntPtr GetShellWindow();
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr h,ref MonitorInfo info);
    [DllImport("shcore")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32")] public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
    static string Class(IntPtr h){var b=new StringBuilder(128);GetClassNameW(h,b,b.Capacity);return b.ToString();}
    static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
    public static IntPtr[] Owned(uint pid,string cls,bool visible){
        var result=new List<IntPtr>();EnumWindows((h,_)=>{if(Pid(h)==pid&&Class(h)==cls&&(!visible||IsWindowVisible(h)))result.Add(h);return true;},IntPtr.Zero);
        return result.ToArray();
    }
    public static Rect? Panel(uint pid){
        var hits=Owned(pid,"OuzenPanel",true);
        if(hits.Length>1)throw new InvalidOperationException("More than one owned native panel");
        Rect r;if(hits.Length==0||!GetWindowRect(hits[0],out r)||Pid(hits[0])!=pid)return null;return r;
    }
    public static Rect Work(){var m=MonitorFromPoint(new Point(0,0),1);var i=new MonitorInfo();i.Size=(uint)Marshal.SizeOf(typeof(MonitorInfo));if(m==IntPtr.Zero||!GetMonitorInfoW(m,ref i))throw new InvalidOperationException("No primary work area");return i.Work;}
    public static int Dpi(){uint x,y;if(GetDpiForMonitor(MonitorFromPoint(new Point(0,0),1),0,out x,out y)!=0||x==0)throw new InvalidOperationException("No primary DPI");return (int)x;}
    public static Point Cursor(){Point p;if(!GetCursorPos(out p))throw new InvalidOperationException("Cursor unavailable");return p;}
    public static bool Move(Point p){Point q;return SetCursorPos(p.X,p.Y)&&GetCursorPos(out q)&&q.X==p.X&&q.Y==p.Y;}
    public static Task<Rect[]> Sample(uint pid){
        var started=new ManualResetEventSlim(false);
        var result=Task.Run(()=>{
            IntPtr old=SetThreadDpiAwarenessContext((IntPtr)(-4));
            var rows=new List<Rect>();
            try{
                if(old==IntPtr.Zero)throw new InvalidOperationException("Sampling DPI context unavailable");
                started.Set();var timer=System.Diagnostics.Stopwatch.StartNew();
                while(timer.ElapsedMilliseconds<850){var r=Panel(pid);if(r.HasValue)rows.Add(r.Value);Thread.Sleep(9);}
                return rows.ToArray();
            }finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);started.Set();}
        });
        if(!started.Wait(3000))throw new InvalidOperationException("Geometry sample could not start");
        return result;
    }

}
'@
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
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,EnumProc cb,IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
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
    public static IntPtr[] VisibleDialogChildren(IntPtr dialog,uint pid){
        if(Pid(dialog)!=pid||!IsWindowVisible(dialog))throw new InvalidOperationException("Unexpected dialog identity");
        var result=new List<IntPtr>();EnumChildWindows(dialog,(h,_)=>{
            if(Pid(h)==pid&&GetParent(h)==dialog&&IsWindowVisible(h))result.Add(h);return true;
        },IntPtr.Zero);return result.ToArray();
    }
    public static bool Checked(IntPtr h){
        IntPtr value;if(SendMessageTimeoutW(h,0x00F0,IntPtr.Zero,IntPtr.Zero,2,1500,out value)==IntPtr.Zero)
            throw new InvalidOperationException("Dialog radio check read failed");
        return value.ToInt64()==1;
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
$oldDpi=[GridWin18]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($oldDpi-eq [IntPtr]::Zero){throw 'Cannot establish physical per-monitor DPI context'}
$engine=$null;$seeded=$false;$complete=$false;$cursor=$null
$script:terminalFixture=$null
function Wait-Exact([scriptblock]$Check,[string]$Reason,[int]$Seconds=12){
    $until=[DateTime]::UtcNow.AddSeconds($Seconds)
    while([DateTime]::UtcNow-lt $until){$v=& $Check;if($v){return $v};Start-Sleep -Milliseconds 70}
    throw $Reason
}
function Owned([string]$Class){return @([WidgetWinCheck]::Owned([uint32]$engine.Id,$Class,$true))}
function Dialog([string]$Title){
    $matches=@((Owned '#32770') | Where-Object {[WidgetWinCheck]::Title($_) -ceq $Title})
    if($matches.Count -gt 1){throw "Ambiguous candidate-owned dialog $Title"}
    if($matches.Count -eq 1){return $matches[0]}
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
function Gap-Px([int]$gap){return [int][Math]::Floor(($gap*$dpi+48)/96.0)}
function At-Gap([int]$gap){
    $r=[GridWin18]::Panel([uint32]$engine.Id)
    if($null-eq $r){return $null}
    $g=Gap-Px $gap
    if($r.Left-eq ($work.Left+$g) -and $r.Top-eq ($work.Top+$g)){return $r}
}
function Begin-Engine([int]$gap){
    $script:engine=Start-Process -FilePath $corePath -WorkingDirectory $App -ArgumentList '--background' -PassThru
    $r=Wait-Exact {At-Gap $gap} "Expected exact initial native grid placement at gap $gap" 45
    if([IO.Path]::GetFullPath($engine.Path)-ine $corePath){throw 'Unexpected core image'}
    return $r
}
function End-Engine{
    if(!$engine){return}
    $engine.Refresh();if($engine.HasExited){return}
    $h=@([GridWin18]::Owned([uint32]$engine.Id,'Ouzen.Desktop.Engine',$false))
    if($h.Count-ne 1 -or ![GridWin18]::PostMessageW($h[0],0x10,[IntPtr]::Zero,[IntPtr]::Zero)-or !$engine.WaitForExit(18000)){
        throw 'Cannot gracefully stop exact owned engine'
    }
    if(Test-Path -LiteralPath (Join-Path $profile 'running.lock')){throw 'Clean engine exit left a running marker'}
}
function Change-Gap([int]$Old,[int]$New,[bool]$Reduce){
    $before=Wait-Exact {At-Gap $Old} "Grid start is not at gap $Old"
    $data=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json -AsHashtable
    $widget=$data.widgets[0]
    if($data.widgets.Count-ne 1-or $widget.id-cne 'grid-only'-or $widget.x-ne 333-or $widget.y-ne 222-or $widget.gridGap-ne $Old-or $data.reduceMotion-ne $Reduce){throw 'Unexpected fixture model before grid edit'}
    $panel=Wait-Exact { $hits=@(Owned 'OuzenPanel');if($hits.Count-eq 1){$hits[0]} } 'Unique exact owned native grid panel unavailable'
    $dialog=Open-Editor $panel 'Fixture auto grid only'
    $tab=Get-Child $dialog 101 'Button'
    if([WidgetWinCheck]::EditText($tab)-cne 'Size and position' -or ![WidgetWinCheck]::IsWindowEnabled($tab)){throw 'Unexpected exact Size and position tab'}
    # Native radio tabs update visibility asynchronously after a click. Invoke
    # the owned real button, then independently read the checked radio and
    # find the actual visible labeled field on that tab. Neither a computed
    # dynamic field ID nor an unobserved page transition is proof of identity.
    if(![WidgetWinCheck]::PostMessageW($tab,0x00F5,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Actual native size tab invocation failed'}
    [void](Wait-Exact {[WidgetWinCheck]::Checked($tab)} 'Actual native size tab did not become checked' 6)
    $spacing=Wait-Exact {
        $children=@([WidgetWinCheck]::VisibleDialogChildren($dialog,[uint32]$engine.Id))
        $labels=@($children|Where-Object {[WidgetWinCheck]::Class($_)-ieq 'Static' -and [WidgetWinCheck]::EditText($_)-ceq 'Grid spacing (px)'})
        if($labels.Count-gt 1){throw 'Ambiguous visible grid spacing label'}
        if($labels.Count-eq 1){
            $labelBounds=[WidgetWinCheck]::Bounds($labels[0])
            $scale=[WidgetWinCheck]::GetDpiForWindow($dialog)/96.0
            # Product dialog places the edit immediately to the right of
            # its exact label (one dialog unit between their edges).
            $edits=@($children|Where-Object {
                if([WidgetWinCheck]::Class($_)-ine 'Edit' -or ![WidgetWinCheck]::IsWindowEnabled($_)){return $false}
                $r=[WidgetWinCheck]::Bounds($_)
                $r.Width-gt 0 -and [Math]::Abs($r.Top-$labelBounds.Top)-le 8*$scale -and
                    $r.Left-ge ($labelBounds.Right-2*$scale) -and $r.Left-le ($labelBounds.Right+8*$scale)
            })
            if($edits.Count-gt 1){throw 'Ambiguous visible exact label-adjacent grid spacing edit'}
            if($edits.Count-eq 1){
                $edit=$edits[0]
                if([WidgetWinCheck]::EditText($edit)-cne [string]$Old){throw 'Exact labeled grid spacing edit did not contain previous value'}
                Write-Host "Exact native Grid spacing field visible: HWND=$($edit.ToInt64()) id=$([WidgetWinCheck]::GetDlgCtrlID($edit)) text=$Old"
                return $edit
            }
        }
    } 'Actual checked tab did not expose exact labeled Grid spacing edit' 8
    [WidgetWinCheck]::SetEdit($spacing,[string]$New)
    $apply=Get-Child $dialog 1 'Button'
    if(![WidgetWinCheck]::IsWindowEnabled($apply)){throw 'Exact Apply button disabled'}
    if(![GridWin18]::Move([GridWin18+Point]::new($work.Right-10,$work.Bottom-10))){throw 'Cannot move fixture cursor outside animation path'}
    $sampling=[GridWin18]::Sample([uint32]$engine.Id)
    # Invoke the actual standard native button, rather than post an internal
    # app command or click with the mouse held in the sweep. The exact owned
    # enabled button receives BM_CLICK and the production dialog validates
    # input/saves/refreshes itself.
    if(![WidgetWinCheck]::PostMessageW($apply,0x00F5,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Owned native Apply button invocation failed'}
    [void](Wait-Exact {![WidgetWinCheck]::IsWindow($dialog)} 'Actual native Apply did not close grid editor')
    $rows=@($sampling.GetAwaiter().GetResult())
    $final=Wait-Exact {At-Gap $New} "Grid failed to settle at exact final gap $New"
    if($final.Width-ne $before.Width-or $final.Height-ne $before.Height){throw 'Grid slide unexpectedly resized the widget'}
    $read=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json -AsHashtable
    if($read.widgets.Count-ne 1-or $read.widgets[0].id-cne 'grid-only'-or !$read.widgets[0].autoGrid-or
       $read.widgets[0].gridGap-ne $New-or $read.widgets[0].x-ne 333-or $read.widgets[0].y-ne 222-or
       $read.reduceMotion-ne $Reduce){throw 'Visual grid movement mutated unrelated persisted placement'}
    $minX=[Math]::Min($before.Left,$final.Left);$maxX=[Math]::Max($before.Left,$final.Left)
    $minY=[Math]::Min($before.Top,$final.Top);$maxY=[Math]::Max($before.Top,$final.Top)
    $intermediate=@($rows|Where-Object {($_.Left-ne $before.Left-or $_.Top-ne $before.Top)-and ($_.Left-ne $final.Left-or $_.Top-ne $final.Top)})
    foreach($r in $rows){
        if($r.Width-ne $before.Width-or $r.Height-ne $before.Height-or $r.Left-lt $minX-or $r.Left-gt $maxX-or $r.Top-lt $minY-or $r.Top-gt $maxY){throw 'Visible actual widget escaped the safe swept geometry'}
    }
    if($Reduce-and $intermediate.Count){throw 'Actual intermediate geometry observed with reduced motion enabled'}
    Write-Host "PASS exact native grid target $Old -> $New DIP, no model x/y change; observed $($intermediate.Count) actual intermediate samples; reduced=$Reduce"
    if(!$Reduce-and !$intermediate.Count){Write-Host 'No intermediate frame observed (motion gated or sample missed); not claiming visual animation proof.'}
}
try{
    if([GridWin18]::GetShellWindow()-eq [IntPtr]::Zero){throw 'Interactive Explorer shell required'}
    $work=[GridWin18]::Work();$dpi=[GridWin18]::Dpi()
    if($work.Width*96.0/$dpi-lt 700-or $work.Height*96.0/$dpi-lt 450){throw 'Insufficient primary work area'}
    $cursor=[GridWin18]::Cursor()
    if(![GridWin18]::Move([GridWin18+Point]::new($work.Right-10,$work.Bottom-10))){throw 'Cannot move test pointer outside exact fixture swept region'}
    New-Item -ItemType Directory -Path $profile|Out-Null;$seeded=$true
    $fixture=[ordered]@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;organizerStartup=$false;startup=$false;hideIcons=$false;reduceMotion=$false;widgets=@(
      [ordered]@{id='grid-only';name='Fixture auto grid only';type='clock';x=333;y=222;width=210;height=118;title=$true;seconds=$true;enabled=$true;autoGrid=$true;gridGap=12;gridMotion=$true;locked=$false;through=$false;opacity=98;refresh=1}
    );docks=@();groups=@();rules=@();custom=@();walls=@{}}
    [IO.File]::WriteAllText($stateFile,(ConvertTo-Json -InputObject $fixture -Depth 30 -Compress),[Text.UTF8Encoding]::new($false))
    [void](Begin-Engine 12)
    Change-Gap 12 60 $false
    End-Engine
    # Toggle reduced motion only in the disposable fixture while the exact
    # engine is stopped, then exercise a second real editor operation.
    $reduced=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json -AsHashtable
    if($reduced.widgets[0].gridGap-ne 60 -or $reduced.widgets[0].x-ne 333 -or $reduced.widgets[0].y-ne 222){throw 'Unexpected persisted geometry before reduced-motion restart'}
    $reduced.reduceMotion=$true
    [IO.File]::WriteAllText($stateFile,(ConvertTo-Json -InputObject $reduced -Depth 30 -Compress),[Text.UTF8Encoding]::new($false))
    [void](Begin-Engine 60)
    Change-Gap 60 26 $true
    End-Engine;[void](Begin-Engine 26);End-Engine
    $saved=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json -AsHashtable
    if($saved.widgets[0].x-ne 333-or $saved.widgets[0].y-ne 222-or $saved.widgets[0].gridGap-ne 26){throw 'Restart changed persisted fixture positions'}
    Write-Host 'PASS exact grid target survives actual engine restart; no temporary path persisted'
    $complete=$true
}finally{
    try{
        if($engine -and !$engine.HasExited){
            foreach($h in @([WidgetWinCheck]::Owned([uint32]$engine.Id,'#32770',$true))){[void][WidgetWinCheck]::PostMessageW($h,0x10,0,0)}
            if(@(Owned '#32768').Count -and [WidgetWinCheck]::Pid([WidgetWinCheck]::GetForegroundWindow())-eq $engine.Id){
                [WidgetWinCheck]::KeyEvent(0x1b,$false);[WidgetWinCheck]::KeyEvent(0x1b,$true)
            }
            End-Engine
        }
        if($complete-and $seeded-and $engine.HasExited-and !(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))){Remove-Item -LiteralPath $profile -Recurse -Force}
        elseif($seeded){Write-Host "Retained disposable profile on failure: $profile"}
    }finally{
        try{Restore-TerminalFixture}finally{
            if($null-ne $cursor){[void][GridWin18]::Move($cursor)}
            [void][GridWin18]::SetThreadDpiAwarenessContext($oldDpi)
        }
    }
}
