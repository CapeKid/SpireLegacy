# Installs the current Release DLL in a lab, then runs the native class Ancient checks:
# Dusty Tome offers, paid base/upgraded plays, and each Ancient's rule and drawback.
param([string]$LabName,[string]$ExpectedVersion,[string]$Tag)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$private=(Resolve-Path (Join-Path $root 'private')).Path
$lab=Join-Path $private $LabName
$version=(Get-Content -LiteralPath (Join-Path $lab 'release_info.json') -Raw | ConvertFrom-Json).version
if($version -ne $ExpectedVersion -or -not (Get-Content -LiteralPath (Join-Path $lab 'lab-provenance.json') -Raw | ConvertFrom-Json).independentCopies){throw 'Unexpected lab'}
$exe=Join-Path $lab 'SlayTheSpire2.exe'
if(Get-CimInstance Win32_Process | Where-Object ExecutablePath -EQ $exe){throw 'Lab is occupied'}
$mod=Join-Path $lab 'mods/SpireLegacy'
Copy-Item -LiteralPath (Join-Path $root 'sts2/bin/Release/net9.0/SpireLegacy.dll') -Destination $mod -Force
Copy-Item -LiteralPath (Join-Path $root 'sts2/SpireLegacy.json') -Destination $mod -Force
New-Item -Path (Join-Path $private 'sts2-evidence') -ItemType Directory -Force | Out-Null
$py='C:/Users/seth3/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
# The Ancient check waits for its own log and profile names; the Tome check takes a profile.
$checks=@(
 @{script='sts2-ancient-check.py';profile="sts2-ancient-$Tag-profile";log="ancient-$Tag.out.log";args=@($Tag)},
 @{script='sts2-tome-parity-check.py';profile="$Tag-tome-parity";log=$null;args=@('PROFILE',$Tag)})
foreach($check in $checks){
 $profile=Join-Path $private $check.profile
 New-Item -Path $profile -ItemType Directory | Out-Null
 $log=if($check.log){Join-Path $private $check.log}else{Join-Path $profile 'launch.log'}
 $err=Join-Path $profile 'errors.log'
 $env:HEIR_TEST_MODE='1';$env:HEIR_TEST_ROOT=$private;$env:HEIR_DATA_DIR=$profile
 $env:HEIR_EXPECTED_DLL_SHA256=(Get-FileHash -LiteralPath (Join-Path $mod 'SpireLegacy.dll')).Hash.ToLowerInvariant()
 $child=Start-Process -FilePath $exe -WorkingDirectory $lab -ArgumentList '--force-steam=off --rendering-method gl_compatibility --rendering-driver opengl3 --position -2000,-2000' -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
 try{
  $deadline=[DateTime]::UtcNow.AddSeconds(90)
  do{Start-Sleep -Milliseconds 500;$output=(Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue)+(Get-Content -LiteralPath $err -Raw -ErrorAction SilentlyContinue)}
  until($output -match 'Time to main menu' -or $child.HasExited -or [DateTime]::UtcNow -ge $deadline)
  if($output -notmatch 'Spire Legacy StS2 port initialized' -or $output -notmatch 'Time to main menu'){throw "Lab did not start for $($check.script)"}
  "== $($check.script)"
  & $py (Join-Path $root "scripts/$($check.script)") @($check.args | ForEach-Object { if($_ -eq 'PROFILE'){$profile}else{$_} })
  if($LASTEXITCODE){throw "$($check.script) failed ($LASTEXITCODE)"}
 }finally{
  $live=Get-CimInstance Win32_Process -Filter "ProcessId=$($child.Id)"
  if($live){if($live.ExecutablePath -ne $exe){throw 'Unexpected game process path'};Stop-Process -Id $child.Id;Wait-Process -Id $child.Id -ErrorAction SilentlyContinue}
 }
}
"ANCIENT CHECKS PASSED $LabName"
