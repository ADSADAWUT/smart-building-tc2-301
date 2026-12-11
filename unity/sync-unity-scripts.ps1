$ErrorActionPreference = "Stop"

$sourceDir = "C:\Users\isod\.gemini\antigravity\scratch\smart-building-tc2-301\unity"
$unityProjectDir = "Z:\Unity\work\My project"
$targetAssetsDir = Join-Path $unityProjectDir "Assets"

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$unityBackupDir = Join-Path $unityProjectDir ("Backups\" + $timestamp)
$localBackupDir = Join-Path $sourceDir ("backups\" + $timestamp)

$scripts = @(
    "OneWayWall.cs",
    "RoomCameraController.cs",
    "RoomDeviceController.cs",
    "TC2301RoomBuilder.cs"
)

New-Item -ItemType Directory -Force -Path $unityBackupDir | Out-Null
New-Item -ItemType Directory -Force -Path $localBackupDir | Out-Null

foreach ($file in $scripts) {
    $existingInUnity = Join-Path $targetAssetsDir $file
    if (Test-Path $existingInUnity) {
        Copy-Item -Path $existingInUnity -Destination (Join-Path $unityBackupDir $file) -Force
        Copy-Item -Path $existingInUnity -Destination (Join-Path $localBackupDir $file) -Force
    }

    $newFile = Join-Path $sourceDir $file
    if (Test-Path $newFile) {
        Copy-Item -Path $newFile -Destination $existingInUnity -Force
    }
}

Write-Output "Backed up old scripts to: $unityBackupDir"
Write-Output "Backed up old scripts to: $localBackupDir"
Write-Output "Synced updated scripts to: $targetAssetsDir"
