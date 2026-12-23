# Run only on a fresh disposable Windows CI worker. No existing user profile is modified.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer, [Parameter(Mandatory)][string]$Portable, [string]$PreviousInstaller)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {throw 'This integration check requires a clean GitHub-hosted runner.'}
$defaultInstall = "$env:LOCALAPPDATA\Programs\OuzenDesktop"
$installation = "$env:RUNNER_TEMP\Ouzen custom path"
$state = "$env:LOCALAPPDATA\OuzenDesktop"
if ((Test-Path $state) -or (Test-Path $installation)) {throw 'Expected an unused Windows user profile'}
$exe = 'OuzenDesktop.exe'
$log = "$state\startup.log"
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class OuzenWindow {
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string caption);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
  [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out System.Drawing.Rectangle r);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
}
'@ -ReferencedAssemblies System.Drawing.Primitives
function Wait-For($test, $reason, $loops=80) {
    for ($i=0; $i -lt $loops; $i++) {
        if (& $test) {return}
        Start-Sleep -Milliseconds 250
    }
    throw $reason
}
function Close-UI($ui) {
    if (!$ui.CloseMainWindow() -or !$ui.WaitForExit(12000)) {throw 'The UI could not close'}
}
function Close-Engine {
    $core=Get-Process Ouzen.Desktop.Core
    $window=[OuzenWindow]::FindWindow('Ouzen.Desktop.Engine','Ouzen Engine')
    if (!$window -or ![OuzenWindow]::PostMessage($window,16,0,0) -or !$core.WaitForExit(12000) -or (Test-Path "$state\running.lock")) {throw 'Engine shutdown failed'}
}
function Get-Quick($path) {
    $q=Start-Process -FilePath $path -PassThru -ArgumentList '--quick'
    Wait-For { $q.Refresh(); $q.MainWindowTitle -like 'Ouzen Desktop*Quick' -and $q.Responding -and [OuzenWindow]::IsWindowEnabled([OuzenWindow]::GetDlgItem($q.MainWindowHandle,31)) } 'No responsive Quick window'
    Wait-For { (Test-Path $log) -and (Get-Content $log -Tail 1) -match 'Engine connected' } 'No connection to engine'
    return $q
}
function Invoke-Control($ui,$id) {
    $child=[OuzenWindow]::GetDlgItem($ui.MainWindowHandle,$id)
    if (!$child -or ![OuzenWindow]::IsWindowEnabled($child) -or ![OuzenWindow]::PostMessage($child,245,0,0)) {throw "Unable to activate button $id"}
    Start-Sleep -Milliseconds 450
}
function Save-QuickView($ui,$file) {
    $bounds = New-Object Drawing.Rectangle
    if (![OuzenWindow]::GetClientRect($ui.MainWindowHandle,[ref]$bounds)) {throw 'No client area'}
    $img=[Drawing.Bitmap]::new($bounds.Width,$bounds.Height)
    $g=[Drawing.Graphics]::FromImage($img)
    $dc=$g.GetHdc()
    try {$ok=[OuzenWindow]::PrintWindow($ui.MainWindowHandle,$dc,3)} finally {$g.ReleaseHdc($dc);$g.Dispose()}
    try {
        if ($ok -and $img.GetPixel(2,2).ToArgb() -ne $img.GetPixel($img.Width-2,2).ToArgb()) {
            $img.Save((Join-Path $PSScriptRoot "Screens\$file.png"), [Drawing.Imaging.ImageFormat]::Png)
            Write-Host "Captured $file $($img.Width)x$($img.Height)"
        }
    } finally {$img.Dispose()}
}
$os=Get-CimInstance Win32_OperatingSystem
Write-Host "Environment $($os.Caption) build $($os.BuildNumber)"
$installerProcess=Start-Process $Installer -ArgumentList "/S /D=$installation" -PassThru
if (!$installerProcess.WaitForExit(120000) -or $installerProcess.ExitCode -ne 0) {throw 'Setup failed'}
$portableDir=Join-Path $env:RUNNER_TEMP 'Ouzen portable'
[IO.Compression.ZipFile]::ExtractToDirectory($Portable,$portableDir)
$portableApp=Join-Path $portableDir 'OuzenDesktop'
$count=0
foreach ($entry in Get-ChildItem $portableApp -File -Recurse -Force) {
    $dest=Join-Path $installation ([IO.Path]::GetRelativePath($portableApp,$entry.FullName))
    if ((Get-FileHash $entry.FullName).Hash -ne (Get-FileHash $dest).Hash) {throw "Installation mismatch $dest"}
    $count++
}
if ((Test-Path "$portableApp\Assets\Wallpapers") -or (Test-Path "$portableApp\Assets\Covers") -or (Test-Path "$portableApp\Assets\Themes") -or !(Test-Path "$portableApp\Assets\Fonts\Harmattan-Regular.ttf")) {throw 'Asset mismatch'}
Write-Host "PASS custom installation path, Harmattan and clean assets"
Write-Host "PASS installer and all $count portable files match"
$link = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Ouzen Desktop.lnk'
$shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($link)
if ($shortcut.TargetPath -ne "$installation\$exe") {throw 'Incorrect desktop shortcut'}
# Seed a private local fixture for the notice. This never creates a public release.
New-Item -ItemType Directory -Path $state -Force | Out-Null
@{last=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds(); latest='1.3.0'} | ConvertTo-Json | Set-Content "$state\release-cache.json" -Encoding utf8NoBOM
$env:OUZEN_CHECK_UI='1'
$env:OUZEN_CHECK_NOTICE='1'
function Check-Library($language) {
    $file="$state\Library-$language.png"
    Wait-For {
        if ((Test-Path "$state\ui.log") -and (Select-String -Path "$state\ui.log" -Pattern 'System.InvalidOperationException:|Transition unavailable')) {throw 'UI interaction or animation failed'}
        (Test-Path "$state\ui.log") -and (Select-String -Path "$state\ui.log" -Pattern "Interaction checks passed $language") } "No successful $language library test" 260
    if (!(Select-String -Path "$state\ui.log" -Pattern "Release notification passed $language")) {throw 'Release notice missing'}
    if ((Get-Item $file).Length -lt 10000) {throw "Empty capture $language"}
    foreach ($screen in @('Home','Library','Details','Widgets','Widgets-Dark','Editor','Dock','Groups','Themes','Profiles','Personalization','Settings','Monitor','About','Appearance','Updates')) {
        $img="$state\$screen-$language.png"
        if (!(Test-Path $img) -or (Get-Item $img).Length -lt 10000) {throw "Missing $screen $language"}
        Copy-Item $img "$PSScriptRoot\Screens\" -Force
    }
    Write-Host "PASS $language 16 views, empty library, local import, search, favorites, details, widget creation, duplication, groups, undo and redo"
}
$launcher=Start-Process $shortcut.TargetPath -PassThru
if (!$launcher.WaitForExit(30000)) {throw 'Default shortcut did not open the full editor'}
$editor=Get-Process Ouzen.Desktop.UI
Check-Library 'EN'
$editor.Refresh()
if (!$editor.Responding -or $editor.MainWindowTitle -ne 'Ouzen Desktop') {throw 'Missing default window'}
Write-Host 'PASS clean first launch via desktop shortcut target'
& "$PSScriptRoot\Measure.ps1" -Seconds 4 -Scenario full -Output "$env:RUNNER_TEMP\full.csv" | Format-Table
Close-UI $editor
Close-Engine
'{"schema":1,"lang":"ar","profile":"desktop","theme":"Ouzen Blue","walls":{},"widgets":[],"docks":[],"groups":[],"rules":[]}' | Set-Content "$state\settings.json" -Encoding utf8NoBOM
$q=Get-Quick $shortcut.TargetPath
$first=Get-Process Ouzen.Desktop.Core
Save-QuickView $q 'Quick-Home-AR'
foreach ($nav in 2,3,4,5,6) {Invoke-Control $q $nav}
Invoke-Control $q 11
Wait-For { (Get-Content "$state\settings.json" -Raw | ConvertFrom-Json).limit -eq 15 } 'Low power setting not saved'
Invoke-Control $q 3
Invoke-Control $q 10
Wait-For { (Get-Content "$state\settings.json" -Raw | ConvertFrom-Json).widgets[0].enabled } 'Clock was not enabled'
Save-QuickView $q 'Quick-Widgets-AR'
Invoke-Control $q 10
Write-Host 'PASS Arabic Quick, six pages, 15 FPS setting, clock on and off'
Close-UI $q
Start-Sleep -Milliseconds 600
if ($first.HasExited) {throw 'Engine did not survive window close'}
& "$PSScriptRoot\Measure.ps1" -Seconds 10 -Scenario engine -Output "$env:RUNNER_TEMP\core.csv" | Format-Table
$q=Get-Quick "$installation\$exe"
if ((Get-Process Ouzen.Desktop.Core).Id -ne $first.Id) {throw 'Duplicate engine'}
Write-Host 'PASS reconnect to existing engine'
& "$PSScriptRoot\Measure.ps1" -Seconds 6 -Scenario quick -Output "$env:RUNNER_TEMP\quick.csv" | Format-Table
Invoke-Control $q 1
Invoke-Control $q 30
if (!$q.WaitForExit(30000)) {throw 'WinUI handoff failed'}
Check-Library 'AR'
$full=Get-Process Ouzen.Desktop.UI
if (!$full.MainWindowHandle -or !$full.Responding -or $full.MainWindowTitle -ne 'Ouzen Desktop') {throw 'Missing full window'}
$navMsg=[OuzenWindow]::RegisterWindowMessage('Ouzen.Desktop.Navigate.1')
$pages=@('home','walls','widgets','dock','groups','themes','personal','profiles','monitor','settings','about')
foreach ($idx in 0..10) {
    $beforeNav=@(Select-String -Path "$state\ui.log" -Pattern '  Frame ').Count
    if (![OuzenWindow]::PostMessage($full.MainWindowHandle,$navMsg,$idx,0)) {throw "Navigation failed $idx"}
    Wait-For { (@(Select-String -Path "$state\ui.log" -Pattern '  Frame ').Count -gt $beforeNav) -and ((Get-Content "$state\ui.log" -Tail 3) -like "*Frame $($pages[$idx]) *") } "Did not render $($pages[$idx])" 24
    $full.Refresh()
    if ($full.HasExited -or !$full.Responding) {throw "Editor stopped at page $idx"}
}
if (!(Select-String -Path "$state\ui.log" -Pattern 'Library ready, [0-9]') -or (Select-String -Path "$state\ui.log" -Pattern 'Exception:|Fatal ')) {throw 'Editor logged a failure or the library is empty'}
Write-Host 'PASS full editor, local library and all navigation requests'
Close-UI $full
Close-Engine
$un=Start-Process "$installation\Uninstall.exe" -ArgumentList '/S' -PassThru
if (!$un.WaitForExit(20000)) {throw 'Uninstall did not finish'}
Wait-For { !(Test-Path "$installation\$exe") -and !(Test-Path $link) } 'Uninstall did not remove program and shortcut'
if (!(Test-Path "$state\settings.json")) {throw 'Uninstaller removed personal settings'}
Write-Host 'PASS clean shutdown and uninstall with preserved user data'
Remove-Item Env:\OUZEN_CHECK_UI
Remove-Item Env:\OUZEN_CHECK_NOTICE
@{last=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds(); latest='1.1.0'} | ConvertTo-Json | Set-Content "$state\release-cache.json" -Encoding utf8NoBOM
$q=Get-Quick "$portableApp\$exe"
Close-UI $q
Close-Engine
Write-Host 'PASS extracted portable program started, connected and exited'

