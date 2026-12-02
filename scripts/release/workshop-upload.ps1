<#
.SYNOPSIS
Uploads a staged Spire Legacy workspace to its existing Workshop item and checks Steam really took it.

.DESCRIPTION
Content upload (default): checks the staged workspace (mod ID, item marker, visibility, BaseLib,
DLL hash, changeNote version), runs ModUploader, then reads Steam's workshop_log.txt.
ModUploader can print "Successfully uploaded" while Steam logs "No content change detected"
and keeps the old content. That attempt counts as failed and is retried up to -MaxAttempts.

Metadata-only (-MetadataOnly -ChangeNote '...'): updates title, description and tags from
sts2/workshop.json (or workshop-beta.json) without changing content. The workspace content must
match the last verified delivery (private/sts2-evidence/workshop-live-<channel>.json, written by
workshop-verify.ps1) and Steam must not have seen a newer manifest since. Re-stage the live release
with the packagers and its DLL hash if the staging was cleaned up. Steam must log
"No content change detected"; anything else is reported as an unintended content change.

Uploads publish to Steam. Run only with the owner's authorization for that channel.

.EXAMPLE
pwsh scripts/release/workshop-upload.ps1 -Channel private -Workspace build/sts2/private-beta-201/workshop -ExpectedDllSha256 85b3...
.EXAMPLE
pwsh scripts/release/workshop-upload.ps1 -Channel public -Workspace build/public-201/build/sts2/workshop -MetadataOnly -ChangeNote '2.0.1: description update'
#>
param(
    [Parameter(Mandatory)][ValidateSet('private', 'public')][string]$Channel,
    [Parameter(Mandatory)][string]$Workspace,
    [string]$ExpectedDllSha256,
    [switch]$MetadataOnly,
    [string]$ChangeNote,
    [ValidateRange(1, 3)][int]$MaxAttempts = 2,
    [string]$LogDir,
    [switch]$DryRun
)
. (Join-Path $PSScriptRoot 'workshop-common.ps1')

$t = $WorkshopTargets[$Channel]
$staged = Get-StagedWorkspace $Channel $Workspace
$version = $staged.Manifest.version
$steamRoot = Get-SteamRoot
$workshopLog = Join-Path $steamRoot 'logs/workshop_log.txt'
if (-not $LogDir) { $LogDir = Join-Path $RepoRoot "private/sts2-evidence/release-$version" }
$uploadWorkspace = $staged.Path
$tempWorkspace = $null

if ($MetadataOnly) {
    if (-not $ChangeNote) { throw '-MetadataOnly needs -ChangeNote.' }
    $receiptPath = Get-LiveReceiptPath $Channel
    if (-not (Test-Path -LiteralPath $receiptPath)) { throw "No verified delivery receipt at $receiptPath. Run workshop-verify.ps1 for the live release first." }
    $live = Read-Json $receiptPath
    $inventoryHash = Get-InventoryHash (Get-Inventory $staged.Content)
    if ($inventoryHash -ne $live.inventorySha256) {
        throw "Workspace content differs from the verified live $Channel content (manifest $($live.steamContentManifest), $($live.version)). A metadata-only upload would change content. Re-stage the live release with its DLL hash $($live.dllSha256)."
    }
    $newer = Find-ServerManifest $workshopLog $t.Item -After (ConvertTo-LocalTime $live.verifiedUtc)
    if ($newer -and $newer -ne $live.steamContentManifest) {
        throw "Steam reports manifest $newer for item $($t.Item), newer than the verified $($live.steamContentManifest). Verify the live content again first."
    }
    $metadata = Read-Json (Join-Path $RepoRoot $t.Metadata)
    if ($metadata.visibility -ne $t.Visibility) { throw "$($t.Metadata) visibility is $($metadata.visibility), expected $($t.Visibility)." }
    $metadata.changeNote = $ChangeNote
    # Upload from a copy so the staged workspace keeps its release changeNote.
    $tempWorkspace = Join-Path ([IO.Path]::GetTempPath()) "SpireLegacy-metadata-$Channel-$([guid]::NewGuid().ToString('N').Substring(0,8))"
    Copy-Item -LiteralPath $staged.Path -Destination $tempWorkspace -Recurse
    $metadata | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $tempWorkspace 'workshop.json') -Encoding utf8
    $uploadWorkspace = $tempWorkspace
} else {
    if (-not $ExpectedDllSha256) { throw 'A content upload needs -ExpectedDllSha256 (the gameplay-tested DLL).' }
    if ($staged.DllSha256 -ne $ExpectedDllSha256.ToLowerInvariant()) { throw "Staged DLL $($staged.DllSha256) is not the tested DLL $ExpectedDllSha256." }
    if (-not "$($staged.Config.changeNote)".StartsWith("${version}:")) { throw "changeNote must start with '${version}:'." }
    $repoMetadata = Read-Json (Join-Path $RepoRoot $t.Metadata)
    if ($repoMetadata.description -ne $staged.Config.description) { Write-Warning "Staged description differs from $($t.Metadata); the upload will publish the staged one." }
}

