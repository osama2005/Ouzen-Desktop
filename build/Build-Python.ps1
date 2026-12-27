# Download official Python 3.12.10 embeddable x64 runtime and stage PythonEngine + ouzen_py.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$AppDirectory)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$appDir = [IO.Path]::GetFullPath($AppDirectory)
$pyDest = Join-Path $appDir 'PythonEngine'
$pkgDest = Join-Path $appDir 'python'
$version = '3.12.10'
$url = "https://www.python.org/ftp/python/$version/python-$version-embed-amd64.zip"
$cacheDir = Join-Path $root 'artifacts/cache'
$zipPath = Join-Path $cacheDir "python-$version-embed-amd64.zip"

New-Item -ItemType Directory -Path $cacheDir -Force | Out-Null
if (!(Test-Path -LiteralPath $zipPath -PathType Leaf)) {
    Write-Host "Downloading official Python $version embeddable package..."
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $url -OutFile $zipPath -UseBasicParsing
}

$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash

if (Test-Path -LiteralPath $pyDest) {
    Remove-Item -LiteralPath $pyDest -Recurse -Force
}
if (Test-Path -LiteralPath $pkgDest) {
    Remove-Item -LiteralPath $pkgDest -Recurse -Force
}
New-Item -ItemType Directory -Path $pyDest -Force | Out-Null
Expand-Archive -LiteralPath $zipPath -DestinationPath $pyDest -Force

foreach ($required in @('python.exe', 'python312.dll', 'python312._pth', 'LICENSE.txt')) {
    if (!(Test-Path -LiteralPath (Join-Path $pyDest $required) -PathType Leaf)) {
        throw "Python embeddable archive missing required file: $required"
    }
}

# Verify x64 PE signature for python.exe
$bytes = [IO.File]::ReadAllBytes((Join-Path $pyDest 'python.exe'))
if ($bytes.Length -lt 128 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
    throw 'python.exe is not a valid PE file'
}
$offset = [BitConverter]::ToInt32($bytes, 0x3C)
if ($offset -lt 0 -or $offset -gt ($bytes.Length - 6) -or [BitConverter]::ToUInt32($bytes, $offset) -ne 0x4550 -or [BitConverter]::ToUInt16($bytes, $offset + 4) -ne 0x8664) {
    throw 'python.exe is not a Windows x64 PE binary'
}

# Configure python312._pth so ..\python (ouzen_py) resolves cleanly
$pthPath = Join-Path $pyDest 'python312._pth'
@(
    'python312.zip',
    '.',
    '..\python',
    'import site'
) | Set-Content -LiteralPath $pthPath -Encoding ascii

# Stage pure-stdlib ouzen_py package (exclude tests & __pycache__)
$srcPkg = Join-Path $root 'python/ouzen_py'
$dstPkg = Join-Path $pkgDest 'ouzen_py'
New-Item -ItemType Directory -Path $dstPkg -Force | Out-Null
Get-ChildItem -LiteralPath $srcPkg -File -Filter '*.py' | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $dstPkg $_.Name) -Force
}

# Write manifest
$manifest = @{
    version = $version
    sourceUrl = $url
    archiveSha256 = $zipHash
    license = 'PSF-2.0'
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $pyDest 'ouzen-python-manifest.json') -Encoding utf8

# Run Python unit test suite directly with the bundled embeddable runtime
$pyExe = Join-Path $pyDest 'python.exe'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:PYTHONPATH = (Join-Path $root 'python')
& $pyExe -m unittest discover -s (Join-Path $root 'python/tests') -v
if ($LASTEXITCODE -ne 0) {
    throw "Bundled Python unit tests failed ($LASTEXITCODE)"
}

# Verify staged service module imports cleanly
$env:PYTHONPATH = ''
$ping = '{"id":1,"cmd":"ping","params":{}}' | & $pyExe -u -m ouzen_py.service
if ($LASTEXITCODE -ne 0 -or ($ping -notmatch '"ok":\s*true')) {
    throw "Staged ouzen_py.service ping failed: $ping"
}
Write-Host "OK: Bundled Python $version verified ($ping)"
