# Shared helpers for workshop-upload.ps1 and workshop-verify.ps1. Dot-source only.
$ErrorActionPreference = 'Stop'

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$AppId = '2868840'
$BaseLibItem = 3737335127
$WorkshopTargets = @{
    private = @{ Item = '3822395190'; Mod = 'SpireLegacyBeta'; Visibility = 'private'; Metadata = 'sts2/workshop-beta.json' }
    public  = @{ Item = '3816525393'; Mod = 'SpireLegacy';     Visibility = 'public';  Metadata = 'sts2/workshop.json' }
}

function Get-SteamRoot {
    $path = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction SilentlyContinue).SteamPath
    if (-not $path) { $path = 'C:/Program Files (x86)/Steam' }
    if (-not (Test-Path -LiteralPath (Join-Path $path 'steam.exe'))) { throw "Steam not found at $path" }
    return $path
}

function Read-Json([string]$Path) { Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json }

# Relative path -> SHA-256 for every file under $Path.
function Get-Inventory([string]$Path) {
    $root = (Resolve-Path -LiteralPath $Path).Path
    $inventory = @{}
    foreach ($file in Get-ChildItem -LiteralPath $root -File -Recurse) {
        $name = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('\', '/')
        $inventory[$name] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return $inventory
}

# One hash for a whole inventory, so receipts can be compared cheaply.
function Get-InventoryHash([hashtable]$Inventory) {
    $lines = $Inventory.Keys | Sort-Object { $_ } -Culture '' | ForEach-Object { "$_`t$($Inventory[$_])" }
    $bytes = [Text.Encoding]::UTF8.GetBytes(($lines -join "`n"))
    return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
}

function Compare-Inventory([hashtable]$Expected, [hashtable]$Actual, [string]$What) {
    $problems = @()
    foreach ($name in $Expected.Keys) {
        if (-not $Actual.ContainsKey($name)) { $problems += "missing $name" }
        elseif ($Expected[$name] -ne $Actual[$name]) { $problems += "differs $name" }
    }
    foreach ($name in $Actual.Keys) { if (-not $Expected.ContainsKey($name)) { $problems += "extra $name" } }
    if ($problems) { throw "$What does not match staging ($($problems.Count) problems): $(($problems | Select-Object -First 10) -join '; ')" }
}

function Get-FileLength([string]$Path) { if (Test-Path -LiteralPath $Path) { (Get-Item -LiteralPath $Path).Length } else { 0 } }

# Text appended to a log after $Offset. Steam keeps its logs open, so share read/write.
function Read-LogSince([string]$Path, [long]$Offset) {
    if (-not (Test-Path -LiteralPath $Path)) { return '' }
    $stream = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try {
        if ($stream.Length -lt $Offset) { $Offset = 0 }  # log rotated
        $null = $stream.Seek($Offset, 'Begin')
        return (New-Object IO.StreamReader($stream)).ReadToEnd()
    } finally { $stream.Dispose() }
}

# Validates a staged workspace and returns its manifest, workshop.json and content path.
function Get-StagedWorkspace([string]$Channel, [string]$Workspace) {
    $t = $WorkshopTargets[$Channel]
    $ws = (Resolve-Path -LiteralPath $Workspace).Path
    $content = Join-Path $ws "content/$($t.Mod)"
    if (-not (Test-Path -LiteralPath (Join-Path $content "$($t.Mod).json"))) { throw "$ws has no content/$($t.Mod). Is it the $Channel staging?" }
    $manifest = Read-Json (Join-Path $content "$($t.Mod).json")
    $config = Read-Json (Join-Path $ws 'workshop.json')
    $marker = (Get-Content -LiteralPath (Join-Path $ws 'mod_id.txt') -Raw).Trim()
    $baseLib = $manifest.dependencies | Where-Object id -eq 'BaseLib'
    $problems = @()
    if ($manifest.id -ne $t.Mod) { $problems += "manifest id $($manifest.id) is not $($t.Mod)" }
    if ($marker -ne $t.Item) { $problems += "mod_id.txt $marker is not $($t.Item)" }
    if ($config.visibility -ne $t.Visibility) { $problems += "visibility $($config.visibility) is not $($t.Visibility)" }
    if (-not $baseLib) { $problems += 'manifest has no BaseLib dependency' }
    if ($BaseLibItem -notin $config.dependencies) { $problems += "workshop.json lacks BaseLib item $BaseLibItem" }
    if ($problems) { throw "$Channel workspace preflight failed: $($problems -join '; ')" }
    return [pscustomobject]@{
        Path = $ws; Content = $content; Manifest = $manifest; Config = $config
        DllSha256 = (Get-FileHash -LiteralPath (Join-Path $content "$($t.Mod).dll") -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}

# Latest content manifest the Steam client saw from the server for $Item in workshop_log.txt,
# after byte $Offset and (optionally) logged after local time $After.
function Find-ServerManifest([string]$WorkshopLog, [string]$Item, [long]$Offset = 0, [Nullable[datetime]]$After = $null) {
    $text = Read-LogSince $WorkshopLog $Offset
    $found = [regex]::Matches($text, "(?m)^\[([0-9-]+ [0-9:]+)\][^\r\n]*changed cached item $Item, new manifest (\d+)")
    $latest = $null
    foreach ($m in $found) {
        if ($After -and [datetime]::ParseExact($m.Groups[1].Value, 'yyyy-MM-dd HH:mm:ss', $null) -le $After) { continue }
        $latest = $m.Groups[2].Value
    }
    return $latest
}

$LiveReceiptDir = Join-Path $RepoRoot 'private/sts2-evidence'
function Get-LiveReceiptPath([string]$Channel) { Join-Path $LiveReceiptDir "workshop-live-$Channel.json" }

# ConvertFrom-Json may already have turned an ISO timestamp into a DateTime.
function ConvertTo-LocalTime($Value) {
    if ($Value -is [datetime]) { return $Value.ToLocalTime() }
    return [datetimeoffset]::Parse("$Value", [Globalization.CultureInfo]::InvariantCulture).LocalDateTime
}
