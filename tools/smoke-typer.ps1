param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public class TyperTestWindow {
    [DllImport("user32.dll")] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr window, StringBuilder text, int maxLength);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint current, uint target, bool attach);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    public static void ForceForeground(IntPtr window) {
        uint processId;
        uint foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out processId);
        uint currentThread = GetCurrentThreadId();
        AttachThreadInput(currentThread, foregroundThread, true);
        ShowWindow(window, 1);
        BringWindowToTop(window);
        SetForegroundWindow(window);
        SetFocus(window);
        AttachThreadInput(currentThread, foregroundThread, false);
    }
}
"@

$testDirectory = Join-Path $env:TEMP ("PhantomMotion-typer-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$targetExecutable = Join-Path $testDirectory "TyperTarget.exe"
Add-Type -ReferencedAssemblies System.Windows.Forms.dll, System.Drawing.dll -OutputAssembly $targetExecutable -OutputType WindowsApplication -TypeDefinition @"
using System;
using System.IO;
using System.Windows.Forms;
public sealed class TargetForm : Form {
    private readonly TextBox input = new TextBox();
    public TargetForm() {
        Text = "PhantomMotion Typer Target";
        Width = 500;
        Height = 300;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        input.Multiline = true;
        input.Dock = DockStyle.Fill;
        input.KeyPress += (sender, args) => File.AppendAllText(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keys.txt"), ((int)args.KeyChar).ToString() + ",");
        Controls.Add(input);
        ActiveControl = input;
        Shown += (sender, args) => input.Focus();
        var timer = new System.Windows.Forms.Timer { Interval = 200 };
        timer.Tick += (sender, args) => {
            File.WriteAllText(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "typed.txt"), input.Text);
        };
        timer.Start();
    }
    [STAThread]
    public static void Main() {
        Application.EnableVisualStyles();
        Application.Run(new TargetForm());
    }
}
"@

$target = Start-Process -FilePath $targetExecutable -PassThru
$typer = $null
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        Start-Sleep -Milliseconds 250
        $target.Refresh()
        if ($target.HasExited) { throw "The typer test target exited before the test could start." }
    } while ($target.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
    if ($target.MainWindowHandle -eq [IntPtr]::Zero) { throw "The typer test target did not open." }
    [TyperTestWindow]::SetForegroundWindow($target.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 500

    $expected = "PhantomMotion auto typer " + [char]0x2713 + " 123"
    $textFile = Join-Path $testDirectory "input.txt"
    [System.IO.File]::WriteAllText($textFile, $expected, (New-Object System.Text.UTF8Encoding($false)))
    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $Executable
    $startInfo.UseShellExecute = $false
    $startInfo.Arguments = '--typer-test-file "' + $textFile + '" --typer-delay 1500'
    $typer = [System.Diagnostics.Process]::Start($startInfo)
    [TyperTestWindow]::ForceForeground($target.MainWindowHandle) | Out-Null
    $typer.WaitForExit()
    if ($typer.ExitCode -ne 0) {
        throw "Typer test exited with code $($typer.ExitCode): $(Get-Content "$env:TEMP/PhantomMotion-typer-test.txt")"
    }

    Start-Sleep -Milliseconds 600
    [string]$actual = [System.IO.File]::ReadAllText((Join-Path $testDirectory "typed.txt"), [System.Text.Encoding]::UTF8)
    $actual = $actual.TrimEnd([char]13, [char]10)
    if ($actual -ne $expected) {
        $keys = if (Test-Path (Join-Path $testDirectory "keys.txt")) { Get-Content -LiteralPath (Join-Path $testDirectory "keys.txt") -Raw } else { "none" }
        throw "Typed text mismatch. Expected '$expected', got '$actual'. Key events: $keys"
    }
    Write-Output "PASS: typed exact Unicode text into the foreground app: $expected"
}
finally {
    if ($typer -and -not $typer.HasExited) { Stop-Process -Id $typer.Id -Force }
    if ($target -and -not $target.HasExited) { Stop-Process -Id $target.Id -Force }
    if ($typer) { $typer.Dispose() }
    if ($target) { $target.Dispose() }
    Remove-Item -LiteralPath $testDirectory -Recurse -Force
}
