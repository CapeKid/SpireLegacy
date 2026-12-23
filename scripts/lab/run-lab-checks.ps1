# Installs the current Release DLL, manifest and mod art in one private lab, then runs
# in-game check suites from scripts/lab/suites.json. Each check gets a fresh game and profile.
# -Suite takes suite or group names (release, regression, balance-snapshots); a failed check is
# retried once at the end, alone and in a fresh game and profile; a pass there is reported as PASSED ON RETRY
# with the first failure, whose profile is kept. The rest still run.
# Checks run in parallel (-Parallel and -MaxGames, default 4) at 8x game speed (-Speedup).
# Example: scripts/lab/run-lab-checks.ps1 -LabName sts2-111-bal80c -ExpectedVersion v0.111.0 -Tag rel82k1 -Suite release
#Requires -Version 7
param(
 [Parameter(Mandatory)][string]$LabName,
 [Parameter(Mandatory)][string]$ExpectedVersion,
 [Parameter(Mandatory)][string]$Tag,
 [string[]]$Suite=@('release'),
 # Card behaviour does not differ between game branches (check-branch-compat.py covers API breaks),
 # so secondary branches can run smoke versions: the 45-card sweep instead of the full card sweep,
 # and the power audit's smoke tag (one mode per class, base form only). Group suites also skip their
 # cardOnly checks (see suites.json) there, unless -AllChecks is passed.
 [switch]$SmokeSweep,
 # Group suites skip their systemOnly checks here, unless -AllChecks is passed (another lab runs them).
 [switch]$SkipSystemChecks,
 # Concurrent game instances in this lab; 1 runs checks one at a time.
 [ValidateRange(1,16)][int]$Parallel=4,
 # Concurrent games across all labs on this PC. Each game normally peaks at 1.2-1.4 GB, so eight at once
 # leave a 16 GB PC short of memory.
 [ValidateRange(1,16)][int]$MaxGames=4,
 # No rendering at all (Godot --headless). Screenshot checks (class-size, localization, ancients) fail headless.
 [switch]$Headless,
 # Minimum game speed in test mode (HEIR_TEST_SPEEDUP, 1-8). 1 restores real time for checks that never set a speed.
 [ValidateRange(1,8)][double]$Speedup=8,
 # Run "whenChanged" and "whenCardsChanged" suites (see suites.json) even when nothing they cover changed.
 [switch]$AllChecks,
 # Report failures at once instead of retrying them.
 [switch]$NoRetry)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$private=(Resolve-Path (Join-Path $root 'private')).Path
