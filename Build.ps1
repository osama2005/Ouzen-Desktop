# Run from PowerShell with .NET 10, MinGW-w64 POSIX x64, Python 3 and NSIS on PATH.
[CmdletBinding()]
param([switch]$SkipInstaller, [string]$NativeDirectory, [string]$OrganizerSourceDirectory)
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
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/Tests.csproj','-c','Release','--','Assets/Ouzen.png')
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/FileManagerFixtures/FileManagerFixtures.csproj','-c','Release')
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/StudioFixtures/StudioFixtures.csproj','-c','Release')
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/DesktopMapFixtures/DesktopMapFixtures.csproj','-c','Release')
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/InstalledWidgetFixtures/InstalledWidgetFixtures.csproj','-c','Release')
Invoke-Checked 'dotnet' @('run','--project','Ouzen.Desktop.Tests/DashboardFixtures/DashboardFixtures.csproj','-c','Release')
Invoke-Checked 'dotnet' @('publish','Ouzen.Desktop.UI/Ouzen.Desktop.UI.csproj','-c','Release','-r','win-x64','--self-contained','true','-o',$App)
if ($NativeDirectory) {
    foreach ($name in @('OuzenDesktop.exe','Ouzen.Desktop.Core.exe')) {
        Copy-Item -LiteralPath (Join-Path $NativeDirectory $name) -Destination $App -Force
    }
} else {
    $Cxx = if ($env:CXX) {$env:CXX} else {'g++'}
    $Target = & $Cxx -dumpmachine
    if ($Target -notmatch 'x86_64-w64-mingw32') { throw "Use the MinGW-w64 x64 g++ compiler. Detected $Target" }
    Invoke-Checked $Cxx @('-std=c++20','-O1','-IThirdParty','-static','Ouzen.Desktop.Tests/RulesTests.cpp','-o',"$Build\RulesTests.exe")
    Invoke-Checked "$Build\RulesTests.exe" @()
    Invoke-Checked 'windres' @('-I.','-i','Ouzen.Desktop.Core/Core.rc','-O','coff','-o',"$Build\core.res")
    $Libs='user32 gdi32 shell32 ole32 oleaut32 uuid advapi32 comctl32 shlwapi wtsapi32 iphlpapi pdh dwmapi d2d1 dwrite d3d11 dxgi dcomp windowscodecs gdiplus mfuuid psapi shcore propsys winmm winhttp'
    $Options=@('-std=c++20','-O1','-s','-static','-municode','-mwindows','-DUNICODE','-D_UNICODE','-IThirdParty','-I.','Ouzen.Desktop.Core/main.cpp',"$Build\core.res",'-o',"$App\Ouzen.Desktop.Core.exe")
    $Options+=$Libs.Split(' ') | ForEach-Object { "-l$_" }
    Invoke-Checked $Cxx $Options
    Invoke-Checked 'windres' @('-I.','-i','Ouzen.Desktop.Launcher/Launcher.rc','-O','coff','-o',"$Build\launcher.res")
    Invoke-Checked $Cxx @('-std=c++20','-O1','-s','-static','-municode','-mwindows','-DUNICODE','-D_UNICODE','-IThirdParty','-I.','Ouzen.Desktop.Launcher/main.cpp',"$Build\launcher.res",'-o',"$App\OuzenDesktop.exe",'-luser32','-lgdi32','-lshell32','-lole32','-ladvapi32','-lcomdlg32','-luuid')
 }
foreach ($needed in @('OuzenDesktop.exe','Ouzen.Desktop.Core.exe','Ouzen.Desktop.UI.exe','Microsoft.WindowsAppRuntime.dll','coreclr.dll','Assets\Ouzen.ico')) {
    if (!(Test-Path -LiteralPath (Join-Path $App $needed))) {throw "Incomplete publish. Missing $needed"}
}
$packages=@(Get-ChildItem -Path $App -Filter *.pri | Where-Object { $_.Name -match '^(Ouzen.*|resources)\.pri$' })
if (!$packages.Count) {
    Get-ChildItem Ouzen.Desktop.UI/bin,Ouzen.Desktop.UI/obj -Filter *.pri -Recurse | ForEach-Object {Write-Host $_.FullName}
    throw 'The application resource index is missing'
}
$packages | ForEach-Object {Write-Host "Application PRI $($_.Name), $($_.Length) bytes"}
& "$PSScriptRoot/build/Build-Organizer.ps1" -Destination (Join-Path $App 'OrganizerEngine') -SourceDirectory $OrganizerSourceDirectory
Copy-Item Notices -Destination $App -Recurse -Force
Remove-Item -LiteralPath "$App\Ouzen.Desktop.UI.pdb" -ErrorAction SilentlyContinue
if (-not $SkipInstaller) {
    $Setup=Join-Path $Build 'OuzenDesktop-1.10.0-x64-Setup.exe'
    Invoke-Checked 'python' @('build/deletes.py',$App,"$Build\uninstall.nsh")
    $NSIS = (Get-Command makensis -ErrorAction SilentlyContinue).Source
    if (!$NSIS) { $NSIS = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
    Invoke-Checked $NSIS @('/INPUTCHARSET','UTF8',"/DPAYLOAD=$App","/DDELETES=$Build\uninstall.nsh","/DOUTPUT=$Setup",'Ouzen.Desktop.Installer/Setup.nsi')
    Get-FileHash -Algorithm SHA256 -LiteralPath $Setup
}
