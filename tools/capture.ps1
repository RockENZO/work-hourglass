param(
    [Parameter(Mandatory = $true)][string]$Time,
    [Parameter(Mandatory = $true)][string]$Output,
    [switch]$Collapsed
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class WinCap {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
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
$docs = Join-Path $root 'docs'
New-Item -ItemType Directory -Force -Path $docs | Out-Null

$original = New-Object WinCap+POINT
[WinCap]::GetCursorPos([ref]$original) | Out-Null

Get-Process -Name WorkHourglass -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $exe
$psi.Arguments = "--preview $Time"
$psi.UseShellExecute = $false
$proc = [System.Diagnostics.Process]::Start($psi)
[WinCap]::SetCursorPos(200, 500) | Out-Null
Start-Sleep -Milliseconds 1800

$hwnd = [WinCap]::FindByPid([uint32]$proc.Id)
if ($hwnd -eq [IntPtr]::Zero) {
    throw "Widget window not found for PID $($proc.Id)"
}
$rect = New-Object WinCap+RECT
[WinCap]::GetWindowRect($hwnd, [ref]$rect) | Out-Null

if (-not $Collapsed) {
    $centerX = [int](($rect.Left + $rect.Right) / 2)
    $centerY = [int](($rect.Top + $rect.Bottom) / 2)
    [WinCap]::SetCursorPos($centerX, $centerY) | Out-Null
    Start-Sleep -Milliseconds 900
    [WinCap]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
}

$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
$graphics.Dispose()

$pad = if ($Collapsed) { 36 } else { 28 }
$x = [Math]::Max(0, $rect.Left - $pad)
$y = [Math]::Max(0, $rect.Top - $pad)
$w = [Math]::Min($bounds.Width - $x, ($rect.Right - $rect.Left) + $pad * 2)
$h = [Math]::Min($bounds.Height - $y, ($rect.Bottom - $rect.Top) + $pad * 2)
$crop = $bitmap.Clone((New-Object System.Drawing.Rectangle $x, $y, $w, $h), $bitmap.PixelFormat)
$outPath = Join-Path $docs $Output
$crop.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$crop.Dispose()
$bitmap.Dispose()

[WinCap]::SetCursorPos($original.X, $original.Y) | Out-Null
Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
Write-Output "Saved $outPath ($w x $h) from preview $Time"