# Exercise the real upgrade path only against the previously verified Ouzen release.
if ($PreviousInstaller) {
    $installation=$defaultInstall
    $oldHash='7da0956b3836c24a72915315081dc7a8ddbd478ebc087ad8fd5f025cc0688d3e'
    if ((Get-FileHash -LiteralPath $PreviousInstaller).Hash -ne $oldHash) {throw 'Unexpected 1.1.0 installer hash'}
    $old=Start-Process $PreviousInstaller -ArgumentList '/S' -PassThru
    if (!$old.WaitForExit(120000) -or $old.ExitCode -ne 0) {throw 'Old installer did not finish'}
    $previous=Get-Quick "$installation\$exe"
    Close-UI $previous
    Close-Engine
    $settingsFile="$state\settings.json"
    $before=(Get-FileHash $settingsFile).Hash
    $upgrade=Start-Process $Installer -ArgumentList '/S' -PassThru
    if (!$upgrade.WaitForExit(120000) -or $upgrade.ExitCode -ne 0) {throw 'Upgrade failed'}
    if ((Get-FileHash $settingsFile).Hash -ne $before) {throw 'Installer modified preferences'}
    if ((Get-FileHash "$installation\$exe").Hash -ne (Get-FileHash "$portableApp\$exe").Hash) {throw 'Launcher was not upgraded'}
    $priorStarts=@(Select-String -Path "$state\ui.log" -Pattern 'Library ready,').Count
    Start-Process $link
    Wait-For { (Get-Process Ouzen.Desktop.UI -ErrorAction SilentlyContinue) -and (@(Select-String -Path "$state\ui.log" -Pattern 'Library ready,').Count -gt $priorStarts) } 'Desktop link did not open the editor after upgrade' 160
    $after=Get-Process Ouzen.Desktop.UI
    Wait-For { $after.Refresh(); $after.MainWindowTitle -eq 'Ouzen Desktop' -and $after.Responding } 'Upgraded window not responding'
    $retained=Get-Content $settingsFile -Raw | ConvertFrom-Json
    if ($retained.lang -ne 'ar' -or $retained.limit -ne 15) {throw 'Upgraded app lost preferences'}
    Close-UI $after
    Close-Engine
    Write-Host 'PASS in-place update from 1.1.0 and desktop link, Arabic and low power preference retained'
}
$check=Start-Process "$portableApp\Ouzen.Desktop.Core.exe" -ArgumentList '--release-check' -PassThru
if (!$check.WaitForExit(22000)) {throw 'Online check timeout'}
if ($check.ExitCode -gt 1073741824) {
    Write-Host "PASS live GitHub Releases endpoint, numeric version $($check.ExitCode - 1073741824)"
} else { Write-Warning "GitHub metadata unavailable. Offline behavior applied, code $($check.ExitCode)" }

