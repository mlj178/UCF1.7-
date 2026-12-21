param(
    [string]$GameRoot = 'D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1\UnityCrossFire1.7.1',
    [string]$BackupDir = '',
)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$dstDir = Join-Path $GameRoot 'UnityCrossFire_Data'
if (-not (Test-Path -LiteralPath $dstDir)) { throw "Game data directory not found: $dstDir" }
if ([string]::IsNullOrWhiteSpace($BackupDir)) {
    $rootBak = Join-Path $projectRoot 'backup\original_UnityCrossFire_Data'
    if (-not (Test-Path -LiteralPath $rootBak)) { throw "No backup directory found: $rootBak" }
    $BackupDir = (Get-ChildItem -LiteralPath $rootBak -Directory | Sort-Object Name | Select-Object -Last 1).FullName
}
if (-not (Test-Path -LiteralPath $BackupDir)) { throw "Backup dir not found: $BackupDir" }
foreach ($f in @('level3', 'sharedassets0.assets')) {
    $src = Join-Path $BackupDir $f
    if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $dstDir $f) -Force; "restored $f" } else { "WARN backup missing $f" }
}
foreach ($f in @('sharedassets12.assets', 'sharedassets12.assets.resS')) {
    $p = Join-Path $dstDir $f
    if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force; "removed $f" }
}
"uninstalled using backup: $BackupDir"
