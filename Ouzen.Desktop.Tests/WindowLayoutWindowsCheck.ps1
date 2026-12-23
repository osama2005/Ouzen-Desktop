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
 & dotnet run --project (Join-Path $PSScriptRoot 'WindowLayoutFixtures/WindowLayoutFixtures.csproj') -c Release -- --native $exe $one $other
 if($LASTEXITCODE -ne 0){throw 'Native fixture failed'}
}finally{
 # Close only the two exact disposable test processes created above.
 foreach($p in @($p1,$p2)){
  if($p){try{$p.Refresh();if(!$p.HasExited -and $p.Path -eq $exe){$p.CloseMainWindow()|Out-Null;if(!$p.WaitForExit(5000)){throw 'Fixture did not close'}}}catch{Write-Warning $_}}
 }
 if((!$p1 -or $p1.HasExited) -and (!$p2 -or $p2.HasExited)){Remove-Item -LiteralPath $folder -Recurse -Force}
}
