# Runs the same suites in the regular (v0.111.0) and public-beta (v0.115.0) labs in parallel.
# Example: scripts/lab/run-release-checks.ps1 -Tag rel82k            (release suites)
#          scripts/lab/run-release-checks.ps1 -Tag rhy3 -Suite rhythm
#          -AllChecks also runs "whenChanged" suites (ancients) when nothing they cover changed.
#          The 115 lab runs smoke versions of the card sweep and power audit; -FullSweep runs the full ones there too.
#          -Parallel N sets concurrent games per lab (default 4, so 8 in total).
#Requires -Version 7
param([Parameter(Mandatory)][string]$Tag,[string[]]$Suite=@('release'),[int]$Parallel=4,[switch]$Headless,[double]$Speedup=8,[switch]$AllChecks,[switch]$FullSweep)
$ErrorActionPreference='Stop'
$runner=Join-Path $PSScriptRoot 'run-lab-checks.ps1'
# Fourth field: smoke sweep. Card behaviour doesn't differ by branch; check-branch-compat.py covers 115's API.
$labs=@(@('sts2-111-bal80c','v0.111.0','1',$false),@('sts2-115-parity-dec13','v0.115.0','5',-not $FullSweep))
$jobs=foreach($l in $labs){
 Start-Job -Name $l[0] -ArgumentList $runner,$l[0],$l[1],"$Tag$($l[2])",$Suite,$Parallel,$Headless.IsPresent,$Speedup,$AllChecks.IsPresent,$l[3] -ScriptBlock{
  param($runner,$lab,$ver,$tag,$suite,$parallel,$headless,$speedup,$all,$smoke)
  & $runner -LabName $lab -ExpectedVersion $ver -Tag $tag -Suite $suite -Parallel $parallel -Headless:$headless -Speedup $speedup -AllChecks:$all -SmokeSweep:$smoke *>&1 | ForEach-Object { "$_" } }}
$failed=@()
$ErrorActionPreference='Continue'
foreach($j in $jobs){
 Wait-Job $j | Out-Null
 "================= $($j.Name)"
 $out=@(Receive-Job $j 2>&1 | ForEach-Object { "$_" });$out
 # Job state alone can read Completed when nothing ran; require the runner's own pass line.
 if($j.State -ne 'Completed' -or $out -notcontains "ALL SUITES PASSED $($j.Name)"){$failed+=$j.Name}
 Remove-Job $j }
if($failed){Write-Host "LAB CHECKS FAILED: $($failed -join ', ')";exit 1}
'BOTH LABS PASSED'
