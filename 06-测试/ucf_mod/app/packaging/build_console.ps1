# UCF 控制台 0.2 一键构建（PyInstaller onedir + Inno Setup）
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File app\packaging\build_console.ps1
# 产物：release\UCF控制台0.2.exe（安装器）+ release\SHA256.txt
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
while (-not (Test-Path -LiteralPath (Join-Path $root '.ucfroot')) -and (Split-Path -Parent $root) -ne $root) {
    $root = Split-Path -Parent $root
}
$version = '0.2'
$appExeName = 'UCF控制台' + $version
$buildRoot = Join-Path $root 'build_console'
$stage = Join-Path $buildRoot 'stage'
$dist = Join-Path $buildRoot 'dist'
$release = Join-Path $root 'release'
$extraDir = Join-Path $buildRoot 'extras'

$repoRoot = Split-Path -Parent (Split-Path -Parent $root)
$venv = Join-Path $repoRoot '04-正式发行版\.venv-build'
$python = Join-Path $venv 'Scripts\python.exe'
if (-not (Test-Path -LiteralPath $python -PathType Leaf)) {
    throw "未找到构建环境：$python"
}

$iscc = $env:ISCC_PATH
if (-not $iscc) {
    $cmd = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
    foreach ($candidate in @(
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe'
    )) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $iscc = $candidate; break }
    }
}
if (-not $iscc -or -not (Test-Path -LiteralPath $iscc -PathType Leaf)) {
    throw '未找到 iscc.exe（Inno Setup 6）'
}

if (Test-Path -LiteralPath $buildRoot) { Remove-Item -LiteralPath $buildRoot -Recurse -Force }
if (Test-Path -LiteralPath $release) { Remove-Item -LiteralPath $release -Recurse -Force }
New-Item -ItemType Directory -Force -Path $buildRoot | Out-Null
New-Item -ItemType Directory -Force -Path $release | Out-Null

Write-Output '[1/6] 分拣地图 / 成品 / payload / gamepatch'
& $python (Join-Path $PSScriptRoot 'stage_console.py')
if ($LASTEXITCODE -ne 0) { throw "数据分拣失败：$LASTEXITCODE" }

Write-Output '[2/6] PyInstaller onedir'
$env:UCF_CONSOLE_STAGE = $stage
$pyArgs = @(
    '-m', 'PyInstaller',
    '--clean', '--noconfirm',
    '--workpath', (Join-Path $buildRoot 'work'),
    '--distpath', $dist,
    (Join-Path $PSScriptRoot 'console_onedir.spec')
)
& $python @pyArgs
if ($LASTEXITCODE -ne 0) { throw "PyInstaller 失败：$LASTEXITCODE" }

$exe = Join-Path $dist (Join-Path $appExeName "$appExeName.exe")
$internal = Join-Path $dist (Join-Path $appExeName '_internal')
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "未找到主 exe：$exe" }
if (-not (Test-Path -LiteralPath $internal -PathType Container)) { throw "未找到 _internal：$internal" }
$finalEx = Join-Path $internal 'data\maps\10_Nano30_Storm飓风危城\final\n0-0000000000000000.txt'
if (-not (Test-Path -LiteralPath $finalEx -PathType Leaf)) { throw "安装包缺少暴风成品：$finalEx" }

Write-Output '[3/6] 准备附加资源'
New-Item -ItemType Directory -Force -Path $extraDir | Out-Null
$resourceDir = Join-Path $repoRoot '04-正式发行版\00-资源'
foreach ($name in @('UCF1.7Q群1095388251.jpg', 'win7用不了，只有win10和11能用.txt')) {
    $src = Join-Path $resourceDir $name
    if (-not (Test-Path -LiteralPath $src -PathType Leaf)) { throw "缺少资源：$src" }
    Copy-Item -LiteralPath $src -Destination (Join-Path $extraDir $name) -Force
}

Write-Output '[4/6] Inno Setup'
$isccArgs = @(
    "/DAppVersion=$version",
    "/DBuildDistDir=$dist",
    "/DReleaseOutputDir=$release",
    "/DExtraDir=$extraDir",
    (Join-Path $PSScriptRoot 'installer.iss')
)
& $iscc @isccArgs
if ($LASTEXITCODE -ne 0) { throw "Inno Setup 失败：$LASTEXITCODE" }

$installer = Join-Path $release "$appExeName.exe"
if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) { throw "未找到安装器：$installer" }

Write-Output '[5/6] 汇总发布文件'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.txt') -Destination (Join-Path $release 'README.txt') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '免责声明.txt') -Destination (Join-Path $release '免责声明.txt') -Force
foreach ($name in @('UCF1.7Q群1095388251.jpg', 'win7用不了，只有win10和11能用.txt')) {
    Copy-Item -LiteralPath (Join-Path $extraDir $name) -Destination (Join-Path $release $name) -Force
}

Write-Output '[6/6] SHA256'
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash
"$hash  $appExeName.exe" | Out-File -Encoding utf8 -FilePath (Join-Path $release 'SHA256.txt')

Write-Output ''
Write-Output "安装器：$installer"
Write-Output "SHA256：$hash"
