param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

function Find-AutomationElement($root, [string]$name, $controlType) {
    $condition = New-Object System.Windows.Automation.PropertyCondition (
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

$process = Start-Process -FilePath $Executable -ArgumentList "--ui-test-host" -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.HasExited) { throw "PhantomMotion exited before the hotkey test." }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw "PhantomMotion did not open." }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $start = Find-AutomationElement $root "Start automation" ([System.Windows.Automation.ControlType]::Button)
    if ($null -eq $start) { throw "Could not find the Start automation button." }
    $invoke = $start.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    ([System.Windows.Automation.InvokePattern]$invoke).Invoke()
    Start-Sleep -Milliseconds 800

    $stop = Find-AutomationElement $root "Stop automation" ([System.Windows.Automation.ControlType]::Button)
    if ($null -eq $stop) { throw "Automation did not start." }
    $textElements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition (
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Text)))
    $hotkey = $null
    foreach ($element in $textElements) {
        if ($element.Current.Name -match "Stop hotkey: Ctrl\+Alt\+Shift\+(\w+)") {
            $hotkey = $Matches[1]
            break
        }
    }
    if ([string]::IsNullOrWhiteSpace($hotkey)) { throw "Could not determine the active stop hotkey." }
    $shell = New-Object -ComObject WScript.Shell
    $shell.SendKeys("^%+{$hotkey}")
    Start-Sleep -Milliseconds 1200

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $startedAgain = Find-AutomationElement $root "Start automation" ([System.Windows.Automation.ControlType]::Button)
    if ($null -eq $startedAgain) { throw "The global stop hotkey did not stop automation." }
    Write-Output "PASS: Ctrl+Alt+Shift+$hotkey stopped background automation."
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.Dispose()
}