$uploader = (Resolve-Path (Join-Path $RepoRoot 'private/sts2-tools/uploader/ModUploader.exe')).Path
$mode = if ($MetadataOnly) { 'metadata-only' } else { 'content' }
Write-Host "$Channel $mode upload: item $($t.Item), $($t.Mod) $version, DLL $($staged.DllSha256)"
if ($DryRun) {
    Write-Host "Dry run: preflight passed. Would run: $uploader upload --workspace $uploadWorkspace --id $($t.Item)"
    if ($tempWorkspace) { Remove-Item -LiteralPath $tempWorkspace -Recurse -Force }
    return
}

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$result = $null
try {
    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
        $offset = Get-FileLength $workshopLog
        $logFile = Join-Path $LogDir "upload-$Channel-$mode-$attempt.log"
        Push-Location (Split-Path $uploader -Parent)
        try { & $uploader upload --workspace $uploadWorkspace --id $t.Item 2>&1 | Tee-Object -FilePath $logFile | Out-Host; $exit = $LASTEXITCODE }
        finally { Pop-Location }
        if ($exit -ne 0) { throw "ModUploader exited with $exit (log $logFile)." }

        # Steam writes its verdict to workshop_log.txt around the time ModUploader returns.
        $deadline = (Get-Date).AddSeconds(60); $text = ''
        while ($true) {
            $text = Read-LogSince $workshopLog $offset
            if ($text -match "Upload finished for workshop item $($t.Item) : (\w+)") { break }
            if ((Get-Date) -ge $deadline) { throw "Steam logged no 'Upload finished' for item $($t.Item) within 60 s (log $logFile)." }
            Start-Sleep -Seconds 2
        }
        $status = $Matches[1]
        $noChange = $text -match "No content change detected for item $($t.Item)"
        Write-Host "Attempt ${attempt}: Steam upload status $status, content $(if ($noChange) { 'unchanged' } else { 'changed' })."
        if ($status -ne 'OK') { throw "Steam reported upload status $status for item $($t.Item)." }
        if ($MetadataOnly) {
            if (-not $noChange) { throw "Steam did not report 'No content change' for a metadata-only upload. Content may have changed: verify item $($t.Item) now." }
            $result = 'metadata-updated'; break
        }
        if (-not $noChange) { $result = 'content-updated'; break }
        if ($attempt -lt $MaxAttempts) { Write-Warning 'Steam kept the old content. Retrying the upload.' }
    }
    if (-not $result) { throw "Steam kept the old content after $MaxAttempts attempts. Nothing new reached item $($t.Item)." }
} finally {
    if ($tempWorkspace) { Remove-Item -LiteralPath $tempWorkspace -Recurse -Force -ErrorAction SilentlyContinue }
}

[pscustomobject]@{ channel = $Channel; item = $t.Item; version = $version; mode = $mode; result = $result; attempts = $attempt; uploadedUtc = [datetime]::UtcNow.ToString('O') } | ConvertTo-Json
if ($result -eq 'content-updated') { Write-Host "Next: pwsh scripts/release/workshop-verify.ps1 -Channel $Channel -Workspace $($staged.Path)" }
