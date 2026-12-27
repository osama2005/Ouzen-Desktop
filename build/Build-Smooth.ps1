# Build and stage unmodified pinned fursonek/smooth v0.6.0 (GPL-3.0, separate executable).
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination, [string]$SourceDirectory)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$pinned = 'f8599a83c7216d11eca02cb884f4af203839281f'
$destination = [IO.Path]::GetFullPath($Destination)
$work = Join-Path $root 'artifacts/smooth-source'

function Check([string]$Tool, [string[]]$Arguments) {
    & $Tool @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Tool failed ($LASTEXITCODE)" }
}

if (-not $SourceDirectory) {
    if (-not (Test-Path -LiteralPath (Join-Path $work '.git'))) {
        New-Item -ItemType Directory -Path (Split-Path -Parent $work) -Force | Out-Null
        Check 'git' @('init', $work)
        Check 'git' @('-C', $work, 'config', 'core.autocrlf', 'false')
        Check 'git' @('-C', $work, 'remote', 'add', 'origin', 'https://github.com/fursonek/smooth.git')
        Check 'git' @('-C', $work, 'fetch', '--depth=1', 'origin', $pinned)
        Check 'git' @('-C', $work, 'checkout', '--detach', $pinned)
    }
    $SourceDirectory = $work
}
$SourceDirectory = [IO.Path]::GetFullPath($SourceDirectory)
$actual = (& git -C $SourceDirectory rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $actual -cne $pinned) {
    throw "Smooth source revision mismatch: $actual"
}

$previousToolchain = $env:RUSTUP_TOOLCHAIN
$previousTarget = $env:CARGO_TARGET_DIR
$targetDir = Join-Path $SourceDirectory 'target/ouzen-smooth'

Push-Location -LiteralPath $SourceDirectory
try {
    Check 'rustup' @('toolchain', 'install', '1.95.0-x86_64-pc-windows-msvc', '--profile', 'minimal')
    $env:RUSTUP_TOOLCHAIN = '1.95.0-x86_64-pc-windows-msvc'
    $env:CARGO_TARGET_DIR = $targetDir
    Check 'cargo' @('build', '--release', '--locked', '-p', 'smooth-shell')

    $exe = Join-Path $targetDir 'release/smooth.exe'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) {
        throw "Built smooth.exe not found at $exe"
    }

    $stage = $destination + '.stage-' + [Guid]::NewGuid().ToString('N')
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    Copy-Item -LiteralPath $exe -Destination (Join-Path $stage 'smooth.exe') -Force
    Copy-Item -LiteralPath (Join-Path $SourceDirectory 'LICENSE') -Destination (Join-Path $stage 'LICENSE') -Force
    Copy-Item -LiteralPath (Join-Path $SourceDirectory 'README.md') -Destination (Join-Path $stage 'README.md') -Force
    Copy-Item -LiteralPath (Join-Path $root 'ThirdParty/Smooth/README.md') -Destination (Join-Path $stage 'OUZEN-INTEGRATION.md') -Force

    # Verify Windows x64 PE signature
    $bytes = [IO.File]::ReadAllBytes((Join-Path $stage 'smooth.exe'))
    if ($bytes.Length -lt 128 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
        throw 'smooth.exe is not a valid PE file'
    }
    $offset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($offset -lt 0 -or $offset -gt ($bytes.Length - 6) -or [BitConverter]::ToUInt32($bytes, $offset) -ne 0x4550 -or [BitConverter]::ToUInt16($bytes, $offset + 4) -ne 0x8664) {
        throw 'smooth.exe is not a Windows x64 PE binary'
    }

    $manifest = @{
        source = $pinned
        version = '0.6.0'
        license = 'GPL-3.0-only'
        files = @(Get-ChildItem -LiteralPath $stage -File | Sort-Object Name | ForEach-Object {
            @{
                name = $_.Name
                sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
            }
        })
    }
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $stage 'ouzen-smooth-manifest.json') -Encoding utf8

    if (Test-Path -LiteralPath $destination) {
        throw "Smooth destination already exists: $destination"
    }
    Move-Item -LiteralPath $stage -Destination $destination
} finally {
    Pop-Location
    $env:RUSTUP_TOOLCHAIN = $previousToolchain
    $env:CARGO_TARGET_DIR = $previousTarget
}
