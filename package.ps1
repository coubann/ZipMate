param(
    [switch]$SkipSource
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$appDir = Join-Path $root 'app\ZipMate'
$dist = Join-Path $root 'dist'
$version = '1.1.1'
$zipName = "ZipMate-$version-x64-portable.zip"
$sourceZipName = "ZipMate-$version-source.zip"
$seven = Join-Path $appDir 'engine\7z.exe'

if (-not (Test-Path -LiteralPath (Join-Path $appDir 'ZipMate.exe'))) {
    throw "Build output not found. Run build.ps1 first."
}
if (-not (Test-Path -LiteralPath $seven)) { throw "7-Zip engine not found: $seven" }

$resolvedDist = [System.IO.Path]::GetFullPath($dist)
$resolvedRoot = [System.IO.Path]::GetFullPath($root).TrimEnd([char]92) + [string][char]92
if (-not $resolvedDist.StartsWith($resolvedRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to package outside the workspace: $resolvedDist"
}
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$stage = Join-Path $dist 'ZipMate'
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

# Copy only runtime files. In particular, never copy the test data folder.
Get-ChildItem -LiteralPath $appDir -File | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $stage $_.Name) -Force
}
Get-ChildItem -LiteralPath $appDir -Directory | Where-Object { $_.Name -ne 'data' } | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $stage $_.Name) -Recurse -Force
}
$packaging = Join-Path $root 'packaging'
Get-ChildItem -LiteralPath $packaging -File | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $stage $_.Name) -Force
}
Get-ChildItem -LiteralPath $packaging -Directory | ForEach-Object {
    $dest = Join-Path $stage $_.Name
    if (Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
    Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force
}
$dataStage = Join-Path $stage 'data'
if (Test-Path -LiteralPath $dataStage) { Remove-Item -LiteralPath $dataStage -Recurse -Force }

$stamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
Set-Content -LiteralPath (Join-Path $stage 'VERSION.txt') -Value @(
    "ZipMate $version (Windows x64 portable)",
    "7-Zip 26.06 (x64) engine",
    "Packaged: $stamp"
) -Encoding ASCII

$zipPath = Join-Path $dist $zipName
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
Push-Location $dist
try {
    & $seven a -tzip -mx=9 $zipPath 'ZipMate' -bso0 -bsp0 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "7-Zip failed to create $zipName" }
} finally { Pop-Location }
& $seven t $zipPath -bso0 -bsp0 | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Archive integrity check failed: $zipPath" }
$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
Set-Content -LiteralPath ($zipPath + '.sha256.txt') -Value ("$zipHash *$zipName") -Encoding ASCII

$setupScript = Join-Path $root 'build-setup.ps1'
if (Test-Path -LiteralPath $setupScript) {
    & $setupScript
    if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) { throw "Setup build failed." }
}

if (-not $SkipSource) {
    $sourceTmp = Join-Path $dist '_source-stage'
    if (Test-Path -LiteralPath $sourceTmp) { Remove-Item -LiteralPath $sourceTmp -Recurse -Force }
    $sourceFolder = Join-Path $sourceTmp "ZipMate-$version-source"
    New-Item -ItemType Directory -Force -Path $sourceFolder | Out-Null
    $items = @('src', 'installer', 'assets', 'tests', 'tools', 'packaging', 'vendor',
        'build.ps1', 'build-setup.ps1', 'package.ps1', 'README.md', 'LICENSE')
    foreach ($item in $items) {
        $from = Join-Path $root $item
        if (Test-Path -LiteralPath $from) {
            Copy-Item -LiteralPath $from -Destination (Join-Path $sourceFolder $item) -Recurse -Force
        }
    }
    $pyCache = Join-Path $sourceFolder 'tools\__pycache__'
    if (Test-Path -LiteralPath $pyCache) { Remove-Item -LiteralPath $pyCache -Recurse -Force }
    $sourceZip = Join-Path $dist $sourceZipName
    if (Test-Path -LiteralPath $sourceZip) { Remove-Item -LiteralPath $sourceZip -Force }
    Push-Location $sourceTmp
    try {
        & $seven a -tzip -mx=9 $sourceZip "ZipMate-$version-source" -bso0 -bsp0 | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "7-Zip failed to create $sourceZipName" }
    } finally { Pop-Location }
    & $seven t $sourceZip -bso0 -bsp0 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Archive integrity check failed: $sourceZip" }
    $srcHash = (Get-FileHash -LiteralPath $sourceZip -Algorithm SHA256).Hash
    Set-Content -LiteralPath ($sourceZip + '.sha256.txt') -Value ("$srcHash *$sourceZipName") -Encoding ASCII
    Remove-Item -LiteralPath $sourceTmp -Recurse -Force
}

Write-Host ("Portable package: {0} ({1:N0} bytes)" -f $zipPath, (Get-Item -LiteralPath $zipPath).Length)
Write-Host ("SHA-256: {0}" -f $zipHash)
$setupExe = Join-Path $dist "ZipMate-$version-x64-setup.exe"
if (Test-Path -LiteralPath $setupExe) {
    Write-Host ("Installer:        {0} ({1:N0} bytes)" -f $setupExe, (Get-Item -LiteralPath $setupExe).Length)
}
if (-not $SkipSource) {
    Write-Host ("Source package:   {0}" -f (Join-Path $dist $sourceZipName))
}
