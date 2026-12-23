param(
    [switch]$SkipEngineCopy
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "C# compiler not found: $csc"
}

$stage = Join-Path $root 'app\ZipMate'
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$sources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' |
    Sort-Object Name | ForEach-Object { $_.FullName }
$refs = @(
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll', '/r:Microsoft.VisualBasic.dll'
)
$cscArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    '/langversion:5',
    ('/win32icon:' + (Join-Path $root 'assets\app.ico')),
    ('/win32manifest:' + (Join-Path $root 'src\app.manifest')),
    ('/out:' + (Join-Path $stage 'ZipMate.exe'))
) + $refs + $sources

Write-Host 'Compiling ZipMate.exe ...'
$compileOutput = & $csc @cscArgs 2>&1
if ($LASTEXITCODE -ne 0) {
    $compileOutput | ForEach-Object { Write-Host $_ }
    throw "csc failed with exit code $LASTEXITCODE"
}
if ($compileOutput) { $compileOutput | ForEach-Object { Write-Host $_ } }

if (-not $SkipEngineCopy) {
    $vendor = Join-Path $root 'vendor\7zip\x64'
    if (-not (Test-Path -LiteralPath (Join-Path $vendor '7z.exe')) -or
        -not (Test-Path -LiteralPath (Join-Path $vendor '7z.dll'))) {
        throw "Bundled 7-Zip engine not found in $vendor"
    }
    $engine = Join-Path $stage 'engine'
    New-Item -ItemType Directory -Force -Path $engine | Out-Null
    Get-ChildItem -LiteralPath $vendor -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $engine $_.Name) -Force
    }
}

$packaging = Join-Path $root 'packaging'
if (Test-Path -LiteralPath $packaging) {
    Get-ChildItem -LiteralPath $packaging -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $stage $_.Name) -Force
    }
    Get-ChildItem -LiteralPath $packaging -Directory | ForEach-Object {
        $dest = Join-Path $stage $_.Name
        if (Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
        Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force
    }
}

$exe = Join-Path $stage 'ZipMate.exe'
$info = Get-Item -LiteralPath $exe
Write-Host ("Built {0} ({1:N0} bytes)" -f $exe, $info.Length)
