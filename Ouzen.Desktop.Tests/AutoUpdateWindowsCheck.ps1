# Actual uninstrumented background engine on a fresh disposable hosted account.
# The HTTPS endpoint is the real official repo. No fake release is published,
# no installer is downloaded, and offline/limited responses are permitted.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
      [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS-cne 'true'-or $env:RUNNER_ENVIRONMENT-cne 'github-hosted'-or !$env:RUNNER_TEMP-or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
$app=[IO.Path]::GetFullPath($App);$output=[IO.Path]::GetFullPath($Output)
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([char]92,[char]47)+[IO.Path]::DirectorySeparatorChar
if(!$output.StartsWith($root,[StringComparison]::OrdinalIgnoreCase)){throw 'Evidence output must be a child of disposable RUNNER_TEMP'}
if(Test-Path $output){if(@(Get-ChildItem -LiteralPath $output -Force).Count){throw 'Expected empty evidence directory'}}
else{New-Item -ItemType Directory -Path $output|Out-Null}
$exe=Join-Path $app 'Ouzen.Desktop.Core.exe'
if(!(Test-Path -LiteralPath $exe -PathType Leaf)-or (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash-ine $ExpectedCoreSha){throw 'Exact production core identity mismatch'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$settings=Join-Path $profile 'settings.json';$cache=Join-Path $profile 'release-cache.json';$lock=Join-Path $profile 'running.lock'
if((Test-Path $profile)-or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Expected a fresh disposable account and no running instance'}
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class AutoUpdateQaNative {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 public static bool OwnedHost(uint pid){
  var h=FindWindow("Ouzen.Desktop.Engine",null);
  if(h==IntPtr.Zero)return false;uint actual;GetWindowThreadProcessId(h,out actual);return actual==pid;
 }
 public static void CloseOwned(uint pid){
  var h=FindWindow("Ouzen.Desktop.Engine",null);uint actual=0;
  if(h!=IntPtr.Zero)GetWindowThreadProcessId(h,out actual);
  if(actual!=pid||!PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("Exact owned engine close unavailable");
 }
}
'@
function Wait-For([scriptblock]$predicate,[string]$reason,[int]$seconds=30){
 $deadline=[DateTime]::UtcNow.AddSeconds($seconds)
 while([DateTime]::UtcNow-lt $deadline){if(&$predicate){return};Start-Sleep -Milliseconds 200}
 throw $reason
}
function Epoch { [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() }
function Seed([bool]$enabled){
 $data=@{schema=1;lang='en';profile='desktop';automatic=$false;githubUpdates=$enabled;autoUpdates=$false;startup=$false;confirmExit=$false;organizerStartup=$false;walls=@{};widgets=@();groups=@();docks=@();rules=@()}
 [IO.File]::WriteAllText($settings,($data|ConvertTo-Json -Depth 15),[Text.UTF8Encoding]::new($false))
}
function Read-Cache {
 if(!(Test-Path -LiteralPath $cache)){return $null}
 try{return Get-Content -LiteralPath $cache -Raw|ConvertFrom-Json -AsHashtable}catch{return $null}
}
function Open-Engine {
 $script:owned=Start-Process -FilePath $exe -ArgumentList '--background' -PassThru
 Wait-For {
  !$script:owned.HasExited-and (Test-Path -LiteralPath $lock)-and [AutoUpdateQaNative]::OwnedHost([uint32]$script:owned.Id)
 } 'Actual owned background engine did not start'
 if($script:owned.Path-ine $exe){throw 'Unexpected engine path'}
 if(Get-Process Ouzen.Desktop.UI -ErrorAction SilentlyContinue){throw 'Background engine unexpectedly launched UI'}
}
function Close-Engine {
 if(!$script:owned-or $script:owned.HasExited){return}
 if($script:owned.Path-ine $exe){throw 'Refusing foreign engine'}
 [AutoUpdateQaNative]::CloseOwned([uint32]$script:owned.Id)
 Wait-For {$script:owned.HasExited-and !(Test-Path -LiteralPath $lock)} 'Owned engine failed normal exit' 45
 if(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue){throw 'Unexpected process remained after owned shutdown'}
}
$script:owned=$null
try{
 New-Item -ItemType Directory -Path $profile|Out-Null
 Seed $false
 Open-Engine
 Start-Sleep -Seconds 14
 if(Test-Path -LiteralPath $cache){throw 'Opt-out still scheduled a release check'}
 Close-Engine
 Write-Host 'PASS automatic update opt-out performs no scheduled startup request'

 Seed $true
 $start=Epoch
 Open-Engine
 Wait-For { $data=Read-Cache;$data-and [long]$data.last-ge $start } 'No automatic startup check with UI absent' 40
 $attempt=Read-Cache
 $last=[long]$attempt.last
 Wait-For {
  $done=Read-Cache
  $done-and ([long]$done.checked-ge $last-or [int]$done.failures-gt 0)
 } 'Automatic child did not complete or back off' 30
 $result=Read-Cache
 if([long]$result.last-ne $last){throw 'Unexpected overlapping update attempt'}
 $delta=[long]$result.next-$last
 if([long]$result.checked-ge $last){
  if($result.latest-notmatch '^\d{1,3}\.\d{1,3}\.\d{1,3}$'-or $result.failures-ne 0-or $delta-lt 1200-or $delta-gt 1230){throw 'Successful official metadata did not schedule the recurring interval'}
  Write-Host "PASS background startup checked the actual official stable release metadata ($($result.latest)); recurring deadline persisted"
 }else{
  if($result.failures-ne 1-or $delta-lt 120-or $delta-gt 86430){throw 'Offline/rate-limit retry schedule invalid'}
  Write-Host 'PASS background startup attempted the official endpoint; offline or rate-limited response backed off'
 }
 Close-Engine

 Open-Engine
 Start-Sleep -Seconds 13
 $restart=Read-Cache
 if(!$restart-or [long]$restart.last-ne $last-or [long]$restart.next-le (Epoch)){throw 'Quick restart repeated its request or lost the deadline'}
 if(Get-Process Ouzen.Desktop.UI -ErrorAction SilentlyContinue){throw 'Update checking opened a UI without consent'}
 Close-Engine
 Write-Host 'PASS quick restart retains a future deadline without another network request'
 $evidence=@{lastAttempt=$last;lastSuccess=$result.checked;latestReported=$result.latest;nextAfterAttempt=$result.next;nextAfterRestart=$restart.next;
    failures=$result.failures;rateLimited=([long]$result.throttleUntil-gt $last);automaticInstall=$false;physicalNotification='not exercised without a real newer release'}
 $evidence|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $output 'auto-update-evidence.json') -Encoding utf8NoBOM
 Write-Host 'PASS AutoUpdateWindowsCheck (actual background process and scheduler; no synthetic public release claims)'
}finally{
 try{Close-Engine}
 finally{
  if(!(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue)-and (Test-Path -LiteralPath $settings)){
    $fixture=Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json
    if($fixture.lang-eq 'en'-and @($fixture.widgets).Count-eq 0-and @($fixture.docks).Count-eq 0-and @($fixture.groups).Count-eq 0){
      Remove-Item -LiteralPath $profile -Recurse -Force
    }
  }
 }
}
