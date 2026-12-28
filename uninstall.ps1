#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'WorkHourglass')
)

$ErrorActionPreference = 'Stop'
$taskName = 'WorkHourglass'

try {
    $task = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
    if ($null -ne $task) {
        Unregister-ScheduledTask -TaskName $taskName -TaskPath '\' -Confirm:$false
        Write-Host '已删除计划任务。'
    }
    else {
        Write-Host '计划任务不存在，跳过。'
    }
}
catch {
    Write-Warning "删除计划任务失败：$($_.Exception.Message)"
}

Get-Process -Name WorkHourglass -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) '今日工时.lnk'
if (Test-Path -LiteralPath $shortcutPath) {
    Remove-Item -LiteralPath $shortcutPath -Force
    Write-Host '已删除开始菜单快捷方式。'
}

$dir = [System.IO.Path]::GetFullPath($InstallDir)
$leaf = Split-Path -Leaf $dir
$exe = Join-Path $dir 'WorkHourglass.exe'
if ((Test-Path -LiteralPath $exe) -and ($leaf -eq 'WorkHourglass')) {
    Remove-Item -LiteralPath $dir -Recurse -Force
    Write-Host "已删除安装目录：$dir"
}
else {
    Write-Warning "未找到标准安装目录，跳过删除：$dir"
}