# Only the disposable test account is used. Exercise real layered windows.
$settingsFile="$state\settings.json"
$settings=[IO.File]::ReadAllBytes($settingsFile)
try {
    $data=@{schema=1;lang='ar';profile='desktop';githubUpdates=$false;groups=@();docks=@();walls=@{};rules=@();widgets=@(
        @{id='steps-test';type='steps';face='dots';night=$true;name='الخطوات';enabled=$true;count=40;width=214;height=152}
    )}
    $data|ConvertTo-Json -Depth 7|Set-Content $settingsFile -Encoding utf8NoBOM
    $app=Start-Process "$portableApp\Ouzen.Desktop.Core.exe" -ArgumentList '--background' -PassThru
    Wait-For { [OuzenWindow]::IsWindowVisible([OuzenWindow]::FindWindow('OuzenPanel','Ouzen Panel')) } 'Missing manual step widget'
    $hw=[OuzenWindow]::FindWindow('OuzenPanel','Ouzen Panel')
    $pos=130*65536+188
    [void][OuzenWindow]::PostMessage($hw,513,1,$pos)
    [void][OuzenWindow]::PostMessage($hw,514,0,$pos)
    Wait-For { (Get-Content $settingsFile -Raw|ConvertFrom-Json).widgets[0].count -eq 140 } 'Widget click was not saved'
    Close-Engine
    Write-Host 'PASS native card click increased the manual step counter and persisted'
    $data.widgets=@()
    $tray=[OuzenWindow]::FindWindow('Shell_TrayWnd','')
    if($tray -and [OuzenWindow]::IsWindowVisible($tray)){
        $data.docks=@(@{type='dock';id='bar1';enabled=$true;replaceBar=$true;running=$true;items=@()})
        $data|ConvertTo-Json -Depth 7|Set-Content $settingsFile -Encoding utf8NoBOM
        $app=Start-Process "$portableApp\Ouzen.Desktop.Core.exe" -ArgumentList '--background' -PassThru
        Wait-For { ![OuzenWindow]::IsWindowVisible($tray) -and [OuzenWindow]::IsWindowVisible([OuzenWindow]::FindWindow('OuzenPanel','Ouzen Panel')) } 'Taskbar swap unavailable'
        [void][OuzenWindow]::PostMessage([OuzenWindow]::FindWindow('Ouzen.Desktop.Engine','Ouzen Engine'),16,0,0)
        if(!$app.WaitForExit(15000)){throw 'Normal exit failed'}
        Wait-For { [OuzenWindow]::IsWindowVisible($tray) } 'Taskbar did not return'
        $app=Start-Process "$portableApp\Ouzen.Desktop.Core.exe" -ArgumentList '--background' -PassThru
        Wait-For { ![OuzenWindow]::IsWindowVisible($tray) } 'Second taskbar swap failed'
        Stop-Process -Id $app.Id -Force
        Wait-For { [OuzenWindow]::IsWindowVisible($tray) } 'Taskbar crash recovery failed'
        Write-Host 'PASS taskbar replacement, normal restore and crash restore'
    }else {Write-Host 'SKIP Explorer taskbar unavailable in this Windows session'}
}finally{
    if($app -and !$app.HasExited){Stop-Process -Id $app.Id -Force}
    [IO.File]::WriteAllBytes($settingsFile,$settings)
}
