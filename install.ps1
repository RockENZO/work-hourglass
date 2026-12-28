#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'WorkHourglass'),
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceExe = Join-Path $root 'dist\WorkHourglass.exe'
if (-not (Test-Path -LiteralPath $sourceExe)) {
    throw "找不到 $sourceExe。请先运行 build.ps1，或使用完整发布包。"
}

$installDir = [System.IO.Path]::GetFullPath($InstallDir)
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
$targetExe = Join-Path $installDir 'WorkHourglass.exe'

Get-Process -Name WorkHourglass -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300
Copy-Item -LiteralPath $sourceExe -Destination $targetExe -Force

$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) '今日工时.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $targetExe
$shortcut.WorkingDirectory = $installDir
$shortcut.IconLocation = "$targetExe,0"
$shortcut.Description = '今日工时沙漏（10:00–19:00）'
$shortcut.Save()

$taskName = 'WorkHourglass'
$action = New-ScheduledTaskAction -Execute $targetExe
$dailyTrigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday,Tuesday,Wednesday,Thursday,Friday -At '09:30'
$logonTrigger = New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME"
$triggers = @($dailyTrigger, $logonTrigger)
$settings = New-ScheduledTaskSettingsSet `
    -StartWhenAvailable `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit (New-TimeSpan -Hours 10) `
    -MultipleInstances IgnoreNew
$principal = New-ScheduledTaskPrincipal `
    -UserId "$env:USERDOMAIN\$env:USERNAME" `
    -LogonType Interactive `
    -RunLevel Limited

Register-ScheduledTask `
    -TaskName $taskName `
    -TaskPath '\' `
    -Action $action `
    -Trigger $triggers `
    -Settings $settings `
    -Principal $principal `
    -Description '工作日 9:30 及登录时启动今日工时沙漏；程序在 19:30 自动退出，周末或不在显示时段时静默退出。' `
    -Force | Out-Null

$task = Get-ScheduledTask -TaskName $taskName -TaskPath '\'
$info = Get-ScheduledTaskInfo -TaskName $taskName -TaskPath '\'

Write-Host "已安装：$targetExe"
Write-Host "计划任务：$taskName（状态：$($task.State)）"
Write-Host "工作日 09:30 启动，登录时也会检查启动；周末自动隐藏，程序在 19:30 自动退出。"
Write-Host "下次运行：$($info.NextRunTime)"
Write-Host "开始菜单快捷方式：$shortcutPath"

$now = Get-Date
if ($NoStart) {
    Write-Host '已按 -NoStart 跳过启动。'
}
elseif ($now.TimeOfDay -ge [TimeSpan]::FromHours(9.5) -and $now.TimeOfDay -lt [TimeSpan]::FromHours(19.5)) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $targetExe
    $psi.WorkingDirectory = $installDir
    $psi.UseShellExecute = $false
    [System.Diagnostics.Process]::Start($psi) | Out-Null
    Write-Host '已在当前时段启动。'
}
else {
    Write-Host '当前不在 09:30–19:30 显示时段，未启动；将在下一个 09:30 自动显示。'
}