$config=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'suites.json') -Raw | ConvertFrom-Json
# pwsh -File passes 'a,b' as one string.
$Suite=@($Suite | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$names=@($Suite | ForEach-Object { if($config.groups.$_){$config.groups.$_}else{$_} } | Select-Object -Unique)
# A "whenChanged" suite pulled in by a group runs only if a file matching its pattern changed since the
# last "Release ..." commit before HEAD, or is uncommitted. Naming the suite directly or -AllChecks forces it.
# "whenCardsChanged" suites work the same way, by card and effect id (cards_changed.py).
$py=if($env:SPIRE_PYTHON){$env:SPIRE_PYTHON}else{Join-Path $root 'tools/python/Scripts/python.exe'}
if(-not (Test-Path -LiteralPath $py)){throw "Python not found at $py; set SPIRE_PYTHON."}
$direct=@($Suite | Where-Object { -not $config.groups.$_ })
if(-not $AllChecks){
 $base=git -C $root log -1 --grep='^Release ' --format=%H HEAD~1 2>$null
 $changed=if($LASTEXITCODE -eq 0 -and $base){@(git -C $root diff --name-only $base)+@(git -C $root ls-files --others --exclude-standard)}else{$null}
 $cardSuites=@()
 if($null -ne $changed){$cardSuites=@(& $py -X utf8 (Join-Path $PSScriptRoot 'cards_changed.py') $base);if($LASTEXITCODE -ne 0){throw 'cards_changed.py failed'}}
 $names=@($names | Where-Object {
  $pattern=$config.whenChanged.$_;$byCard=$config.whenCardsChanged.PSObject.Properties.Name -contains $_
  if((-not $pattern -and -not $byCard) -or $_ -in $direct -or $null -eq $changed){return $true}
  if(($pattern -and ($changed -match $pattern)) -or $_ -in $cardSuites){return $true}
  "Skipped ${_}: nothing it covers changed since $($base.Substring(0,7))" | Out-Host;$false })}
foreach($name in $names){if(-not $config.suites.$name){throw "Unknown suite '$name'. Groups: $($config.groups.PSObject.Properties.Name -join ', '). Suites: $($config.suites.PSObject.Properties.Name -join ', ')"}}

$lab=Join-Path $private $LabName
$version=(Get-Content -LiteralPath (Join-Path $lab 'release_info.json') -Raw | ConvertFrom-Json).version
if($version -ne $ExpectedVersion -or -not (Get-Content -LiteralPath (Join-Path $lab 'lab-provenance.json') -Raw | ConvertFrom-Json).independentCopies){throw "Unexpected lab: $LabName is $version"}
$exe=Join-Path $lab 'SlayTheSpire2.exe'
if(Get-CimInstance Win32_Process | Where-Object ExecutablePath -EQ $exe){throw 'Lab is occupied'}

# Install the build under test. Art is copied too: stale lab art fails the card sweep.
# assets.json/host_assets.json stay out; the game parses them as manifests.
$mod=Join-Path $lab 'mods/SpireLegacy'
Copy-Item -LiteralPath (Join-Path $root 'sts2/bin/Release/net9.0/SpireLegacy.dll') -Destination $mod -Force
Copy-Item -LiteralPath (Join-Path $root 'sts2/SpireLegacy.json') -Destination $mod -Force
$art=Join-Path $root 'src/main/resources/heir'
Get-ChildItem -LiteralPath $art -Recurse -File | Where-Object { $_.DirectoryName -ne $art -or $_.Name -notin 'assets.json','host_assets.json' } | ForEach-Object {
 $target=Join-Path (Join-Path $mod 'heir') $_.FullName.Substring($art.Length+1)
 $old=Get-Item -LiteralPath $target -ErrorAction SilentlyContinue
 if($old -and $old.Length -eq $_.Length -and $old.LastWriteTimeUtc -eq $_.LastWriteTimeUtc){return}
 New-Item -Path (Split-Path $target) -ItemType Directory -Force | Out-Null
 Copy-Item -LiteralPath $_.FullName -Destination $target -Force }
$hash=(Get-FileHash -LiteralPath (Join-Path $mod 'SpireLegacy.dll')).Hash.ToLowerInvariant()
New-Item -Path (Join-Path $private 'sts2-evidence') -ItemType Directory -Force | Out-Null
"Lab $LabName ($version), DLL $hash, suites: $($names -join ', ')"

# Checks are independent (own profile, own game, own env), so they run as concurrent game
# instances. -Parallel 1 gives the old sequential order. Env goes to each child process directly
# (never $env:), because parallel runspaces share one process environment.

# Builds one runnable check. The retry pass builds it again with its own tag, because profile, log and
# evidence names all come from the tag and must not overwrite the first attempt's.
function New-LabJob($Name,$Check,$SuiteTag){
 $label=$Check.script -replace '\.py$',''
 if($Check.name){$label+="-$($Check.name)"}
 $profile=Join-Path $private $(if($Check.profile){$Check.profile -replace '\{tag\}',$SuiteTag}else{"sts2-$SuiteTag-$label-profile"})
 if(Test-Path -LiteralPath $profile){throw "Profile already exists: $profile. Use a new -Tag."}
 $templates=@(if($Check.args){$Check.args}else{'{profile}'})
 # Smoke rewrites touch only the {tag} templates; rewriting after substitution also renamed the profile path.
 if($SmokeSweep -and $Name -eq 'card-sweep'){$templates=@($templates | ForEach-Object { $_ -replace '^\{tag\}-all-','{tag}-smoke-' })}
 if($SmokeSweep -and $Check.script -eq 'sts2-power-audit.py'){$templates=@($templates | ForEach-Object { $_ -replace '^\{tag\}-power$','{tag}-power-smoke' })}
 $arguments=@($templates | ForEach-Object { $_ -replace '\{profile\}',$profile -replace '\{tag\}',$SuiteTag })
 # A check that times effects with wall-clock sleeps sets "speedup" (e.g. 1) in suites.json.
 [pscustomobject]@{Suite=$Name;Label=$label;Check=$Check;Profile=$profile;Speedup=$(if($Check.speedup){[double]$Check.speedup}else{$Speedup})
  Log=$(if($Check.log){Join-Path $private ($Check.log -replace '\{tag\}',$SuiteTag)}else{Join-Path $profile 'launch.log'})
  Script=(Join-Path $root "scripts/$($Check.script)");Arguments=$arguments}}
# Two suites in one run can list the same check (same script, args template and speed); it runs once.
$seen=@{};$left=@()
$jobs=@(foreach($name in $names){
 foreach($check in $config.suites.$name){
  if(-not $AllChecks -and $name -notin $direct -and (($SmokeSweep -and $check.cardOnly) -or ($SkipSystemChecks -and $check.systemOnly) -or $check.publicOnly)){$left+=$name;continue}
  $key="$($check.script)|$(@($check.args) -join '|')|$($check.profile)|$($check.speedup)"
  if($seen.ContainsKey($key)){"Skipped $name/$($check.script -replace '\.py$','')$(if($check.name){"-$($check.name)"}): already runs in $($seen[$key])" | Out-Host;continue}
  $seen[$key]=$name
  New-LabJob $name $check "$Tag-$name"}})
$left=@($left | Select-Object -Unique)
if($left){"Checks left to the other lab or to -AllChecks: $($left -join ', ')"}
$names=@($names | Where-Object { $_ -notin $left -or $_ -in $jobs.Suite })
# Longest first, by each check's time in the last run here, so no long check is left running alone at the end.
# A check without a recorded time goes first.
$timingFile=Join-Path $private "sts2-evidence/lab-timings-$LabName.json"
$timings=if(Test-Path -LiteralPath $timingFile){Get-Content -LiteralPath $timingFile -Raw | ConvertFrom-Json -AsHashtable}else{@{}}
$jobs=@($jobs | Sort-Object -Stable -Descending { $id="$($_.Suite)/$($_.Label)";if($timings.ContainsKey($id)){$timings[$id]}else{[int]::MaxValue} })
$dupes=$jobs | Group-Object Profile | Where-Object Count -GT 1
if($dupes){throw "Checks share a profile: $($dupes.Name -join ', ')"}

# Each game gets its own Godot user folder (APPDATA points into its profile), seeded with the lab's
# settings, so concurrent games never share shader cache, logs or crash reports.
$userDirName=[regex]::Match((Get-Content -LiteralPath (Join-Path $lab 'override.cfg') -Raw),'custom_user_dir_name="([^"]+)"').Groups[1].Value
if(-not $userDirName){throw "No custom user dir in $lab/override.cfg"}
$userSeed=Join-Path $env:APPDATA $userDirName
$gameArgs='--force-steam=off --rendering-method gl_compatibility --rendering-driver opengl3 --position -2000,-2000'
if($Headless){$gameArgs='--force-steam=off --headless'}
# Sped-up games advance a fixed 1/90 s (times the speed) per frame, however slow the PC is. Without it, v0.111 moves
# hand cards by Lerp(target, delta*7) unclamped: at 8x, frames over 36 ms make positions grow exponentially, then the
# card trail draws a point every 48 px and the game freezes and fills memory. v0.115 clamps the lerp.
$fixedStep='--fixed-fps 90'

$runCheck={
 $job=$_;$exe=$using:exe;$lab=$using:lab;$py=$using:py
 $ErrorActionPreference='Stop'
 $appData=Join-Path $job.Profile 'appdata'
 $environment=@{HEIR_TEST_MODE='1';HEIR_TEST_ROOT=$using:private;HEIR_DATA_DIR=$job.Profile;HEIR_EXPECTED_DLL_SHA256=$using:hash;APPDATA=$appData;HEIR_TEST_SPEEDUP=[string]$job.Speedup}
 $id="$($job.Suite)/$($job.Label)";$started=Get-Date;$child=$null
 try{
  New-Item -Path $job.Profile -ItemType Directory | Out-Null
  $userDir=New-Item -Path (Join-Path $appData $using:userDirName) -ItemType Directory -Force
  foreach($seed in 'default','mod_configs','steam','localization_override','shader_cache','sentry.dat'){
   $source=Join-Path $using:userSeed $seed
   if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination $userDir -Recurse -Force}}
  $err=Join-Path $job.Profile 'errors.log';$checkLog=Join-Path $job.Profile 'check.log'
  # At most two games load at once across all labs (concurrent loads can stall); a failed start is retried once.
  $gate=[System.Threading.Semaphore]::new(2,2,'SpireLegacyLabStart')
  $admit=[System.Threading.Semaphore]::new(1,1,'SpireLegacyLabAdmit')
  foreach($attempt in 1..2){
   [void]$gate.WaitOne()
   try{
    # One start is admitted at a time, across labs, once a game slot and enough memory are free.
    # With no lab game running it always proceeds, so low memory slows a run but never blocks it.
    [void]$admit.WaitOne()
    try{
     while($true){
      $running=@(Get-Process SlayTheSpire2 -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith("$using:private\",[StringComparison]::OrdinalIgnoreCase) }).Count
      if(-not $running){break}
      $os=Get-CimInstance Win32_OperatingSystem  # KB
      if($running -lt $using:MaxGames -and $os.FreeVirtualMemory -ge 4MB -and $os.FreePhysicalMemory -ge 700KB){break}
      Start-Sleep -Seconds 1}
     $child=Start-Process -FilePath $exe -WorkingDirectory $lab -ArgumentList $(if($job.Speedup -gt 1){"$using:gameArgs $using:fixedStep"}else{$using:gameArgs}) -WindowStyle Hidden -PassThru -RedirectStandardOutput $job.Log -RedirectStandardError $err -Environment $environment
     $started=Get-Date  # Leave out the wait for a free game slot.
    }finally{[void]$admit.Release()}
    $deadline=[DateTime]::UtcNow.AddSeconds(90)
    do{Start-Sleep -Milliseconds 250;$output=(Get-Content -LiteralPath $job.Log -Raw -ErrorAction SilentlyContinue)+(Get-Content -LiteralPath $err -Raw -ErrorAction SilentlyContinue)}
    until($output -match 'Time to main menu' -or $child.HasExited -or [DateTime]::UtcNow -ge $deadline)
   }finally{[void]$gate.Release()}
   if($output -match 'Spire Legacy StS2 port initialized' -and $output -match 'Time to main menu'){break}
   $live=Get-CimInstance Win32_Process -Filter "ProcessId=$($child.Id)"
   if($live){if($live.ExecutablePath -ne $exe){throw 'Unexpected game process path'};Stop-Process -Id $child.Id;Wait-Process -Id $child.Id -ErrorAction SilentlyContinue}
   if($attempt -eq 2){throw "Lab did not start for $id"}
   "retrying start for $id" | Out-Host}
  try{
   $pyEnv=$environment.Clone();$pyEnv.HEIR_GAME_LOG=$job.Log;if($env:HEIR_ORACLE_TIMING){$pyEnv.HEIR_ORACLE_TIMING=$env:HEIR_ORACLE_TIMING}
   $pyErr=Join-Path $job.Profile 'check.err.log'
   $run=Start-Process -FilePath $py -ArgumentList (@($job.Script)+$job.Arguments | ForEach-Object { '"'+$_+'"' }) -WindowStyle Hidden -PassThru -RedirectStandardOutput $checkLog -RedirectStandardError $pyErr -Environment $pyEnv
   $run.WaitForExit();$code=$run.ExitCode
   if($code){
    $why=Select-String -LiteralPath $err -Pattern 'Exception:' -ErrorAction SilentlyContinue | Select-Object -First 1
    $tail=((Get-Content -LiteralPath $checkLog -Tail 4 -ErrorAction SilentlyContinue)+(Get-Content -LiteralPath $pyErr -Tail 6 -ErrorAction SilentlyContinue)) -join "`n"
    throw "$id failed ($code)$(if($why){': '+$why.Line.Trim()}) — profile $($job.Profile)`n$tail"}
  }finally{
   $live=Get-CimInstance Win32_Process -Filter "ProcessId=$($child.Id)"
   if($live){if($live.ExecutablePath -ne $exe){throw 'Unexpected game process path'};Stop-Process -Id $child.Id;Wait-Process -Id $child.Id -ErrorAction SilentlyContinue}}
  Remove-Item -LiteralPath $appData -Recurse -Force -ErrorAction SilentlyContinue  # failed checks keep theirs for diagnosis
  $seconds=[int]((Get-Date)-$started).TotalSeconds
  "== $id passed (${seconds}s)" | Out-Host
  [pscustomobject]@{Suite=$job.Suite;Id=$id;Failed=$false;Message='';Job=$job;Seconds=$seconds}
 }catch{
  "FAILED $($_.Exception.Message)" | Out-Host
  [pscustomobject]@{Suite=$job.Suite;Id=$id;Failed=$true;Message=$_.Exception.Message;Job=$job;Seconds=[int]((Get-Date)-$started).TotalSeconds}
 }
}
$results=@($jobs | ForEach-Object -ThrottleLimit $Parallel -Parallel $runCheck)
$failures=@($results | Where-Object Failed)
foreach($r in $results){if(-not $r.Failed){$timings[$r.Id]=$r.Seconds}}
$timings | ConvertTo-Json | Set-Content -LiteralPath $timingFile
foreach($r in $results | Sort-Object Seconds -Descending){"TIME $($r.Seconds)s $($r.Id)$(if($r.Failed){' (failed)'})"}
# Many failures mean a broken build rather than a busy machine, so they are not retried.
$maxRetries=8;$recovered=@()
if($failures.Count -gt $maxRetries){"Not retrying: $($failures.Count) checks failed (limit $maxRetries)."}
elseif($failures -and -not $NoRetry){
 "Retrying $($failures.Count) failed check(s) one at a time: $($failures.Id -join ', ')"
 $first=@{};foreach($f in $failures){$first[$f.Id]=$f}
 $again=@($failures | ForEach-Object { New-LabJob $_.Suite $_.Job.Check "$Tag-r2-$($_.Suite)" })
 $second=@($again | ForEach-Object -ThrottleLimit 1 -Parallel $runCheck)
 $recovered=@($second | Where-Object { -not $_.Failed } | ForEach-Object { $first[$_.Id] })
 $failures=@($second | Where-Object Failed)}
# Output stream, not Out-Host: run-release-checks.ps1 only sees this.
foreach($f in $failures){"FAILURE $($f.Id) ${LabName}: $($f.Message)"}
foreach($r in $recovered){"PASSED ON RETRY $($r.Id) $LabName; first failure: $($r.Message)"}
foreach($name in $names){if(-not ($failures | Where-Object Suite -EQ $name)){"SUITE PASSED $name $LabName"}}
if($failures){throw "$($failures.Count) failed in ${LabName}: $(($failures.Id) -join ', ')"}
"ALL SUITES PASSED $LabName"
