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
  if(!$shellPid){throw 'Hosted limitation: no ordinary desktop shell available for safe fixture launch'}
  $shell=Get-Process -Id $shellPid
  $expectedShell=Join-Path $env:windir 'explorer.exe'
  if($shell.Path -ine $expectedShell -or ![OuzenLayoutProbe]::Ordinary($shell)){throw 'Hosted limitation: exact desktop Explorer shell is elevated, not same user/session, or unavailable'}
  foreach($p in @($p1,$p2)){
   $p.Refresh()
   if($p.HasExited -or $p.Path -ine $exe -or !($p.MainWindowTitle -in @($one,$other)) -or !$p.CloseMainWindow() -or !$p.WaitForExit(5000)){throw 'Refusing to replace non-verified fixture process'}
  }
  # No credentials, runas, impersonation or product access-control bypass.
  # Standard Explorer open operation; verify its child independently.
  $launch=New-Object -ComObject Shell.Application
  try{
   $launch.ShellExecute($exe,('"'+$one+'" 0'),$folder,'open',1)
   $launch.ShellExecute($exe,('"'+$other+'" 340'),$folder,'open',1)
  }finally{[void][Runtime.InteropServices.Marshal]::ReleaseComObject($launch)}
  $deadline=[DateTime]::UtcNow.AddSeconds(30)
  do{
   $candidates=@(Get-Process -Name 'OuzenLayoutFixture' -ErrorAction SilentlyContinue | Where-Object {$_.Path -ieq $exe})
   $p1=@($candidates|Where-Object {$_.MainWindowTitle -ceq $one})|Select-Object -First 1
   $p2=@($candidates|Where-Object {$_.MainWindowTitle -ceq $other})|Select-Object -First 1
   if($candidates.Count -eq 2 -and $p1 -and $p2){break}
   Start-Sleep -Milliseconds 300
  }while([DateTime]::UtcNow -lt $deadline)
  if($candidates.Count -ne 2 -or !$p1 -or !$p2 -or $p1.Id -eq $p2.Id){throw 'Normal Explorer open did not create two exact synthetic windows'}
  foreach($p in @($p1,$p2)){
   Write-Host ('Explorer-open exact synthetic fixture: '+[OuzenLayoutProbe]::Describe($p,$p.MainWindowHandle))
   if(![OuzenLayoutProbe]::Ordinary($p)){throw 'Hosted limitation: normal Explorer open did not yield ordinary fixture token'}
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
