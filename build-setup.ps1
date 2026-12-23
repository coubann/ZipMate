param()

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = '1.1.1'
$dist = Join-Path $root 'dist'
$payload = Join-Path $dist "ZipMate-$version-x64-portable.zip"
$outExe = Join-Path $dist "ZipMate-$version-x64-setup.exe"
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path -LiteralPath $payload)) { throw "Portable payload not found: $payload" }
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc" }
if (-not (Test-Path -LiteralPath (Join-Path $root 'installer\Setup.cs'))) { throw "Installer source not found." }

$sources = @(
    (Join-Path $root 'installer\Setup.cs'),
    (Join-Path $root 'src\AppCore.cs'),
    (Join-Path $root 'src\Native.cs'),
    (Join-Path $root 'src\ShellIntegration.cs'),
    (Join-Path $root 'src\FileAssociations.cs')
)
$refs = @(
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll', '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll'
)
$cscArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    '/langversion:5',
    ('/win32icon:' + (Join-Path $root 'assets\app.ico')),
    ('/win32manifest:' + (Join-Path $root 'installer\setup.manifest')),
    ('/resource:' + $payload + ',ZipMate.payload.zip'),
    ('/out:' + $outExe)
) + $refs + $sources

if (Test-Path -LiteralPath $outExe) { Remove-Item -LiteralPath $outExe -Force }
Write-Host 'Compiling ZipMate-Setup.exe (with embedded portable payload) ...'
$compileOutput = & $csc @cscArgs 2>&1
if ($LASTEXITCODE -ne 0) {
    $compileOutput | ForEach-Object { Write-Host $_ }
    throw "Setup compiler failed with exit code $LASTEXITCODE"
}
if ($compileOutput) { $compileOutput | ForEach-Object { Write-Host $_ } }
$hash = (Get-FileHash -LiteralPath $outExe -Algorithm SHA256).Hash
$name = Split-Path -Leaf $outExe
Set-Content -LiteralPath ($outExe + '.sha256.txt') -Value ("$hash *$name") -Encoding ASCII
Write-Host ("Setup package: {0} ({1:N0} bytes)" -f $outExe, (Get-Item -LiteralPath $outExe).Length)
Write-Host ("SHA-256: {0}" -f $hash)
