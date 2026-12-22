# For a disposable Windows account after closing Ouzen from the tray.
[CmdletBinding()]
param([string]$App="$env:LOCALAPPDATA\Programs\OuzenDesktop")
$ErrorActionPreference='Stop'
$exe=Join-Path $App 'OuzenDesktop.exe'
$managed=Join-Path $App 'Ouzen.Desktop.UI.exe'
$corePath=Join-Path $App 'Ouzen.Desktop.Core.exe'
$logs=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
if (Get-Process -Name 'OuzenDesktop','Ouzen.Desktop.UI','Ouzen.Desktop.Core' -ErrorAction SilentlyContinue) {
    throw 'Exit other instances using the tray before testing.'
}
foreach ($file in @($exe,$managed,$corePath)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {throw "Missing executable $file"}
}
$start=[DateTimeOffset]::UtcNow
$launcher=Start-Process -PassThru -FilePath $exe -WorkingDirectory $App -ArgumentList '--full','walls'
for ($n=0;$n -lt 72;$n++) {
    Start-Sleep -Milliseconds 500
    $launcher.Refresh()
    $full=Get-Process -Name 'Ouzen.Desktop.UI' -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $managed} | Select-Object -First 1
    if ($launcher.HasExited -and $launcher.ExitCode -ne 0) {throw "Launcher exited with $($launcher.ExitCode). See $logs\startup.log"}
    if ($launcher.HasExited -and $full -and $full.MainWindowHandle -and $full.MainWindowTitle -eq 'Ouzen Desktop' -and $full.Responding) {
        $engine=Get-Process -Name 'Ouzen.Desktop.Core' -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $corePath} | Select-Object -First 1
        if (-not $engine) {throw 'UI appeared without the engine'}
        $elapsed=([DateTimeOffset]::UtcNow-$start).TotalSeconds
        Start-Sleep -Seconds 4
        $full.Refresh()
        $engine.Refresh()
        if ($engine.HasExited -or $full.HasExited -or -not $full.Responding) {throw 'The UI or engine stopped during initialization'}
        Write-Output ("PASS Full interface responding in {0:N1} seconds. Check the library, then exit from the tray." -f $elapsed)
        return
    }
}
throw "Full UI did not report readiness. Inspect $logs\startup.log and $logs\ui.log locally. Quick view may still be active."
