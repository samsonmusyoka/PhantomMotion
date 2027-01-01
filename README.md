# PhantomMotion

**Human-like mouse jiggler and Windows keep-awake utility**
Created and developed by **Samson Musyoka (SKMusyoka)**.

PhantomMotion moves the pointer along smooth quadratic Bézier paths and types text into the foreground application with randomized, human-like timing. It uses native Windows APIs to keep the system awake, reset the idle timer, and send Unicode keyboard input. Version 1.2 adds the adjustable background auto typer; the original PowerShell mouse-jiggler script remains available.

## Download

Get the latest Windows x64 executable from [GitHub Releases](https://github.com/samsonmusyoka/PhantomMotion/releases/latest).

1. Download and extract `PhantomMotion-1.2.0-win-x64.zip`.
2. Run `PhantomMotion.exe`.
3. Configure movement and/or the Auto Typer, then click **Start automation**.
4. Click **Stop automation** when finished, or press **Ctrl+Alt+Shift+F8** from anywhere.

**No PowerShell, .NET installation, or administrator rights are required.** The executable is self-contained and supports Windows 10/11 x64. Windows may show SmartScreen warnings for a new unsigned application.

## Desktop features

- Smooth Bézier movement with smoothstep acceleration and deceleration
- Randomized 12–18 second default cadence, configurable from 1 second to 1 hour
- Five-percent screen margin and bounded cursor coordinates
- Remembers the last eight destinations to avoid repeats
- Optional pause when manual mouse movement is detected (local sessions only)
- Optional system + display keep-awake, or system-only keep-awake
- System-tray menu with Show, Start / Stop, and Exit
- Optional minimize-to-tray behavior
- Settings saved under `%LOCALAPPDATA%\PhantomMotion\settings.json`
- Responsive interface: movement runs asynchronously and stops immediately on request
- Adjustable Unicode auto typer with randomized human pacing (20–300 WPM)
- Auto Typer pauses whenever PhantomMotion itself is focused
- Optional repeated typing and a global stop hotkey

## Auto Typer

1. Open the **AUTO TYPER** tab.
2. Enable **Enable background auto typer**.
3. Enter or paste the text to type. Line breaks and tabs are supported.
4. Adjust **Typing speed** from 20 to 300 words per minute.
5. Click **Start automation**, then switch to the target application within the three-second countdown.

PhantomMotion sends one Unicode keyboard event per character with randomized delay, extra pauses after punctuation, and longer pauses at spaces. It types only while another application is in the foreground and automatically waits when you return to PhantomMotion. Enable **Repeat the text until stopped** to loop the text.

Press **Ctrl+Alt+Shift+F8** to stop automation from any application. Applications running with higher privileges than PhantomMotion may reject injected input for security reasons.

## Usage notes

Use this utility for legitimate availability, presentations, testing, or learning scenarios. Follow the policies of your device administrator and any remote-desktop provider. PhantomMotion does not guarantee compatibility with monitoring software or bypass session security policies.

Movement uses the primary display bounds. In Remote Desktop sessions, manual-movement interruption is disabled because remote cursor reporting can differ. Closing the window minimizes to the tray when that option is enabled; choose **Exit** from the tray menu to stop completely.

The keep-awake request is released when movement stops or the application exits.

## Build from source

Requirements: Windows 10/11, .NET 8 SDK, and x64 runtime.

```powershell
git clone https://github.com/samsonmusyoka/PhantomMotion.git
cd PhantomMotion
dotnet build -c Release
dotnet publish -c Release -o publish
```

The published executable is `publish\PhantomMotion.exe`.

Run the native API smoke test with:

```powershell
.\publish\PhantomMotion.exe --smoke-test
Get-Content "$env:TEMP\PhantomMotion-smoke-test.txt"
```

The movement engine can be exercised for one cycle with `PhantomMotion.exe --engine-test`; the result is written to `%TEMP%\PhantomMotion-engine-test.txt`. The UI launch test is available as `tools\smoke-ui.ps1`.

The Unicode auto typer has an isolated end-to-end test that types into a temporary foreground window:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\smoke-typer.ps1 -Executable .\publish\PhantomMotion.exe
```

## PowerShell version

The original dependency-free script is included as `jiggler.ps1` and as a release asset:

```powershell
powershell -ExecutionPolicy Bypass -File .\jiggler.ps1
```

Press `Ctrl+C` to stop the script. It runs with the original ~15-second cadence.

## How it works

| Component | Purpose |
|-----------|---------|
| `GetCursorPos` / `SetCursorPos` | Read and set the cursor position |
| `mouse_event` | Send a zero-distance move to reset idle input |
| `SetThreadExecutionState` | Request system and optional display keep-awake |
| `SendInput` | Send Unicode key-down/key-up events to the foreground app |
| Quadratic Bézier + smoothstep | Generate natural acceleration, travel, and deceleration |
| Target history | Enforce destination separation and avoid recent targets |

## License

[MIT](LICENSE) — Copyright © 2027 Samson Musyoka (SKMusyoka).
