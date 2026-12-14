# Installs the current Release DLL, manifest and mod art in one private lab, then runs
# in-game check suites from scripts/lab/suites.json. Each check gets a fresh game and profile.
# -Suite takes suite or group names (release, regression, balance-snapshots); a failed check is
# reported and the rest still run, unless -StopOnFailure.
# Example: scripts/lab/run-lab-checks.ps1 -LabName sts2-111-bal80c -ExpectedVersion v0.111.0 -Tag rel82k1 -Suite release
#Requires -Version 7
param(
 [Parameter(Mandatory)][string]$LabName,
 [Parameter(Mandatory)][string]$ExpectedVersion,
 [Parameter(Mandatory)][string]$Tag,
 [string[]]$Suite=@('release'),
 [switch]$StopOnFailure,
 # Card behaviour does not differ between game branches (check-branch-compat.py covers API breaks),
 # so secondary branches can run the 45-card smoke sweep instead of the full card sweep.
 [switch]$SmokeSweep)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$private=(Resolve-Path (Join-Path $root 'private')).Path
$config=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'suites.json') -Raw | ConvertFrom-Json
$names=@($Suite | ForEach-Object { if($config.groups.$_){$config.groups.$_}else{$_} } | Select-Object -Unique)
foreach($name in $names){if(-not $config.suites.$name){throw "Unknown suite '$name'. Groups: $($config.groups.PSObject.Properties.Name -join ', '). Suites: $($config.suites.PSObject.Properties.Name -join ', ')"}}
$py=if($env:SPIRE_PYTHON){$env:SPIRE_PYTHON}else{Join-Path $root 'tools/python/Scripts/python.exe'}
if(-not (Test-Path -LiteralPath $py)){throw "Python not found at $py; set SPIRE_PYTHON."}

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
 New-Item -Path (Split-Path $target) -ItemType Directory -Force | Out-Null
 Copy-Item -LiteralPath $_.FullName -Destination $target -Force }
$hash=(Get-FileHash -LiteralPath (Join-Path $mod 'SpireLegacy.dll')).Hash.ToLowerInvariant()
New-Item -Path (Join-Path $private 'sts2-evidence') -ItemType Directory -Force | Out-Null
"Lab $LabName ($version), DLL $hash, suites: $($names -join ', ')"

$failures=@()
foreach($name in $names){
 $suiteTag="$Tag-$name";$suiteFailed=$false
 foreach($check in $config.suites.$name){
  if($suiteFailed){break}
  $label=$check.script -replace '\.py$',''
  if($check.name){$label+="-$($check.name)"}
  $profile=Join-Path $private $(if($check.profile){$check.profile -replace '\{tag\}',$suiteTag}else{"sts2-$suiteTag-$label-profile"})
  if(Test-Path -LiteralPath $profile){throw "Profile already exists: $profile. Use a new -Tag."}
  New-Item -Path $profile -ItemType Directory | Out-Null
  $log=if($check.log){Join-Path $private ($check.log -replace '\{tag\}',$suiteTag)}else{Join-Path $profile 'launch.log'}
  $err=Join-Path $profile 'errors.log'
  $arguments=@(@(if($check.args){$check.args}else{'{profile}'}) | ForEach-Object { $_ -replace '\{profile\}',$profile -replace '\{tag\}',$suiteTag })
  if($SmokeSweep -and $name -eq 'card-sweep'){$arguments=@($arguments | ForEach-Object { $_ -replace '-all$','-smoke' })}
  $env:HEIR_TEST_MODE='1';$env:HEIR_TEST_ROOT=$private;$env:HEIR_DATA_DIR=$profile;$env:HEIR_EXPECTED_DLL_SHA256=$hash
  $child=$null
  try{
  $child=Start-Process -FilePath $exe -WorkingDirectory $lab -ArgumentList '--force-steam=off --rendering-method gl_compatibility --rendering-driver opengl3 --position -2000,-2000' -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
  try{
   $deadline=[DateTime]::UtcNow.AddSeconds(90)
   do{Start-Sleep -Milliseconds 500;$output=(Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue)+(Get-Content -LiteralPath $err -Raw -ErrorAction SilentlyContinue)}
   until($output -match 'Time to main menu' -or $child.HasExited -or [DateTime]::UtcNow -ge $deadline)
   if($output -notmatch 'Spire Legacy StS2 port initialized' -or $output -notmatch 'Time to main menu'){throw "Lab did not start for $name/$label"}
   "== $name/$label"
   $checkLog=Join-Path $profile 'check.log'
   $ErrorActionPreference='Continue'
   & $py (Join-Path $root "scripts/$($check.script)") @arguments *>&1 | ForEach-Object { "$_" } | Tee-Object -LiteralPath $checkLog
   $code=$LASTEXITCODE;$ErrorActionPreference='Stop'
   if($code){
    $why=Select-String -LiteralPath $err -Pattern 'Exception:' -ErrorAction SilentlyContinue | Select-Object -First 1
    $tail=(Get-Content -LiteralPath $checkLog -Tail 8 -ErrorAction SilentlyContinue) -join "`n"
    throw "$name/$label failed ($code)$(if($why){': '+$why.Line.Trim()}) — profile $profile`n$tail"}
  }finally{
   if($child){
    $live=Get-CimInstance Win32_Process -Filter "ProcessId=$($child.Id)"
    if($live){if($live.ExecutablePath -ne $exe){throw 'Unexpected game process path'};Stop-Process -Id $child.Id;Wait-Process -Id $child.Id -ErrorAction SilentlyContinue}}
  }
  }catch{
   if($StopOnFailure -or $_.Exception.Message -eq 'Unexpected game process path'){throw}
   "FAILED $($_.Exception.Message)";$failures+="$name/$label";$suiteFailed=$true
  }
 }
 if(-not $suiteFailed){"SUITE PASSED $name $LabName"}
}
if($failures){throw "$($failures.Count) failed in ${LabName}: $($failures -join ', ')"}
"ALL SUITES PASSED $LabName"
