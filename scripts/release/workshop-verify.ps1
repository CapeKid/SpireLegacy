<#
.SYNOPSIS
Downloads a Workshop item's live content through Steam and checks it file-by-file against staging.

.DESCRIPTION
1. Finds the content manifest: -ManifestId, else (public) the Steam Web API, else the newest
   "changed cached item <id>, new manifest <n>" line Steam logged after the last upload of the item.
   The Steam client can take many minutes to notice an upload; the script waits -ManifestTimeoutSeconds.
2. Moves the old steamapps/content/app_2868840/depot_2868840/<mod> folder aside. A depot download into
   an existing folder is a delta that can leave stale files and falsely fail (or pass) the comparison.
3. Runs steam.exe -console +download_depot and waits for "Depot download complete" for that manifest,
   reading only console_log.txt lines written after the request, never an earlier download's line.
4. Compares every file with the staged content, checks the downloaded manifest's version, mod ID and
   BaseLib dependency, and writes a receipt to private/sts2-evidence/release-<version>/delivery-<channel>.json
   plus private/sts2-evidence/workshop-live-<channel>.json (used by workshop-upload.ps1 -MetadataOnly).

The moved-aside folder is Steam's own download cache; it is removed after a successful check
unless -KeepAside. On failure it is kept and its path is printed.

.EXAMPLE
pwsh scripts/release/workshop-verify.ps1 -Channel private -Workspace build/sts2/private-beta-201/workshop
#>
param(
    [Parameter(Mandatory)][ValidateSet('private', 'public')][string]$Channel,
    [Parameter(Mandatory)][string]$Workspace,
    [ValidatePattern('^[0-9]{15,20}$')][string]$ManifestId,
    [int]$ManifestTimeoutSeconds = 1200,
    [int]$DownloadTimeoutSeconds = 300,
    [switch]$KeepAside
)
. (Join-Path $PSScriptRoot 'workshop-common.ps1')

$t = $WorkshopTargets[$Channel]
$staged = Get-StagedWorkspace $Channel $Workspace
$version = $staged.Manifest.version
$steamRoot = Get-SteamRoot
$workshopLog = Join-Path $steamRoot 'logs/workshop_log.txt'
$consoleLog = Join-Path $steamRoot 'logs/console_log.txt'

if (-not $ManifestId -and $Channel -eq 'public') {
    $details = Invoke-RestMethod -Method Post -Uri 'https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/' -Body @{ itemcount = 1; 'publishedfileids[0]' = $t.Item }
    $ManifestId = "$($details.response.publishedfiledetails[0].hcontent_file)"
    Write-Host "Steam Web API: item $($t.Item) content manifest $ManifestId."
}
if (-not $ManifestId) {
    # Only accept a manifest Steam reported after the most recent upload of this item.
    $all = Read-LogSince $workshopLog 0
    $uploads = [regex]::Matches($all, "Upload finished for workshop item $($t.Item) : OK")
    $after = if ($uploads.Count) { [Text.Encoding]::UTF8.GetByteCount($all.Substring(0, $uploads[$uploads.Count - 1].Index)) } else { 0 }
    # Steam logs the uploaded manifest directly; use the latest upload's ID when present.
    $uploaded = [regex]::Matches($all, "Uploaded new content \( ManifestID (\d+) \) for item $($t.Item)\.")
    $found = if ($uploaded.Count) { $uploaded[$uploaded.Count - 1].Groups[1].Value } else { $null }
    if (-not $found) {
        $deadline = (Get-Date).AddSeconds($ManifestTimeoutSeconds)
        Write-Host "Waiting up to $ManifestTimeoutSeconds s for Steam to report the new manifest of item $($t.Item)..."
        # Poll into a plain local: assigning an empty result to the validated -ManifestId parameter throws.
        while (-not ($found = Find-ServerManifest $workshopLog $t.Item $after)) {
            if ((Get-Date) -ge $deadline) { throw "Steam has not reported a new manifest for item $($t.Item) since its last upload. Pass -ManifestId (Steam workshop page, or workshop_log.txt) or wait longer." }
            Start-Sleep -Seconds 10
        }
    }
    $ManifestId = $found
    Write-Host "Steam client: item $($t.Item) content manifest $ManifestId."
}

$depotRoot = Join-Path $steamRoot "steamapps/content/app_$AppId/depot_$AppId"
$delivery = Join-Path $depotRoot $t.Mod
$aside = $null
if (Test-Path -LiteralPath $delivery) {
    $aside = Join-Path ([IO.Path]::GetTempPath()) "SpireLegacy-depot-aside/$($t.Mod)-$(Get-Date -Format yyyyMMdd-HHmmss)"
    New-Item -ItemType Directory -Force -Path (Split-Path $aside -Parent) | Out-Null
    Move-Item -LiteralPath $delivery -Destination $aside
    Write-Host "Moved the previous depot copy aside to $aside."
}

$ok = $false
try {
    $offset = Get-FileLength $consoleLog
    Start-Process -FilePath (Join-Path $steamRoot 'steam.exe') -ArgumentList '-console', '+download_depot', $AppId, $AppId, $ManifestId
    $deadline = (Get-Date).AddSeconds($DownloadTimeoutSeconds)
    while ($true) {
        $text = Read-LogSince $consoleLog $offset
        if ($text -match "Depot download complete .*\(manifest $ManifestId\)") { break }
        if ($text -match "Depot download failed[^\r\n]*") { throw "Steam: $($Matches[0])" }
        if ((Get-Date) -ge $deadline) { throw "No 'Depot download complete' for manifest $ManifestId within $DownloadTimeoutSeconds s. Is Steam running and signed in?" }
        Start-Sleep -Seconds 2
    }
    # Steam's completion line names the folder it wrote; confirm it is the mod's folder.
    if (-not (Test-Path -LiteralPath $delivery)) { throw "Steam finished but $delivery does not exist. Check the completion line in console_log.txt." }

    $expected = Get-Inventory $staged.Content
    $delivered = Get-Inventory $delivery
    Compare-Inventory $expected $delivered "Downloaded $Channel content (manifest $ManifestId)"
    $manifest = Read-Json (Join-Path $delivery "$($t.Mod).json")
    if ($manifest.version -ne $version -or $manifest.id -ne $t.Mod -or 'BaseLib' -notin $manifest.dependencies.id) { throw 'Downloaded manifest has the wrong version, mod ID or dependencies.' }

    $receipt = [ordered]@{
        channel = $Channel; item = $t.Item; steamContentManifest = $ManifestId
        version = $manifest.version; modId = $manifest.id; files = $expected.Count
        dllSha256 = $delivered["$($t.Mod).dll"]; inventorySha256 = Get-InventoryHash $delivered
        verifiedUtc = [datetime]::UtcNow.ToString('O')
    }
    $releaseDir = Join-Path $LiveReceiptDir "release-$version"
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
    $json = $receipt | ConvertTo-Json
    Set-Content -LiteralPath (Join-Path $releaseDir "delivery-$Channel.json") -Value $json -Encoding utf8
    Set-Content -LiteralPath (Get-LiveReceiptPath $Channel) -Value $json -Encoding utf8
    $json
    $ok = $true
} finally {
    if ($aside) {
        if ($ok -and -not $KeepAside) { Remove-Item -LiteralPath $aside -Recurse -Force; Write-Host 'Removed the previous depot copy.' }
        elseif (-not (Test-Path -LiteralPath $delivery)) { Move-Item -LiteralPath $aside -Destination $delivery; Write-Host 'Restored the previous depot copy.' }
        else { Write-Host "Previous depot copy kept at $aside." }
    }
}
