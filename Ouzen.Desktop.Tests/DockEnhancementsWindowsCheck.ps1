# Actual dock app folders, direct search, reorder, hover labels/preview and reported download provider.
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
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetProcessTimes(IntPtr p,out long creation,out long exit,out long kernel,out long user);
 public static ulong CreationFileTime(uint pid){
  IntPtr p=OpenProcess(0x1000u,false,pid);if(p==IntPtr.Zero)throw new InvalidOperationException("Exact fixture process creation read unavailable");
  try{long creation,exit,kernel,user;if(!GetProcessTimes(p,out creation,out exit,out kernel,out user)||creation<=0)throw new InvalidOperationException("Exact process creation FILETIME unavailable");return (ulong)creation;}
  finally{CloseHandle(p);}
 }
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
 public static void TypeAscii(IntPtr dialog,IntPtr child,string text){
  if(!EditFocused(dialog,child)||text.Length>32)throw new InvalidOperationException("Native search edit not focused");
  foreach(char c in text){if(c<'a'||c>'z'||!EditFocused(dialog,child))throw new InvalidOperationException("Native search focus/input invalid");
    ushort vk=(ushort)Char.ToUpperInvariant(c);Keyboard(vk,false);try{System.Threading.Thread.Sleep(35);}finally{Keyboard(vk,true);}}
 }
 public static int ListCount(IntPtr control){IntPtr n;if(SendMessageTimeoutW(control,0x018B,IntPtr.Zero,IntPtr.Zero,2,1500,out n)==IntPtr.Zero)return -1;return n.ToInt32();}
 public static bool ReorderAt(IntPtr dock,int sx,int sy,int dx,int dy){
  if(!MoveOwned(dock,sx,sy)||!PointOwned(dock,dx,dy))return false;
  MouseEvent(2);try{System.Threading.Thread.Sleep(130);for(int i=1;i<=20;i++){if(!SetCursorPos(sx+(dx-sx)*i/20,sy+(dy-sy)*i/20))return false;System.Threading.Thread.Sleep(25);}
    if(!PointOwned(dock,dx,dy))return false;return true;}finally{MouseEvent(4);}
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
$dpiPrior=[DesktopDockQa]::SetThreadDpiAwarenessContext([IntPtr](-4));if(!$dpiPrior){throw 'Physical coordinates unavailable'}
$cursor=[DesktopDockQa+Point]::new(0,0);$null=[DesktopDockQa]::GetCursorPos([ref]$cursor)
$engine=$null;$processes=@();$settings=Join-Path $profile 'settings.json'
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=25){$end=[DateTime]::UtcNow.AddSeconds($seconds);while([DateTime]::UtcNow-lt$end){if(&$test){return};Start-Sleep -Milliseconds 120};throw $reason}
function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable -Depth 32}
function Owned([string]$cls){if($engine-and!$engine.HasExited){[DesktopDockQa]::Owned([uint32]$engine.Id,$cls,$true)}}
function Dock {$hits=@(Owned 'OuzenPanel');if($hits.Count-ne1){throw "Expected one exact native dock, got $($hits.Count)"};return $hits[0]}
function RectPoint([IntPtr]$h,[double]$x,[double]$y){$r=[DesktopDockQa]::Bounds($h);return [DesktopDockQa+Point]::new(($r.Left+[int]($r.Width*$x)),($r.Top+[int]($r.Height*$y)))}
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
 $source=Join-Path $FixtureRoot 'DockFixture.cs'
 @'
