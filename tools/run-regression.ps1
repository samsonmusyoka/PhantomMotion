param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
$repoRoot = Split-Path $PSScriptRoot -Parent

function Invoke-AppTest([string]$Argument, [string]$ReportName) {
    $process = Start-Process -FilePath $Executable -ArgumentList $Argument -Wait -PassThru
    $reportPath = Join-Path $env:TEMP $ReportName
    Write-Output "$Argument exit: $($process.ExitCode)"
    if (Test-Path $reportPath) { Get-Content $reportPath }
    if ($process.ExitCode -ne 0) { throw "$Argument failed with exit code $($process.ExitCode)" }
}

Invoke-AppTest "--smoke-test" "PhantomMotion-smoke-test.txt"
Invoke-AppTest "--engine-test" "PhantomMotion-engine-test.txt"
Invoke-AppTest "--overlay-test" "PhantomMotion-overlay-test.txt"
Invoke-AppTest "--full-overlay-test" "PhantomMotion-full-overlay-test.txt"
Invoke-AppTest "--full-overlay-render-test" "PhantomMotion-full-overlay-render-test.txt"
Invoke-AppTest "--assistant-test" "PhantomMotion-assistant-test.txt"
Invoke-AppTest "--assistant-render-test" "PhantomMotion-assistant-render-test.txt"
Invoke-AppTest "--assistant-handoff-test" "PhantomMotion-assistant-handoff-test.txt"
Invoke-AppTest "--productivity-test" "PhantomMotion-productivity-test.txt"
Invoke-AppTest "--update-test" "PhantomMotion-update-test.txt"
Invoke-AppTest "--check-update" "PhantomMotion-update-check.txt"

$uiTests = @(
    "smoke-minimize.ps1",
    "smoke-full-overlay.ps1",
    "smoke-hotkey.ps1",
    "smoke-typer.ps1",
    "smoke-assistant.ps1",
    "smoke-productivity.ps1",
    "smoke-updater.ps1"
)
foreach ($test in $uiTests) {
    Write-Output "--- $test ---"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $test) -Executable $Executable
    if ($LASTEXITCODE -ne 0) { throw "$test failed with exit code $LASTEXITCODE" }
}

Write-Output "PASS: full v1.7 regression suite completed."
