param([Parameter(Mandatory = $true)][string]$Executable)

$ErrorActionPreference = "Stop"
$Executable = (Resolve-Path $Executable).Path
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public sealed class TyperDesktop {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public uint dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION {
        public IntPtr hProcess;
        public IntPtr hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateDesktopW(string desktop, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll")]
    public static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")]
    public static extern bool SwitchDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CreateProcessW(string application, StringBuilder commandLine, IntPtr processAttributes,
        IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory,
        ref STARTUPINFO startupInfo, out PROCESS_INFORMATION processInformation);
    [DllImport("kernel32.dll")]
    public static extern bool CloseHandle(IntPtr handle);
    public static IntPtr Create(string name) {
        IntPtr desktop = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x01FF, IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new InvalidOperationException("CreateDesktop failed: " + Marshal.GetLastWin32Error());
        return desktop;
    }
    public static int StartOnDesktop(string executable, string arguments, string desktopName) {
        var startup = new STARTUPINFO();
        startup.cb = Marshal.SizeOf<STARTUPINFO>();
        startup.lpDesktop = desktopName;
        var commandLine = new StringBuilder("\"" + executable + "\" " + arguments);
        PROCESS_INFORMATION process;
        if (!CreateProcessW(executable, commandLine, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero,
            AppDomain.CurrentDomain.BaseDirectory, ref startup, out process))
            throw new InvalidOperationException("CreateProcess failed: " + Marshal.GetLastWin32Error());
        CloseHandle(process.hThread);
        CloseHandle(process.hProcess);
        return (int)process.dwProcessId;
    }
}
'@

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
        Controls.Add(input);
        ActiveControl = input;
        Shown += (sender, args) => { Activate(); input.Focus(); };
        var timer = new System.Windows.Forms.Timer { Interval = 200 };
        timer.Tick += (sender, args) => {
            Activate();
            input.Focus();
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "typed.txt"), input.Text);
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

$desktopName = "PhantomMotionTyper" + [guid]::NewGuid().ToString("N")
$desktop = [IntPtr]::Zero
$originalDesktop = [IntPtr]::Zero
$target = $null
$typer = $null
try {
    $desktop = [TyperDesktop]::Create($desktopName)
    $originalDesktop = [TyperDesktop]::OpenInputDesktop(0, $false, 0x0101)
    if ($originalDesktop -eq [IntPtr]::Zero) { throw "Could not open the current input desktop." }
    if (-not [TyperDesktop]::SwitchDesktop($desktop)) { throw "Could not switch to the isolated test desktop." }
    $targetPid = [TyperDesktop]::StartOnDesktop($targetExecutable, "", $desktopName)
    $target = [System.Diagnostics.Process]::GetProcessById($targetPid)
    $typedFile = Join-Path $testDirectory "typed.txt"
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    while (-not (Test-Path $typedFile) -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 250
    }
    if (-not (Test-Path $typedFile)) { throw "The isolated typer target did not become ready." }

    $expected = "PhantomMotion auto typer " + [char]0x2713 + " 123"
    $textFile = Join-Path $testDirectory "input.txt"
    [System.IO.File]::WriteAllText($textFile, $expected, (New-Object System.Text.UTF8Encoding($false)))
    $arguments = '--typer-test-file "' + $textFile + '" --typer-delay 1500'
    $typerPid = [TyperDesktop]::StartOnDesktop($Executable, $arguments, $desktopName)
    $typer = [System.Diagnostics.Process]::GetProcessById($typerPid)
    if (-not $typer.WaitForExit(45000)) { throw "The isolated typer test timed out." }
    $report = Get-Content "$env:TEMP/PhantomMotion-typer-test.txt" -Raw
    if (-not $report.StartsWith("PASS:")) { throw "Typer test failed: $report" }

    Start-Sleep -Milliseconds 600
    [string]$actual = [System.IO.File]::ReadAllText($typedFile, [System.Text.Encoding]::UTF8)
    $actual = $actual.TrimEnd([char]13, [char]10)
    if ($actual -ne $expected) {
        throw "Typed text mismatch. Expected '$expected', got '$actual'."
    }
    Write-Output "PASS: typed exact Unicode text in an isolated foreground app: $expected"
}
finally {
    if ($typer -and -not $typer.HasExited) { Stop-Process -Id $typer.Id -Force }
    if ($target -and -not $target.HasExited) { Stop-Process -Id $target.Id -Force }
    if ($typer) { $typer.Dispose() }
    if ($target) { $target.Dispose() }
    if ($originalDesktop -ne [IntPtr]::Zero) {
        [TyperDesktop]::SwitchDesktop($originalDesktop) | Out-Null
        [TyperDesktop]::CloseDesktop($originalDesktop) | Out-Null
    }
    if ($desktop -ne [IntPtr]::Zero) { [TyperDesktop]::CloseDesktop($desktop) | Out-Null }
    Remove-Item -LiteralPath $testDirectory -Recurse -Force
}
