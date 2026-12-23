# Windows PowerShell 5.1 disposable native geometry acceptance. No real app windows moved.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Disposable hosted interactive runner only'}
$folder=Join-Path $env:RUNNER_TEMP ('Ouzen-layout-native-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder|Out-Null
$exe=Join-Path $folder 'OuzenLayoutFixture.exe'
$one='Ouzen layout selected '+[Guid]::NewGuid().ToString('N')
$other='Ouzen layout untouched '+[Guid]::NewGuid().ToString('N')
Add-Type -TypeDefinition @'
using System;
using System.Windows.Forms;
using System.Drawing;
public static class Fixture {
 [STAThread] public static void Main(string[] args) {
   var w=new Form();w.Text=args[0];w.StartPosition=FormStartPosition.Manual;
   var area=Screen.PrimaryScreen.WorkingArea;
   w.Bounds=new Rectangle(area.Left+80+int.Parse(args[1]),area.Top+80,300,200);
   Application.Run(w);
 }
}
'@ -ReferencedAssemblies System.Windows.Forms,System.Drawing -OutputAssembly $exe -OutputType WindowsApplication
# Pure diagnostic for the two exact owned fixtures only; no product guard bypass.
Add-Type @'
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
public static class OuzenLayoutProbe {
 [DllImport("advapi32.dll",SetLastError=true)]
 static extern bool OpenProcessToken(IntPtr handle,uint access,out SafeAccessTokenHandle token);
 [DllImport("advapi32.dll",SetLastError=true)]
 static extern bool GetTokenInformation(SafeAccessTokenHandle token,int kind,out int value,int size,out int returned);
 [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("advapi32.dll",SetLastError=true,EntryPoint="GetTokenInformation")]
 static extern bool GetLinkedToken(SafeAccessTokenHandle token,int kind,out IntPtr value,int size,out int returned);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup {
  public int cb; public string reserved,desktop,title;
  public int x,y,xSize,ySize,xChars,yChars,fill,flags;
  public short show,cbReserved2; public IntPtr reserved2,stdIn,stdOut,stdErr;
 }
 [StructLayout(LayoutKind.Sequential)] struct ProcInfo {public IntPtr process,thread;public uint pid,tid;}
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateProcessWithTokenW(SafeAccessTokenHandle token,uint logonFlags,string app,StringBuilder cmd,uint flags,IntPtr environment,string directory,ref Startup info,out ProcInfo result);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 static int TokenValue(SafeAccessTokenHandle token,int kind){
  int n,bytes;if(!GetTokenInformation(token,kind,out n,4,out bytes))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());return n;
 }
 public static uint LaunchOwnLinkedLimited(string exe,string folder,string title,int offset){
  if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")throw new InvalidOperationException("Disposable hosted fixture only");
  string parent=Path.GetFullPath(Environment.GetEnvironmentVariable("RUNNER_TEMP")).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  string path=Path.GetFullPath(exe),dir=Path.GetFullPath(folder);
  if(!dir.StartsWith(parent,StringComparison.OrdinalIgnoreCase)||Path.GetFileName(dir).IndexOf("Ouzen-layout-native-",StringComparison.Ordinal)!=0||
     path!=Path.Combine(dir,"OuzenLayoutFixture.exe")||!File.Exists(path)||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)||File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)||
     !System.Text.RegularExpressions.Regex.IsMatch(title,@"^Ouzen layout (selected|untouched) [0-9a-f]{32}$")||(offset!=0&&offset!=340))
   throw new InvalidOperationException("Refuse non-fixture executable/arguments");
  using(var current=Process.GetCurrentProcess())using(var self=WindowsIdentity.GetCurrent()){
   SafeAccessTokenHandle own;
   if(!OpenProcessToken(current.Handle,8,out own))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   using(own){
    int elevationType=TokenValue(own,18); // TokenElevationTypeFull=2; Default=1 means no linked token.
    if(elevationType!=2||TokenValue(own,20)!=1)throw new InvalidOperationException("Hosted limitation: current user has no full/limited UAC token pair; elevation type="+elevationType);
    IntPtr link;int bytes;
    if(!GetLinkedToken(own,19,out link,IntPtr.Size,out bytes)||link==IntPtr.Zero)
      throw new InvalidOperationException("Hosted limitation: current user's existing linked limited token unavailable (Win32 "+Marshal.GetLastWin32Error()+")");
    using(SafeAccessTokenHandle limited=new SafeAccessTokenHandle(link))using(var identity=new WindowsIdentity(limited.DangerousGetHandle())){
     if(identity.User.Value!=self.User.Value||TokenValue(limited,12)!=current.SessionId||TokenValue(limited,8)!=1||TokenValue(limited,18)!=3||TokenValue(limited,20)!=0)
       throw new InvalidOperationException("Refuse linked token that is not this same user's own ordinary primary token in the current session");
     var startup=new Startup();startup.cb=Marshal.SizeOf(typeof(Startup));startup.desktop="winsta0\\default";
     var command=new StringBuilder("\""+path+"\" \""+title+"\" "+offset);
     ProcInfo proc;
     // Only existing lower-privilege token. No token modification, privilege adjustment, password, elevation or user impersonation.
     if(!CreateProcessWithTokenW(limited,0,path,command,0,IntPtr.Zero,dir,ref startup,out proc))
       throw new InvalidOperationException("Hosted limitation: normal CreateProcessWithTokenW unavailable using existing same-user limited token (Win32 "+Marshal.GetLastWin32Error()+"); no privilege changes attempted");
     try{return proc.pid;}finally{CloseHandle(proc.thread);CloseHandle(proc.process);}
    }
   }
  }
 }
 public static uint ShellPid(){uint p;GetWindowThreadProcessId(GetShellWindow(),out p);return p;}
 public static bool Ordinary(Process p){
  SafeAccessTokenHandle t;
  if(!OpenProcessToken(p.Handle,8,out t))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  using(t)using(var id=new WindowsIdentity(t.DangerousGetHandle()))using(var self=WindowsIdentity.GetCurrent())using(var now=Process.GetCurrentProcess()){
   int elevated,bytes;
   if(!GetTokenInformation(t,20,out elevated,4,out bytes))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   return p.SessionId==now.SessionId&&id.User.Value==self.User.Value&&elevated==0;
  }
 }
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,uint attr,out int value,int size);
 public static string Describe(Process p,IntPtr hwnd) {
  SafeAccessTokenHandle t;
  if(!OpenProcessToken(p.Handle,8,out t))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  using(t)using(var id=new WindowsIdentity(t.DangerousGetHandle()))using(var self=WindowsIdentity.GetCurrent()){
   int elevated,bytes;
   if(!GetTokenInformation(t,20,out elevated,4,out bytes))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   int cloaked;int status=hwnd==IntPtr.Zero?-1:DwmGetWindowAttribute(hwnd,14,out cloaked,4);
   if(hwnd==IntPtr.Zero) return "PID="+p.Id+" session="+p.SessionId+" sameSid="+(id.User.Value==self.User.Value)+" elevated="+elevated;
   status=DwmGetWindowAttribute(hwnd,14,out cloaked,4);
   return "PID="+p.Id+" session="+p.SessionId+" sameSid="+(id.User.Value==self.User.Value)+" elevated="+elevated+" visible="+IsWindowVisible(hwnd)+" iconic="+IsIconic(hwnd)+" maximized="+IsZoomed(hwnd)+" owner="+GetWindow(hwnd,4)+" style="+GetWindowLongPtr(hwnd,-16).ToInt64().ToString("X")+" exStyle="+GetWindowLongPtr(hwnd,-20).ToInt64().ToString("X")+" cloakStatus="+status+" cloaked="+cloaked;
  }
 }
}
'@
$p1=$null;$p2=$null
try{
 $p1=Start-Process -FilePath $exe -ArgumentList ('"'+$one+'" 0') -PassThru
 $p2=Start-Process -FilePath $exe -ArgumentList ('"'+$other+'" 340') -PassThru
 $until=(Get-Date).AddSeconds(30)
 do{
  $p1.Refresh();$p2.Refresh()
  if($p1.MainWindowTitle -eq $one -and $p2.MainWindowTitle -eq $other){break}
  Start-Sleep -Milliseconds 300
 }while((Get-Date)-lt $until)
 if($p1.MainWindowTitle -ne $one -or $p2.MainWindowTitle -ne $other){throw 'Exact native fixture windows did not open'}
 if($p1.Path -ine $exe -or $p2.Path -ine $exe -or $p1.Id -eq $p2.Id){throw 'Exact fixture process identity changed'}
 Write-Host ('Native window-layout runner token: '+[OuzenLayoutProbe]::Describe((Get-Process -Id $PID),[IntPtr]::Zero))
 foreach($p in @($p1,$p2)){
  Write-Host ('Exact synthetic native fixture: '+[OuzenLayoutProbe]::Describe($p,$p.MainWindowHandle))
 }
 # Product only manipulates ordinary same-user windows. If hosted runner
 # launches its fixtures elevated, try normal Explorer ShellExecute ONLY
 # when the existing desktop shell itself has a verified ordinary token.
 if(![OuzenLayoutProbe]::Ordinary($p1) -or ![OuzenLayoutProbe]::Ordinary($p2)){
  Write-Host 'Direct fixture launch was not ordinary; checking existing same-session Explorer shell'
  $shellPid=[OuzenLayoutProbe]::ShellPid()
  $ordinaryShell=$false
  if($shellPid){
   try{$shell=Get-Process -Id $shellPid;$ordinaryShell=$shell.Path -ieq (Join-Path $env:windir 'explorer.exe') -and [OuzenLayoutProbe]::Ordinary($shell)}
   catch{Write-Host 'Desktop shell token unavailable for normal Explorer open'}
  }
  foreach($p in @($p1,$p2)){
   $p.Refresh()
   if($p.HasExited -or $p.Path -ine $exe -or !($p.MainWindowTitle -in @($one,$other)) -or !$p.CloseMainWindow() -or !$p.WaitForExit(5000)){throw 'Refusing to replace non-verified fixture process'}
  }
  # No credentials, runas, impersonation or product access-control bypass.
  # Standard Explorer open operation; verify its child independently.
  $expectedPids=@()
  if($ordinaryShell){
   $launch=New-Object -ComObject Shell.Application
   try{
    $launch.ShellExecute($exe,('"'+$one+'" 0'),$folder,'open',1)
    $launch.ShellExecute($exe,('"'+$other+'" 340'),$folder,'open',1)
   }finally{[void][Runtime.InteropServices.Marshal]::ReleaseComObject($launch)}
  }else{
   Write-Host 'Ordinary Explorer unavailable; checking only current user own existing UAC limited token'
   $expectedPids+= [OuzenLayoutProbe]::LaunchOwnLinkedLimited($exe,$folder,$one,0)
   $p1=Get-Process -Id $expectedPids[0] # retained for exact cleanup even if second launch fails
   $expectedPids+= [OuzenLayoutProbe]::LaunchOwnLinkedLimited($exe,$folder,$other,340)
   $p2=Get-Process -Id $expectedPids[1]
  }
  $deadline=[DateTime]::UtcNow.AddSeconds(30)
  do{
   $candidates=@(Get-Process -Name 'OuzenLayoutFixture' -ErrorAction SilentlyContinue | Where-Object {$_.Path -ieq $exe})
   $p1=@($candidates|Where-Object {$_.MainWindowTitle -ceq $one})|Select-Object -First 1
   $p2=@($candidates|Where-Object {$_.MainWindowTitle -ceq $other})|Select-Object -First 1
   if($candidates.Count -eq 2 -and $p1 -and $p2){break}
   Start-Sleep -Milliseconds 300
  }while([DateTime]::UtcNow -lt $deadline)
  if($candidates.Count -ne 2 -or !$p1 -or !$p2 -or $p1.Id -eq $p2.Id){throw 'Normal Explorer open did not create two exact synthetic windows'}
  if($expectedPids.Count -and ($p1.Id -ne $expectedPids[0] -or $p2.Id -ne $expectedPids[1])){throw 'Exact limited-token child PID differs'}
  foreach($p in @($p1,$p2)){
   Write-Host ('Ordinary-launch exact synthetic fixture: '+[OuzenLayoutProbe]::Describe($p,$p.MainWindowHandle))
   if(![OuzenLayoutProbe]::Ordinary($p)){throw 'Hosted limitation: lower-privilege fixture launch did not yield ordinary token'}
  }
 }
 & dotnet run --project (Join-Path $PSScriptRoot 'WindowLayoutFixtures/WindowLayoutFixtures.csproj') -c Release -- --native $exe $one $other
 if($LASTEXITCODE -ne 0){throw 'Native fixture failed'}
}finally{
 # Close only the two exact disposable test processes created above.
 foreach($p in @($p1,$p2)){
  if($p){try{$p.Refresh();if(!$p.HasExited -and $p.Path -eq $exe){$p.CloseMainWindow()|Out-Null;if(!$p.WaitForExit(5000)){throw 'Fixture did not close'}}}catch{Write-Warning $_}}
 }
 if((!$p1 -or $p1.HasExited) -and (!$p2 -or $p2.HasExited)){Remove-Item -LiteralPath $folder -Recurse -Force}
}
