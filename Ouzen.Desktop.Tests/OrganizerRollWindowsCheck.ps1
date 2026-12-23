# Supplement to existing organizer fixture lane AFTER actual organizer activation and unique
# native fence create, BEFORE fixture teardown. Same pinned engine, no changed system settings.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$FenceTitle)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Disposable hosted interactive runner only'}
if($FenceTitle -notmatch '^Ouzen-R5-Fence-[0-9a-f]{32}$'){throw 'Only exact unique synthetic organizer fixture title accepted'}
$app=[IO.Path]::GetFullPath($App)
$expected=Join-Path $app 'OrganizerEngine\pecofence.exe'
$cli=Join-Path $app 'OrganizerEngine\pecofence-cli.exe'
$p=@(Get-Process pecofence -ErrorAction SilentlyContinue)
if($p.Count -ne 1 -or $p[0].Path -ne $expected){throw 'Expected precisely bundled engine'}
$pidFixture=$p[0].Id
Add-Type @'
using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
public static class RollFixture {
 delegate bool EnumProc(IntPtr hwnd,IntPtr unused);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int count);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Rect r);
 [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
 public static IntPtr[] Find(uint pid,string title){
  var list=new List<IntPtr>();EnumWindows((h,l)=>{uint id;GetWindowThreadProcessId(h,out id);
    var b=new StringBuilder(256);
    if(id==pid&&IsWindowVisible(h)&&GetWindowText(h,b,b.Capacity)>0&&b.ToString()==title)list.Add(h);
    return true;},IntPtr.Zero);return list.ToArray();
 }
 public static int Height(IntPtr hwnd){Rect r;return IsWindowVisible(hwnd)&&GetWindowRect(hwnd,out r)?r.bottom-r.top:0;}
 public static int Animations(){int value;return SystemParametersInfo(0x1042,0,out value,0)?value:-1;}
}
'@
function Peco-Status {
 $text=& $cli --ascii --compact --timeout 12000 status
 if($LASTEXITCODE -ne 0){throw 'Native CLI status failed'}
 return ($text -join "`n"|ConvertFrom-Json)
}
$st=Peco-Status
if($st.pid -ne $pidFixture -or $st.appVersion -ne '0.5.7' -or $st.configPath -ne (Join-Path $env:LOCALAPPDATA 'OuzenDesktop\OrganizerEngine\config.json')){throw 'Native status identity mismatch'}
$rows=& $cli --ascii --compact --timeout 12000 fence list
if($LASTEXITCODE -ne 0){throw 'Native list failed'}
$f=@(($rows -join "`n"|ConvertFrom-Json)|Where-Object title -eq $FenceTitle)
if($f.Count -ne 1 -or $f[0].rolledUp){throw 'Expected one expanded synthetic fixture'}
$fixtureId=[string]$f[0].id
if($fixtureId -notmatch '^[0-9a-fA-F-]+$'){throw 'Unexpected native fixture id'}
$hwnd=@([RollFixture]::Find([uint32]$pidFixture,$FenceTitle))
if($hwnd.Count -ne 1){throw 'Expected exactly visible native Peco fixture HWND'}
$window=$hwnd[0]
$initial=[RollFixture]::Height($window)
if($initial -lt 80){throw 'Expanded native fixture height too small'}
function Invoke-RollSample([string]$Action){
 $info=[Diagnostics.ProcessStartInfo]::new()
 $info.FileName=$cli;$info.Arguments="--ascii --compact --timeout 12000 fence $Action $fixtureId";$info.WorkingDirectory=Split-Path -Parent $cli
 $info.UseShellExecute=$false;$info.CreateNoWindow=$true;$info.RedirectStandardOutput=$true;$info.RedirectStandardError=$true
 $info.StandardOutputEncoding=[Text.Encoding]::UTF8;$info.StandardErrorEncoding=[Text.Encoding]::UTF8
 $child=[Diagnostics.Process]::Start($info)
 $out=$child.StandardOutput.ReadToEndAsync();$err=$child.StandardError.ReadToEndAsync()
 $heights=New-Object 'System.Collections.Generic.List[int]'
 $clock=[Diagnostics.Stopwatch]::StartNew()
 try{
  while($clock.ElapsedMilliseconds -lt 15000){
   $height=[RollFixture]::Height($window);if($height -gt 0){$heights.Add($height)}
   if($child.HasExited){if(!$script:ended){$script:ended=$clock.ElapsedMilliseconds};if($clock.ElapsedMilliseconds -gt $script:ended+1000){break}}
   Start-Sleep -Milliseconds 10
  }
  if(!$child.HasExited -or $child.ExitCode -ne 0){throw "Native roll command failed: $Action $($err.GetAwaiter().GetResult())"}
  $raw=$out.GetAwaiter().GetResult()|ConvertFrom-Json
  if($raw.fence.rolledUp -ne ($Action -eq 'roll')){throw 'Native rolled-up state mismatch'}
  return $heights.ToArray()
 }finally{$script:ended=0;$child.Dispose()}
}
$script:ended=0
$down=@(Invoke-RollSample 'roll')
$collapsed=[RollFixture]::Height($window)
if($collapsed -le 0 -or $collapsed -ge $initial-20){throw 'Native fixture did not visibly collapse'}
$up=@(Invoke-RollSample 'unroll')
$expanded=[RollFixture]::Height($window)
if($expanded -le $collapsed+20 -or [Math]::Abs($expanded-$initial) -gt 5){throw 'Native fixture did not visibly re-expand to initial height'}
$middle=@($down+$up|Where-Object {$_ -gt $collapsed -and $_ -lt $expanded}|Select-Object -Unique).Count
Write-Host "PASS native pinned organizer roll/unroll visible HWND geometry: expanded=$initial collapsed=$collapsed restored=$expanded; sampled intermediate heights=$middle, Windows client-area animation setting=$([RollFixture]::Animations()). Motion preference is read only; hosted sampling does not establish subjective smoothness."
