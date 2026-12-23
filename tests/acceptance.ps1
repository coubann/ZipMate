param(
    [switch]$KeepWork
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'app\ZipMate\ZipMate.exe'
$seven = Join-Path $root 'app\ZipMate\engine\7z.exe'
$work = Join-Path $root '.tools\acceptance'
$script:checks = 0

if (-not (Test-Path -LiteralPath $exe)) { throw "ZipMate.exe not found: $exe" }
if (-not (Test-Path -LiteralPath $seven)) { throw "7z.exe not found: $seven" }

function Quote-Arg([string]$a) {
    if ($null -eq $a -or $a.Length -eq 0) { return '""' }
    if ($a -notmatch '[\s"]') { return $a }
    return '"' + ($a -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
}

function Invoke-ZipMate {
    param(
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [int]$Expect = 0,
        [int]$TimeoutMs = 180000
    )
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $exe
    $psi.Arguments = (($Arguments | ForEach-Object { Quote-Arg ([string]$_) }) -join ' ')
    $psi.WorkingDirectory = $root
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $p = [System.Diagnostics.Process]::Start($psi)
    if (-not $p.WaitForExit($TimeoutMs)) {
        try { $p.Kill() } catch { }
        throw "TIMEOUT after $TimeoutMs ms: $($Arguments -join ' ')"
    }
    if ($p.ExitCode -ne $Expect) {
        throw "Exit code $($p.ExitCode), expected $Expect for: $($Arguments -join ' ')"
    }
}

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw "ASSERT FAILED: $Message" }
    $script:checks++
    Write-Host ("  ok  " + $Message)
}

function Assert-Hash {
    param([string]$Expected, [string]$Actual)
    if (-not (Test-Path -LiteralPath $Actual)) { throw "Missing expected file: $Actual" }
    $a = (Get-FileHash -LiteralPath $Expected -Algorithm SHA256).Hash
    $b = (Get-FileHash -LiteralPath $Actual -Algorithm SHA256).Hash
    if ($a -ne $b) { throw "Hash mismatch: $Actual" }
    $script:checks++
    Write-Host ("  ok  hash " + (Split-Path -Leaf $Actual))
}

function Count-Files([string]$Dir) {
    return @(Get-ChildItem -LiteralPath $Dir -Recurse -File -Force -ErrorAction SilentlyContinue).Count
}

