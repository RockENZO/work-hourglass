#requires -Version 5.1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = Join-Path $root 'src\WorkHourglass.cs'
$icon = Join-Path $root 'assets\app.ico'
$outDir = Join-Path $root 'dist'
$outFile = Join-Path $outDir 'WorkHourglass.exe'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw '找不到 .NET Framework 4 的 csc.exe，无法编译。'
}
if (-not (Test-Path $source)) {
    throw "找不到源码：$source"
}
if (-not (Test-Path $icon)) {
    throw "找不到图标：$icon（先运行 tools\make_icon.py）"
}

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

& $csc @(
    '/nologo'
    '/target:winexe'
    '/optimize+'
    '/platform:anycpu'
    "/out:$outFile"
    '/r:System.dll'
    '/r:System.Drawing.dll'
    '/r:System.Windows.Forms.dll'
    "/win32icon:$icon"
    $source
)

if ($LASTEXITCODE -ne 0) {
    throw "编译失败（csc 退出码 $LASTEXITCODE）"
}

$info = Get-Item $outFile
"已生成：$outFile"
"大小：$([math]::Round($info.Length / 1KB, 1)) KB"
