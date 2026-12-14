# Runs run-lab-checks.ps1 on several labs at once. Each lab has its own game copy and each check its own
# profile (the oracle talks through files in that profile), so labs do not interfere.
# Only -FullLab runs the full card sweep; the others run the smoke sweep (see -SmokeSweep).
# Each lab's output goes to private/<Tag>-<LabName>.log.
# Example: scripts/lab/run-lab-matrix.ps1 -Tag rel90 -Suite release,localization
#Requires -Version 7
param(
 [Parameter(Mandatory)][string]$Tag,
 [string[]]$Suite=@('release'),
 [string[]]$Labs=@('sts2-111-bal80c=v0.111.0','sts2-114-bal80a=v0.114.0','sts2-115-parity-dec13=v0.115.0'),
 [string]$FullLab='',
 [int]$Parallel=2)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$runner=Join-Path $PSScriptRoot 'run-lab-checks.ps1'
$entries=@($Labs | ForEach-Object { $n,$v=$_ -split '=',2; [pscustomobject]@{Name=$n;Version=$v} })
if(-not $FullLab){$FullLab=$entries[-1].Name}
if($FullLab -notin $entries.Name){throw "FullLab $FullLab is not in -Labs"}
$started=Get-Date
$jobs=foreach($e in $entries){
 while(@(Get-Job -State Running).Count -ge $Parallel){Start-Sleep -Seconds 5}
 $log=Join-Path $root "private/$Tag-$($e.Name).log"
 Write-Host "Starting $($e.Name) ($($e.Version))$(if($e.Name -ne $FullLab){' with smoke sweep'}) -> $log"
 Start-Job -Name $e.Name -ArgumentList $runner,$e.Name,$e.Version,"$Tag$($e.Version -replace '[v.]','')",$Suite,($e.Name -ne $FullLab),$log -ScriptBlock {
  param($runner,$name,$version,$tag,$suite,$smoke,$log)
  & $runner -LabName $name -ExpectedVersion $version -Tag $tag -Suite $suite -SmokeSweep:$smoke *>&1 | ForEach-Object { "$_" } | Set-Content -LiteralPath $log
 }
}
$jobs | Wait-Job | Out-Null
$failed=@()
foreach($j in $jobs){
 $log=Join-Path $root "private/$Tag-$($j.Name).log"
 $ok=(Get-Content -LiteralPath $log -Tail 3 -ErrorAction SilentlyContinue) -match 'ALL SUITES PASSED'
 "$($j.Name): $(if($ok){'passed'}else{'FAILED'})"
 if(-not $ok){$failed+=$j.Name}
 Remove-Job $j -Force
}
"Elapsed $([int]((Get-Date)-$started).TotalMinutes) min"
if($failed){throw "Failed labs: $($failed -join ', ')"}
