param(
    [Parameter(Mandatory = $true)][string]$Executable,
    [string]$ScreenshotPath = (Join-Path $env:TEMP "PhantomMotion-ui.png"),
    [switch]$SelectTyper,
    [switch]$SelectOverlay,
    [switch]$SelectAssistant,
    [switch]$FullOverlay
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class PhantomWindow {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extraInfo);
}
"@

$process = Start-Process -FilePath $Executable -ArgumentList "--ui-test-host" -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.HasExited) { throw "PhantomMotion exited before opening its window (code $($process.ExitCode))." }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)

    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw "No application window appeared within 15 seconds." }
    [PhantomWindow]::SetForegroundWindow($process.MainWindowHandle) | Out-Null
    [PhantomWindow]::SetWindowPos($process.MainWindowHandle, [IntPtr]::Zero, 0, 0, 0, 0, 0x0041) | Out-Null
    Start-Sleep -Milliseconds 500
    if ($SelectTyper -or $SelectOverlay -or $SelectAssistant) {
        Add-Type -AssemblyName UIAutomationClient
        Add-Type -AssemblyName UIAutomationTypes
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
        $tabName = if ($SelectAssistant) { "ASSISTANT" } elseif ($SelectOverlay) { "OVERLAY" } else { "AUTO TYPER" }
        $condition = New-Object System.Windows.Automation.PropertyCondition (
            [System.Windows.Automation.AutomationElement]::NameProperty, $tabName)
        $tab = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -eq $tab) { throw "Could not find the $tabName tab." }
        $pattern = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        ([System.Windows.Automation.SelectionItemPattern]$pattern).Select()
        Start-Sleep -Milliseconds 300
        if ($FullOverlay) {
            $condition = New-Object System.Windows.Automation.PropertyCondition (
                [System.Windows.Automation.AutomationElement]::NameProperty, "Use entire tool as a floating overlay")
            $toggle = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -eq $toggle) { throw "Could not find the full-overlay toggle." }
            $togglePattern = $toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
            ([System.Windows.Automation.TogglePattern]$togglePattern).Toggle()
            Start-Sleep -Milliseconds 500
        }
    }
    $rect = New-Object PhantomWindow+RECT
    if (-not [PhantomWindow]::GetWindowRect($process.MainWindowHandle, [ref]$rect)) {
        throw "Could not read the application window bounds."
    }
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -le 0 -or $height -le 0) { throw "Application window has invalid dimensions." }

    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $handle = $graphics.GetHdc()
        try {
            if (-not [PhantomWindow]::PrintWindow($process.MainWindowHandle, $handle, 2)) {
                throw "Windows could not render the application window."
            }
        }
        finally {
            $graphics.ReleaseHdc($handle)
        }
        $bitmap.Save($ScreenshotPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
    Write-Output "PASS: window '$($process.MainWindowTitle)' opened at ${width}x${height}; screenshot: $ScreenshotPath"
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.Dispose()
}
