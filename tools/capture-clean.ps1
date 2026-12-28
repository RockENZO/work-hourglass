param(
    [Parameter(Mandatory = $true)][string]$Time,
    [Parameter(Mandatory = $true)][string]$Output,
    [switch]$Collapsed
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class CleanCapture {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);
  public static IntPtr FindByPid(uint target) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => {
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid == target) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); if (sb.Length > 0) { found = h; return false; } }
      return true;
    }, IntPtr.Zero);
    return found;
  }
}
'@

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$exe = Join-Path $root 'dist\WorkHourglass.exe'
$rawDir = Join-Path $root 'docs\raw'
New-Item -ItemType Directory -Force -Path $rawDir | Out-Null

$original = New-Object CleanCapture+POINT
[CleanCapture]::GetCursorPos([ref]$original) | Out-Null

Get-Process -Name WorkHourglass -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $exe
$psi.Arguments = "--preview $Time"
$psi.UseShellExecute = $false
$proc = [System.Diagnostics.Process]::Start($psi)
[CleanCapture]::SetCursorPos(200, 500) | Out-Null
Start-Sleep -Milliseconds 1800

$hwnd = [CleanCapture]::FindByPid([uint32]$proc.Id)
if ($hwnd -eq [IntPtr]::Zero) {
    throw "Widget window not found for PID $($proc.Id)"
}
$rect = New-Object CleanCapture+RECT
[CleanCapture]::GetWindowRect($hwnd, [ref]$rect) | Out-Null

if (-not $Collapsed) {
    $centerX = [int](($rect.Left + $rect.Right) / 2)
    $centerY = [int](($rect.Top + $rect.Bottom) / 2)
    [CleanCapture]::SetCursorPos($centerX, $centerY) | Out-Null
    Start-Sleep -Milliseconds 1600
    [CleanCapture]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
}

$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top
$bitmap = New-Object System.Drawing.Bitmap $width, $height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$hdc = $graphics.GetHdc()
$ok = [CleanCapture]::PrintWindow($hwnd, $hdc, 2)
$graphics.ReleaseHdc($hdc)
$graphics.Dispose()

$outPath = Join-Path $rawDir $Output
$bitmap.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()

[CleanCapture]::SetCursorPos($original.X, $original.Y) | Out-Null
Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
Write-Output "Saved raw $outPath (${width}x${height}) from preview $Time, PrintWindow=$ok"