try {
    $resolvedWork = [System.IO.Path]::GetFullPath($work)
    $resolvedRoot = [System.IO.Path]::GetFullPath($root).TrimEnd([char]92) + [string][char]92
    if (-not $resolvedWork.StartsWith($resolvedRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean a test directory outside the workspace: $resolvedWork"
    }
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    $inputDir = Join-Path $work 'input'
    $deep = Join-Path $inputDir 'sub\深层'
    New-Item -ItemType Directory -Force -Path $deep | Out-Null
    Set-Content -LiteralPath (Join-Path $inputDir 'a.txt') -Value 'ZipMate acceptance test file.' -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $inputDir 'sub\中文 文件.txt') -Value '中文路径与空格测试' -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $deep '深层.txt') -Value 'nested depth test' -Encoding UTF8
    $big = Join-Path $inputDir 'big.bin'
    $rng = New-Object System.Security.Cryptography.RNGCryptoServiceProvider
    $bytes = New-Object byte[] 2621440
    $rng.GetBytes($bytes)
    $rng.Dispose()
    [System.IO.File]::WriteAllBytes($big, $bytes)
    $out = Join-Path $work 'out'
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $bigHash = (Get-FileHash -LiteralPath $big -Algorithm SHA256).Hash

    Write-Host "[1] 7z create / test / extract-folder"
    $arc7z = Join-Path $out 'sample.7z'
    Invoke-ZipMate @('--pack', $arc7z, $inputDir, '--level', '5', '--headless') -Expect 0
    Assert-True (Test-Path -LiteralPath $arc7z) '7z archive created'
    Invoke-ZipMate @('--test', $arc7z, '--headless') -Expect 0
    $script:checks++; Write-Host '  ok  --test passes'
    Invoke-ZipMate @('--extract-folder', $arc7z, '--headless') -Expect 0
    $extract7z = Join-Path $out 'sample'
    Assert-Hash (Join-Path $inputDir 'a.txt') (Join-Path $extract7z 'input\a.txt')
    Assert-Hash (Join-Path $inputDir 'sub\中文 文件.txt') (Join-Path $extract7z 'input\sub\中文 文件.txt')
    Assert-Hash (Join-Path $deep '深层.txt') (Join-Path $extract7z 'input\sub\深层\深层.txt')
    Assert-Hash $big (Join-Path $extract7z 'input\big.bin')
    Assert-True ((Count-Files $extract7z) -eq 4) 'extract-folder produced 4 files'

    Write-Host "[2] selective extraction using an archive-relative path"
    $filtered = Join-Path $work 'filtered'
    Invoke-ZipMate @('--extract-here', $arc7z, '--out', $filtered, '--headless', 'input\sub') -Expect 0
    Assert-True (Test-Path -LiteralPath (Join-Path $filtered 'input\sub\中文 文件.txt')) 'selected subfolder extracted'
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $filtered 'input\a.txt'))) 'unselected file was not extracted'
    Assert-True ((Count-Files $filtered) -eq 2) 'selective extraction produced 2 files'

    Write-Host "[3] ZIP create / extract"
    $arcZip = Join-Path $out 'sample.zip'
    Invoke-ZipMate @('--pack', $arcZip, $inputDir, '--level', '5', '--headless') -Expect 0
    $extractZip = Join-Path $work 'extractzip'
    Invoke-ZipMate @('--extract-here', $arcZip, '--out', $extractZip, '--headless') -Expect 0
    Assert-Hash $big (Join-Path $extractZip 'input\big.bin')
    Assert-Hash (Join-Path $inputDir 'sub\中文 文件.txt') (Join-Path $extractZip 'input\sub\中文 文件.txt')

    Write-Host "[4] TAR create / extract"
    $arcTar = Join-Path $out 'sample.tar'
    Invoke-ZipMate @('--pack', $arcTar, $inputDir, '--headless') -Expect 0
    $extractTar = Join-Path $work 'extracttar'
    Invoke-ZipMate @('--extract-here', $arcTar, '--out', $extractTar, '--headless') -Expect 0
    Assert-Hash (Join-Path $inputDir 'a.txt') (Join-Path $extractTar 'input\a.txt')

    Write-Host "[5] AES-256 7z with encrypted file names"
    $arcSecret = Join-Path $out 'secret.7z'
    Invoke-ZipMate @('--pack', $arcSecret, $inputDir, '--password', 'S3cret!Pass', '--encrypt-names', '--headless') -Expect 0
    Invoke-ZipMate @('--test', $arcSecret, '--headless') -Expect 2
    Invoke-ZipMate @('--test', $arcSecret, '--password', 'WrongPass', '--headless') -Expect 2
    Invoke-ZipMate @('--test', $arcSecret, '--password', 'S3cret!Pass', '--headless') -Expect 0
    $extractSecret = Join-Path $work 'extractsecret'
    Invoke-ZipMate @('--extract-here', $arcSecret, '--password', 'S3cret!Pass', '--out', $extractSecret, '--headless') -Expect 0
    Assert-Hash $big (Join-Path $extractSecret 'input\big.bin')
    Assert-Hash (Join-Path $inputDir 'a.txt') (Join-Path $extractSecret 'input\a.txt')

    Write-Host "[6] 7z split volumes"
    $arcSplit = Join-Path $out 'split.7z'
    Invoke-ZipMate @('--pack', $arcSplit, $big, '--level', '0', '--volume', '1m', '--headless') -Expect 0
    Assert-True (Test-Path -LiteralPath ($arcSplit + '.001')) 'first volume exists'
    Assert-True (-not (Test-Path -LiteralPath $arcSplit)) 'non-split .7z file is absent'
    Invoke-ZipMate @('--test', ($arcSplit + '.001'), '--headless') -Expect 0
    $extractSplit = Join-Path $work 'extractsplit'
    Invoke-ZipMate @('--extract-here', ($arcSplit + '.001'), '--out', $extractSplit, '--headless') -Expect 0
    Assert-True (Test-Path -LiteralPath (Join-Path $extractSplit 'big.bin')) 'split-volume archive extracted'
    Assert-Hash $big (Join-Path $extractSplit 'big.bin')

    Write-Host "[7] RAR3 and RAR5 read/extract compatibility"
    foreach ($rarName in @('rar3-subdirs.rar', 'rar5-subdirs.rar')) {
        $rar = Join-Path (Join-Path $PSScriptRoot 'fixtures') $rarName
        Invoke-ZipMate @('--info', $rar, '--headless') -Expect 0
        Invoke-ZipMate @('--test', $rar, '--headless') -Expect 0
        $rarOut = Join-Path $work ('rar_' + $rarName)
        Invoke-ZipMate @('--extract-here', $rar, '--out', $rarOut, '--headless') -Expect 0
        Assert-True ((Count-Files $rarOut) -eq 4) ($rarName + ' extracted 4 files')
    }

    Write-Host "[8] quick add-to-7z entrypoint"
    $quickDir = Join-Path $work 'quick'
    New-Item -ItemType Directory -Force -Path $quickDir | Out-Null
    $quickFile = Join-Path $quickDir 'quick.txt'
    Set-Content -LiteralPath $quickFile -Value 'quick add test' -Encoding UTF8
    Invoke-ZipMate @('--add-7z', $quickFile, '--headless') -Expect 0
    $quickArc = Join-Path $quickDir 'quick.7z'
    Assert-True (Test-Path -LiteralPath $quickArc) 'add-7z produced sibling archive'
    Invoke-ZipMate @('--test', $quickArc, '--headless') -Expect 0

    Write-Host "[9] clear failure for unsupported RAR creation"
    Invoke-ZipMate @('--pack', (Join-Path $out 'not-possible.rar'), $inputDir, '--headless') -Expect 2
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $out 'not-possible.rar'))) 'no RAR was created'

    Write-Host ""
    Write-Host ("ACCEPTANCE PASSED: " + $script:checks + " checks")
    $resultFile = Join-Path $PSScriptRoot 'acceptance-last.txt'
    $stamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
    $engineLine = (& $seven i 2>$null | Where-Object { $_ -and $_.ToString().Trim().StartsWith('7-Zip') } | Select-Object -First 1)
    if (-not $engineLine) { $engineLine = '7-Zip 26.06 (x64)' }
    $report = "ZipMate acceptance: PASSED`r`nChecks: $($script:checks)`r`nDate: $stamp`r`nEngine: $engineLine"
    Set-Content -LiteralPath $resultFile -Value $report -Encoding UTF8
}
finally {
    if (-not $KeepWork -and (Test-Path -LiteralPath $work)) {
        $resolvedWork2 = [System.IO.Path]::GetFullPath($work)
        $resolvedRoot2 = [System.IO.Path]::GetFullPath($root).TrimEnd([char]92) + [string][char]92
        if ($resolvedWork2.StartsWith($resolvedRoot2, [System.StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $resolvedWork2 -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
