# Isolated follow-on installer acceptance. It never runs in the tutorial profile.
[CmdletBinding()]
param([ValidateSet('fresh','migration')][string]$Mode,[string]$App,[string]$Install,
      [string]$InstallerSha,[string]$Previous,[string]$Evidence)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or $env:GITHUB_REPOSITORY -cne 'osama2005/Ouzen-Desktop' -or
   $env:GITHUB_REF -cne 'refs/heads/ouzen-150-tutorial-capture-only'){throw 'Not the isolated hosted job'}
if($App -notlike "$env:RUNNER_TEMP\*" -or $Install -notlike "$env:RUNNER_TEMP\*" -or $Evidence -notlike "$env:RUNNER_TEMP\*" -or $InstallerSha -cnotmatch '^[0-9a-f]{64}$'){throw 'Unscoped installer inputs'}
if((Get-FileHash -LiteralPath $Install).Hash.ToLowerInvariant() -cne $InstallerSha){throw 'Candidate installer integrity'}
$oldSha='6736280f8311768cc4e4ab1d1df5a2021b6db5a5da3b614fe9931453cacd50eb'
$state=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$program=Join-Path $env:LOCALAPPDATA 'Programs\OuzenDesktop'
$reg='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\OuzenDesktop'
$desk=[Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)
$link=Join-Path $desk 'Ouzen Desktop.lnk'
$dest=if($Mode -eq 'fresh'){Join-Path $env:RUNNER_TEMP 'Ouzen tutorial acceptance custom path'}else{$program}
foreach($p in @($state,$program,$reg,$link,$dest,$Evidence)){
 if(Test-Path -LiteralPath $p){throw 'Expected a fresh disposable account and app paths'}
}
if(Get-Process -Name 'OuzenDesktop','Ouzen.Desktop.UI','Ouzen.Desktop.Core' -ErrorAction SilentlyContinue){throw 'Unexpected existing application process'}
function Run-Setup([string]$Path,[string]$Flags){
 $p=Start-Process -FilePath $Path -ArgumentList $Flags -PassThru
 if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Installer failed to complete'}
}
function Read-Install([string]$Version){
 $item=Get-ItemProperty -LiteralPath $reg
 if($item.InstallLocation.TrimEnd('\') -cne $dest.TrimEnd('\') -or $item.DisplayVersion -cne $Version){throw 'Installation registry mismatch'}
 $shell=New-Object -ComObject WScript.Shell
 if(!(Test-Path -LiteralPath $link -PathType Leaf) -or $shell.CreateShortcut($link).TargetPath -cne (Join-Path $dest 'OuzenDesktop.exe')){throw 'Desktop shortcut not preserved at exact path'}
}
$count=0
if($Mode -eq 'migration'){
 if($Previous -notlike "$env:RUNNER_TEMP\*" -or (Get-Item -LiteralPath $Previous).Length -ne 68869181 -or
   (Get-FileHash -LiteralPath $Previous).Hash.ToLowerInvariant() -cne $oldSha){throw 'Previous official 1.4 installer digest'}
 Run-Setup $Previous '/S'
 Read-Install '1.4.0'
 $null=New-Item -ItemType Directory -Path $state -Force
 $settings=Join-Path $state 'settings.json'
 if(Test-Path -LiteralPath $settings){throw 'Refuse an existing settings file'}
 '{"schema":1,"lang":"ar","profile":"desktop","theme":"Ouzen Blue","limit":15,"walls":{},"widgets":[],"docks":[],"groups":[],"rules":[]}' |
    Set-Content -LiteralPath $settings -Encoding utf8NoBOM
 $before=(Get-FileHash -LiteralPath $settings).Hash
 Run-Setup $Install '/S'
 if((Get-FileHash -LiteralPath $settings).Hash -cne $before){throw 'Installer changed seeded legacy settings'}
}else{
 Run-Setup $Install "/S /D=$dest"
}
Read-Install '1.5.0'
# Match every supplied portable file vs actual installed payload; installer-created
# control/uninstall files are not expected in portable and not counted.
if(Get-ChildItem -LiteralPath $dest -Force -Recurse -Attributes ReparsePoint){throw 'Refuse reparse install payload'}
foreach($f in (Get-ChildItem -LiteralPath $App -Recurse -Force -File)){
 $rel=[IO.Path]::GetRelativePath($App,$f.FullName)
 $i=Join-Path $dest $rel
 if(!(Test-Path -LiteralPath $i -PathType Leaf) -or (Get-FileHash -LiteralPath $i).Hash -cne (Get-FileHash -LiteralPath $f.FullName).Hash){throw 'Installer payload differs from attested portable'}
 $count++
}
if($count -lt 3){throw 'No attested payload comparison was performed'}
& "$env:GITHUB_WORKSPACE\Ouzen.Desktop.Tests\FullSmoke.ps1" -App $dest | Out-Null
if($Mode -eq 'migration'){
 $after=Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
 if($after.lang -cne 'ar' -or $after.limit -ne 15){throw 'Upgraded application failed to load legacy settings'}
}
$null=New-Item -ItemType Directory -Path $Evidence
[ordered]@{
 version='1.5.0';mode=$Mode;result='PASS'; portable_payload_files_matched=$count;
 launch='FullSmoke native + WinUI'; custom_path=($Mode -eq 'fresh'); prior_release=$(if($Mode -eq 'migration'){'1.4.0'}else{$null});
 prior_settings_fixture_preserved=($Mode -eq 'migration'); shortcut_target_verified=$true;
 installer_sha256=$InstallerSha; source_run=$env:SOURCE_RUN
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Evidence 'installer-evidence.json') -Encoding utf8
