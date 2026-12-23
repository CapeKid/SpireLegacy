# Runs the same suites in the regular (v0.111.0) and public-beta (v0.115.0) labs in parallel.
# Example: scripts/lab/run-release-checks.ps1 -Tag rel82k            (release suites)
#          scripts/lab/run-release-checks.ps1 -Tag rhy3 -Suite rhythm
#          -AllChecks also runs the suites that groups skip when nothing they cover changed. Use it before a public release:
#          scripts/lab/run-release-checks.ps1 -Tag rel82k -Suite release,regression,balance-snapshots -AllChecks
#          Private releases run each cardOnly check (suites.json) in the 111 lab only and each systemOnly check in the 115 lab only,
#          and leave out publicOnly checks; -AllChecks runs everything in both.
#          The log lists each check's time (TIME lines); the next run starts the longest checks first.
#          The 115 lab runs smoke versions of the card sweep and power audit; -FullSweep runs the full ones there too.
#          -MaxGames N caps concurrent games across both labs (default 4); -Parallel N caps them per lab.
#          A failed check is retried once and reported as PASSED ON RETRY; -NoRetry turns that off.
#Requires -Version 7
param([Parameter(Mandatory)][string]$Tag,[string[]]$Suite=@('release'),[int]$Parallel=4,[int]$MaxGames=4,[switch]$NoRetry,[switch]$Headless,[double]$Speedup=8,[switch]$AllChecks,[switch]$FullSweep)
$ErrorActionPreference='Stop'
$runner=Join-Path $PSScriptRoot 'run-lab-checks.ps1'
# Fourth field: smoke sweep; fifth: leave systemOnly checks to the other lab. Card behaviour doesn't differ by branch; check-branch-compat.py covers 115's API.
$labs=@(@('sts2-111-bal80c','v0.111.0','1',$false,$true),@('sts2-115-parity-dec13','v0.115.0','5',(-not $FullSweep),$false))
$jobs=foreach($l in $labs){
 Start-Job -Name $l[0] -ArgumentList $runner,$l[0],$l[1],"$Tag$($l[2])",$Suite,$Parallel,$Headless.IsPresent,$Speedup,$AllChecks.IsPresent,$l[3],$MaxGames,$NoRetry.IsPresent,$l[4] -ScriptBlock{
  param($runner,$lab,$ver,$tag,$suite,$parallel,$headless,$speedup,$all,$smoke,$maxGames,$noRetry,$skipSystem)
  & $runner -LabName $lab -ExpectedVersion $ver -Tag $tag -Suite $suite -Parallel $parallel -Headless:$headless -Speedup $speedup -AllChecks:$all -SmokeSweep:$smoke -SkipSystemChecks:$skipSystem -MaxGames $maxGames -NoRetry:$noRetry *>&1 | ForEach-Object { "$_" } }}
$failed=@();$retried=@()
$ErrorActionPreference='Continue'
foreach($j in $jobs){
 Wait-Job $j | Out-Null
 "================= $($j.Name)"
 $out=@(Receive-Job $j 2>&1 | ForEach-Object { "$_" });$out
 $retried+=@($out | Where-Object { $_ -match '^PASSED ON RETRY' } | ForEach-Object { ($_ -split "`n")[0] })
 # Job state alone can read Completed when nothing ran; require the runner's own pass line.
 if($j.State -ne 'Completed' -or $out -notcontains "ALL SUITES PASSED $($j.Name)"){$failed+=$j.Name}
 Remove-Job $j }
if($retried){"$($retried.Count) check(s) failed once and passed on retry:";$retried}
if($failed){Write-Host "LAB CHECKS FAILED: $($failed -join ', ')";exit 1}
'BOTH LABS PASSED'
exit 0
