param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
$testDirectory = Join-Path $env:TEMP ("PhantomMotion-updater-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$downloaded = Join-Path $testDirectory "PhantomMotion.new.exe"
$target = Join-Path $testDirectory "PhantomMotionUpdaterTest.exe"
Copy-Item -LiteralPath $Executable -Destination $downloaded
Copy-Item -LiteralPath "$env:WINDIR\System32\cmd.exe" -Destination $target
$before = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
$started = $null
try {
    $process = Start-Process -FilePath $Executable -ArgumentList @(
        "--apply-update", $downloaded, $target, "-1"
    ) -PassThru
    if (-not $process.WaitForExit(30000)) { throw "Updater mode did not exit within 30 seconds." }
    if ($process.ExitCode -ne 0) { throw "Updater mode exited with code $($process.ExitCode)." }
    $after = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
    $expected = (Get-FileHash -LiteralPath $downloaded -Algorithm SHA256).Hash
    if ($before -eq $after -or $after -ne $expected) {
        throw "The updater did not replace the target with the verified executable."
    }
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        Start-Sleep -Milliseconds 250
        $started = Get-Process -Name "PhantomMotionUpdaterTest" -ErrorAction SilentlyContinue | Select-Object -First 1
    } while ($null -eq $started -and [DateTime]::UtcNow -lt $deadline)
    if ($null -eq $started) { throw "The updated executable did not restart." }
    Write-Output "PASS: updater replaced the target executable and restarted it."
}
finally {
    if ($started -and -not $started.HasExited) {
        Stop-Process -Id $started.Id -Force
        $started.WaitForExit(5000) | Out-Null
    }
    Get-Process -Name "PhantomMotionUpdaterTest" -ErrorAction SilentlyContinue | Stop-Process -Force
    for ($attempt = 0; $attempt -lt 10; $attempt++) {
        try {
            Remove-Item -LiteralPath $testDirectory -Recurse -Force -ErrorAction Stop
            break
        }
        catch {
            Start-Sleep -Milliseconds 250
        }
    }
}
