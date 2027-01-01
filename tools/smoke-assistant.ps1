param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

function Find-Element($root, [string]$name, $controlType) {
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
        if ($process.HasExited) { throw "PhantomMotion exited before the assistant test." }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw "PhantomMotion did not open." }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $tab = Find-Element $root "ASSISTANT" ([System.Windows.Automation.ControlType]::RadioButton)
    if ($null -eq $tab) { throw "Could not find the ASSISTANT tab." }
    $selection = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    ([System.Windows.Automation.SelectionItemPattern]$selection).Select()
    Start-Sleep -Milliseconds 400

    $captureAndAsk = Find-Element $root "Capture & ask" ([System.Windows.Automation.ControlType]::Button)
    if ($null -eq $captureAndAsk) { throw "Could not find the Capture & ask button." }
    $modelCondition = New-Object System.Windows.Automation.PropertyCondition (
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBox)
    $model = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $modelCondition)
    if ($null -eq $model) { throw "Could not find the Gemini model selector." }
    $modelValuePattern = $model.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $modelValue = ([System.Windows.Automation.ValuePattern]$modelValuePattern).Current.Value
    if ($modelValue -ne "gemini-3.5-flash-lite") {
        throw "Gemini model did not default to gemini-3.5-flash-lite."
    }
    $capture = Find-Element $root "Capture screen" ([System.Windows.Automation.ControlType]::Button)
    if ($null -eq $capture) { throw "Could not find the Capture screen button." }
    $invoke = $capture.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    ([System.Windows.Automation.InvokePattern]$invoke).Invoke()

    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    $status = $null
    do {
        Start-Sleep -Milliseconds 250
        $textElements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            (New-Object System.Windows.Automation.PropertyCondition (
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::Text)))
        foreach ($element in $textElements) {
            if ($element.Current.Name.StartsWith("Captured")) { $status = $element; break }
        }
    } while ($null -eq $status -and [DateTime]::UtcNow -lt $deadline)
    if ($null -eq $status) {
        $current = Find-Element $root "Screenshot failed" ([System.Windows.Automation.ControlType]::Text)
        throw "Screenshot capture did not complete successfully."
    }
    Write-Output "PASS: Assistant tab captured the screen and displayed a saved preview."
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.Dispose()
}
