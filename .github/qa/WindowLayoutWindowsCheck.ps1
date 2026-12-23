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
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,uint attr,out int value,int size);
 public static int Elevation(Process p){
  SafeAccessTokenHandle t;
  if(!OpenProcessToken(p.Handle,8,out t))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  using(t)using(var id=new WindowsIdentity(t.DangerousGetHandle()))using(var self=WindowsIdentity.GetCurrent())using(var current=Process.GetCurrentProcess()){
   if(id.User.Value!=self.User.Value||p.SessionId!=current.SessionId)throw new InvalidOperationException("Refuse fixture outside current user/session");
   int elevated,bytes;if(!GetTokenInformation(t,20,out elevated,4,out bytes))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   return elevated;
  }
 }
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
 $project=Join-Path $PSScriptRoot 'WindowLayoutFixtures/WindowLayoutFixtures.csproj'
 $service=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../Ouzen.Desktop.WindowLayouts/WindowLayoutService.cs'))
 if((Get-FileHash -LiteralPath $service -Algorithm SHA256).Hash.ToLowerInvariant() -cne '307da8918b4e87a33c5b0a66edb561676f22ec43ae86a1bf3ae11158af19b06d'){throw 'Exact reviewed product WindowLayoutService source differs'}
 $e1=[OuzenLayoutProbe]::Elevation($p1);$e2=[OuzenLayoutProbe]::Elevation($p2)
 if($e1 -eq 0 -and $e2 -eq 0){
  & dotnet run --project $project -c Release -- --native $exe $one $other
  if($LASTEXITCODE -ne 0){throw 'Native fixture failed'}
 }elseif($e1 -eq 1 -and $e2 -eq 1){
  # Retain all existing pure positive geometry tests against exact product source.
  & dotnet run --project $project -c Release
  if($LASTEXITCODE -ne 0){throw 'Pure positive window layout fixture failed'}
  # The only actual windows involved are our two known elevated synthetic children.
  # Compile the *same* product service unchanged into a separate disposable negative fixture.
  $negative=Join-Path $folder 'Negative'
  New-Item -ItemType Directory -Path $negative|Out-Null
  $link=[Security.SecurityElement]::Escape($service)
  @"
<Project Sdk="Microsoft.NET.Sdk">
 <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework><UseWindowsForms>true</UseWindowsForms><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
 <ItemGroup><Compile Include="$link" Link="WindowLayoutService.cs"/></ItemGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $negative 'Negative.csproj') -Encoding UTF8
  @'
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using System.Windows.Forms;
using W=Ouzen.WindowLayouts.WindowLayoutService;
if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||args.Length!=5)throw new InvalidOperationException("Hosted negative fixture only");
string exe=Path.GetFullPath(args[0]);
if(!int.TryParse(args[1],out int first)||!int.TryParse(args[3],out int second)||first==second)throw new InvalidOperationException("Ambiguous fixture identity");
using var own=Process.GetCurrentProcess();using var self=WindowsIdentity.GetCurrent();
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);Console.WriteLine("PASS "+label);}
W.Window ReadExact(int pid,string title){
 using var p=Process.GetProcessById(pid);
 if(!string.Equals(p.MainModule?.FileName,exe,StringComparison.OrdinalIgnoreCase)||p.SessionId!=own.SessionId||p.MainWindowTitle!=title||p.MainWindowHandle==0)
  throw new InvalidOperationException("Wrong synthetic process/path/title/session");
 nint hwnd=p.MainWindowHandle;
 if(!Native.IsWindowVisible(hwnd)||Native.IsIconic(hwnd)||Native.IsZoomed(hwnd)||Native.GetWindow(hwnd,4)!=0||Native.GetWindowThreadProcessId(hwnd,out uint actual)==0||actual!=(uint)pid)
  throw new InvalidOperationException("Wrong synthetic native window");
 if(!Native.OpenProcessToken(p.SafeHandle,8,out var token))throw new InvalidOperationException("Synthetic token unavailable");
 using(token)using(var identity=new WindowsIdentity(token.DangerousGetHandle())){
  if(identity.User?.Value!=self.User?.Value||!Native.GetTokenInformation(token,20,out int elevated,4,out _)||elevated!=1)
   throw new InvalidOperationException("Both exact test processes must be same user/session and elevated");
 }
 if(!Native.GetWindowRect(hwnd,out W.Rect rect))throw new InvalidOperationException("Native geometry unavailable");
 var screen=Screen.FromHandle(hwnd);var a=screen.WorkingArea;var work=new W.Rect(a.Left,a.Top,a.Right,a.Bottom);
 if(W.Normalize(rect,work)==null)throw new InvalidOperationException("Synthetic window outside normal work area");
 return new(hwnd,(uint)pid,p.StartTime.ToUniversalTime().Ticks,exe,title,screen.DeviceName,rect,work);
}
var selected=ReadExact(first,args[2]);var untouched=ReadExact(second,args[4]);
var live=W.Discover();
Check(!live.Any(x=>x.Handle==selected.Handle||x.Handle==untouched.Handle||x.Pid==selected.Pid||x.Pid==untouched.Pid),"actual elevated synthetic HWNDs excluded from Discover");
var layout=W.Create("Elevated fixture refused","work",[selected]);
Check(W.Preview(layout).Length==0,"actual elevated synthetic window excluded from Preview");
var box=layout.Windows[0].Bounds;
double alternateX=box.X<.2?.4:.05;if(alternateX+box.Width>1)alternateX=0;
var intended=layout with{Windows=[layout.Windows[0] with {Bounds=box with {X=alternateX}}]};
var target=W.Denormalize(intended.Windows[0].Bounds,selected.Work)??throw new InvalidOperationException("Synthetic alternate placement invalid");
Check(target.Left!=selected.Bounds.Left,"synthetic negative placement differs from original geometry");
// Fabricated stale confirmation refers only to independently verified exact synthetic elevated HWND.
// Actual Restore refreshes discovery; no privileged window enters candidate set.
var result=W.Restore(intended,[new W.Match(selected,intended.Windows[0],target)]);
Check(result.Moved==0&&result.Skipped==1&&result.UndoEntries.Length==0,"actual Restore refuses elevated stale synthetic confirmation");
var undo=W.UndoLast([new W.Undo(selected,target,selected.Bounds)]);
Check(undo.Moved==0&&undo.Skipped==1,"actual Undo refuses exact elevated synthetic HWND");
Check(ReadExact(first,args[2]).Bounds==selected.Bounds&&ReadExact(second,args[4]).Bounds==untouched.Bounds,"both actual elevated fixture geometries unchanged");
Console.WriteLine("PASS native elevated-window exclusion and mutation refusal; POSITIVE non-elevated native layout unavailable on this hosted runner");
static class Native{
 [DllImport("user32.dll")] internal static extern bool IsWindowVisible(nint hwnd);
 [DllImport("user32.dll")] internal static extern bool IsIconic(nint hwnd);
 [DllImport("user32.dll")] internal static extern bool IsZoomed(nint hwnd);
 [DllImport("user32.dll")] internal static extern nint GetWindow(nint hwnd,uint cmd);
 [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
 [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint hwnd,out W.Rect rect);
 [DllImport("advapi32.dll",SetLastError=true)] internal static extern bool OpenProcessToken(SafeProcessHandle h,uint access,out SafeAccessTokenHandle token);
 [DllImport("advapi32.dll",SetLastError=true)] internal static extern bool GetTokenInformation(SafeAccessTokenHandle token,int info,out int value,int n,out int returned);
}
'@ | Set-Content -LiteralPath (Join-Path $negative 'Program.cs') -Encoding UTF8
  & dotnet run --project (Join-Path $negative 'Negative.csproj') -c Release -- $exe $p1.Id $one $p2.Id $other
  if($LASTEXITCODE -ne 0){throw 'Native elevated-window negative fixture failed'}
 }else{throw 'Unexpected mixed synthetic elevations; refusing geometry fixture'}
}finally{
 # Close only the two exact disposable test processes created above.
 foreach($p in @($p1,$p2)){
  if($p){try{$p.Refresh();if(!$p.HasExited -and $p.Path -eq $exe){$p.CloseMainWindow()|Out-Null;if(!$p.WaitForExit(5000)){throw 'Fixture did not close'}}}catch{Write-Warning $_}}
 }
 if((!$p1 -or $p1.HasExited) -and (!$p2 -or $p2.HasExited)){Remove-Item -LiteralPath $folder -Recurse -Force}
}
