param(
    [string]$GameRoot = 'D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1\UnityCrossFire1.7.1',
    [switch]$NoBackup
)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$srcDir = Join-Path $projectRoot 'output\game\UnityCrossFire_Data'
$dstDir = Join-Path $GameRoot 'UnityCrossFire_Data'
if (-not (Test-Path -LiteralPath $dstDir)) { throw "Game data directory not found: $dstDir" }
$files = @('level3', 'sharedassets0.assets', 'sharedassets12.assets', 'sharedassets12.assets.resS')
foreach ($f in $files) {
    $src = Join-Path $srcDir $f
    if (-not (Test-Path -LiteralPath $src)) { throw "Missing output file: $src" }
}
$timestamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$bakDir = Join-Path $projectRoot "backup\original_UnityCrossFire_Data\$timestamp"
if (-not $NoBackup) {
    New-Item -ItemType Directory -Force -Path $bakDir | Out-Null
    foreach ($f in @('level3', 'sharedassets0.assets')) {
        $dst = Join-Path $dstDir $f
        if (Test-Path -LiteralPath $dst) { Copy-Item -LiteralPath $dst -Destination (Join-Path $bakDir $f) -Force }
    }
    @('sharedassets12.assets', 'sharedassets12.assets.resS') | Set-Content -LiteralPath (Join-Path $bakDir 'added_files.txt') -Encoding UTF8
    "backup created: $bakDir"
}
$report = @()
foreach ($f in $files) {
    $src = Join-Path $srcDir $f
    $dst = Join-Path $dstDir $f
    Copy-Item -LiteralPath $src -Destination $dst -Force
    $h1 = (Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash
    $h2 = (Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash
    if ($h1 -ne $h2) { throw "Hash mismatch after install: $f" }
    $report += [pscustomobject]@{ file = $f; size = (Get-Item -LiteralPath $dst).Length; sha256 = $h2 }
}
$logDir = Join-Path $projectRoot 'work\logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$logPath = Join-Path $logDir "install_$timestamp.json"
$report | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $logPath -Encoding UTF8
$report | Format-Table -AutoSize | Out-String -Width 200
"installed to: $dstDir"
"backup: $bakDir"
"install log: $logPath"
