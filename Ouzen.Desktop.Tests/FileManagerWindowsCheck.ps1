# Disposable hosted runner only. Actual UI then native bin check for a unique fixture.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App)
if($PSVersionTable.PSVersion.Major -lt 7){throw 'Run this screenshot harness from PowerShell 7'}
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Hosted CI only'}
$app=[IO.Path]::GetFullPath($App)
$root=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$log=Join-Path $root 'ui.log'
if(Test-Path -LiteralPath $root){throw 'Expected new disposable test profile'}
$env:OUZEN_CHECK_UI='1'
$env:OUZEN_CHECK_FILES='1'
function Wait-For([scriptblock]$condition,[int]$seconds,[string]$message){
 $until=(Get-Date).AddSeconds($seconds)
 while((Get-Date)-lt $until){if(&$condition){return};Start-Sleep -Milliseconds 250}
 throw $message
}
try{
 foreach($lang in @('en','ar')){
  if(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue){throw 'Existing Ouzen test process'}
  # The first language intentionally exercises dual-pane session persistence.
  # The second screenshot lane must use a fresh layout, not inherit the deleted synthetic paths.
  if($lang -ceq 'ar'){
   $session=Join-Path $root 'FileManager\session.json'
   $f=Get-Item -LiteralPath $session -Force; $dir=Get-Item -LiteralPath $f.DirectoryName -Force
   if($f.PSIsContainer -or ($f.Attributes -band [IO.FileAttributes]::ReparsePoint) -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $f.Length -gt 128KB){throw 'Unsafe synthetic session'}
   $j=Get-Content -LiteralPath $session -Raw|ConvertFrom-Json
   if($j.Version -ne 1 -or !$j.Dual -or @($j.Panes).Count -ne 2 -or @($j.Panes|ForEach-Object Tabs).Count -ne 2){throw 'Expected exact preceding English dual session'}
   $tabs=@($j.Panes|ForEach-Object Tabs); $p0=[IO.Path]::GetFullPath($tabs[0].Path); $p1=[IO.Path]::GetFullPath($tabs[1].Path); $parent=[IO.Path]::GetDirectoryName($p0)
   if([IO.Path]::GetFileName($p0) -cne 'left' -or [IO.Path]::GetFileName($p1) -cne 'right' -or [IO.Path]::GetDirectoryName($p1) -ine $parent -or [IO.Path]::GetFileName($parent) -cnotlike 'Ouzen-file-ui-*' -or [IO.Path]::GetDirectoryName($parent).TrimEnd('\') -ine [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')){throw 'Session paths not exact disposable fixture'}
   Remove-Item -LiteralPath $session
   if(Test-Path -LiteralPath $session){throw 'Failed synthetic session reset'}
  }
  New-Item -ItemType Directory -Path $root -Force|Out-Null
  $settings=Join-Path $root 'settings.json'
  if(Test-Path $settings){$state=Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable;$state.lang=$lang}
  else{$state=@{schema=1;lang=$lang;profile='desktop';walls=@{};widgets=@();docks=@();groups=@();rules=@()}}
  [IO.File]::WriteAllText($settings,($state|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
  $marker='File manager QA passed '+$lang.ToUpperInvariant()
  $before=if(Test-Path -LiteralPath $log -PathType Leaf){@(Select-String -LiteralPath $log -SimpleMatch $marker).Count}else{0}
  Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full'|Out-Null
  Wait-For { if(Test-Path -LiteralPath $log -PathType Leaf){@(Select-String -LiteralPath $log -SimpleMatch $marker).Count -gt $before}else{$false} } 100 "File manager UI $lang failed"
  Wait-For { !(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue) } 30 'UI did not close'
  foreach($name in @('Files-single','Files-dual')){
   $image=Join-Path $root ($name+'-'+$lang.ToUpperInvariant()+'.png')
   if(!(Test-Path $image) -or (Get-Item $image).Length -lt 10000){throw "Missing real screenshot: $image"}
  }
 }
 $env:OUZEN_CHECK_RECYCLE='1'
 $result=dotnet run --project (Join-Path $PSScriptRoot 'FileManagerFixtures/FileManagerFixtures.csproj') -c Release
 if($LASTEXITCODE -ne 0){throw 'File manager fixture tests failed'}
 $result|Write-Host
 $name=($result|Where-Object {$_ -like 'RECYCLE_FIXTURE=*'}|Select-Object -Last 1) -replace '^RECYCLE_FIXTURE=',''
 if(!$name){throw 'Native recycle fixture was not run'}
 $shell=New-Object -ComObject Shell.Application
 $bin=$shell.Namespace(10)
 if(!$bin){throw 'Windows Recycle Bin unavailable'}
 $match=@($bin.Items()|Where-Object {$_.Name -eq $name -or $_.Name -eq [IO.Path]::GetFileNameWithoutExtension($name)})
 if($match.Count -ne 1){throw 'Deleted fixture was not confirmed in actual Recycle Bin'}
 Write-Host 'PASS File Manager English and Arabic actual panes, tabs, filter, copy, screenshots, and actual Recycle Bin item.'
}finally{
 Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_RECYCLE -ErrorAction SilentlyContinue
 if(Test-Path $log){Get-Content $log -Tail 45}
}
