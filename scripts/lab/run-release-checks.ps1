# Runs the same suites in the regular (v0.111.0) and public-beta (v0.114.0) labs in parallel.
# Example: scripts/lab/run-release-checks.ps1 -Tag rel82k            (release suites)
#          scripts/lab/run-release-checks.ps1 -Tag rhy3 -Suite rhythm
#          -AllChecks also runs "whenChanged" suites (ancients) when nothing they cover changed.
#          -Parallel N sets concurrent games per lab (default 4, so 8 in total).
#Requires -Version 7
param([Parameter(Mandatory)][string]$Tag,[string[]]$Suite=@('release'),[int]$Parallel=4,[switch]$Headless,[double]$Speedup=8,[switch]$AllChecks)
$ErrorActionPreference='Stop'
$runner=Join-Path $PSScriptRoot 'run-lab-checks.ps1'
$labs=@(@('sts2-111-bal80c','v0.111.0','1'),@('sts2-114-bal80b','v0.114.0','4'))
$jobs=foreach($l in $labs){
 Start-Job -Name $l[0] -ArgumentList $runner,$l[0],$l[1],"$Tag$($l[2])",$Suite,$Parallel,$Headless.IsPresent,$Speedup,$AllChecks.IsPresent -ScriptBlock{
  param($runner,$lab,$ver,$tag,$suite,$parallel,$headless,$speedup,$all)
  & $runner -LabName $lab -ExpectedVersion $ver -Tag $tag -Suite $suite -Parallel $parallel -Headless:$headless -Speedup $speedup -AllChecks:$all *>&1 | ForEach-Object { "$_" } }}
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
