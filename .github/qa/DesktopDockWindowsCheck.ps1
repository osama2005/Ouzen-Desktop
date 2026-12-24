# Actual default desktop-only dock, direct native context/settings and Explorer drag/drop.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$FixtureRoot,
  [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedCoreSHA256)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Disposable hosted desktop only'}
if([Threading.Thread]::CurrentThread.GetApartmentState()-ne 'STA'){throw 'Run with pwsh -STA'}
$App=[IO.Path]::GetFullPath($App);$FixtureRoot=[IO.Path]::GetFullPath($FixtureRoot)
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([char]92,[char]47)+'\'
if(!$FixtureRoot.StartsWith($root,[StringComparison]::OrdinalIgnoreCase)-or(Test-Path $FixtureRoot)-or $App.StartsWith($FixtureRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unused fixture directory required'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $profile 'settings.json'
$corePath=Join-Path $App 'Ouzen.Desktop.Core.exe'
if((Test-Path $profile) -or (Get-Process OuzenDesktop,Ouzen.Desktop.UI,Ouzen.Desktop.Core,pecofence -ErrorAction SilentlyContinue)){throw 'Unused profile required'}
if(!(Test-Path $corePath)-or (Get-FileHash $corePath -Algorithm SHA256).Hash-ine$ExpectedCoreSHA256){throw 'Exact candidate hash mismatch'}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class DesktopDockQa{
 [StructLayout(LayoutKind.Sequential)] public struct Point{public int X,Y; public Point(int x,int y){X=x;Y=y;}}
 [StructLayout(LayoutKind.Sequential)] public struct Rect{public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}} public int Height{get{return Bottom-Top;}}}
 [StructLayout(LayoutKind.Sequential)] struct MonitorInfo{public uint Size;public Rect Display,Work;public uint Flags;}
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr p);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
 [StructLayout(LayoutKind.Sequential)] struct GuiInfo {public uint Size,Flags;public IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;public Rect CaretRect;}
 [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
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
 [StructLayout(LayoutKind.Sequential)] struct Mouse {public int X,Y;public uint Data,Flags,Time;public IntPtr Extra;}
 [StructLayout(LayoutKind.Sequential)] struct Key {public ushort Vk,Scan;public uint Flags,Time;public IntPtr Extra;}
 [StructLayout(LayoutKind.Explicit)] struct InputData {[FieldOffset(0)] public Mouse Mouse;[FieldOffset(0)] public Key Key;}
 [StructLayout(LayoutKind.Sequential)] struct Input {public uint Type;public InputData Data;}
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] items,int size);
 public static void MouseEvent(uint flags){var i=new Input();i.Data.Mouse.Flags=flags;if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(Input)))!=1)throw new InvalidOperationException("Native mouse input unavailable: "+Marshal.GetLastWin32Error());}
 public static void Click(uint down,uint up){MouseEvent(down);try{System.Threading.Thread.Sleep(100);}finally{MouseEvent(up);}}
 public static bool OwnedControl(IntPtr dialog,IntPtr child){return IsWindow(dialog)&&IsWindow(child)&&IsChild(dialog,child)&&Pid(dialog)==Pid(child)&&IsWindowVisible(child)&&IsWindowEnabled(child);}
 public static bool Editable(IntPtr dialog,IntPtr child){return OwnedControl(dialog,child)&&String.Equals(Class(child),"Edit",StringComparison.OrdinalIgnoreCase)&&(GetWindowLong(child,-16)&0x800)==0;}
 public static bool EditFocused(IntPtr dialog,IntPtr child){
  uint pid,thread=GetWindowThreadProcessId(child,out pid);var gui=new GuiInfo();gui.Size=(uint)Marshal.SizeOf(typeof(GuiInfo));
  return Editable(dialog,child)&&Root(GetForegroundWindow())==dialog&&GetGUIThreadInfo(thread,ref gui)&&gui.Focus==child;
 }
 static void Keyboard(ushort vk,bool up){var i=new Input();i.Type=1;i.Data.Key.Vk=vk;i.Data.Key.Flags=up?2u:0u;if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(Input)))!=1)throw new InvalidOperationException("Native keyboard input unavailable: "+Marshal.GetLastWin32Error());}
 public static void EnterDigits(IntPtr dialog,IntPtr child,string value){
  if(String.IsNullOrEmpty(value)||value.Length>4||!EditFocused(dialog,child))throw new InvalidOperationException("Exact native edit does not own keyboard focus");
  foreach(char c in value)if(c<'0'||c>'9')throw new InvalidOperationException("Non-digit fixture input");
  Keyboard(0x11,false);try{Keyboard(0x41,false);try{System.Threading.Thread.Sleep(30);}finally{Keyboard(0x41,true);}}finally{Keyboard(0x11,true);}
  foreach(char c in value){
   if(!EditFocused(dialog,child))throw new InvalidOperationException("Exact native edit lost keyboard focus");
   Keyboard((ushort)c,false);try{System.Threading.Thread.Sleep(35);}finally{Keyboard((ushort)c,true);}
  }
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr MessageText(IntPtr h,uint m,IntPtr w,StringBuilder b,uint flags,uint timeout,out IntPtr result);
 public static string EditText(IntPtr dialog,IntPtr child){
  if(!Editable(dialog,child))throw new InvalidOperationException("Exact native edit unavailable for readback");
  var b=new StringBuilder(32);IntPtr ignored;if(MessageText(child,0x000d,(IntPtr)b.Capacity,b,2,1500,out ignored)==IntPtr.Zero)throw new InvalidOperationException("Actual native Edit readback timed out");return b.ToString();
 }
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr h,ref MonitorInfo i);
 [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
 [DllImport("user32.dll")] public static extern uint GetDoubleClickTime();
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
 // GDI+ CopyFromScreen rejects the combined CAPTUREBLT raster op.
 // Capture the actual composited owned rect via native BitBlt instead.
 public static void CaptureToHdc(IntPtr dest,int x,int y,int width,int height){
  if(dest==IntPtr.Zero||width<1||height<1||width>8192||height>8192)throw new InvalidOperationException("Unsafe screenshot bounds");
  IntPtr screen=GetDC(IntPtr.Zero);if(screen==IntPtr.Zero)throw new InvalidOperationException("No desktop capture DC");
  try{if(!BitBlt(dest,0,0,width,height,screen,x,y,0x40CC0020u))throw new InvalidOperationException("Actual composited screen capture failed");}
  finally{ReleaseDC(IntPtr.Zero,screen);}
 }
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
 public static bool MoveOwned(IntPtr h,int x,int y){
  if(!PointOwned(h,x,y)||!SetCursorPos(x,y))return false;
  System.Threading.Thread.Sleep(75);Point p;
  return GetCursorPos(out p)&&p.X==x&&p.Y==y&&PointOwned(h,x,y);
 }
 public static bool ClickAtOwned(IntPtr h,int x,int y){
  if(!MoveOwned(h,x,y))return false;
  Click(2,4);return true;
 }
 public static bool AnimationEnabled(){bool enabled=false;return SystemParametersInfo(0x1042,0,out enabled,0)&&enabled;}
 [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint uiParam,[MarshalAs(UnmanagedType.Bool)] out bool value,uint flags);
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
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] public static extern void SHChangeNotify(uint e,uint flags,string file,IntPtr unused);
 public static string Text(IntPtr h){var b=new StringBuilder(256);GetWindowTextW(h,b,256);return b.ToString();}
 public static IntPtr Root(IntPtr h){return GetAncestor(h,2);}
 public static IntPtr At(int x,int y){return WindowFromPoint(new Point(x,y));}
 public static IntPtr DesktopHost(){
   var pid=Pid(GetShellWindow());IntPtr result=IntPtr.Zero;
   EnumWindows((h,l)=>{var c=Class(h);if(pid!=0&&Pid(h)==pid&&(c=="WorkerW"||c=="Progman")&&
       FindWindowExW(h,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero&&IsWindowVisible(h)){result=h;return false;}return true;},IntPtr.Zero);
   return result;
 }
 public static IntPtr DesktopList(IntPtr desktop){
  var owner=Pid(GetShellWindow());
  if(owner==0||desktop!=DesktopHost()||Pid(desktop)!=owner)return IntPtr.Zero;
  var view=FindWindowExW(desktop,IntPtr.Zero,"SHELLDLL_DefView",null);
  var list=view==IntPtr.Zero?IntPtr.Zero:FindWindowExW(view,IntPtr.Zero,"SysListView32",null);
  return list!=IntPtr.Zero&&Pid(view)==owner&&Pid(list)==owner?list:IntPtr.Zero;
 }
 public static int DesktopListCount(IntPtr list){
  IntPtr n;if(list==IntPtr.Zero||Class(list)!="SysListView32"||SendMessageTimeoutW(list,0x1004,IntPtr.Zero,IntPtr.Zero,2,1500,out n)==IntPtr.Zero)return -1;
  return n.ToInt32();
 }
 [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint objectId,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out object accessible);
 public static object ListAccessibility(IntPtr list){
  if(list==IntPtr.Zero||Class(list)!="SysListView32"||!IsWindowVisible(list))return null;
  Guid iid=new Guid("618736e0-3c3d-11cf-810c-00aa00389b71");object accessible;
  return AccessibleObjectFromWindow(list,0xFFFFFFFCu,ref iid,out accessible)>=0?accessible:null;
 }
 public static bool DesktopForeground(){
   var d=DesktopHost();var fg=Root(GetForegroundWindow());
   return d!=IntPtr.Zero&&(fg==d||fg==GetShellWindow());
 }
 [StructLayout(LayoutKind.Sequential)] struct MenuBarInfo{public uint Size;public Rect Bounds;public IntPtr Menu,SubmenuWindow;public uint Flags;}
 [DllImport("user32.dll")] static extern bool GetMenuBarInfo(IntPtr hwnd,int objectId,int itemId,ref MenuBarInfo info);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
 [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr m,uint i,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetMenuStringW(IntPtr m,uint i,StringBuilder text,int capacity,uint flags);
 [DllImport("user32.dll")] static extern bool GetMenuItemRect(IntPtr h,IntPtr menu,uint i,out Rect r);
 // Read only actual popup entries, using documented OBJID_CLIENT first;
 // the already-proven native-widget fixture reads MN_GETHMENU as fallback.
 public static Rect MenuItem(IntPtr popup,string label){
  var info=new MenuBarInfo();info.Size=(uint)Marshal.SizeOf(typeof(MenuBarInfo));
  IntPtr menu=IntPtr.Zero;
  if(GetMenuBarInfo(popup,-4,0,ref info))menu=info.Menu;
  if(menu==IntPtr.Zero&&(SendMessageTimeoutW(popup,0x01e1,IntPtr.Zero,IntPtr.Zero,2,1500,out menu)==IntPtr.Zero||menu==IntPtr.Zero))
    throw new InvalidOperationException("Native popup HMENU unavailable");
  int count=GetMenuItemCount(menu);if(count<1||count>64)throw new InvalidOperationException("Native popup item count unavailable/unsafe");
  int hit=-1;var observed=new List<string>();
  for(int i=0;i<count;i++){
    var b=new StringBuilder(256);GetMenuStringW(menu,(uint)i,b,b.Capacity,0x400);string name=b.ToString();observed.Add(name);
    if(name==label){if(hit!=-1)throw new InvalidOperationException("Ambiguous exact native popup label");hit=i;}
  }
  if(hit<0)throw new InvalidOperationException("Missing actual popup label "+label+"; observed: "+String.Join(" | ",observed));
  uint state=GetMenuState(menu,(uint)hit,0x400);Rect r;
  if(state==UInt32.MaxValue||(state&3u)!=0||!GetMenuItemRect(IntPtr.Zero,menu,(uint)hit,out r)||r.Width<1||r.Height<1)
     throw new InvalidOperationException("Actual native popup item unavailable or disabled: "+label);
  return r;
 }
 public static bool RightAt(IntPtr h,int x,int y){
   if(!MoveOwned(h,x,y))return false;Click(8,16);return true;
 }
 public static uint ExactRunningTarget(string file){
  foreach(var p in System.Diagnostics.Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(file))){
   using(p){if(String.Equals(ProcessPath((uint)p.Id),file,StringComparison.OrdinalIgnoreCase))return (uint)p.Id;}
  }return 0;
 }
 public static string DragEvidence(IntPtr desktop,IntPtr dock,int dx,int dy){
  var fg=Root(GetForegroundWindow());uint pid,tid=GetWindowThreadProcessId(desktop,out pid);
  var g=new GuiInfo();g.Size=(uint)Marshal.SizeOf(typeof(GuiInfo));GetGUIThreadInfo(tid,ref g);
  var active=new GuiInfo();active.Size=(uint)Marshal.SizeOf(typeof(GuiInfo));GetGUIThreadInfo(0,ref active);
  return "foreground="+Class(fg)+" pid="+Pid(fg)+" image="+ProcessPath(Pid(fg))+
    " shellCapture="+Class(g.Capture)+" pid="+Pid(g.Capture)+" activeCapture="+Class(active.Capture)+" pid="+Pid(active.Capture)+
    " visible="+IsWindowVisible(dock)+" hit="+Class(Root(At(dx,dy)))+" hitPid="+Pid(Root(At(dx,dy)));
 }
 public static bool DragFromDesktop(IntPtr desktop,int sx,int sy,IntPtr dock,int dx,int dy,string targetExe){
   if(!DesktopForeground()||!PointOwned(desktop,sx,sy)||!PointOwned(dock,dx,dy)||!MoveOwned(desktop,sx,sy))return false;
   uint running=ExactRunningTarget(targetExe);if(running!=0)throw new InvalidOperationException("Fixture shortcut target unexpectedly RUNNING before drag PID="+running);
   MouseEvent(2);
   try{
    System.Threading.Thread.Sleep(150);
    for(int i=1;i<=32;i++){
     if(!SetCursorPos(sx+(dx-sx)*i/32,sy+(dy-sy)*i/32))return false;
     System.Threading.Thread.Sleep(30);
     if(i%4==0){running=ExactRunningTarget(targetExe);if(running!=0)throw new InvalidOperationException("Fixture shortcut target LAUNCHED rather than dragged PID="+running+"; "+DragEvidence(desktop,dock,dx,dy));}
    }
    System.Threading.Thread.Sleep(350);
    running=ExactRunningTarget(targetExe);if(running!=0)throw new InvalidOperationException("Fixture shortcut target LAUNCHED during held drag PID="+running+"; "+DragEvidence(desktop,dock,dx,dy));
    Point end;
    if(!GetCursorPos(out end)||end.X!=dx||end.Y!=dy||!IsWindowVisible(dock)||!PointOwned(dock,dx,dy))
       throw new InvalidOperationException("Actual dock lost ownership/visibility while desktop pointer drag held; "+DragEvidence(desktop,dock,dx,dy));
    return true;
   }finally{MouseEvent(4);}
 }
 public static bool ClickOwned(IntPtr h){
  var r=Bounds(h);var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
  if(GetAncestor(WindowFromPoint(p),2)!=h||!SetCursorPos(p.X,p.Y))return false;
  Click(2,4);return true;
 }
}
'@
$dpiPrior=[DesktopDockQa]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($dpiPrior-eq [IntPtr]::Zero){throw 'Physical coordinates unavailable'}
$cursor=[DesktopDockQa+Point]::new(0,0);$null=[DesktopDockQa]::GetCursorPos([ref]$cursor)
$engine=$null;$normal=$null;$folderWindow=[IntPtr]::Zero;$folderPid=0;$link=$null;$createdDesktopLink=$false;$linkHash=$null
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=25){
 $end=[DateTime]::UtcNow.AddSeconds($seconds)
 while([DateTime]::UtcNow-lt$end){if(&$test){return};Start-Sleep -Milliseconds 120};throw $reason
}
function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable -Depth 32}
function Visible-Dock {
 if(!$engine-or$engine.HasExited){return}
 [DesktopDockQa]::Owned([uint32]$engine.Id,'OuzenPanel',$true)
}
function Dock { $p=@(Visible-Dock);if($p.Count-ne 1){throw "Expected sole exact core dock, got $($p.Count)"};return $p[0] }
$script:usedShellMinimize=$false
function Describe-Foreground {
 $fg=[DesktopDockQa]::Root([DesktopDockQa]::GetForegroundWindow())
 return ('HWND={0}; class={1}; pid={2}; host={3}; shell={4}' -f $fg,[DesktopDockQa]::Class($fg),[DesktopDockQa]::Pid($fg),[DesktopDockQa]::DesktopHost(),[DesktopDockQa]::GetShellWindow())
}
function Desktop([string]$phase='desktop') {
 $d=[DesktopDockQa]::DesktopHost()
 if(!$d-or [DesktopDockQa]::Pid($d)-ne[DesktopDockQa]::Pid([DesktopDockQa]::GetShellWindow())){throw "Actual Explorer desktop host unavailable at $phase"}
 # Never synthesize a foreground state or accept a normal Explorer folder.
 # First try real activation/click on the verified owner. If other runner
 # windows cover the desktop, use Explorer's native MinimizeAll operation,
 # only within the guarded disposable hosted session, then retry real clicks.
 for($attempt=0;$attempt-lt2;$attempt++){
   if([DesktopDockQa]::DesktopForeground()){break}
   $null=[DesktopDockQa]::SetForegroundWindow($d)
   Start-Sleep -Milliseconds 250
   if([DesktopDockQa]::DesktopForeground()){break}
   $r=[DesktopDockQa]::Work()
   foreach($fx in @(.35,.65,.50,.25,.75,.88,.12)){foreach($fy in @(.35,.55,.25,.75,.12)){
      $x=$r.Left+[int]($r.Width*$fx);$y=$r.Top+[int]($r.Height*$fy)
      if([DesktopDockQa]::PointOwned($d,$x,$y)){
        $null=[DesktopDockQa]::ClickAtOwned($d,$x,$y);Start-Sleep -Milliseconds 220
        if([DesktopDockQa]::DesktopForeground()){break}
      }
   };if([DesktopDockQa]::DesktopForeground()){break}}
   if([DesktopDockQa]::DesktopForeground()){break}
   if($attempt-eq0){
      Write-Host ("Establish desktop at $phase; covered or activation refused: "+(Describe-Foreground))
      $shellApp=New-Object -ComObject Shell.Application
      try{$shellApp.MinimizeAll();$script:usedShellMinimize=$true}finally{[void][Runtime.InteropServices.Marshal]::ReleaseComObject($shellApp)}
      Start-Sleep -Milliseconds 650
      # Shell may reparent the desktop view; re-read exact real HWND.
      $d=[DesktopDockQa]::DesktopHost()
      if(!$d-or [DesktopDockQa]::Pid($d)-ne[DesktopDockQa]::Pid([DesktopDockQa]::GetShellWindow())){throw "Actual Explorer desktop host unavailable after MinimizeAll at $phase"}
   }
 }
 if(![DesktopDockQa]::DesktopForeground()){throw ("Cannot establish real Explorer desktop foreground at $phase; "+(Describe-Foreground))}
 Write-Host ("Verified Explorer desktop foreground at $phase; "+(Describe-Foreground))
 return $d
}
function RectPoint([IntPtr]$h,[double]$x,[double]$y){
 $r=[DesktopDockQa]::Bounds($h)
 return [DesktopDockQa+Point]::new(($r.Left+[int]($r.Width*$x)),($r.Top+[int]($r.Height*$y)))
}
function Menu([IntPtr]$dock,[double]$x,[double]$y,[string]$name){
 if([DesktopDockQa]::Pid($dock)-ne$engine.Id -or [DesktopDockQa]::Class($dock)-cne 'OuzenPanel' -or ![DesktopDockQa]::IsWindowVisible($dock)){throw 'Invalid native dock context target'}
 $p=RectPoint $dock $x $y
 if(![DesktopDockQa]::RightAt($dock,$p.X,$p.Y)){throw 'Right click target not owned by exact dock'}
 $script:menuH=[IntPtr]::Zero
 Wait-For {
   $popups=@([DesktopDockQa]::Owned([uint32]$engine.Id,'#32768',$true))
   if($popups.Count-gt1){throw 'Ambiguous exact candidate native popup'}
   if($popups.Count-eq1){$script:menuH=$popups[0];return $true};return $false
 } ("Actual native right-click popup did not appear: $name; "+(Describe-Foreground)) 12
 Write-Host "Verified exact candidate native popup HWND $menuH for $name"
 try{
   $r=[DesktopDockQa]::MenuItem($menuH,$name)
   $mx=$r.Left+[int]($r.Width/2);$my=$r.Top+[int]($r.Height/2)
 }catch{
   Write-Host ('Native menu item lookup: '+$_.Exception.Message)
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($menuH)
   $condition=[System.Windows.Automation.AndCondition]::new(
      [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$name),
      [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::MenuItem))
   $found=@($root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition))
   if($found.Count-ne1 -or $found[0].Current.ProcessId-ne$engine.Id -or !$found[0].Current.IsEnabled -or $found[0].Current.IsOffscreen){throw "Exact accessible owned native menu item missing: $name"}
   $b=$found[0].Current.BoundingRectangle;if($b.IsEmpty){throw 'Actual native menu item has no visible bounds'}
   $mx=[int]($b.X+$b.Width/2);$my=[int]($b.Y+$b.Height/2)
 }
 if(![DesktopDockQa]::ClickAtOwned($menuH,$mx,$my)){throw "Refusing non-owned native menu item input: $name"}
 Wait-For {@([DesktopDockQa]::Owned([uint32]$engine.Id,'#32768',$true)).Count-eq0} "Native popup did not close after clicking $name" 12
 Start-Sleep -Milliseconds 250
}
function Dialog {
 $script:dlg=[IntPtr]::Zero
 Wait-For {
   $a=@([DesktopDockQa]::Owned([uint32]$engine.Id,'#32770',$true)|Where-Object {[DesktopDockQa]::Text($_)-like 'Customize dock:*'})
   if($a.Count-ne 1){return $false};$script:dlg=$a[0];return $true
 } 'Direct native dock settings dialog missing'
 if(Get-Process Ouzen.Desktop.UI -ErrorAction SilentlyContinue){throw 'Direct settings opened the main editor'}
 return $dlg
}
function Control([IntPtr]$dlg,[int]$id){
 $c=[DesktopDockQa]::GetDlgItem($dlg,$id)
 if(!$c-or [DesktopDockQa]::Pid($c)-ne$engine.Id){throw "Native control $id not owned"}
 return $c
}
function Click-Control([IntPtr]$dlg,[int]$id){
 $c=Control $dlg $id;$p=RectPoint $c .5 .5
 if(![DesktopDockQa]::OwnedControl($dlg,$c) -or [DesktopDockQa]::Class($c)-ine'Button' -or [DesktopDockQa]::At($p.X,$p.Y)-ne$c){throw "Control $id unavailable, disabled or obstructed in actual dialog"}
 if(![DesktopDockQa]::ClickAtOwned($dlg,$p.X,$p.Y)){throw "Control $id not clickable in actual dialog"}
 Start-Sleep -Milliseconds 120
}
function Value-Control([IntPtr]$dlg,[int]$id,[string]$value){
 $c=Control $dlg $id
 if(![DesktopDockQa]::Editable($dlg,$c)){throw "Actual exact editable control $id unavailable, disabled, read-only or wrong class"}
 $p=RectPoint $c .5 .5
 if([DesktopDockQa]::At($p.X,$p.Y)-ne$c -or ![DesktopDockQa]::ClickAtOwned($dlg,$p.X,$p.Y)){throw "Actual native edit $id not physically clickable"}
 Wait-For {[DesktopDockQa]::EditFocused($dlg,$c)} "Actual exact native Edit $id did not receive keyboard focus" 5
 [DesktopDockQa]::EnterDigits($dlg,$c,$value)
 Wait-For {[DesktopDockQa]::EditText($dlg,$c)-ceq$value} "Actual native Edit $id did not retain typed value" 5
 Write-Host "PASS real native edit keyboard input and exact control readback ID=$id value=$value"
}
function Capture([string]$name,[IntPtr]$h,[uint32]$ownerPid){
 $r=[DesktopDockQa]::Bounds($h)
 foreach($fx in @(.25,.5,.75)){foreach($fy in @(.25,.5,.75)){
  $p=RectPoint $h $fx $fy
  if([DesktopDockQa]::Pid([DesktopDockQa]::At($p.X,$p.Y))-ne$ownerPid){throw "Obscured actual screenshot $name"}
 }}
 $bmp=[Drawing.Bitmap]::new($r.Width,$r.Height);$g=[Drawing.Graphics]::FromImage($bmp)
 try{
   $dc=$g.GetHdc()
   try{[DesktopDockQa]::CaptureToHdc($dc,$r.Left,$r.Top,$r.Width,$r.Height)}finally{$g.ReleaseHdc($dc)}
   $bmp.Save((Join-Path $FixtureRoot ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 }finally{$g.Dispose();$bmp.Dispose()}
}
try{
 New-Item -ItemType Directory -Path $profile,$FixtureRoot|Out-Null
 $tray=[DesktopDockQa]::FindWindowW('Shell_TrayWnd',$null)
 if(!$tray-or ![DesktopDockQa]::IsWindowVisible($tray)){throw 'Expected actual native Windows taskbar'}
 $trayOwner=[DesktopDockQa]::Pid($tray)
 $source=Join-Path $FixtureRoot 'App.cs'
 @'
using System;
using System.Drawing;
using System.Windows.Forms;
public sealed class DesktopFixture:Form {
 public DesktopFixture(string[] args){Text="Ouzen desktop-only fixture";BackColor=Color.MediumPurple;StartPosition=FormStartPosition.Manual;ShowInTaskbar=true;
 if(args.Length==4)Bounds=new Rectangle(int.Parse(args[0]),int.Parse(args[1]),int.Parse(args[2]),int.Parse(args[3]));}
 [STAThread] static void Main(string[] args){Application.EnableVisualStyles();Application.Run(new DesktopFixture(args));}
}
'@|Set-Content -LiteralPath $source -Encoding UTF8
 $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 $a=Join-Path $FixtureRoot 'FixtureA.exe';$b=Join-Path $FixtureRoot 'FixtureB.exe'
 & $csc '/nologo' '/target:winexe' '/reference:System.Windows.Forms.dll' '/reference:System.Drawing.dll' "/out:$a" $source
 if($LASTEXITCODE-ne0-or !(Test-Path $a)){throw 'Actual normal-window fixture compilation failed'}
 Copy-Item $a $b
 $aHash=(Get-FileHash $a).Hash;$bHash=(Get-FileHash $b).Hash
 $data=@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;
   walls=@{};widgets=@();rules=@();groups=@();docks=@(@{id='desktop-only-fixture';type='dock';name='QA desktop dock';enabled=$true;
    side='bottom';edge=16;icon=44;spacing=16;radius=14;opacity=95;style='solid';running=$false;indicator=$false;labels=$false;
    replaceBar=$true;items=@($a)})}
 # No desktopOnly key: exercise migration/default. No Windows pin is touched.
 $data|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
 $desk=Desktop 'before engine start'
 $engine=Start-Process $corePath -ArgumentList '--background' -PassThru
 Wait-For {
   if($engine.HasExited){throw "Candidate engine exited before ownership check (exit $($engine.ExitCode))"}
   $path=[DesktopDockQa]::ProcessPath([uint32]$engine.Id)
   if($path -and $path-ine$corePath){throw 'Unexpected product path'}
   return ($path -and $path-ieq$corePath)
 } 'Exact candidate process image unavailable' 8
 Wait-For {
   if($engine.HasExited){throw "Candidate engine exited during startup (exit $($engine.ExitCode))"}
   $eh=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
   if(!$eh -or [DesktopDockQa]::Pid($eh)-ne$engine.Id){return $false}
   try{$lock=Get-Content -LiteralPath (Join-Path $profile 'running.lock') -Raw|ConvertFrom-Json;return $lock.pid-eq$engine.Id}catch{return $false}
 } 'Exact candidate window and running-lock owner unavailable'
 Wait-For {@(Visible-Dock).Count-eq 1 -and !(State).docks[0].replaceBar} 'Default desktop-only dock did not appear/migrate replacement' 
 $dock=Dock
 if([DesktopDockQa]::Topmost($dock)-or ![DesktopDockQa]::IsWindowVisible($tray)-or [DesktopDockQa]::Pid($tray)-ne$trayOwner){throw 'Desktop-only dock touched native taskbar or is topmost'}
 $r=[DesktopDockQa]::Bounds($dock)
 # A real ordinary app window overlaps the full previous dock bounds.
 $normal=Start-Process $a -ArgumentList @(($r.Left-30),($r.Top-40),($r.Width+60),($r.Height+65)) -PassThru
 Wait-For {$normal.Refresh();$normal.MainWindowHandle-ne0} 'Real overlapping application missing'
 $h=$normal.MainWindowHandle
 Write-Host "Synthetic normal app class=$([DesktopDockQa]::Class($h)) PID=$($normal.Id) exact image=$([DesktopDockQa]::ProcessPath([uint32]$normal.Id))"
 $null=[DesktopDockQa]::SetForegroundWindow($h)
 if([DesktopDockQa]::GetForegroundWindow()-ne$h){$null=[DesktopDockQa]::ClickOwned($h)}
 Wait-For {[DesktopDockQa]::GetForegroundWindow()-eq$h -and @(Visible-Dock).Count-eq0} 'Dock remained visible over ordinary application'
 $pt=[DesktopDockQa+Point]::new($r.Left+[int]($r.Width/2),$r.Top+[int]($r.Height/2))
 if([DesktopDockQa]::Pid([DesktopDockQa]::At($pt.X,$pt.Y))-ne$normal.Id){throw 'Ordinary window not actually covering the previous dock bounds'}
 $null=$normal.CloseMainWindow();if(!$normal.WaitForExit(5000)){throw 'Fixture close failed'}
 $desk=Desktop 'after normal app closed';Wait-For {@(Visible-Dock).Count-eq1} 'Dock did not return to Explorer desktop'
 if((Dock)-ne$dock){throw 'Visibility switch unnecessarily recreated dock'}
 # Ordinary Explorer folders are not the actual desktop shell.
 Start-Process explorer.exe -ArgumentList ('/separate,"'+$FixtureRoot+'"')
 Wait-For {
   $fg=[DesktopDockQa]::Root([DesktopDockQa]::GetForegroundWindow())
   if([DesktopDockQa]::Class($fg)-eq 'CabinetWClass' -and [DesktopDockQa]::Text($fg)-like ('*'+[IO.Path]::GetFileName($FixtureRoot)+'*')){
      $fp=[DesktopDockQa]::Pid($fg)
      if(!$fp -or [DesktopDockQa]::ProcessPath($fp)-ine (Join-Path $env:WINDIR 'explorer.exe')){throw 'Observed folder is not exact Windows Explorer'}
      $script:folderWindow=$fg;$script:folderPid=$fp;return $true
   }
   return $false
 } 'Actual ordinary Explorer folder foreground unavailable'
 Wait-For {@(Visible-Dock).Count-eq0} 'Desktop-only dock displayed above Explorer folder'
 # WM_CLOSE is asynchronous: verify the exact synthetic Explorer window
 # has closed, rather than trying to activate desktop while it still owns focus.
 if(![DesktopDockQa]::IsWindow($folderWindow) -or [DesktopDockQa]::Pid($folderWindow)-ne$folderPid -or
    [DesktopDockQa]::Class($folderWindow)-cne 'CabinetWClass' -or [DesktopDockQa]::ProcessPath($folderPid)-ine(Join-Path $env:WINDIR 'explorer.exe') -or
    [DesktopDockQa]::Text($folderWindow)-notlike('*'+[IO.Path]::GetFileName($FixtureRoot)+'*')){throw 'Refusing close of unverified synthetic Explorer folder'}
 if(![DesktopDockQa]::PostMessageW($folderWindow,16,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Exact synthetic Explorer folder refused close request'}
 Write-Host "Posted close to exact synthetic Explorer folder HWND=$folderWindow PID=$folderPid; awaiting destruction"
 Wait-For {![DesktopDockQa]::IsWindow($folderWindow)} "Exact synthetic Explorer folder HWND=$folderWindow remained alive; no further dock input sent" 20
 Write-Host "Verified exact synthetic Explorer folder HWND=$folderWindow closed"
 $folderWindow=[IntPtr]::Zero;$folderPid=0
 $desk=Desktop 'after Explorer folder closed';Wait-For {@(Visible-Dock).Count-eq1} 'Dock did not return after Explorer folder'
 Write-Host 'PASS default desktop-only dock is non-topmost, hides over actual overlapping app and ordinary Explorer, returns on desktop, native taskbar preserved'
 # Real native right-click on left padding, not on an application tile.
 $dock=Dock; $r=[DesktopDockQa]::Bounds($dock);$scale=[DesktopDockQa]::GetDpiForWindow($dock)/96.0
 Menu $dock ([Math]::Min(.06,4*$scale/$r.Width)) .5 'Customize this dock…'
 $dlg=Dialog
 Value-Control $dlg 1001 '78'
 Click-Control $dlg 1003
 Click-Control $dlg 101
 Value-Control $dlg 1010 '56'
 Value-Control $dlg 1011 '20'
 Click-Control $dlg 102
 Click-Control $dlg 1019
 Click-Control $dlg 1020
 Capture 'DesktopDock-DirectSettings' $dlg ([uint32]$engine.Id)
 Click-Control $dlg 1
 Wait-For {
    $d=(State).docks[0];$d.icon-eq56 -and $d.spacing-eq20 -and $d.opacity-eq78 -and $d.capsule -and $d.showClock -and $d.clock12
 } 'Direct native appearance/clock changes not saved'
 if(Get-Process Ouzen.Desktop.UI -ErrorAction SilentlyContinue){throw 'Main UI launched despite native context editor'}
 $desk=Desktop 'after direct settings saved';Wait-For {@(Visible-Dock).Count-eq1} 'Updated desktop dock unavailable'
 $dock=Dock;Capture 'DesktopDock-Live' $dock ([uint32]$engine.Id)
 $r=[DesktopDockQa]::Bounds($dock);$scale=[DesktopDockQa]::GetDpiForWindow($dock)/96.0
 Menu $dock ([Math]::Min(.06,4*$scale/$r.Width)) .5 '12-hour clock'
 Wait-For {!(State).docks[0].clock12 -and (State).docks[0].showClock} 'Direct menu clock format did not persist'
 Write-Host 'PASS actual native dock context editor shape/size/spacing/opacity and independent 12/24-hour clock; no main editor'
 # Remove old icon in actual menu; original app file remains unmodified.
 $desk=Desktop 'before remove';Wait-For {@(Visible-Dock).Count-eq1} 'Dock unavailable for remove'
 $dock=Dock;$r=[DesktopDockQa]::Bounds($dock);$scale=[DesktopDockQa]::GetDpiForWindow($dock)/96.0
 $iconX=(8+((56+20)/2))*$scale/$r.Width
 Menu $dock $iconX .5 'Remove from dock'
 Wait-For {(State).docks[0].items.Count-eq0} 'Direct context remove did not remove dock favorite'
 if((Get-FileHash $a).Hash-ne$aHash){throw 'Original application changed'}
 # Physical Windows Explorer desktop shortcut drag (OLE). Use official
 # ShellWindows SWC_DESKTOP and IFolderView, not inaccessible virtual UIA.
 # This native probe only reads actual desktop view path/item/selection data;
 # no SelectItem, shell shortcut activation, drop or product API is invoked.
 $probeSource=Join-Path $FixtureRoot 'DesktopViewProbe.cpp'
 @'
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <shlguid.h>
#include <exdisp.h>
#include <servprov.h>
#include <wrl/client.h>
#include <cstdio>
#include <cstdlib>
#include <cwchar>
#include <string>
#include <vector>
using Microsoft::WRL::ComPtr;
static void line(const char* key,const std::wstring& value){
 int n=WideCharToMultiByte(CP_UTF8,0,value.data(),int(value.size()),nullptr,0,nullptr,nullptr);
 std::string bytes(size_t(n), '\0');if(n)WideCharToMultiByte(CP_UTF8,0,value.data(),int(value.size()),bytes.data(),n,nullptr,nullptr);
 std::printf("%s=%s\n",key,bytes.c_str());
}
static int fail(const char* where,HRESULT hr=E_FAIL){std::fprintf(stderr,"Native desktop probe %s HRESULT=0x%08lX\n",where,(unsigned long)hr);return 2;}
static DWORD owner(HWND w){DWORD p=0;GetWindowThreadProcessId(w,&p);return p;}
static bool same(const std::wstring& a,const wchar_t* b){return CompareStringOrdinal(a.c_str(),-1,b,-1,TRUE)==CSTR_EQUAL;}
static std::wstring pathFor(IShellFolder* parent,PCUITEMID_CHILD pidl){
 ComPtr<IShellItem> si;if(FAILED(SHCreateItemWithParent(nullptr,parent,pidl,IID_PPV_ARGS(si.GetAddressOf()))))return {};
 PWSTR raw=nullptr;if(FAILED(si->GetDisplayName(SIGDN_FILESYSPATH,&raw))||!raw)return {};
 std::wstring result(raw);CoTaskMemFree(raw);return result;
}
static int probe(int argc,wchar_t** argv){
 if(argc<4)return fail("arguments");
 auto desktop=reinterpret_cast<HWND>(_wcstoui64(argv[2],nullptr,10));auto list=reinterpret_cast<HWND>(_wcstoui64(argv[3],nullptr,10));
 DWORD shell=owner(GetShellWindow());wchar_t cls[128]{};GetClassNameW(list,cls,128);
 if(!shell||owner(desktop)!=shell||owner(list)!=shell||GetAncestor(list,GA_ROOT)!=desktop||wcscmp(cls,L"SysListView32")||!IsWindowVisible(list))return fail("exact visible Explorer desktop list");
 ComPtr<IShellWindows> sw;HRESULT hr=CoCreateInstance(CLSID_ShellWindows,nullptr,CLSCTX_ALL,IID_PPV_ARGS(sw.GetAddressOf()));if(FAILED(hr))return fail("ShellWindows",hr);
 VARIANT loc{},empty{};VariantInit(&loc);VariantInit(&empty);loc.vt=VT_I4;loc.lVal=CSIDL_DESKTOP;
 long shellHwnd=0;ComPtr<IDispatch> disp;hr=sw->FindWindowSW(&loc,&empty,SWC_DESKTOP,&shellHwnd,SWFO_NEEDDISPATCH,disp.GetAddressOf());if(hr!=S_OK||!disp)return fail("FindWindowSW desktop",hr);
 ComPtr<IServiceProvider> provider;hr=disp.As(&provider);if(FAILED(hr))return fail("desktop service provider",hr);
 ComPtr<IShellBrowser> browser;hr=provider->QueryService(SID_STopLevelBrowser,IID_PPV_ARGS(browser.GetAddressOf()));if(FAILED(hr))return fail("top-level desktop browser",hr);
 ComPtr<IShellView> sv;hr=browser->QueryActiveShellView(sv.GetAddressOf());if(FAILED(hr))return fail("desktop active view",hr);
 HWND vh=nullptr;hr=sv->GetWindow(&vh);if(FAILED(hr)||owner(vh)!=shell||GetAncestor(vh,GA_ROOT)!=desktop||!(vh==list||IsChild(vh,list)))return fail("desktop view not actual verified list parent",hr);
 ComPtr<IFolderView> view;hr=sv.As(&view);if(FAILED(hr))return fail("IFolderView",hr);
 ComPtr<IShellFolder> folder;hr=view->GetFolder(IID_PPV_ARGS(folder.GetAddressOf()));if(FAILED(hr))return fail("actual view shell folder",hr);
 int count=0;hr=view->ItemCount(SVGIO_ALLVIEW,&count);if(FAILED(hr)||count<0||count>512)return fail("desktop view count",hr);
 std::printf("VIEWCOUNT=%d\n",count);
 if(!wcscmp(argv[1],L"desktop")){
  // The real Explorer process token, not the PowerShell process's choice of Desktop.
  HANDLE p=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,shell),token=nullptr;
  if(!p)return fail("Explorer process token query");
  BOOL opened=OpenProcessToken(p,TOKEN_QUERY|TOKEN_DUPLICATE,&token);CloseHandle(p);
  if(!opened)return fail("Explorer user token");
  HANDLE query=nullptr;BOOL dup=DuplicateTokenEx(token,TOKEN_QUERY|TOKEN_IMPERSONATE,nullptr,SecurityImpersonation,TokenImpersonation,&query);CloseHandle(token);
  if(!dup)return fail("Explorer user known-folder query token");
  PWSTR known=nullptr;hr=SHGetKnownFolderPath(FOLDERID_Desktop,0,query,&known);CloseHandle(query);
  if(FAILED(hr)||!known)return fail("Explorer actual desktop known folder",hr);
  line("DESKTOP",known);CoTaskMemFree(known);return 0;
 }
 if(argc!=5)return fail("source path argument");const wchar_t* source=argv[4];
 if(!wcscmp(argv[1],L"selected")){
  int selected=0;hr=view->ItemCount(SVGIO_SELECTION,&selected);if(FAILED(hr)||selected!=1)return 3;
  ComPtr<IEnumIDList> items;hr=view->Items(SVGIO_SELECTION,IID_PPV_ARGS(items.GetAddressOf()));if(FAILED(hr))return fail("selected items",hr);
  PITEMID_CHILD id=nullptr;ULONG fetched=0;hr=items->Next(1,&id,&fetched);if(hr!=S_OK||fetched!=1||!id)return 3;
  auto path=pathFor(folder.Get(),id);CoTaskMemFree(id);
  if(!same(path,source))return 3;
  std::puts("SELECTED=1");return 0;
 }
 if(wcscmp(argv[1],L"position"))return fail("unknown probe mode");
 int matches=0,files=0;POINT pos{};
 for(int i=0;i<count;++i){
  PITEMID_CHILD id=nullptr;if(FAILED(view->Item(i,&id))||!id)return fail("view item PIDL");
  auto path=pathFor(folder.Get(),id);if(!path.empty())++files;
  if(same(path,source)){++matches;hr=view->GetItemPosition(id,&pos);if(FAILED(hr)){CoTaskMemFree(id);return fail("item position",hr);}}
  CoTaskMemFree(id);
 }
 std::printf("FILES=%d\nMATCHES=%d\n",files,matches);
 if(matches!=1)return matches==0?3:fail("ambiguous exact path");
 POINT spacing{};hr=view->GetSpacing(&spacing);if(FAILED(hr)||spacing.x<8||spacing.y<8||spacing.x>512||spacing.y>512)return fail("native icon spacing",hr);
 int icon=32;ComPtr<IFolderView2> v2;if(SUCCEEDED(view.As(&v2))){FOLDERVIEWMODE mode{};int size=0;if(SUCCEEDED(v2->GetViewModeAndIconSize(&mode,&size))&&size>=16&&size<=256)icon=size;}
 RECT client{};if(!GetClientRect(list,&client))return fail("desktop list client bounds");
 // Item position is in native list-view coordinates; try a few points inside
 // its own icon/cell. PowerShell physically clicks and re-queries selection
 // to prove the exact path before any drag, never guesses an item by screen position.
 POINT candidates[]={{pos.x+spacing.x/2,pos.y+icon/2},{pos.x+icon/2,pos.y+icon/2},{pos.x+spacing.x/2,pos.y+spacing.y/3}};
 int visible=0;for(auto p:candidates){
  if(!PtInRect(&client,p)||!ClientToScreen(list,&p)||WindowFromPoint(p)!=list)continue;
  std::printf("POINT=%ld,%ld\n",p.x,p.y);++visible;
 }
 if(!visible)return fail("exact item position not rendered in actual desktop list");
 line("EXACT",source);return 0;
}
int wmain(int argc,wchar_t** argv){
 SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
 HRESULT hr=CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);if(FAILED(hr))return fail("COM STA",hr);
 int result=probe(argc,argv);CoUninitialize();return result;
}
'@|Set-Content -LiteralPath $probeSource -Encoding utf8NoBOM
 $probeExe=Join-Path $FixtureRoot 'DesktopViewProbe.exe';$probeObj=Join-Path $FixtureRoot 'DesktopViewProbe.obj'
 $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
 if(!(Test-Path -LiteralPath $vswhere -PathType Leaf)){throw 'Hosted Windows SDK compiler probe unavailable'}
 $vs=(& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath|Select-Object -First 1)
 if(!$vs){throw 'Hosted native MSVC installation unavailable'}
 $vcvars=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
 if(!(Test-Path -LiteralPath $vcvars -PathType Leaf)){throw 'Hosted native compiler activation unavailable'}
 $compile=Join-Path $FixtureRoot 'CompileDesktopViewProbe.cmd'
 @('@echo off',('call "'+$vcvars+'" >nul'),'if errorlevel 1 exit /b 1',('cl /nologo /EHsc /std:c++17 /MT /DUNICODE /D_UNICODE /Fo"'+$probeObj+'" /Fe"'+$probeExe+'" "'+$probeSource+'" user32.lib ole32.lib oleaut32.lib shell32.lib advapi32.lib uuid.lib'),'exit /b %errorlevel%')|Set-Content -LiteralPath $compile -Encoding ascii
 & cmd.exe /d /c $compile
 if($LASTEXITCODE-ne0-or !(Test-Path -LiteralPath $probeExe -PathType Leaf)){throw 'Actual native Shell IFolderView probe compilation failed'}
 $desk=Desktop 'before exact desktop-path probe';$list=[DesktopDockQa]::DesktopList($desk)
 $known=@(& $probeExe desktop ($desk.ToInt64()) ($list.ToInt64()));$probeCode=$LASTEXITCODE
 if($probeCode-ne0){throw 'Cannot verify actual shell Desktop directory; no shortcut drag issued'}
 $knownDir=@($known|Where-Object {$_-clike 'DESKTOP=*'})
 if($knownDir.Count-ne1){throw 'Actual Explorer Desktop path ambiguous'}
 $desktopDir=[IO.Path]::GetFullPath($knownDir[0].Substring(8))
 if($desktopDir-notmatch'^[A-Za-z]:\\' -or !(Test-Path -LiteralPath $desktopDir -PathType Container) -or ((Get-Item -LiteralPath $desktopDir).Attributes-band[IO.FileAttributes]::ReparsePoint)){throw 'Actual Explorer Desktop folder is not ordinary local storage'}
 $drive=[IO.DriveInfo]::new([IO.Path]::GetPathRoot($desktopDir))
 if($drive.DriveType-ne[IO.DriveType]::Fixed){throw 'Actual Explorer Desktop is not on a fixed local drive'}
 $ancestor=Get-Item -LiteralPath $desktopDir
 while($ancestor){if($ancestor.Attributes-band[IO.FileAttributes]::ReparsePoint){throw 'Actual Explorer Desktop path has a redirected component'};$ancestor=$ancestor.Parent}
 Write-Host "Native shell verified actual desktop known folder: $desktopDir"
 $link=Join-Path $desktopDir 'Ouzen-QA-Dock-App-B.lnk'
 if(Test-Path $link){throw 'Refuse existing desktop shortcut'}
 $sc=(New-Object -ComObject WScript.Shell).CreateShortcut($link);$sc.TargetPath=$b;$sc.WorkingDirectory=$FixtureRoot;$sc.Save();$createdDesktopLink=$true
 $linkHash=(Get-FileHash -LiteralPath $link).Hash
 [DesktopDockQa]::SHChangeNotify(2,0x1005,$link,[IntPtr]::Zero)
 Write-Host "Verified actual synthetic .lnk at shell Desktop path; SHA256=$linkHash"
 $script:desktopRefreshed=$false
 function Drag-Shortcut {
    $desktop=Desktop 'before physical shortcut drag';$list=[DesktopDockQa]::DesktopList($desktop)
    if(!$list -or (Get-FileHash -LiteralPath $link).Hash-ne$linkHash){throw 'Exact desktop view or synthetic shortcut changed'}
    $output=@();$end=[DateTime]::UtcNow.AddSeconds(10)
    do{
       $output=@(& $probeExe position ($desktop.ToInt64()) ($list.ToInt64()) $link)
       $rc=$LASTEXITCODE;if($rc-eq0){break};if($rc-ne3){throw 'Native exact desktop view probe failed; no drag issued'}
       Start-Sleep -Milliseconds 250
    }while([DateTime]::UtcNow-lt$end)
    if($rc-ne0 -and !$script:desktopRefreshed){
       Write-Host ('Synthetic shortcut absent from actual native view; refreshing only exact desktop directory once. '+($output-join'; '))
       [DesktopDockQa]::SHChangeNotify(0x1000,0x1005,$desktopDir,[IntPtr]::Zero);$script:desktopRefreshed=$true;Start-Sleep -Milliseconds 750
       $end=[DateTime]::UtcNow.AddSeconds(10)
       do{
         $output=@(& $probeExe position ($desktop.ToInt64()) ($list.ToInt64()) $link)
         $rc=$LASTEXITCODE;if($rc-eq0){break};if($rc-ne3){throw 'Native exact desktop view probe failed after refresh; no drag issued'};Start-Sleep -Milliseconds 300
       }while([DateTime]::UtcNow-lt$end)
    }
    if($rc-ne0){throw ('Exact synthetic shortcut absent from actual Explorer IFolderView; no drag issued. '+($output-join'; '))}
    if(@($output|Where-Object {$_-ieq('EXACT='+$link)}).Count-ne1){throw 'Native exact view did not return the verified shortcut path'}
    $pts=@($output|Where-Object {$_-match '^POINT=-?\d+,-?\d+$'}|Select-Object -Unique)
    if(!$pts.Count-or$pts.Count-gt3){throw 'No bounded actual rendered shortcut points'}
    $sx=0;$sy=0;$selected=$false
    foreach($point in $pts){
       $xy=$point.Substring(6).Split(',');$sx=[int]$xy[0];$sy=[int]$xy[1]
       if([DesktopDockQa]::At($sx,$sy)-ne$list -or ![DesktopDockQa]::ClickAtOwned($desktop,$sx,$sy)){continue}
       Start-Sleep -Milliseconds 160
       $check=@(& $probeExe selected ($desktop.ToInt64()) ($list.ToInt64()) $link);$rc=$LASTEXITCODE
       if($rc-eq0 -and $check-contains 'SELECTED=1'){$selected=$true;break}
       if($rc-ne3){throw 'Actual desktop selection read failed; no drag issued'}
    }
    if(!$selected){throw 'Physical click did not select exact synthetic .lnk in actual Explorer view; no drag issued'}
    # The preceding physical selection click and next press MUST be outside
    # the OS double-click interval. R3f observed WinForms foreground after
    # immediate second click: that may have launched the shortcut target.
    $doubleClick=[DesktopDockQa]::GetDoubleClickTime();if($doubleClick-lt1-or$doubleClick-gt5000){throw 'Unexpected system double-click interval'}
    Start-Sleep -Milliseconds ([int]$doubleClick+175)
    if([DesktopDockQa]::ExactRunningTarget($b)-ne0){throw 'Actual shortcut target launched during single selection; no drag issued'}
    if(![DesktopDockQa]::DesktopForeground() -or [DesktopDockQa]::At($sx,$sy)-ne$list){throw 'Exact desktop icon lost ownership before drag'}
    $check=@(& $probeExe selected ($desktop.ToInt64()) ($list.ToInt64()) $link)
    if($LASTEXITCODE-ne0 -or $check-notcontains'SELECTED=1'){throw 'Exact source selection no longer holds after double-click wait'}
    $target=Dock;$p=RectPoint $target .25 .5
    Write-Host "Actual double-click threshold $doubleClick ms plus margin waited; synthetic target not running"
    Write-Host "Verified exact actual Explorer IFolderView filesystem path and physical single-click selection ($sx,$sy) in HWND=$list; dock target ($($p.X),$($p.Y))"
    if(![DesktopDockQa]::DragFromDesktop($desktop,$sx,$sy,$target,$p.X,$p.Y,$b)){throw 'Actual owned desktop shortcut pointer drag unavailable'}
    if([DesktopDockQa]::ExactRunningTarget($b)-ne0){throw 'Shortcut target launched by release instead of pinning'}
    Write-Host 'Physical drag delivered to actual still-visible owned dock HWND; checking persisted pin'
 }
 $desk=Desktop 'before pin drag';Wait-For {@(Visible-Dock).Count-eq1} 'Dock unavailable for original Explorer drag'
 Drag-Shortcut
 Wait-For {(State).docks[0].items.Count-eq1 -and (State).docks[0].items[0]-ieq$link} 'Actual Explorer pointer drag did not pin local app shortcut'
 if((Get-FileHash $link).Hash-ne$linkHash-or (Get-FileHash $b).Hash-ne$bHash){throw 'Drag modified source shortcut or target'}
 $desk=Desktop 'before duplicate drag';Wait-For {@(Visible-Dock).Count-eq1} 'Updated dock unavailable'
 Drag-Shortcut;Start-Sleep -Milliseconds 600
 if((State).docks[0].items.Count-ne1){throw 'Duplicate shortcut was added'}
 $dock=Dock;$r=[DesktopDockQa]::Bounds($dock);$scale=[DesktopDockQa]::GetDpiForWindow($dock)/96.0
 $iconX=(8+((56+20)/2))*$scale/$r.Width;Menu $dock $iconX .5 'Remove from dock'
 Wait-For {(State).docks[0].items.Count-eq0} 'Dragged shortcut context removal failed'
 if((Get-FileHash $link).Hash-ne$linkHash-or(get-FileHash $b).Hash-ne$bHash){throw 'Removal modified original shortcut or app'}
 if(![DesktopDockQa]::IsWindowVisible($tray)-or[DesktopDockQa]::Pid($tray)-ne$trayOwner){throw 'Native taskbar changed'}
 Write-Host 'PASS actual Explorer desktop pointer drag adds shortcut, duplicates refused, context removal never deletes/uninstalls source'
 $engineWindow=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
 if([DesktopDockQa]::Pid($engineWindow)-ne$engine.Id -or [DesktopDockQa]::ProcessPath([uint32]$engine.Id)-ine$corePath){throw 'Engine shutdown target not owned'}
 $null=[DesktopDockQa]::PostMessageW($engineWindow,16,[IntPtr]::Zero,[IntPtr]::Zero)
 if(!$engine.WaitForExit(15000)){throw 'Normal full exit failed'}
 if($engine.ExitCode-ne0 -or (Test-Path -LiteralPath (Join-Path $profile 'running.lock'))){throw 'Normal exit code or running-lock cleanup failed'}
 Write-Host 'PASS desktop-only dock normal exit leaves Windows taskbar untouched'
}catch{
 Write-Host ('Fixture failure at '+$_.InvocationInfo.PositionMessage);throw
}finally{
 if($createdDesktopLink -and $link -and (Test-Path -LiteralPath $link -PathType Leaf)){
   if(!$linkHash-or(Get-FileHash -LiteralPath $link).Hash-ne$linkHash){Write-Warning 'Synthetic shortcut changed; refusing cleanup of unknown bytes'}
   else{Remove-Item -LiteralPath $link -Force}
 }
 if($folderWindow -and [DesktopDockQa]::IsWindow($folderWindow) -and [DesktopDockQa]::Pid($folderWindow)-eq$folderPid -and
    [DesktopDockQa]::Class($folderWindow)-ceq 'CabinetWClass' -and [DesktopDockQa]::ProcessPath($folderPid)-ieq(Join-Path $env:WINDIR 'explorer.exe') -and
    [DesktopDockQa]::Text($folderWindow)-like('*'+[IO.Path]::GetFileName($FixtureRoot)+'*')){$null=[DesktopDockQa]::PostMessageW($folderWindow,16,[IntPtr]::Zero,[IntPtr]::Zero)}
 if($b -and (Test-Path -LiteralPath $b -PathType Leaf)){
   $targetPid=[DesktopDockQa]::ExactRunningTarget($b)
   if($targetPid-ne0 -and [DesktopDockQa]::ProcessPath($targetPid)-ieq$b){
     $targetProcess=Get-Process -Id ([int]$targetPid) -ErrorAction SilentlyContinue
     if($targetProcess){$null=$targetProcess.CloseMainWindow();$null=$targetProcess.WaitForExit(3000)}
   }
 }
 if($normal-and!$normal.HasExited){$null=$normal.CloseMainWindow();$null=$normal.WaitForExit(3000)}
 if($engine-and!$engine.HasExited){
    $h=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
    if($h-and[DesktopDockQa]::Pid($h)-eq$engine.Id -and [DesktopDockQa]::ProcessPath([uint32]$engine.Id)-ieq$corePath){$null=[DesktopDockQa]::PostMessageW($h,16,[IntPtr]::Zero,[IntPtr]::Zero);$null=$engine.WaitForExit(15000)}
 }
 if($script:usedShellMinimize){
   $shellApp=New-Object -ComObject Shell.Application
   try{$shellApp.UndoMinimizeALL()}finally{[void][Runtime.InteropServices.Marshal]::ReleaseComObject($shellApp)}
 }
 $null=[DesktopDockQa]::SetCursorPos($cursor.X,$cursor.Y)
 $null=[DesktopDockQa]::SetThreadDpiAwarenessContext($dpiPrior)
}
