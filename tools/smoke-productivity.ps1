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
        if ($process.HasExited) { throw "PhantomMotion exited before the productivity test." }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw "PhantomMotion did not open." }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $tab = Find-Element $root "ASSISTANT" ([System.Windows.Automation.ControlType]::RadioButton)
    if ($null -eq $tab) { throw "Could not find the ASSISTANT tab." }
    $selection = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    ([System.Windows.Automation.SelectionItemPattern]$selection).Select()
    Start-Sleep -Milliseconds 400

    foreach ($name in @("Capture & ask", "Snip region", "Code sidebar", "About and local logs")) {
        $element = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
            (New-Object System.Windows.Automation.PropertyCondition (
                [System.Windows.Automation.AutomationElement]::NameProperty, $name)))
        if ($null -eq $element) { throw "Could not find productivity control: $name" }
    }
    $dropText = Find-Element $root "Drop images, text, or code files here" ([System.Windows.Automation.ControlType]::Text)
    if ($null -eq $dropText) { throw "Could not find the attachment drop zone." }

    $buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition (
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Button)))
    $newChat = $buttons | Where-Object { $_.Current.Name -eq "+" } | Select-Object -First 1
    if ($null -eq $newChat) { throw "Could not find the New chat button." }
    $invoke = $newChat.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    ([System.Windows.Automation.InvokePattern]$invoke).Invoke()
    Start-Sleep -Milliseconds 500

    $title = Find-Element $root "New chat" ([System.Windows.Automation.ControlType]::Text)
    if ($null -eq $title) { throw "New chat did not update the chat title." }
    Write-Output "PASS: productivity controls are present and a new chat can be created."
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.Dispose()
}
