param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class MinimizeTestWindow {
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
}
'@

$process = Start-Process -FilePath $Executable -ArgumentList "--ui-test-host" -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.HasExited) { throw "PhantomMotion exited before the minimize test." }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw "PhantomMotion did not open." }
    $handle = $process.MainWindowHandle

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
    $condition = New-Object System.Windows.Automation.PropertyCondition (
        [System.Windows.Automation.AutomationElement]::NameProperty, "Minimize to tray")
    $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    if ($null -eq $button) { throw "Could not find the minimize button." }
    $invoke = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    ([System.Windows.Automation.InvokePattern]$invoke).Invoke()
    Start-Sleep -Milliseconds 800

    if ([MinimizeTestWindow]::IsWindowVisible($handle)) {
        throw "The minimize button did not hide the main window."
    }
    Write-Output "PASS: minimize button moved PhantomMotion to the system tray."
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.Dispose()
}
