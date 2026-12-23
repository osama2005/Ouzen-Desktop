# Only on a fresh disposable hosted interactive Windows runner. The UI's opt-in
# test calls the actual application entry point and production authenticated IPC.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Disposable Windows CI only'}
$app=[IO.Path]::GetFullPath($App)
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop/OrganizerEngine'
$log=Join-Path $env:LOCALAPPDATA 'OuzenDesktop/ui.log'
if(Test-Path $profile){throw 'Expected unused organizer profile'}
if(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,pecofence -ErrorAction SilentlyContinue){throw 'Close existing test processes first'}
$env:OUZEN_CHECK_UI='1'
$env:OUZEN_CHECK_ORGANIZER='bootstrap'
function Wait-For([scriptblock]$check,[string]$reason,[int]$seconds=90){
 $end=(Get-Date).AddSeconds($seconds)
 while((Get-Date)-lt $end){if(&$check){return};Start-Sleep -Milliseconds 250}
 throw $reason
}
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class OrganizerShellState {
  [DllImport("shell32.dll")] static extern void SHGetSetSettings(IntPtr s,uint mask,bool set);
  public static bool Hidden() {
    IntPtr s=Marshal.AllocHGlobal(128);
    try{
      for(int i=0;i<128;i++)Marshal.WriteByte(s,i,0);
      SHGetSetSettings(s,0x4000,false);
      return (Marshal.ReadInt32(s)&(1<<12))!=0;
    }finally{Marshal.FreeHGlobal(s);}
  }
}
'@
try{
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full' | Out-Null
 Wait-For {(Test-Path $log) -and (Select-String -Path $log -SimpleMatch 'Organizer QA passed bootstrap')} 'Organizer bootstrap check failed' 150
 Wait-For { !(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,pecofence -ErrorAction SilentlyContinue) -and ![OrganizerShellState]::Hidden() } 'True exit did not restore original desktop' 45
 Start-Sleep -Seconds 7
 if(Get-Process pecofence -ErrorAction SilentlyContinue){throw 'Organizer independently respawned'}
 $env:OUZEN_CHECK_ORGANIZER='startup'
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full' | Out-Null
 Wait-For {(Select-String -Path $log -SimpleMatch 'Organizer QA passed startup')} 'Opt-in restart failed' 120
 # Explicit crash simulation: only on this disposable runner, never a user device.
 $core=Get-Process Ouzen.Desktop.Core
 Stop-Process -Id $core.Id -Force
 if(!$core.WaitForExit(10000)){throw 'Test core process did not terminate'}
 Wait-For {!(Get-Process pecofence -ErrorAction SilentlyContinue) -and ![OrganizerShellState]::Hidden()} 'Owner failure did not restore desktop' 60
 Start-Sleep -Seconds 7
 if(Get-Process pecofence -ErrorAction SilentlyContinue){throw 'Organizer respawned after owner failure'}
 Write-Host 'PASS native organizer bootstrap, persistence and true exit; owner failure restored Windows icons without respawning.'
}finally{
 Remove-Item Env:\OUZEN_CHECK_UI -ErrorAction SilentlyContinue
 Remove-Item Env:\OUZEN_CHECK_ORGANIZER -ErrorAction SilentlyContinue
 Get-Process Ouzen.Desktop.UI -ErrorAction SilentlyContinue | ForEach-Object { [void]$_.CloseMainWindow();[void]$_.WaitForExit(10000) }
 if(Test-Path $log){Get-Content $log -Tail 45}
}
