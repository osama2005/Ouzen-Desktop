# External runtime geometry smoke. Never execute on an owner's PC.
# New isolated profile, exact candidate core IPC and exact owned visible panel,
# no mouse clicks, shell replacement, organizer, or foreign processes.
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
    [DllImport("kernel32")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle handle,out uint pid);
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
    static void ReadExact(Stream p,byte[] b,CancellationToken token){
        int offset=0;while(offset<b.Length){int n=p.ReadAsync(b,offset,b.Length-offset,token).GetAwaiter().GetResult();if(n<1)throw new IOException("IPC EOF");offset+=n;}
    }
    public static string Ask(string pipeName,uint pid,string json){
        using(var pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut,PipeOptions.Asynchronous,System.Security.Principal.TokenImpersonationLevel.Identification))
        using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(15))){
            pipe.Connect(3000);uint actual;if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out actual)||actual!=pid)throw new UnauthorizedAccessException("Unexpected engine PID");
            var data=Encoding.UTF8.GetBytes(json);if(data.Length>4194304)throw new IOException("IPC request exceeds 4 MiB");var header=BitConverter.GetBytes(data.Length);
            pipe.WriteAsync(header,0,4,cancel.Token).GetAwaiter().GetResult();pipe.WriteAsync(data,0,data.Length,cancel.Token).GetAwaiter().GetResult();
            ReadExact(pipe,header,cancel.Token);int n=BitConverter.ToInt32(header,0);if(n<1||n>8388608)throw new IOException("IPC frame size");
            data=new byte[n];ReadExact(pipe,data,cancel.Token);pipe.WriteAsync(new byte[]{1},0,1,cancel.Token).GetAwaiter().GetResult();return Encoding.UTF8.GetString(data);
        }
    }
}
'@
$oldDpi=[GridWin18]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($oldDpi-eq [IntPtr]::Zero){throw 'Cannot establish physical per-monitor DPI context'}
$engine=$null;$seeded=$false;$complete=$false;$cursor=$null
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$pipe="Ouzen.Desktop.1.$sid.$((Get-Process -Id $PID).SessionId)"
function Wait-Exact([scriptblock]$Check,[string]$Reason,[int]$Seconds=12){
    $until=[DateTime]::UtcNow.AddSeconds($Seconds)
    while([DateTime]::UtcNow-lt $until){$v=& $Check;if($v){return $v};Start-Sleep -Milliseconds 70}
    throw $Reason
}
function Ask($Message){
    $engine.Refresh()
    if($engine.HasExited -or [IO.Path]::GetFullPath($engine.Path)-ine $corePath){throw 'Unexpected engine process'}
    $r=[GridWin18]::Ask($pipe,[uint32]$engine.Id,(ConvertTo-Json -InputObject $Message -Depth 50 -Compress))|ConvertFrom-Json -AsHashtable
    if($r.error){throw $r.error};return $r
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
    $data=Ask @{cmd='get'}
    $widget=$data.state.widgets[0]
    if($data.state.widgets.Count-ne 1-or $widget.id-cne 'grid-only'-or $widget.x-ne 333-or $widget.y-ne 222-or $widget.gridGap-ne $Old){throw 'Unexpected fixture model before grid edit'}
    $data.state.widgets[0].gridGap=$New
    $data.state.reduceMotion=$Reduce
    $sampling=[GridWin18]::Sample([uint32]$engine.Id)
    [void](Ask @{cmd='save';revision=$data.revision;state=$data.state})
    $rows=@($sampling.GetAwaiter().GetResult())
    $final=Wait-Exact {At-Gap $New} "Grid failed to settle at exact final gap $New"
    if($final.Width-ne $before.Width-or $final.Height-ne $before.Height){throw 'Grid slide unexpectedly resized the widget'}
    $read=Ask @{cmd='get'}
    if($read.state.widgets.Count-ne 1-or $read.state.widgets[0].id-cne 'grid-only'-or !$read.state.widgets[0].autoGrid-or
       $read.state.widgets[0].gridGap-ne $New-or $read.state.widgets[0].x-ne 333-or $read.state.widgets[0].y-ne 222-or
       $read.state.reduceMotion-ne $Reduce){throw 'Visual grid movement mutated unrelated persisted placement'}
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
    Change-Gap 60 26 $true
    End-Engine;[void](Begin-Engine 26);End-Engine
    $saved=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json -AsHashtable
    if($saved.widgets[0].x-ne 333-or $saved.widgets[0].y-ne 222-or $saved.widgets[0].gridGap-ne 26){throw 'Restart changed persisted fixture positions'}
    Write-Host 'PASS exact grid target survives actual engine restart; no temporary path persisted'
    $complete=$true
}finally{
    try{
        if($engine -and !$engine.HasExited){End-Engine}
        if($complete-and $seeded-and $engine.HasExited-and !(Test-Path -LiteralPath (Join-Path $profile 'running.lock'))){Remove-Item -LiteralPath $profile -Recurse -Force}
        elseif($seeded){Write-Host "Retained disposable profile on failure: $profile"}
    }finally{
        if($null-ne $cursor){[void][GridWin18]::Move($cursor)}
        [void][GridWin18]::SetThreadDpiAwarenessContext($oldDpi)
    }
}
