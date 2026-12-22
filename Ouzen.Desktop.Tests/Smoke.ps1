[CmdletBinding()]
param([string]$App="$env:LOCALAPPDATA\Programs\OuzenDesktop")
$ErrorActionPreference='Stop'
$exe=Join-Path $App 'OuzenDesktop.exe'
if (Get-Process -Name 'OuzenDesktop','Ouzen.Desktop.UI','Ouzen.Desktop.Core' -ErrorAction SilentlyContinue) {
    throw 'Close any previous instance via the tray before running this test.'
}
function Wait-OuzenWindow {
    $proc=Start-Process -PassThru -FilePath $exe -ArgumentList '--quick'
    for ($n=0; $n -lt 80; $n++) {
        Start-Sleep -Milliseconds 500
        $proc.Refresh()
        if ($proc.HasExited) {throw "UI stopped with exit code $($proc.ExitCode)"}
        if ($proc.MainWindowHandle -ne 0 -and $proc.MainWindowTitle -like 'Ouzen Desktop*Quick' -and $proc.Responding) {return $proc}
    }
    throw 'No responsive Ouzen window within 40 seconds'
}
$ui=Wait-OuzenWindow
Start-Sleep -Seconds 8
$core=Get-Process -Name 'Ouzen.Desktop.Core' | Where-Object { $_.Path -eq (Join-Path $App 'Ouzen.Desktop.Core.exe') } | Select-Object -First 1
if (-not $core) {throw 'Engine did not start'}
if (-not $ui.CloseMainWindow() -or -not $ui.WaitForExit(15000)) {throw 'Window did not close. Verify the default close-to-tray option.'}
$core.Refresh()
if ($core.HasExited) {throw 'Engine stopped with the UI'}
$ui=Wait-OuzenWindow
Start-Sleep -Seconds 3
if ($core.HasExited -or $ui.HasExited) {throw 'Reopen failed'}
Write-Output "PASS UI exits, core $($core.Id) survives and UI reopens. Please exit via the tray after testing."
