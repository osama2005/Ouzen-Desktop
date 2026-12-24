# Requires a disposable hosted Windows desktop and the exact product files.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$FixtureRoot,
      [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedCoreSHA256)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted'){throw 'Requires disposable hosted Windows'}
$App=[IO.Path]::GetFullPath($App);$FixtureRoot=[IO.Path]::GetFullPath($FixtureRoot)
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd('\')+'\'
if(!$FixtureRoot.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or
   (Test-Path -LiteralPath $FixtureRoot) -or $App.StartsWith($FixtureRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Expected a fresh isolated fixture directory'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $profile 'settings.json'
$core=Join-Path $App 'Ouzen.Desktop.Core.exe'
if((Test-Path $profile) -or (Get-Process OuzenDesktop,Ouzen.Desktop.UI,Ouzen.Desktop.Core,pecofence -ErrorAction SilentlyContinue)){
    throw 'Expected no Ouzen profile or process'
}
if(!(Test-Path -LiteralPath $core) -or (Get-FileHash -LiteralPath $core -Algorithm SHA256).Hash -ine $ExpectedCoreSHA256){throw 'Exact published candidate core hash mismatch'}
Add-Type @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class DockMotionQa{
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
 [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool QueryFullProcessImageNameW(IntPtr process,uint flags,StringBuilder path,ref uint size);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 public static string ProcessPath(uint pid){
  IntPtr p=OpenProcess(0x1000u,false,pid);if(p==IntPtr.Zero)return null;
  try{var b=new StringBuilder(32768);uint n=(uint)b.Capacity;return QueryFullProcessImageNameW(p,0,b,ref n)?b.ToString():null;}
  finally{CloseHandle(p);}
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
 public static bool PointOwned(IntPtr h,int x,int y){return GetAncestor(WindowFromPoint(new Point(x,y)),2)==h;}
 public static bool MoveOwned(IntPtr h,int x,int y){return PointOwned(h,x,y)&&SetCursorPos(x,y);}
 public static bool ClickAtOwned(IntPtr h,int x,int y){
  if(!MoveOwned(h,x,y))return false;
  mouse_event(2,0,0,0,UIntPtr.Zero);mouse_event(4,0,0,0,UIntPtr.Zero);return true;
 }
 public static bool AnimationEnabled(){
  bool enabled;if(!ReadAnimation(0x1042,0,out enabled,0))throw new InvalidOperationException("SPI_GETCLIENTAREAANIMATION failed: "+Marshal.GetLastWin32Error());return enabled;
 }
 // SPI_SETCLIENTAREAANIMATION takes a BOOL value in pvParam, not a
 // pointer to the GET buffer. Flags zero: never save to the user profile.
 public static void SetAnimation(bool enabled){
  if(!WriteAnimation(0x1043,0,new IntPtr(enabled?1:0),0))throw new InvalidOperationException("SPI_SETCLIENTAREAANIMATION failed: "+Marshal.GetLastWin32Error());
  if(AnimationEnabled()!=enabled)throw new InvalidOperationException("Client-area animation did not match requested state");
 }
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)] static extern bool ReadAnimation(uint action,uint uiParam,[MarshalAs(UnmanagedType.Bool)] out bool value,uint flags);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)] static extern bool WriteAnimation(uint action,uint uiParam,IntPtr value,uint flags);
 [StructLayout(LayoutKind.Sequential)] struct BitmapInfo{
    public uint Size;public int Width,Height;public ushort Planes,Bits;
    public uint Compression,ImageSize;public int X,Y;public uint Colors,Important;
 }
 [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc,IntPtr bitmap,uint start,uint lines,[Out] byte[] bits,ref BitmapInfo info,uint usage);
 public static int GreenPixels(Rect r){
   if(r.Width<1||r.Height<1||r.Width>512||r.Height>512)throw new InvalidOperationException("Unbounded fixture region");
   IntPtr screen=GetDC(IntPtr.Zero),memory=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero;
   if(screen==IntPtr.Zero)throw new InvalidOperationException("No desktop capture DC");
   try{
    memory=CreateCompatibleDC(screen);bitmap=CreateCompatibleBitmap(screen,r.Width,r.Height);
    if(memory==IntPtr.Zero||bitmap==IntPtr.Zero)throw new InvalidOperationException("No fixture capture buffer");
    old=SelectObject(memory,bitmap);
    if(old==IntPtr.Zero||old==new IntPtr(-1)||!BitBlt(memory,0,0,r.Width,r.Height,screen,r.Left,r.Top,0x40CC0020u))
     throw new InvalidOperationException("Actual composited capture failed");
    SelectObject(memory,old);old=IntPtr.Zero;
    var info=new BitmapInfo{Size=40,Width=r.Width,Height=-r.Height,Planes=1,Bits=32};
    byte[] data=new byte[r.Width*r.Height*4];
    if(GetDIBits(memory,bitmap,0,(uint)r.Height,data,ref info,0)!=r.Height)
     throw new InvalidOperationException("Actual composited bitmap read failed");
    int n=0;for(int i=0;i<data.Length;i+=4)if(data[i+1]>175&&data[i+2]<85&&data[i]<145)n++;
    return n;
   }finally{
    if(old!=IntPtr.Zero&&old!=new IntPtr(-1))SelectObject(memory,old);
    if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);if(memory!=IntPtr.Zero)DeleteDC(memory);ReleaseDC(IntPtr.Zero,screen);
   }
 }
 public static bool ClickOwned(IntPtr h){
  var r=Bounds(h);var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
  if(GetAncestor(WindowFromPoint(p),2)!=h||!SetCursorPos(p.X,p.Y))return false;
  mouse_event(2,0,0,0,UIntPtr.Zero);mouse_event(4,0,0,0,UIntPtr.Zero);return true;
 }
}
'@
$priorDpi=[DockMotionQa]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($priorDpi-eq [IntPtr]::Zero){throw 'Cannot use physical coordinates'}
$cursor=[DockMotionQa+Point]::new(0,0);$null=[DockMotionQa]::GetCursorPos([ref]$cursor)
$engine=$null;$one=$null;$two=$null;$tray=[IntPtr]::Zero;$trayPid=0;$trayInitiallyVisible=$false
$originalAnimation=$null
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=20){
    $end=[DateTime]::UtcNow.AddSeconds($seconds)
    while([DateTime]::UtcNow-lt $end){if(&$test){return};Start-Sleep -Milliseconds 100}
    throw $reason
}
function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable -Depth 30}
function Save-Fixture($data){$data|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $settings -Encoding utf8NoBOM}
function Launch-Core {
    if((Get-FileHash -LiteralPath $core -Algorithm SHA256).Hash -ine $ExpectedCoreSHA256){throw 'Candidate core changed during test'}
    $script:engine=Start-Process $core -ArgumentList '--background' -PassThru
    # Start-Process .Path can be null immediately during process creation.
    # Native image query gives exact identity, never accept a mismatched PID
    # or a process that exited before the engine HWND and lock were observed.
    Wait-For {
        if($engine.HasExited){throw "Candidate core exited before ownership check (PID $($engine.Id), exit $($engine.ExitCode))"}
        $path=[DockMotionQa]::ProcessPath([uint32]$engine.Id)
        if($path -and $path-ine$core){throw "Unexpected candidate image path for PID $($engine.Id)"}
        return ($path -and $path-ieq$core)
    } 'Exact candidate process image remained unavailable' 8
    Wait-For {
        if($engine.HasExited){throw "Candidate core exited before engine window (exit $($engine.ExitCode))"}
        $h=[DockMotionQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
        if(!$h -or [DockMotionQa]::Pid($h)-ne$engine.Id){return $false}
        try{$lock=Get-Content -LiteralPath (Join-Path $profile 'running.lock') -Raw | ConvertFrom-Json;return $lock.pid-eq$engine.Id}catch{return $false}
    } 'No owned candidate engine with exact running lock'
    Wait-For {
        if($engine.HasExited){throw "Candidate core exited before dock appeared (exit $($engine.ExitCode))"}
        @(Dock-Matches).Count -eq 1
    } 'Expected one visible owned dock'
    Write-Host "Verified candidate image, engine lock and native dock: PID $($engine.Id)"
}
function Dock-Matches {
    if(!$engine -or $engine.HasExited){return}
    [DockMotionQa]::Owned([uint32]$engine.Id,'OuzenPanel',$true)|Where-Object {[DockMotionQa]::Topmost($_)}
}
function Dock {
    $all=@(Dock-Matches);if($all.Count-ne 1){throw "Expected one exact owned dock, got $($all.Count)"}
    return $all[0]
}
function Stop-Core {
    if(!$engine){return}
    if($engine.HasExited){throw "Candidate exited before requested normal shutdown (exit $($engine.ExitCode))"}
    $h=[DockMotionQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
    if(!$h -or [DockMotionQa]::Pid($h)-ne $engine.Id -or [DockMotionQa]::ProcessPath([uint32]$engine.Id)-ine$core){throw 'Unsafe engine shutdown target'}
    $null=[DockMotionQa]::PostMessageW($h,16,[IntPtr]::Zero,[IntPtr]::Zero)
    if(!$engine.WaitForExit(15000)){throw 'Candidate clean shutdown failed'}
    if($engine.ExitCode-ne0 -or (Test-Path -LiteralPath (Join-Path $profile 'running.lock'))){throw "Candidate normal exit did not complete cleanly (exit $($engine.ExitCode))"}
    Write-Host "Verified candidate normal exit and lock removal: PID $($engine.Id)"
}
function Px([int]$n,[double]$scale){return [int][Math]::Round($n*$scale)}
function Focus-App($proc){
    $proc.Refresh();$h=$proc.MainWindowHandle
    if(!$h -or [DockMotionQa]::Pid($h)-ne $proc.Id){throw 'No owned fixture window'}
    $null=[DockMotionQa]::ShowWindowAsync($h,5)
    for($i=0;$i-lt 8;$i++){
        $null=[DockMotionQa]::SetForegroundWindow($h);Start-Sleep -Milliseconds 100
        if([DockMotionQa]::GetForegroundWindow()-eq $h){break}
        $null=[DockMotionQa]::ClickOwned($h);Start-Sleep -Milliseconds 150
    }
    if([DockMotionQa]::GetForegroundWindow()-ne $h){throw 'Hosted desktop cannot establish actual foreground'}
    $r=[DockMotionQa]::Bounds($h);$null=[DockMotionQa]::SetCursorPos($r.Left+[int]($r.Width/2),$r.Top+[int]($r.Height/2))
}
function AccentAt([int]$x,[int]$y){
    $p=[DockMotionQa]::Pixel($x,$y)
    return $p[0]-gt 155 -and $p[2]-gt 155 -and $p[1]-lt 115
}
function Same-Tray {
    return $tray-ne 0 -and [DockMotionQa]::FindWindowW('Shell_TrayWnd',$null)-eq $tray -and [DockMotionQa]::Pid($tray)-eq $trayPid
}
try {
    New-Item -ItemType Directory -Path $FixtureRoot,$profile|Out-Null
    $tray=[DockMotionQa]::FindWindowW('Shell_TrayWnd',$null)
    if(!$tray){throw 'Hosted Explorer taskbar unavailable'}
    $trayPid=[DockMotionQa]::Pid($tray);$trayInitiallyVisible=[DockMotionQa]::IsWindowVisible($tray)
    if(!$trayPid -or !$trayInitiallyVisible){throw 'Expected a visible native taskbar at fixture entry'}
    if((Get-Process -Id $trayPid).ProcessName -ine 'explorer'){throw 'Unexpected native taskbar owner'}
    # The disposable runner may disable UI animations for performance.
    # Positive compositor assertions require real OS motion; never bypass the
    # product's accessibility policy. Restore exact original state below.
    $originalAnimation=[DockMotionQa]::AnimationEnabled()
    if(!$originalAnimation){[DockMotionQa]::SetAnimation($true)}
    if(![DockMotionQa]::AnimationEnabled()){throw 'Hosted OS did not enable client-area animation; positive hover motion cannot be claimed'}
    Write-Host "Recorded disposable host animation state: $originalAnimation; enabled for positive motion fixture"
    $source=Join-Path $FixtureRoot 'App.cs'
    @'
using System;
using System.Drawing;
using System.Windows.Forms;
public sealed class DockFixture:Form{
 public DockFixture(){Text="QA dock foreground";BackColor=Color.Black;StartPosition=FormStartPosition.Manual;
 Bounds=new Rectangle(AppDomain.CurrentDomain.FriendlyName.StartsWith("FixtureB")?340:55,80,250,180);ShowInTaskbar=true;}
 [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new DockFixture());}
}
'@|Set-Content -LiteralPath $source -Encoding UTF8
    # A distinctive real shell icon makes magnification measurable rather
    # than mistaking a hover background colour for an enlarged icon.
    $icon=Join-Path $FixtureRoot 'green.ico'
    $stream=[IO.File]::Open($icon,[IO.FileMode]::CreateNew);$writer=[IO.BinaryWriter]::new($stream)
    try{
        # ICONDIR + ICONDIRENTRY + 32-bit BITMAPINFOHEADER and opaque green DIB.
        $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]1)
        $writer.Write([byte]32);$writer.Write([byte]32);$writer.Write([byte]0);$writer.Write([byte]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32](40+4096+128));$writer.Write([uint32]22)
        $writer.Write([uint32]40);$writer.Write([int32]32);$writer.Write([int32]64)
        $writer.Write([uint16]1);$writer.Write([uint16]32)
        $writer.Write([uint32]0);$writer.Write([uint32]4096)
        foreach($i in 1..4){$writer.Write([uint32]0)}
        for($i=0;$i-lt 1024;$i++){$writer.Write([byte[]]@(46,245,12,255))}
        $writer.Write([byte[]]::new(128))
    }finally{$writer.Dispose();$stream.Dispose()}
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $a=Join-Path $FixtureRoot 'FixtureA.exe';$b=Join-Path $FixtureRoot 'FixtureB.exe'
    & $csc '/nologo' '/target:winexe' '/reference:System.Windows.Forms.dll' '/reference:System.Drawing.dll' "/win32icon:$icon" "/out:$a" $source
    if($LASTEXITCODE-ne 0 -or !(Test-Path $a)){throw 'Fixture compilation failed'}
    Copy-Item -LiteralPath $a -Destination $b
    $one=Start-Process $a -PassThru;$two=Start-Process $b -PassThru
    Wait-For {$one.Refresh();$two.Refresh();$one.MainWindowHandle-ne 0 -and $two.MainWindowHandle-ne 0} 'Missing foreground app windows'
    $data=@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;
        confirmExit=$false;accent='#FF00FF';quality='high';limit=60;reduce=$false;hideDock=$false;walls=@{};rules=@();groups=@();widgets=@();
        docks=@(@{id='dock-fixture';type='dock';desktopOnly=$false;name='Dock fixture';enabled=$true;side='bottom';edge=16;icon=44;spacing=20;radius=0;
        opacity=100;style='solid';bg='#20242E';fg='#FFFFFF';accent='#FF00FF';indicator=$true;running=$false;autohide=$false;
        zoom=$true;labels=$false;items=@($a,$b)})}
    Save-Fixture $data;Launch-Core
    if(!(Same-Tray) -or ![DockMotionQa]::IsWindowVisible($tray)){throw 'Default floating dock modified native taskbar'}
    $h=Dock;$r=[DockMotionQa]::Bounds($h);$scale=[DockMotionQa]::GetDpiForWindow($h)/96.0
    $unit=(Px 44 $scale)+(Px 20 $scale)
    $startA=$r.Left+(Px 8 $scale);$startB=$startA+$unit
    $cxA=$startA+[int]($unit/2);$cxB=$startB+[int]($unit/2)
    $cy=$r.Top+[int]($r.Height/2);$iy=$r.Bottom-5
    if(!$scale -or ![DockMotionQa]::PointOwned($h,$cxA,$cy) -or ![DockMotionQa]::PointOwned($h,$cxB,$cy)){throw 'Actual visible owned dock coordinates unavailable'}
    if([Math]::Abs($r.Width-(2*$unit+(Px 16 $scale)))-gt 3){throw 'Unexpected actual slot geometry'}
    # Test selection from a real foreground change, not a fake running flag.
    Focus-App $one
    $ax=$cxA+(Px 7 $scale);$bx=$cxB+(Px 7 $scale)
    Wait-For {(AccentAt $ax $iy) -and !(AccentAt $bx $iy)} 'Foreground A active indicator missing'
    Focus-App $two
    Wait-For {(AccentAt $bx $iy) -and !(AccentAt $ax $iy)} 'Foreground B active indicator did not switch'
    if((Dock)-ne $h){throw 'Selection recreated the dock HWND'}
    Write-Host 'PASS real foreground app selection crossed between owned slots'
    $slot=[Activator]::CreateInstance([DockMotionQa+Rect]);$slot.Left=$startA;$slot.Right=$startA+$unit;$slot.Top=$r.Top+2;$slot.Bottom=$r.Bottom-(Px 9 $scale)
    $before=[DockMotionQa]::GreenPixels($slot)
    if($before-lt 100){throw "Distinct actual shell icon not captured ($before)"}
    if(![DockMotionQa]::MoveOwned($h,$cxA,$cy)){throw 'Cannot point at owned dock icon'}
    $samples=[Collections.Generic.List[int]]::new()
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while($timer.ElapsedMilliseconds-lt 350){
        $samples.Add([DockMotionQa]::GreenPixels($slot))
        Start-Sleep -Milliseconds 8
    }
    Wait-For {[DockMotionQa]::GreenPixels($slot)-ge $before*1.14} 'Actual icon did not grow on pointer hover'
    $larger=[DockMotionQa]::GreenPixels($slot)
    $inBetween=@($samples|Where-Object {$_-gt $before*1.03 -and $_-lt $larger*.97})
    if(!$inBetween.Count){throw "No visible intermediate hover frame (baseline $before, final $larger, sampled $($samples -join ','))"}
    if((Dock)-ne $h){throw 'Hover recreated dock HWND'}
    Focus-App $two
    Wait-For {[Math]::Abs([DockMotionQa]::GreenPixels($slot)-$before)-le [Math]::Max(25,$before*.05)} 'Icon did not return to the original size'
    Write-Host "PASS actual composited icon grew via $($inBetween.Count) sampled intermediate frames and returned ($before green pixels -> $larger -> $([DockMotionQa]::GreenPixels($slot)))"
    Stop-Core
    # Replacing the native bar is explicitly requested only in this
    # disposable fixture. Restore button is clicked against actual HWND.
    $data.docks[0].side='left';$data.docks[0].replaceBar=$true
    Save-Fixture $data;Launch-Core
    Wait-For {(Same-Tray) -and ![DockMotionQa]::IsWindowVisible($tray)} 'Explicit replacement unavailable on this hosted desktop'
    $h=Dock;$r=[DockMotionQa]::Bounds($h);$scale=[DockMotionQa]::GetDpiForWindow($h)/96.0
    $rx=$r.Right-(Px 56 $scale);$ry=$r.Top+[int]($r.Height/2)
    if(![DockMotionQa]::ClickAtOwned($h,$rx,$ry)){throw 'Restore button is not actually clickable on owned dock'}
    Wait-For {(Same-Tray) -and [DockMotionQa]::IsWindowVisible($tray) -and !(State).docks[0].replaceBar} 'Restore did not reveal original Explorer bar and turn off replacement'
    Wait-For {$d=@(Dock-Matches);$d.Count-eq 1 -and ([DockMotionQa]::Bounds($d[0])).Height-gt ([DockMotionQa]::Bounds($d[0])).Width} 'Original vertical floating geometry not restored'
    Stop-Core
    $data.docks[0].replaceBar=$true;Save-Fixture $data;Launch-Core
    Wait-For {(Same-Tray) -and ![DockMotionQa]::IsWindowVisible($tray)} 'Second explicit replacement unavailable'
    Stop-Core
    Wait-For {(Same-Tray) -and [DockMotionQa]::IsWindowVisible($tray)} 'Normal full exit did not restore original Explorer'
    Write-Host 'PASS actual Restore button, preserved floating geometry and normal full-exit taskbar restoration'
    # Deliberately simulate unavailability by temporarily hiding only the
    # already-identified native bar. Restore it ourselves even on failure.
    if(!(Same-Tray)){throw 'Explorer identity changed'}
    Focus-App $two
    $null=[DockMotionQa]::ShowWindowAsync($tray,0)
    Wait-For {(Same-Tray) -and ![DockMotionQa]::IsWindowVisible($tray)} 'Hosted shell refused temporary hide; cannot exercise refusal'
    $data.docks[0].replaceBar=$true;Save-Fixture $data;Launch-Core
    Wait-For {!(State).docks[0].replaceBar} 'Replacement refusal left persisted flag active'
    $h=Dock;$r=[DockMotionQa]::Bounds($h)
    if($r.Height-le $r.Width){throw 'Refusal did not keep original vertical floating geometry'}
    if(!(Same-Tray) -or [DockMotionQa]::IsWindowVisible($tray)){throw 'Refusal modified a shell window it did not own'}
    $null=[DockMotionQa]::ShowWindowAsync($tray,4)
    Wait-For {(Same-Tray) -and [DockMotionQa]::IsWindowVisible($tray)} 'Fixture could not reveal Explorer after refusal'
    Start-Sleep -Seconds 2
    if(!(Same-Tray) -or ![DockMotionQa]::IsWindowVisible($tray)){throw 'Refused setting silently hid restored taskbar'}
    Stop-Core
    Write-Host 'PASS real refusal leaves Explorer alone, turns replacement off, retains original floating geometry and does not re-hide'
}finally{
  try{
    if($engine -and !$engine.HasExited){
        try{Stop-Core}catch{
            if([DockMotionQa]::ProcessPath([uint32]$engine.Id)-ieq$core){Stop-Process -Id $engine.Id -Force -ErrorAction SilentlyContinue}
            Write-Warning $_
        }
    }
    if($trayInitiallyVisible -and (Same-Tray)){$null=[DockMotionQa]::ShowWindowAsync($tray,4)}
    foreach($p in @($one,$two)){
        if($p -and !$p.HasExited){$null=$p.CloseMainWindow();if(!$p.WaitForExit(3000)){Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue}}
    }
    $null=[DockMotionQa]::SetCursorPos($cursor.X,$cursor.Y)
    $null=[DockMotionQa]::SetThreadDpiAwarenessContext($priorDpi)
    # Preserve fixture logs for the parent workflow's evidence collection.
  }finally{
    if($null-ne $originalAnimation){
      if([DockMotionQa]::AnimationEnabled()-ne $originalAnimation){[DockMotionQa]::SetAnimation($originalAnimation)}
      if([DockMotionQa]::AnimationEnabled()-ne $originalAnimation){throw 'Failed to restore original client-area animation setting'}
      Write-Host "PASS restored original disposable host animation state: $originalAnimation"
    }
  }
}
