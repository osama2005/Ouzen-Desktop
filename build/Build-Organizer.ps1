# Reconstruct and build the real, pinned PecoFence component for Ouzen.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination, [string]$SourceDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$pinned='293686b71287668875d2af5270d228d862067ecf'
$destination=[IO.Path]::GetFullPath($Destination)
$work=Join-Path $root 'artifacts/pecofence-source'
function Check([string]$Tool,[string[]]$Arguments) {
 & $Tool @Arguments
 if($LASTEXITCODE -ne 0){throw "$Tool failed ($LASTEXITCODE)"}
}
if(-not $SourceDirectory){
 if(-not (Test-Path -LiteralPath (Join-Path $work '.git'))){
  New-Item -ItemType Directory -Path (Split-Path -Parent $work) -Force | Out-Null
  Check 'git' @('init',$work)
  Check 'git' @('-C',$work,'config','core.autocrlf','false')
  Check 'git' @('-C',$work,'remote','add','origin','https://github.com/osama2005/PecoFence.git')
  Check 'git' @('-C',$work,'fetch','--depth=1','origin',$pinned)
  Check 'git' @('-C',$work,'checkout','--detach',$pinned)
 }
 $SourceDirectory=$work
}
$SourceDirectory=[IO.Path]::GetFullPath($SourceDirectory)
$actual=(& git -C $SourceDirectory rev-parse HEAD).Trim()
if($LASTEXITCODE -ne 0 -or $actual -cne $pinned){throw "PecoFence source revision mismatch: $actual"}
$patch=Join-Path $root 'ThirdParty/PecoFence/embedded.patch'
# Reuse only the exact patch on a pristine or already-patched checkout. A user source tree
# must not be silently reset or patched over unrelated tracked changes.
& git -C $SourceDirectory apply --unidiff-zero --reverse --check $patch 2>$null
if($LASTEXITCODE -ne 0){
 if(@(& git -C $SourceDirectory status --porcelain --untracked-files=no).Count -ne 0){throw 'PecoFence source contains unrelated tracked changes'}
 Check 'git' @('-C',$SourceDirectory,'apply','--unidiff-zero','--check',$patch)
 Check 'git' @('-C',$SourceDirectory,'apply','--unidiff-zero',$patch)
}
$expected=@(& git apply --numstat $patch | ForEach-Object {($_ -split "`t")[-1] } | Sort-Object)
$changed=@(& git -C $SourceDirectory diff --name-only | Sort-Object)
if(($expected -join "`n") -cne ($changed -join "`n")){throw 'Unexpected PecoFence source paths'}
# Reverse-check alone does not catch extra edits within touched files. Compare the
# exact canonical tracked diff against the reviewed override, ignoring line endings only.
$actualPatch=(@(& git -C $SourceDirectory -c core.abbrev=7 diff --binary --unified=0 --no-ext-diff --no-textconv --no-color --src-prefix=a/ --dst-prefix=b/) -join "`n").TrimEnd()
if($LASTEXITCODE -ne 0){throw 'PecoFence diff unavailable'}
$reviewed=(Get-Content -LiteralPath $patch -Raw).Replace("`r`n","`n").TrimEnd()
if($actualPatch -cne $reviewed){throw 'The applied PecoFence patch does not exactly match the reviewed variant'}
$previous=$env:RUSTUP_TOOLCHAIN
$previousCargoTarget=$env:CARGO_TARGET_DIR
# cargo and the upstream packager must use the same absolute build directory.
# PowerShell Push-Location does not update the .NET process current directory.
$targetDir=Join-Path $SourceDirectory 'target/ouzen-organizer'
Push-Location -LiteralPath $SourceDirectory
try {
 Check 'rustup' @('toolchain','install','1.95.0-x86_64-pc-windows-msvc','--profile','minimal')
 $env:RUSTUP_TOOLCHAIN='1.95.0-x86_64-pc-windows-msvc'
 $env:CARGO_TARGET_DIR=$targetDir
 Check 'python' @('scripts/check-locales.py')
 Check 'cargo' @('test','--locked','--workspace')
 & ./scripts/make-windows.ps1 -Format Portable -TargetDir $targetDir -Repository osama2005/PecoFence
 if(-not $?){throw 'PecoFence portable packaging failed'}
 $zip=Join-Path $SourceDirectory 'dist/pecofence-v0.5.7-x64-portable.zip'
 if(!(Test-Path -LiteralPath $zip -PathType Leaf)){throw 'PecoFence portable payload missing'}
 $stage=$destination+'.stage-'+[Guid]::NewGuid().ToString('N')
 if(Test-Path -LiteralPath $stage){throw 'Organizer staging directory collision'}
 Expand-Archive -LiteralPath $zip -DestinationPath $stage
 Copy-Item -LiteralPath (Join-Path $SourceDirectory NOTICE) -Destination $stage
 Copy-Item -LiteralPath (Join-Path $root 'ThirdParty/PecoFence/README.md') -Destination (Join-Path $stage 'OUZEN-INTEGRATION.md')
 $peFiles=@('pecofence.exe','pecofence-cli.exe','pecofence-watchdog.exe','pecofence-shell.exe','WebView2Loader.dll')
 $expectedFiles=@($peFiles+@('LICENSE','NOTICE','THIRD-PARTY-LICENSES.txt','LICENSE-WebView2Loader.txt','README.md','UPGRADING.md','SKILL.md','OUZEN-INTEGRATION.md') | Sort-Object)
 $found=@(Get-ChildItem -LiteralPath $stage -Force | Sort-Object Name)
 if(@($found | Where-Object PSIsContainer).Count -ne 0 -or (($found.Name -join "`n") -cne ($expectedFiles -join "`n"))){throw 'Organizer archive has unexpected files or missing licenses'}
 foreach($name in $peFiles){
  $bytes=[IO.File]::ReadAllBytes((Join-Path $stage $name))
  if($bytes.Length -lt 128 -or $bytes[0]-ne 0x4d -or $bytes[1]-ne 0x5a){throw "Not a PE: $name"}
  $offset=[BitConverter]::ToInt32($bytes,0x3c)
  if($offset -lt 0 -or $offset -gt ($bytes.Length-6) -or [BitConverter]::ToUInt32($bytes,$offset) -ne 0x4550 -or [BitConverter]::ToUInt16($bytes,$offset+4) -ne 0x8664){throw "Not a Windows x64 PE: $name"}
 }
 if((Get-Item -LiteralPath (Join-Path $stage 'pecofence.exe')).VersionInfo.ProductVersion -cne '0.5.7'){throw 'Engine ProductVersion mismatch'}
 @{source=$pinned;patch=(Get-FileHash -LiteralPath $patch -Algorithm SHA256).Hash;files=@(Get-ChildItem -LiteralPath $stage -File | Sort-Object Name | ForEach-Object {@{name=$_.Name;sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $stage 'ouzen-engine-manifest.json') -Encoding utf8
 if(Test-Path -LiteralPath $destination){throw "Organizer destination already exists: $destination. Use a clean app staging directory; no user files were removed."}
 Move-Item -LiteralPath $stage -Destination $destination
} finally {
 Pop-Location
 $env:RUSTUP_TOOLCHAIN=$previous
 $env:CARGO_TARGET_DIR=$previousCargoTarget
}
