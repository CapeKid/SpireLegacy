# Runs the same suites in the regular (v0.111.0) and public-beta (v0.114.0) labs in parallel.
# Example: scripts/lab/run-release-checks.ps1 -Tag rel82k            (release suites)
#          scripts/lab/run-release-checks.ps1 -Tag rhy3 -Suite rhythm
param([Parameter(Mandatory)][string]$Tag,[string[]]$Suite=@('release'))
$ErrorActionPreference='Stop'
$runner=Join-Path $PSScriptRoot 'run-lab-checks.ps1'
$labs=@(@('sts2-111-bal80c','v0.111.0','1'),@('sts2-114-bal80b','v0.114.0','4'))
$jobs=foreach($l in $labs){
 Start-Job -Name $l[0] -ArgumentList $runner,$l[0],$l[1],"$Tag$($l[2])",$Suite -ScriptBlock{
  param($runner,$lab,$ver,$tag,$suite)
  & $runner -LabName $lab -ExpectedVersion $ver -Tag $tag -Suite $suite 2>&1 | ForEach-Object { "$_" } }}
$failed=@()
$ErrorActionPreference='Continue'
foreach($j in $jobs){
 Wait-Job $j | Out-Null
 "================= $($j.Name)"
 Receive-Job $j 2>&1 | ForEach-Object { "$_" }
 if($j.State -ne 'Completed'){$failed+=$j.Name}
 Remove-Job $j }
if($failed){throw "Lab checks failed: $($failed -join ', ')"}
'BOTH LABS PASSED'