using System;using System.Windows.Forms;using System.Drawing;
public sealed class DockFixture:Form{
 public DockFixture(){Text=System.IO.Path.GetFileNameWithoutExtension(Application.ExecutablePath)+" native window";BackColor=Color.Navy;StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(60,70,250,160);ShowInTaskbar=true;}
 [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new DockFixture());}
}
'@|Set-Content -LiteralPath $source -Encoding UTF8
 $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 $a=Join-Path $FixtureRoot 'DockAppA.exe';$b=Join-Path $FixtureRoot 'DockAppB.exe';$c=Join-Path $FixtureRoot 'DockAppC.exe'
 & $csc '/nologo' '/target:winexe' '/reference:System.Windows.Forms.dll' '/reference:System.Drawing.dll' "/out:$a" $source
 if($LASTEXITCODE-ne0-or !(Test-Path $a)){throw 'Native app fixture compilation failed'};Copy-Item $a $b;Copy-Item $a $c
 $hashes=@((Get-FileHash $a).Hash,(Get-FileHash $b).Hash,(Get-FileHash $c).Hash)
 $bp=Start-Process $b -PassThru;$cp=Start-Process $c -PassThru;$processes=@($bp,$cp)
 Wait-For {$bp.Refresh();$cp.Refresh();$bp.MainWindowHandle-ne0-and$cp.MainWindowHandle-ne0} 'Actual running fixture windows missing'
 # Actual opt-in synthetic download provider metadata; this does not claim
 # that a browser or downloader implements the protocol automatically.
 $provider=Join-Path $profile 'dock-progress';New-Item -ItemType Directory -Path $provider|Out-Null
 $progressPath=Join-Path $provider ($cp.Id.ToString()+'.json')
 $creation=[DesktopDockQa]::CreationFileTime([uint32]$cp.Id)
 if([DesktopDockQa]::ProcessPath([uint32]$cp.Id)-ine$c -or !$creation){throw 'Exact synthetic provider process identity unavailable'}
 $script:lastPublish=[DateTime]::MinValue
 function Publish-Progress {
    if($cp.HasExited -or [DesktopDockQa]::ProcessPath([uint32]$cp.Id)-ine$c -or [DesktopDockQa]::CreationFileTime([uint32]$cp.Id)-ne$creation){throw 'Synthetic provider process identity changed'}
    $payload=@{operation='download';pid=[uint32]$cp.Id;processStart=[uint64]$creation;percent=37;state='normal'}
    $tmp=$progressPath+'.tmp';[IO.File]::WriteAllText($tmp,($payload|ConvertTo-Json -Compress),[Text.UTF8Encoding]::new($false));[IO.File]::Move($tmp,$progressPath,$true)
    $actual=Get-Content -LiteralPath $progressPath -Raw | ConvertFrom-Json
    if($actual.pid-ne$cp.Id-or [uint64]$actual.processStart-ne$creation-or$actual.percent-ne37-or$actual.operation-cne'download'){throw 'Exact synthetic provider publication readback mismatch'}
    $script:lastPublish=[DateTime]::UtcNow
 }
 Publish-Progress
 Write-Host "Verified exact native GetProcessTimes creation FILETIME $creation for synthetic provider PID=$($cp.Id); 37% publication readback exact"
 $data=@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;accent='#FF00FF';quality='high';reduce=$false;walls=@{};widgets=@();rules=@();groups=@();docks=@(@{
    id='dock-next-fixture';type='dock';name='QA grouped dock';enabled=$true;desktopOnly=$false;side='bottom';edge=16;icon=44;spacing=20;radius=10;opacity=100;style='solid';bg='#20242E';fg='#00FF00';accent='#FF00FF';running=$false;indicator=$true;labels=$false;labelMode='hover';zoom=$false;windowPreview=$true;thumbnailPreview=$false;separateRunning=$true;quickSearch=$true;showProgress=$true;reorderDrag=$true;items=@($a,$b,$c);appFolders=@(@{id='folder-qa';name='QA app folder';items=@($a,$b)})})}
 $data|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
 $engine=Start-Process $corePath -ArgumentList '--background' -PassThru
 Wait-For {if($engine.HasExited){throw "Core exited ($($engine.ExitCode))"};$p=[DesktopDockQa]::ProcessPath([uint32]$engine.Id);if($p-and$p-ine$corePath){throw 'Wrong native candidate image'};$p-ieq$corePath} 'Exact native candidate path unavailable' 8
 Wait-For {$h=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine');$h-ne0-and[DesktopDockQa]::Pid($h)-eq$engine.Id-and@(Owned 'OuzenPanel').Count-eq1} 'Exact candidate native dock missing'
 $dock=Dock;$r=[DesktopDockQa]::Bounds($dock);$dpi=[DesktopDockQa]::GetDpiForWindow($dock)/96.0;$unit=[int][Math]::Round(44*$dpi)+[int][Math]::Round(20*$dpi);$pad=[int][Math]::Round(8*$dpi);$search=[int][Math]::Round(42*$dpi)
 # 3 actual saved favorites collapse into two visual slots + search extension.
 if([Math]::Abs($r.Width-(2*$unit+2*$pad+$search))-gt3){throw "Native folder did not collapse to two tiles ($($r.Width))"}
 $x0=$r.Left+$pad+[int]($unit/2);$x1=$x0+$unit;$cy=$r.Top+[int]([Math]::Round(25*$dpi));
 if(![DesktopDockQa]::PointOwned($dock,$x0,$cy)-or ![DesktopDockQa]::PointOwned($dock,$x1,$cy)){throw 'Exact grouped dock pixels unavailable'}
 Publish-Progress
 $barX=$r.Left+$pad+$unit+[int]([Math]::Round(12*$dpi));$barY=$r.Top+[int]([Math]::Round(52*$dpi))
 Wait-For {
    if(([DateTime]::UtcNow-$script:lastPublish).TotalSeconds-ge5){Publish-Progress}
    $color=[DesktopDockQa]::Pixel($barX,$barY);$color[0]-gt180-and$color[2]-gt180-and$color[1]-lt100
 } 'Actual reported provider progress not rendered on exact C tile'
 Write-Host 'PASS explicit fresh PID/creation-time synthetic download progress rendered; no unsupported browser progress inferred'
 # Hover-only labels reserve geometry, but the actual green text must not
 # render until real pointer entry. Read the bounded caption region separate
 # from icon and active indicator pixels.
 $labelRect=[Activator]::CreateInstance([DesktopDockQa+Rect]);$labelRect.Left=$r.Left+$pad;$labelRect.Right=$labelRect.Left+$unit
 $labelRect.Top=$r.Top+[int]([Math]::Round(54*$dpi));$labelRect.Bottom=$labelRect.Top+[int]([Math]::Round(18*$dpi))
 $nr=[DesktopDockQa]::Bounds($cp.MainWindowHandle);$null=[DesktopDockQa]::SetCursorPos($nr.Left+[int]($nr.Width/2),$nr.Top+[int]($nr.Height/2));Start-Sleep -Milliseconds 300
 $beforeLabel=[DesktopDockQa]::GreenPixels($labelRect)
 # Hover folder: actual observed running B window preview, never an invented title.
 if(![DesktopDockQa]::MoveOwned($dock,$x0,$cy)){throw 'Cannot hover exact grouped slot'}
 Wait-For {[DesktopDockQa]::GreenPixels($labelRect)-gt$beforeLabel+10} 'Actual hover-only label did not render in fixed caption area'
 Write-Host 'PASS actual hover-only label appears in native reserved label area'
 Wait-For {@(Owned 'OuzenDockPeek').Count-eq1} 'Actual native hover preview not shown'
 $peek=@(Owned 'OuzenDockPeek')[0];if([DesktopDockQa]::Pid($peek)-ne$engine.Id){throw 'Unexpected preview owner'}
 Write-Host 'PASS actual hover open-window preview displayed for grouped running app'
 Capture 'DockEnhancements-Grouped' $dock ([uint32]$engine.Id)
 # A genuine click opens actual folder menu with both saved apps; select B.
 if(![DesktopDockQa]::ClickAtOwned($dock,$x0,$cy)){throw 'Grouped folder click failed'}
 Wait-For {@(Owned '#32768').Count-eq1} 'Actual app folder menu missing'
 $menu=@(Owned '#32768')[0];$ra=[DesktopDockQa]::MenuItem($menu,'DockAppA');$rb=[DesktopDockQa]::MenuItem($menu,'DockAppB')
 if(!$ra.Width-or !$rb.Width){throw 'Folder menu missing actual member geometry'}
 if(![DesktopDockQa]::ClickAtOwned($menu,$rb.Left+[int]($rb.Width/2),$rb.Top+[int]($rb.Height/2))){throw 'Actual member B click failed'}
 Wait-For {[DesktopDockQa]::Pid([DesktopDockQa]::GetForegroundWindow())-eq$bp.Id -and @(Owned '#32768').Count-eq0} 'Group member did not activate observed actual app B'
 Write-Host 'PASS native folder menu contains exact saved pins and activates real existing member window'
 Start-Sleep -Milliseconds ([int][DesktopDockQa]::GetDoubleClickTime()+175)
 $dock=Dock;$r=[DesktopDockQa]::Bounds($dock)
 if(![DesktopDockQa]::ReorderAt($dock,$x0,$cy,$x1,$cy)){throw 'Actual held drag between grouped and ordinary favorite unavailable'}
 Wait-For {((State).docks[0].items-join '|')-ceq(@($c,$a,$b)-join '|')} 'Actual native drag did not move folder block after C'
 if(((State).docks[0].appFolders[0].items-join '|')-cne(@($a,$b)-join '|')){throw 'Reorder changed virtual folder membership'}
 if((Get-FileHash $a).Hash-ne$hashes[0]-or(Get-FileHash $b).Hash-ne$hashes[1]-or(Get-FileHash $c).Hash-ne$hashes[2]){throw 'Actual reorder changed application files'}
 Write-Host 'PASS physical native reorder of folder block preserves exact favorites, group membership and source bytes'
 Start-Sleep -Milliseconds 400
 $dock=Dock;$r=[DesktopDockQa]::Bounds($dock);$sx=$r.Right-[int]($search/2)-[int]([Math]::Round(4*$dpi));$sy=$r.Top+[int]($r.Height/2)
 if(![DesktopDockQa]::ClickAtOwned($dock,$sx,$sy)){throw 'Actual dock search button was not clickable'}
 Wait-For {@(Owned 'OuzenDockSearch').Count-eq1} 'Actual native dock search popup missing'
 $searchWindow=@(Owned 'OuzenDockSearch')[0];$edit=[DesktopDockQa]::GetDlgItem($searchWindow,101);$list=[DesktopDockQa]::GetDlgItem($searchWindow,102);$open=[DesktopDockQa]::GetDlgItem($searchWindow,103)
 if(![DesktopDockQa]::Editable($searchWindow,$edit)-or ![DesktopDockQa]::OwnedControl($searchWindow,$list)-or ![DesktopDockQa]::OwnedControl($searchWindow,$open)){throw 'Actual native search controls unavailable'}
 $ep=RectPoint $edit .5 .5;if(![DesktopDockQa]::ClickAtOwned($searchWindow,$ep.X,$ep.Y)){throw 'Actual search field not physically clickable'}
 Wait-For {[DesktopDockQa]::EditFocused($searchWindow,$edit)} 'Exact native search Edit focus unavailable'
 [DesktopDockQa]::TypeAscii($searchWindow,$edit,'dockappc')
 Wait-For {[DesktopDockQa]::EditText($searchWindow,$edit)-ceq'dockappc'-and[DesktopDockQa]::ListCount($list)-eq1} 'Actual search filtering did not find exactly C'
 Capture 'DockEnhancements-Search' $searchWindow ([uint32]$engine.Id)
 $op=RectPoint $open .5 .5;if(![DesktopDockQa]::ClickAtOwned($searchWindow,$op.X,$op.Y)){throw 'Native search actual Open click unavailable'}
 Wait-For {[DesktopDockQa]::Pid([DesktopDockQa]::GetForegroundWindow())-eq$cp.Id-and@(Owned 'OuzenDockSearch').Count-eq0} 'Actual dock search did not activate exact running C'
 Write-Host 'PASS actual native dock search physical typing/filtering/Open controls and real running C activation'
 $h=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine');if([DesktopDockQa]::Pid($h)-ne$engine.Id -or [DesktopDockQa]::ProcessPath([uint32]$engine.Id)-ine$corePath){throw 'Unsafe candidate shutdown'}
 $null=[DesktopDockQa]::PostMessageW($h,16,[IntPtr]::Zero,[IntPtr]::Zero);if(!$engine.WaitForExit(15000)-or$engine.ExitCode-ne0){throw 'Native candidate normal exit failed'}
}finally{
 if($engine-and!$engine.HasExited){$h=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine');if([DesktopDockQa]::Pid($h)-eq$engine.Id-and[DesktopDockQa]::ProcessPath([uint32]$engine.Id)-ieq$corePath){$null=[DesktopDockQa]::PostMessageW($h,16,[IntPtr]::Zero,[IntPtr]::Zero);$null=$engine.WaitForExit(12000)}}
 foreach($p in $processes){if(!$p.HasExited){$null=$p.CloseMainWindow();$null=$p.WaitForExit(3000)}}
 $null=[DesktopDockQa]::SetCursorPos($cursor.X,$cursor.Y);$null=[DesktopDockQa]::SetThreadDpiAwarenessContext($dpiPrior)
}
