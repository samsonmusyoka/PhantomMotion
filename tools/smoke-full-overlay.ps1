param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class FullOverlayTestWindow {
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);
}
'@

$process = Start-Process -FilePath $Executable -ArgumentList "--ui-test-host" -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.HasExited) { throw "PhantomMotion exited before the full-overlay test." }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw "PhantomMotion did not open." }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $headerToggleCondition = New-Object System.Windows.Automation.PropertyCondition (
        [System.Windows.Automation.AutomationElement]::NameProperty, "Toggle full-window overlay")
    $headerToggle = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $headerToggleCondition)
    if ($null -eq $headerToggle) { throw "Could not find the header overlay toggle." }
    $headerInvoke = $headerToggle.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    ([System.Windows.Automation.InvokePattern]$headerInvoke).Invoke()
    Start-Sleep -Milliseconds 700
    $handle = $process.MainWindowHandle
    $style = [FullOverlayTestWindow]::GetWindowLongPtr($handle, -20).ToInt64()
    $affinity = [uint32]0
    [FullOverlayTestWindow]::GetWindowDisplayAffinity($handle, [ref]$affinity) | Out-Null
    if (($style -band 0x80) -eq 0 -or $affinity -ne 0x11) { throw "Header overlay toggle did not enable overlay styles." }
    ([System.Windows.Automation.InvokePattern]$headerInvoke).Invoke()
    Start-Sleep -Milliseconds 700
    $style = [FullOverlayTestWindow]::GetWindowLongPtr($handle, -20).ToInt64()
    [FullOverlayTestWindow]::GetWindowDisplayAffinity($handle, [ref]$affinity) | Out-Null
    if (($style -band 0x80) -ne 0 -or $affinity -ne 0) { throw "Header overlay toggle did not clear overlay styles." }

    $tabCondition = New-Object System.Windows.Automation.PropertyCondition (
        [System.Windows.Automation.AutomationElement]::NameProperty, "OVERLAY")
    $tab = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $tabCondition)
    if ($null -eq $tab) { throw "Could not find the OVERLAY tab." }
    $selection = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    ([System.Windows.Automation.SelectionItemPattern]$selection).Select()
    Start-Sleep -Milliseconds 300

    $toggleCondition = New-Object System.Windows.Automation.PropertyCondition (
        [System.Windows.Automation.AutomationElement]::NameProperty, "Use entire tool as a floating overlay")
    $toggle = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $toggleCondition)
    if ($null -eq $toggle) { throw "Could not find the full-overlay toggle." }
    $togglePattern = $toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    ([System.Windows.Automation.TogglePattern]$togglePattern).Toggle()
    Start-Sleep -Milliseconds 700

    $handle = $process.MainWindowHandle
    $style = [FullOverlayTestWindow]::GetWindowLongPtr($handle, -20).ToInt64()
    $affinity = [uint32]0
    [FullOverlayTestWindow]::GetWindowDisplayAffinity($handle, [ref]$affinity) | Out-Null
    if (($style -band 0x80) -eq 0) { throw "WS_EX_TOOLWINDOW was not applied." }
    if (($style -band 0x08) -eq 0) { throw "WS_EX_TOPMOST was not applied." }
    if ($affinity -ne 0x11) { throw "WDA_EXCLUDEFROMCAPTURE was not applied (affinity=$affinity)." }

    ([System.Windows.Automation.TogglePattern]$togglePattern).Toggle()
    Start-Sleep -Milliseconds 700
    $style = [FullOverlayTestWindow]::GetWindowLongPtr($handle, -20).ToInt64()
    [FullOverlayTestWindow]::GetWindowDisplayAffinity($handle, [ref]$affinity) | Out-Null
    if (($style -band 0x80) -ne 0) { throw "WS_EX_TOOLWINDOW was not cleared." }
    if ($affinity -ne 0) { throw "Capture affinity was not cleared." }
    Write-Output "PASS: full overlay toggled on with capture exclusion/topmost/tool-window styles and cleared cleanly."
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.Dispose()
}
