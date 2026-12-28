$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class UiProbe {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint mapType);
  public static IntPtr FindByPid(uint target) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => {
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid == target) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); if (sb.Length > 0) { found = h; return false; } }
      return true;
    }, IntPtr.Zero);
    return found;
  }
  public static void PressHotkey(bool shift) {
    Press(0x11); Press(0x12); if (shift) Press(0x10); Press(0x48);
    Release(0x48); if (shift) Release(0x10); Release(0x12); Release(0x11);
  }
  private static void Press(byte vk) { keybd_event(vk, (byte)MapVirtualKey(vk, 0), 0, UIntPtr.Zero); }
  private static void Release(byte vk) { keybd_event(vk, (byte)MapVirtualKey(vk, 0), 2, UIntPtr.Zero); }
}
'@

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$exe = Join-Path $root 'dist\WorkHourglass.exe'
$docs = Join-Path $root 'docs'
New-Item -ItemType Directory -Force -Path $docs | Out-Null

function Get-WidgetRect([int]$processId) {
    $hwnd = [UiProbe]::FindByPid([uint32]$processId)
    if ($hwnd -eq [IntPtr]::Zero) { throw "Widget window not found for PID $processId" }
    $rect = New-Object UiProbe+RECT
    [UiProbe]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
    return $rect
}

function Save-WindowImage([int]$processId, [string]$fileName, [int]$pad) {
    $rect = Get-WidgetRect $processId
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $graphics.Dispose()
    $x = [Math]::Max(0, $rect.Left - $pad)
    $y = [Math]::Max(0, $rect.Top - $pad)
    $w = [Math]::Min($bounds.Width - $x, ($rect.Right - $rect.Left) + $pad * 2)
    $h = [Math]::Min($bounds.Height - $y, ($rect.Bottom - $rect.Top) + $pad * 2)
    $crop = $bitmap.Clone((New-Object System.Drawing.Rectangle $x, $y, $w, $h), $bitmap.PixelFormat)
    $path = Join-Path $docs $fileName
    $crop.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $crop.Dispose()
    $bitmap.Dispose()
}

function Format-Rect($rect) {
    return "$($rect.Right - $rect.Left) x $($rect.Bottom - $rect.Top)"
}

$original = New-Object UiProbe+POINT
[UiProbe]::GetCursorPos([ref]$original) | Out-Null

Get-Process -Name WorkHourglass -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $exe
$psi.Arguments = '--preview 16:07'
$psi.UseShellExecute = $false
$proc = [System.Diagnostics.Process]::Start($psi)
[UiProbe]::SetCursorPos(200, 500) | Out-Null
Start-Sleep -Milliseconds 1700

$rect = Get-WidgetRect $proc.Id
"Initial: $(Format-Rect $rect)"
Save-WindowImage $proc.Id 'preview-collapsed.png' 36

$centerX = [int](($rect.Left + $rect.Right) / 2)
$centerY = [int](($rect.Top + $rect.Bottom) / 2)
[UiProbe]::SetCursorPos($centerX, $centerY) | Out-Null
Start-Sleep -Milliseconds 900
$rect = Get-WidgetRect $proc.Id
"After hover: $(Format-Rect $rect)"
Save-WindowImage $proc.Id 'verify-working.png' 28

[UiProbe]::SetCursorPos(200, 500) | Out-Null
Start-Sleep -Milliseconds 2200
$rect = Get-WidgetRect $proc.Id
"After leave: $(Format-Rect $rect)"

[UiProbe]::PressHotkey($false)
Start-Sleep -Milliseconds 900
$rect = Get-WidgetRect $proc.Id
"After Ctrl+Alt+H: $(Format-Rect $rect)"
if (($rect.Right - $rect.Left) -lt 200) {
    [UiProbe]::PressHotkey($true)
    Start-Sleep -Milliseconds 900
    $rect = Get-WidgetRect $proc.Id
    "After Ctrl+Alt+Shift+H: $(Format-Rect $rect)"
}
Save-WindowImage $proc.Id 'verify-hotkey.png' 28

Start-Sleep -Milliseconds 16500
$rect = Get-WidgetRect $proc.Id
"After hotkey timeout: $(Format-Rect $rect)"

[UiProbe]::SetCursorPos($original.X, $original.Y) | Out-Null
Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
