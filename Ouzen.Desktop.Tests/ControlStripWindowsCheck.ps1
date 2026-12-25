# Actual optional control strips / three original dock face designs. Disposable GitHub hosted desktop only.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][ValidateSet('ar','en')][string]$Language,
  [Parameter(Mandatory)][string]$FixtureRoot,
  [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedUiSHA256,
  [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedCoreSHA256,
  [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedLauncherSHA256)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Disposable hosted desktop only'}
if([Threading.Thread]::CurrentThread.GetApartmentState()-ne 'STA'){throw 'Run with pwsh -STA'}
$App=[IO.Path]::GetFullPath($App);$FixtureRoot=[IO.Path]::GetFullPath($FixtureRoot)
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([char]92,[char]47)+'\'
if(!$FixtureRoot.StartsWith($root,[StringComparison]::OrdinalIgnoreCase)-or(Test-Path $FixtureRoot)-or $App.StartsWith($FixtureRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unused fixture directory required'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $profile 'settings.json'
$corePath=Join-Path $App 'Ouzen.Desktop.Core.exe'
if((Test-Path $profile) -or (Get-Process OuzenDesktop,Ouzen.Desktop.UI,Ouzen.Desktop.Core,pecofence -ErrorAction SilentlyContinue)){throw 'Unused profile required'}
$uiPath=Join-Path $App 'Ouzen.Desktop.UI.exe';$launcherPath=Join-Path $App 'OuzenDesktop.exe'
foreach($identity in @(@{path=$corePath;hash=$ExpectedCoreSHA256},@{path=$uiPath;hash=$ExpectedUiSHA256},@{path=$launcherPath;hash=$ExpectedLauncherSHA256})){
 if(!(Test-Path -LiteralPath $identity.path)-or(Get-FileHash -LiteralPath $identity.path -Algorithm SHA256).Hash-ine$identity.hash){throw 'Exact candidate hash mismatch'}
}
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
 [StructLayout(LayoutKind.Sequential)] public struct Placement { public uint Length,Flags,ShowCmd;public Point Min,Max;public Rect Normal; }
 [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement p);
 [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref Placement p);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 public static Placement Position(IntPtr h){var p=new Placement();p.Length=(uint)Marshal.SizeOf(typeof(Placement));if(!GetWindowPlacement(h,ref p))throw new InvalidOperationException("Cannot snapshot fixture window placement");return p;}
 public static bool Minimize(IntPtr h){return ShowWindowAsync(h,6);}
 public static bool Restore(IntPtr h,Placement p){return SetWindowPlacement(h,ref p);}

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

Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class StripAudioQa {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum {
  [PreserveSig]int EnumAudioEndpoints(int flow,uint mask,out IntPtr collection);
  [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice {
  [PreserveSig]int Activate(ref Guid iid,uint clsctx,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object value);
 }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume {
  [PreserveSig]int RegisterControlChangeNotify(IntPtr p);
  [PreserveSig]int UnregisterControlChangeNotify(IntPtr p);
  [PreserveSig]int GetChannelCount(out uint count);
  [PreserveSig]int SetMasterVolumeLevel(float level,IntPtr context);
  [PreserveSig]int SetMasterVolumeLevelScalar(float level,IntPtr context);
  [PreserveSig]int GetMasterVolumeLevel(out float level);
  [PreserveSig]int GetMasterVolumeLevelScalar(out float level);
  [PreserveSig]int SetChannelVolumeLevel(uint channel,float level,IntPtr context);
  [PreserveSig]int SetChannelVolumeLevelScalar(uint channel,float level,IntPtr context);
  [PreserveSig]int GetChannelVolumeLevel(uint channel,out float level);
  [PreserveSig]int GetChannelVolumeLevelScalar(uint channel,out float level);
  [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);
  [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
 }
 public static float[] Read(){
  IEnum e=null;IDevice d=null;object o=null;
  try{
   e=(IEnum)(new Enumerator()); if(e.GetDefaultAudioEndpoint(0,1,out d)<0||d==null)return null;
   var iid=typeof(IVolume).GUID;if(d.Activate(ref iid,23,IntPtr.Zero,out o)<0||o==null)return null;
   var v=(IVolume)o;float level;bool mute;
   if(v.GetMasterVolumeLevelScalar(out level)<0||v.GetMute(out mute)<0)return null;
   return new[]{level,mute?1f:0f};
  }catch(COMException){return null;}finally{if(o!=null)Marshal.FinalReleaseComObject(o);if(d!=null)Marshal.FinalReleaseComObject(d);if(e!=null)Marshal.FinalReleaseComObject(e);}
 }
 public static void Restore(float level,bool mute){
  IEnum e=null;IDevice d=null;object o=null;
  try{e=(IEnum)(new Enumerator());Marshal.ThrowExceptionForHR(e.GetDefaultAudioEndpoint(0,1,out d));
   var iid=typeof(IVolume).GUID;Marshal.ThrowExceptionForHR(d.Activate(ref iid,23,IntPtr.Zero,out o));var v=(IVolume)o;
   Marshal.ThrowExceptionForHR(v.SetMasterVolumeLevelScalar(level,IntPtr.Zero));Marshal.ThrowExceptionForHR(v.SetMute(mute,IntPtr.Zero));
  }finally{if(o!=null)Marshal.FinalReleaseComObject(o);if(d!=null)Marshal.FinalReleaseComObject(d);if(e!=null)Marshal.FinalReleaseComObject(e);}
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
function Capture-Ownership([IntPtr]$h,[uint32]$ownerPid){
 if(![DesktopDockQa]::IsWindow($h)-or![DesktopDockQa]::IsWindowVisible($h)-or[DesktopDockQa]::Pid($h)-ne$ownerPid-or[DesktopDockQa]::Topmost($h)-or![DesktopDockQa]::DesktopForeground()){return $false}
 foreach($fx in @(.25,.5,.75)){foreach($fy in @(.25,.5,.75)){
  $p=RectPoint $h $fx $fy
  if(![DesktopDockQa]::PointOwned($h,$p.X,$p.Y)){return $false}
 }}
 return $true
}
# R3 logs conclusively identify one non-foreground packaged runner Terminal
# obscuring six of nine real dock points while Progman owns foreground.
# Use exactly the same narrow identity/restore policy as the collection
# fixture; no z-order manipulation, offscreen capture, or arbitrary hide.
$script:terminalFixture=$null
function Terminal-Identity([IntPtr]$window){
 if(!$window-or[DesktopDockQa]::Root($window)-ne$window-or[DesktopDockQa]::Class($window)-cne'CASCADIA_HOSTING_WINDOW_CLASS'){return $null}
 $windowPid=[DesktopDockQa]::Pid($window);if(!$windowPid){return $null}
 try{
  $process=Get-Process -Id ([int]$windowPid) -ErrorAction Stop
  if($process.ProcessName-ine'WindowsTerminal'-or$process.SessionId-ne(Get-Process -Id $PID).SessionId){return $null}
  $image=[DesktopDockQa]::ProcessPath($windowPid)
  if(!$image){return $null};$image=[IO.Path]::GetFullPath($image);$package=[IO.Path]::GetDirectoryName($image)
  if([IO.Path]::GetFileName($image)-ine'WindowsTerminal.exe'-or[IO.Path]::GetDirectoryName($package)-ine(Join-Path $env:ProgramFiles 'WindowsApps')-or
     [IO.Path]::GetFileName($package)-notmatch '^Microsoft\.WindowsTerminal(?:Preview)?_[0-9.]+_(?:x64|neutral)__8wekyb3d8bbwe$'){return $null}
  $created=[DesktopDockQa]::CreationFileTime($windowPid)
  return [pscustomobject]@{Window=$window;ProcessId=$windowPid;Image=$image;CreationFileTime=$created}
 }catch{return $null}
}
function Restore-TerminalFixture{
 if(!$script:terminalFixture){return}
 $saved=$script:terminalFixture;$fresh=Terminal-Identity $saved.Identity.Window
 if(!$fresh-or$fresh.ProcessId-ne$saved.Identity.ProcessId-or$fresh.Image-ine$saved.Identity.Image-or$fresh.CreationFileTime-ne$saved.Identity.CreationFileTime){
  Write-Host 'Original disposable terminal identity no longer exists; no replacement window touched.';return
 }
 if(![DesktopDockQa]::Restore($fresh.Window,$saved.Placement)){throw 'Could not restore exact original disposable terminal placement'}
 Wait-For {
   $actual=[DesktopDockQa]::Position($fresh.Window)
   ![DesktopDockQa]::IsIconic($fresh.Window)-and$actual.ShowCmd-eq$saved.Placement.ShowCmd-and
   $actual.Normal.Left-eq$saved.Placement.Normal.Left-and$actual.Normal.Top-eq$saved.Placement.Normal.Top-and
   $actual.Normal.Right-eq$saved.Placement.Normal.Right-and$actual.Normal.Bottom-eq$saved.Placement.Normal.Bottom
 } 'Original verified terminal did not restore its exact placement' 6
 Write-Host "PASS restored exact original terminal placement HWND=$($fresh.Window) PID=$($fresh.ProcessId)"
}
function Expose-ControlStrip([IntPtr]$h,[uint32]$ownerPid){
 if(Capture-Ownership $h $ownerPid){return}
 if(![DesktopDockQa]::DesktopForeground()-or![DesktopDockQa]::IsWindowVisible($h)-or[DesktopDockQa]::Pid($h)-ne$ownerPid-or
   [DesktopDockQa]::Class($h)-cne'OuzenPanel'-or[DesktopDockQa]::Topmost($h)){return}
 $roots=[Collections.Generic.HashSet[IntPtr]]::new()
 foreach($fx in @(.25,.5,.75)){foreach($fy in @(.25,.5,.75)){
   $p=RectPoint $h $fx $fy;[void]$roots.Add([DesktopDockQa]::Root([DesktopDockQa]::At($p.X,$p.Y)))
 }}
 $foreign=@($roots|Where-Object {$_-ne$h})
 # Require actual owned dock points plus one and only one independently
 # verified Terminal obstruction; never minimize Explorer or another app.
 if($script:terminalFixture-or!$roots.Contains($h)-or$foreign.Count-ne1){return}
 $ob=[IntPtr]$foreign[0];$identity=Terminal-Identity $ob
 if(!$identity-or![DesktopDockQa]::IsWindowVisible($ob)-or[DesktopDockQa]::IsIconic($ob)){return}
 $placement=[DesktopDockQa]::Position($ob)
 if($placement.ShowCmd-notin@(1,3)){throw 'Obscuring terminal not normal/maximized; refusing minimize'}
 $script:terminalFixture=[pscustomobject]@{Identity=$identity;Placement=$placement}
 Write-Host "Temporarily minimize sole verified runner terminal occluding native dock HWND=$ob PID=$($identity.ProcessId) image=$($identity.Image)"
 if(![DesktopDockQa]::Minimize($ob)){throw 'Normal terminal minimize request not accepted'}
 Wait-For {[DesktopDockQa]::IsIconic($ob)} 'Exact terminal did not actually minimize' 6
 $null=Desktop
}
function Capture([string]$name,[IntPtr]$h,[uint32]$ownerPid){
 # The core starts non-activating; the first visible HWND can precede its
 # layered surface showing at the desktop z-order. Reconfirm real Explorer
 # foreground and wait for all nine original physical hit points, never
 # reposition/raise the dock or capture an obscured window.
 if(![DesktopDockQa]::DesktopForeground()){$null=Desktop}
 Expose-ControlStrip $h $ownerPid
 try{
   Wait-For {Capture-Ownership $h $ownerPid} "Actual owned surface did not settle for $name" 15
 }catch{
   $r=[DesktopDockQa]::Bounds($h);$fg=[DesktopDockQa]::Root([DesktopDockQa]::GetForegroundWindow())
   Write-Host "Capture diagnostics $name HWND=$h bounds=$($r.Left),$($r.Top),$($r.Right),$($r.Bottom) owner=$ownerPid foreground=$fg class=$([DesktopDockQa]::Class($fg)) pid=$([DesktopDockQa]::Pid($fg)) desktop=$([DesktopDockQa]::DesktopForeground())"
   foreach($fx in @(.25,.5,.75)){foreach($fy in @(.25,.5,.75)){
     $p=RectPoint $h $fx $fy;$hit=[DesktopDockQa]::Root([DesktopDockQa]::At($p.X,$p.Y))
     Write-Host "Capture hit ($($p.X),$($p.Y)) HWND=$hit class=$([DesktopDockQa]::Class($hit)) pid=$([DesktopDockQa]::Pid($hit))"
   }}
   throw
 }
 $r=[DesktopDockQa]::Bounds($h)
 $bmp=[Drawing.Bitmap]::new($r.Width,$r.Height);$g=[Drawing.Graphics]::FromImage($bmp)
 try{
   $dc=$g.GetHdc()
   try{[DesktopDockQa]::CaptureToHdc($dc,$r.Left,$r.Top,$r.Width,$r.Height)}finally{$g.ReleaseHdc($dc)}
   if(!(Capture-Ownership $h $ownerPid)){throw "Actual surface ownership changed during capture: $name"}
   $bmp.Save((Join-Path $FixtureRoot ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 }finally{$g.Dispose();$bmp.Dispose()}
}
function Desktop {
 $d=[DesktopDockQa]::DesktopHost()
 if(!$d-or [DesktopDockQa]::Pid($d)-ne[DesktopDockQa]::Pid([DesktopDockQa]::GetShellWindow())){throw 'Actual Explorer desktop host unavailable'}
 $null=[DesktopDockQa]::SetForegroundWindow($d)
 Start-Sleep -Milliseconds 150
 if(![DesktopDockQa]::DesktopForeground()){
   $r=[DesktopDockQa]::Work()
   foreach($fx in @(.35,.65,.50,.25,.75)){foreach($fy in @(.35,.55,.25)){
      $x=$r.Left+[int]($r.Width*$fx);$y=$r.Top+[int]($r.Height*$fy)
      if([DesktopDockQa]::PointOwned($d,$x,$y)){
        $null=[DesktopDockQa]::ClickAtOwned($d,$x,$y);Start-Sleep -Milliseconds 150
        if([DesktopDockQa]::DesktopForeground()){break}
      }
   };if([DesktopDockQa]::DesktopForeground()){break}}
 }
 if(![DesktopDockQa]::DesktopForeground()){throw 'Cannot establish real Explorer desktop foreground'}
 return $d
}

function Stop-Core {
 if($engine-and!$engine.HasExited){
  $h=[DesktopDockQa]::FindWindowW('Ouzen.Desktop.Engine','Ouzen Engine')
  if([DesktopDockQa]::Pid($h)-ne$engine.Id-or[DesktopDockQa]::ProcessPath([uint32]$engine.Id)-ine$corePath){throw 'Unsafe candidate shutdown'}
  $null=[DesktopDockQa]::PostMessageW($h,16,[IntPtr]::Zero,[IntPtr]::Zero)
  if(!$engine.WaitForExit(15000)-or$engine.ExitCode-ne0){throw 'Native candidate normal exit failed'}
 }
}
function Click-Cell([IntPtr]$h,[int[]]$widths,[int]$index) {
 $r=[DesktopDockQa]::Bounds($h);$dpi=[DesktopDockQa]::GetDpiForWindow($h)/96.0
 $px=@($widths|ForEach-Object{[int][Math]::Floor($_*$dpi+.5)})
 $sum=($px|Measure-Object -Sum).Sum;$before=0
 for($i=0;$i-lt$index;$i++){$before+=$px[$i]}
 $x=$r.Right-[int][Math]::Round(4*$dpi)-$sum+$before+[int]($px[$index]/2);$y=$r.Top+[int]($r.Height/2)
 if(![DesktopDockQa]::PointOwned($h,$x,$y)-or![DesktopDockQa]::ClickAtOwned($h,$x,$y)){throw "Actual owned control-strip cell $index not clickable"}
}
$audioOriginal=$null;$openedExplorer=[IntPtr]::Zero;$uiProcess=$null
try{
 New-Item -ItemType Directory -Path $profile,$FixtureRoot|Out-Null
 $pins=@((Join-Path $env:WINDIR 'System32\notepad.exe'),(Join-Path $env:WINDIR 'explorer.exe'),(Join-Path $env:WINDIR 'System32\control.exe'))
 $pinHashes=@{};foreach($pin in $pins){if(!(Test-Path -LiteralPath $pin)){throw 'Actual pinned executable unavailable'};$pinHashes[$pin]=(Get-FileHash -LiteralPath $pin).Hash}
 $audioOriginal=[StripAudioQa]::Read()
 if($null-eq$audioOriginal){Write-Host 'No actual audio endpoint available: disabled volume state only; no volume-change claim.'}
 $modes=@(
   @{mode='off';style='keycaps';name='DockStyle-Keycaps';widths=@();bg='#25272D';fg='#F4F5F7'},
   @{mode='off';style='ember';name='DockStyle-Ember';widths=@();bg='#D96B24';fg='#FFFFFF'},
   @{mode='off';style='prism';name='DockStyle-Prism';widths=@();bg='#ECA2B8';fg='#22243A'},
   @{mode='system';style='keycaps';name='ControlStrip-System-Keycaps';widths=@(44,56,44,44,76,76);bg='#25272D';fg='#F4F5F7'},
   @{mode='media';style='ember';name='ControlStrip-Media-Ember';widths=@(42,42,42,44,56,44,44);bg='#D96B24';fg='#FFFFFF'},
   @{mode='colorful';style='prism';name='ControlStrip-Colorful-Prism';widths=@(76,76,76,76,76,76);bg='#ECA2B8';fg='#22243A'}
 )
 foreach($case in $modes){
  $null=Desktop
  $data=@{schema=1;lang=$Language;profile='desktop';automatic=$false;githubUpdates=$false;tray=$true;confirmExit=$false;quality='high';reduce=$true;walls=@{};widgets=@();rules=@();groups=@();docks=@(@{
   id='control-strip-fixture';type='dock';name='QA Control Strip';enabled=$true;desktopOnly=$true;replaceBar=$false;side='bottom';edge=16;icon=44;spacing=12;radius=12;opacity=100;style=$case.style;controlStrip=$case.mode;bg=$case.bg;fg=$case.fg;running=$false;indicator=$false;labels=$false;zoom=$false;quickSearch=$false;showClock=($case.mode-eq'off');clock12=$false;items=$pins})}
  $data|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $settings -Encoding utf8NoBOM
  $engine=Start-Process $corePath -ArgumentList '--background' -PassThru
  Wait-For {if($engine.HasExited){throw "Core exited ($($engine.ExitCode))"};[DesktopDockQa]::ProcessPath([uint32]$engine.Id)-ieq$corePath-and@(Owned 'OuzenPanel').Count-eq1} 'Actual control strip missing' 25
  # Startup can briefly reselect a shell or console foreground. Make a real
  # desktop action again after readiness, then allow the desktop-only poll.
  $null=Desktop
  Wait-For {@(Owned 'OuzenPanel').Count-eq1-and[DesktopDockQa]::DesktopForeground()} 'Actual dock not visible on Explorer desktop'
  $dock=Dock;$r=[DesktopDockQa]::Bounds($dock);$dpi=[DesktopDockQa]::GetDpiForWindow($dock)/96.0
  $stripWidth=0;if($case.widths.Count){$stripWidth=($case.widths|ForEach-Object{[int][Math]::Floor($_*$dpi+.5)}|Measure-Object -Sum).Sum}
  $clockWidth=if($case.mode-eq'off'){[int][Math]::Round(88*$dpi)}else{0}
  $expected=$pins.Count*([int][Math]::Round(44*$dpi)+[int][Math]::Round(12*$dpi))+[int][Math]::Round(16*$dpi)+$stripWidth+$clockWidth
  if([Math]::Abs($r.Width-$expected)-gt3 -or [DesktopDockQa]::Topmost($dock)){throw "Actual strip geometry/desktop-only mismatch: $($case.mode), $($r.Width) vs $expected"}
  Capture $case.name $dock ([uint32]$engine.Id)
  if((State).lang-cne$Language){throw 'Actual localized persisted profile differs'}
  if($case.mode-eq'off'){
   Write-Host "PASS standalone actual $Language $($case.style) dock face with three existing app shortcuts and local clock, no control strip"
  }elseif($case.mode-eq'system'){
   if($null-ne$audioOriginal){
    $before=[StripAudioQa]::Read();if($null-eq$before){throw 'Actual endpoint disappeared'}
    $up=$before[0]-lt.94;$index=if($up){2}else{0};Click-Cell $dock $case.widths $index
    Wait-For {$v=[StripAudioQa]::Read();$null-ne$v-and[math]::Abs($v[0]-$before[0])-gt.02 -and (($up-and$v[0]-gt$before[0])-or(!$up-and$v[0]-lt$before[0]))} 'Actual system volume button did not change endpoint'
    $before=[StripAudioQa]::Read();Click-Cell $dock $case.widths 3
    Wait-For {$v=[StripAudioQa]::Read();$null-ne$v-and$v[1]-ne$before[1]} 'Actual mute did not change endpoint'
    [StripAudioQa]::Restore($audioOriginal[0],$audioOriginal[1])
    Write-Host 'PASS physical dock volume and mute changed actual default multimedia endpoint and original restored'
   }
   $explorerPid=[DesktopDockQa]::Pid([DesktopDockQa]::GetShellWindow())
   $existing=[DesktopDockQa]::Owned($explorerPid,'CabinetWClass',$true)
   Click-Cell $dock $case.widths 5
   Wait-For {$f=[DesktopDockQa]::Root([DesktopDockQa]::GetForegroundWindow());[DesktopDockQa]::Class($f)-eq'CabinetWClass' -and $f-notin$existing} 'Native Explorer shortcut did not open a new real Explorer window'
   $openedExplorer=[DesktopDockQa]::Root([DesktopDockQa]::GetForegroundWindow())
   Wait-For {@(Owned 'OuzenPanel').Count-eq0} 'Desktop-only control strip over active Explorer'
   if([DesktopDockQa]::Class($openedExplorer)-ne'CabinetWClass'-or $openedExplorer-in$existing){throw 'Unsafe Explorer cleanup'}
   $null=[DesktopDockQa]::PostMessageW($openedExplorer,16,[IntPtr]::Zero,[IntPtr]::Zero)
   Wait-For {![DesktopDockQa]::IsWindow($openedExplorer)} 'Fixture-created Explorer window did not close'
   $openedExplorer=[IntPtr]::Zero; $null=Desktop
   Write-Host 'PASS physical Explorer shortcut opens actual new Explorer, strip hides over app'
  }elseif($case.mode-eq'media'){
   # Transport unavailable by design; pressing N/A must not navigate or mutate audio.
   $before=[StripAudioQa]::Read();Click-Cell $dock $case.widths 1;Start-Sleep -Milliseconds 400
   if(![DesktopDockQa]::DesktopForeground() -or @(Owned 'OuzenPanel').Count-ne1){throw 'Unavailable transport changed desktop state'}
   $after=[StripAudioQa]::Read()
   if($null-ne$before-and($null-eq$after-or[math]::Abs($before[0]-$after[0])-gt.001-or$before[1]-ne$after[1])){throw 'Unavailable transport changed audio'}
   if($null-ne$audioOriginal){
    $v=[StripAudioQa]::Read();$index=if($v[0]-lt.94){5}else{3};Click-Cell $dock $case.widths $index
    Wait-For {$n=[StripAudioQa]::Read();$null-ne$n-and[math]::Abs($n[0]-$v[0])-gt.02} 'Actual media strip volume button did not change endpoint'
    [StripAudioQa]::Restore($audioOriginal[0],$audioOriginal[1])
   }
   Write-Host 'PASS media strip disabled unavailable transport; real endpoint volume tested when present'
  }else{
   # Physical launch from desktop dock: first a cold managed route, then
   # reuse the same actual full UI across the other five colorful controls.
   # Verify the selected localized nav state and real page content, not
   # an icon+label combination or a collapsed Undo control.
   $routes=@(
     @{index=3;id='files';marker='Ouzen.Files.Address1';en='File Manager';ar='مدير الملفات';more=$false},
     @{index=4;id='monitor';marker='Ouzen.Monitor.Metric.cpu';en='System Monitor';ar='مراقبة النظام';more=$true},
     @{index=5;id='themes';marker='Ouzen.Theme.OpenAppearance';en='Themes';ar='الثيمات';more=$true},
     @{index=0;id='home';marker='Ouzen.Home.DesktopPreview';en='';ar='';more=$false},
     @{index=1;id='walls';marker='';en='Wallpapers';ar='الخلفيات';more=$false},
     @{index=2;id='widgets';marker='Ouzen.Widgets.Studio';en='Widgets';ar='الويدجت';more=$false}
   )
   $openedId=0
   foreach($routeCase in $routes){
    if($openedId){
     if(!$uiProcess-or$uiProcess.HasExited-or$uiProcess.Id-ne$openedId-or[DesktopDockQa]::ProcessPath([uint32]$openedId)-ine$uiPath){throw 'Previously opened exact managed UI changed'}
     $uiProcess.Refresh();$window=$uiProcess.MainWindowHandle
     if(!$window-or[DesktopDockQa]::Pid($window)-ne$openedId){throw 'Exact managed main UI window missing'}
     $null=[DesktopDockQa]::ShowWindowAsync($window,6)
     Wait-For {[DesktopDockQa]::IsIconic($window)} 'Actual existing managed UI did not minimize'
     $null=Desktop
     Wait-For {@(Owned 'OuzenPanel').Count-eq1-and[DesktopDockQa]::DesktopForeground()} 'Desktop-only dock did not reappear for existing UI route'
     $dock=Dock;Expose-ControlStrip $dock ([uint32]$engine.Id)
     Wait-For {Capture-Ownership $dock ([uint32]$engine.Id)} 'Exact dock unavailable for existing UI shortcut'
    }
    Click-Cell $dock $case.widths $routeCase.index
    $navId=if($routeCase.more){'Ouzen.Nav.More'}else{'Ouzen.Nav.'+$routeCase.id}
    $navMatch=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$navId)
    $title=if($Language-eq'ar'){$routeCase.ar}else{$routeCase.en}
    $titleMatch=if($title){[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$title)}else{$null}
    $contentMatch=if($routeCase.marker){[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$routeCase.marker)}else{$null}
    $currentStatus=if($Language-eq'ar'){'الصفحة الحالية'}else{'Current page'}
    Wait-For {
      $script:uiProcess=Get-Process 'Ouzen.Desktop.UI' -ErrorAction SilentlyContinue | Where-Object {[DesktopDockQa]::ProcessPath([uint32]$_.Id)-ieq$uiPath} | Select-Object -First 1
      if(!$script:uiProcess){return $false}
      if($openedId-and$script:uiProcess.Id-ne$openedId){throw 'Colorful shortcut created a second managed process'}
      foreach($h in [DesktopDockQa]::Owned([uint32]$script:uiProcess.Id,'',$true)){
        try{
          if([DesktopDockQa]::IsIconic($h)){continue}
          $el=[System.Windows.Automation.AutomationElement]::FromHandle($h)
          $nav=$el.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$navMatch)
          if(!$nav-or$nav.Current.ProcessId-ne$script:uiProcess.Id-or$nav.Current.ItemStatus-cne$currentStatus){continue}
          if($titleMatch-and!$el.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$titleMatch)){continue}
          if($contentMatch-and!$el.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$contentMatch)){continue}
          return $true
        }catch{}
      }
      return $false
    } "Actual colorful shortcut route did not open the real selected page: $($routeCase.id) ($Language)" 65
    if(!$openedId){$openedId=$uiProcess.Id}
    Wait-For {@(Owned 'OuzenPanel').Count-eq0} "Desktop-only strip over actual opened Ouzen UI: $($routeCase.id)"
    Write-Host "PASS physical colorful shortcut real localized page $($routeCase.id), exact managed process $openedId"
   }
   $null=$uiProcess.CloseMainWindow();$null=$uiProcess.WaitForExit(2000)
  }
  foreach($pin in $pins){if((Get-FileHash -LiteralPath $pin).Hash-ne$pinHashes[$pin]){throw 'Control strip altered existing executable'}}
  if(((State).docks[0].items-join '|')-cne($pins-join '|')){throw 'Control strip altered existing shortcuts'}
  Stop-Core
  Write-Host "PASS actual $($case.mode) / $($case.style) composited capture and preserved existing shortcuts"
 }
}finally{
 try{if($null-ne$audioOriginal){[StripAudioQa]::Restore($audioOriginal[0],$audioOriginal[1]);$a=[StripAudioQa]::Read();if($null-eq$a-or[math]::Abs($a[0]-$audioOriginal[0])-gt.01-or$a[1]-ne$audioOriginal[1]){throw 'Original endpoint state restore failed'}}}
 finally{
  try{if($openedExplorer-ne[IntPtr]::Zero-and[DesktopDockQa]::IsWindow($openedExplorer)-and[DesktopDockQa]::Class($openedExplorer)-eq'CabinetWClass'){$null=[DesktopDockQa]::PostMessageW($openedExplorer,16,[IntPtr]::Zero,[IntPtr]::Zero)}
      if($uiProcess-and!$uiProcess.HasExited-and[DesktopDockQa]::ProcessPath([uint32]$uiProcess.Id)-ieq(Join-Path $App 'Ouzen.Desktop.UI.exe')){$null=$uiProcess.CloseMainWindow();$null=$uiProcess.WaitForExit(2000)}
      Stop-Core
  }finally{
    try{Restore-TerminalFixture}
    finally{$null=[DesktopDockQa]::SetCursorPos($cursor.X,$cursor.Y);$null=[DesktopDockQa]::SetThreadDpiAwarenessContext($dpiPrior)}
  }
 }
}
