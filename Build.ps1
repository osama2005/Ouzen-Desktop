# Run from PowerShell on Windows x64 with Rust (MSVC toolchain), Python 3, and NSIS on PATH.
[CmdletBinding()]
param(
    [switch]$SkipInstaller,
    [string]$OrganizerSourceDirectory,
    [string]$SmoothSourceDirectory
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Invoke-Checked {
    param([string]$Program, [string[]]$Arguments)
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Build failed in $Program ($LASTEXITCODE)" }
}

$Build = Join-Path $PSScriptRoot 'artifacts'
$App = Join-Path $Build 'app'

# Run unit tests across the Rust workspace
Invoke-Checked 'cargo' @('test', '--workspace')

# Build release binary for Ouzen Desktop v3.0.0
Invoke-Checked 'cargo' @('build', '--release', '-p', 'ouzen-app')

# Clean staging folder
if (Test-Path -LiteralPath $App) {
    Remove-Item -LiteralPath $App -Recurse -Force
}
New-Item -Path $App -ItemType Directory -Force | Out-Null

# Stage binary, assets, and notices
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'target\release\OuzenDesktop.exe') -Destination $App -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Assets') -Destination $App -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Notices') -Destination $App -Recurse -Force

# Build and stage real, pinned PecoFence engine (with fixed OuzenDesktop.exe host patch)
& "$PSScriptRoot/build/Build-Organizer.ps1" -Destination (Join-Path $App 'OrganizerEngine') -SourceDirectory $OrganizerSourceDirectory

# Build and stage unmodified, pinned fursonek/smooth v0.6.0 (GPL-3.0 separate executable)
& "$PSScriptRoot/build/Build-Smooth.ps1" -Destination (Join-Path $App 'SmoothEngine') -SourceDirectory $SmoothSourceDirectory

# Download & stage official Python 3.12.10 embeddable runtime + pure-stdlib ouzen_py backend
& "$PSScriptRoot/build/Build-Python.ps1" -AppDirectory $App

# Verify required payload files
$Needed = @(
    'OuzenDesktop.exe',
    'Assets\Ouzen.ico',
    'Assets\Ouzen.png',
    'Assets\Fonts\Harmattan-Regular.ttf',
    'Assets\Fonts\Harmattan-Bold.ttf',
    'OrganizerEngine\pecofence.exe',
    'OrganizerEngine\pecofence-cli.exe',
    'OrganizerEngine\pecofence-watchdog.exe',
    'OrganizerEngine\pecofence-shell.exe',
    'OrganizerEngine\WebView2Loader.dll',
    'OrganizerEngine\ouzen-engine-manifest.json',
    'OrganizerEngine\LICENSE',
    'OrganizerEngine\NOTICE',
    'SmoothEngine\smooth.exe',
    'SmoothEngine\LICENSE',
    'SmoothEngine\README.md',
    'SmoothEngine\OUZEN-INTEGRATION.md',
    'SmoothEngine\ouzen-smooth-manifest.json',
    'PythonEngine\python.exe',
    'PythonEngine\python312.dll',
    'PythonEngine\python312._pth',
    'PythonEngine\LICENSE.txt',
    'PythonEngine\ouzen-python-manifest.json',
    'python\ouzen_py\__init__.py',
    'python\ouzen_py\service.py'
)
foreach ($rel in $Needed) {
    if (!(Test-Path -LiteralPath (Join-Path $App $rel) -PathType Leaf)) {
        throw "Incomplete payload. Missing $rel"
    }
}

if (-not $SkipInstaller) {
    $Setup = Join-Path $Build 'OuzenDesktop-3.0.0-x64-Setup.exe'
    Invoke-Checked 'python' @('build/deletes.py', $App, "$Build\uninstall.nsh")
    $NSIS = (Get-Command makensis -ErrorAction SilentlyContinue).Source
    if (!$NSIS) { $NSIS = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
    Invoke-Checked $NSIS @('/INPUTCHARSET', 'UTF8', "/DPAYLOAD=$App", "/DDELETES=$Build\uninstall.nsh", "/DOUTPUT=$Setup", 'Ouzen.Desktop.Installer/Setup.nsi')
    Get-FileHash -Algorithm SHA256 -LiteralPath $Setup
}
