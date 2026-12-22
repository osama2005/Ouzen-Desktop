# Run from PowerShell with .NET 10, MinGW-w64 POSIX x64, Python 3 and NSIS on PATH.
[CmdletBinding()]
param([switch]$SkipInstaller)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
function Invoke-Checked {
    param([string]$Program, [string[]]$Arguments)
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Build failed in $Program ($LASTEXITCODE)" }
}
$Build=Join-Path $PSScriptRoot 'artifacts'
$App=Join-Path $Build 'app'
New-Item -Path $App -ItemType Directory -Force | Out-Null
$Cxx = if ($env:CXX) {$env:CXX} else {'g++'}
$Target = & $Cxx -dumpmachine
if ($Target -notmatch 'x86_64-w64-mingw32') { throw "Use the MinGW-w64 x64 g++ compiler. Detected $Target" }
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/Tests.csproj','-c','Release','--','Assets/Ouzen.png')
Invoke-Checked $Cxx @('-std=c++20','-O1','-IThirdParty','-static','Ouzen.Desktop.Tests/RulesTests.cpp','-o',"$Build\RulesTests.exe")
Invoke-Checked "$Build\RulesTests.exe" @()
Invoke-Checked 'dotnet' @('publish','Ouzen.Desktop.UI/Ouzen.Desktop.UI.csproj','-c','Release','-r','win-x64','--self-contained','true','-o',$App)
Invoke-Checked 'windres' @('-I.','-i','Ouzen.Desktop.Core/Core.rc','-O','coff','-o',"$Build\core.res")
$Libs='user32 gdi32 shell32 ole32 oleaut32 uuid advapi32 comctl32 shlwapi wtsapi32 iphlpapi pdh dwmapi d2d1 dwrite d3d11 dxgi dcomp windowscodecs gdiplus mfuuid psapi shcore propsys winmm'
$Options=@('-std=c++20','-O1','-s','-static','-municode','-mwindows','-DUNICODE','-D_UNICODE','-IThirdParty','-I.','Ouzen.Desktop.Core/main.cpp',"$Build\core.res",'-o',"$App\Ouzen.Desktop.Core.exe")
$Options+=$Libs.Split(' ') | ForEach-Object { "-l$_" }
Invoke-Checked $Cxx $Options
Invoke-Checked 'windres' @('-I.','-i','Ouzen.Desktop.Launcher/Launcher.rc','-O','coff','-o',"$Build\launcher.res")
Invoke-Checked $Cxx @('-std=c++20','-O1','-s','-static','-municode','-mwindows','-DUNICODE','-D_UNICODE','-IThirdParty','-I.','Ouzen.Desktop.Launcher/main.cpp',"$Build\launcher.res",'-o',"$App\OuzenDesktop.exe",'-luser32','-lgdi32','-lshell32','-lole32','-ladvapi32','-lcomdlg32','-luuid')
Copy-Item Notices -Destination $App -Recurse -Force
Copy-Item README*.md -Destination $App -Force
Remove-Item -LiteralPath "$App\Ouzen.Desktop.UI.pdb" -ErrorAction SilentlyContinue
if (-not $SkipInstaller) {
    $Setup=Join-Path $Build 'OuzenDesktop-1.0.1-Preview-x64-Setup.exe'
    Invoke-Checked 'python' @('build/deletes.py',$App,"$Build\uninstall.nsh")
    Invoke-Checked 'makensis' @("/DPAYLOAD=$App","/DDELETES=$Build\uninstall.nsh","/DOUTPUT=$Setup",'Ouzen.Desktop.Installer/Setup.nsi')
    Get-FileHash -Algorithm SHA256 -LiteralPath $Setup
}
