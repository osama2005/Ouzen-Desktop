[CmdletBinding()]
param([ValidateRange(3,3600)][int]$Seconds=60,[string]$Scenario='idle',[string]$Output='Ouzen-measurements.csv')
$ErrorActionPreference='Stop'
$last=@{}
$cores=[Environment]::ProcessorCount
$rows=for ($step=0; $step -le $Seconds; $step++) {
    $stamp=[DateTimeOffset]::UtcNow
    $totalCpu=0.0
    $totalRam=0L
    $valid=$true
    $processes=@(Get-Process -Name 'OuzenDesktop','Ouzen.Desktop.Core','Ouzen.Desktop.UI' -ErrorAction SilentlyContinue)
    if (-not $processes) {throw 'Start Ouzen Desktop first.'}
    foreach ($proc in $processes) {
        $cpu=$null
        if ($last.ContainsKey($proc.Id)) {
            $cpu=100.0*($proc.CPU-$last[$proc.Id].Time)/(($stamp-$last[$proc.Id].Stamp).TotalSeconds*$cores)
            $totalCpu+=$cpu
        } else { $valid=$false }
        $last[$proc.Id]=@{Time=$proc.CPU;Stamp=$stamp}
        $totalRam+=$proc.WorkingSet64
        if ($step -gt 0) {
            [pscustomobject]@{Time=$stamp.ToString('o');Scenario=$Scenario;Process=$proc.ProcessName;ID=$proc.Id;CPUPercent=$cpu;WorkingSetMiB=[Math]::Round($proc.WorkingSet64/1MB,2)}
        }
    }
    if ($step -gt 0 -and $valid) {
        [pscustomobject]@{Time=$stamp.ToString('o');Scenario=$Scenario;Process='Total';ID=0;CPUPercent=$totalCpu;WorkingSetMiB=[Math]::Round($totalRam/1MB,2)}
    }
    if ($step -lt $Seconds) {Start-Sleep -Seconds 1}
}
$rows | Export-Csv -Path $Output -NoTypeInformation -Encoding UTF8 -NoClobber
$rows | Group-Object Process | ForEach-Object {
    [pscustomobject]@{Process=$_.Name;AverageCPU=($_.Group | Measure-Object CPUPercent -Average).Average;AverageMiB=($_.Group | Measure-Object WorkingSetMiB -Average).Average;PeakMiB=($_.Group | Measure-Object WorkingSetMiB -Maximum).Maximum}
}
