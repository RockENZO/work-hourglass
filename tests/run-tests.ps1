$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$buildScript = Join-Path $root 'build.ps1'
$appExe = Join-Path $root 'dist\WorkHourglass.exe'
$testSource = Join-Path $PSScriptRoot 'ScheduleTests.cs'
$binDir = Join-Path $PSScriptRoot 'bin'
$testExe = Join-Path $binDir 'ScheduleTests.exe'

$cscCandidates = @(
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
    'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
    throw 'csc.exe not found (.NET Framework 4.x required).'
}

Write-Host 'Building WorkHourglass...'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $buildScript
if ($LASTEXITCODE -ne 0) {
    throw "build.ps1 failed with exit code $LASTEXITCODE"
}
if (-not (Test-Path $appExe)) {
    throw "Build output not found: $appExe"
}

New-Item -ItemType Directory -Force -Path $binDir | Out-Null
Write-Host 'Compiling schedule tests...'
& $csc /nologo /target:exe /out:$testExe $testSource
if ($LASTEXITCODE -ne 0) {
    throw "test compile failed with exit code $LASTEXITCODE"
}

Write-Host 'Running schedule tests...'
& $testExe $appExe
if ($LASTEXITCODE -ne 0) {
    throw "tests failed with exit code $LASTEXITCODE"
}

Write-Host 'Schedule tests passed.'
