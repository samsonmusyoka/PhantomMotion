# PhantomMotion

**Human-like mouse jiggler and Windows keep-awake utility**
Created and developed by **Samson Musyoka (SKMusyoka)**.

PhantomMotion moves the pointer along smooth quadratic Bézier paths, types text into the foreground application with randomized, human-like timing, and can turn the entire tool into a capture-excluded floating overlay. It uses native Windows APIs to keep the system awake, reset the idle timer, send Unicode keyboard input, and verify updates from GitHub. Version 1.7 adds saved chats, drag-and-drop context, region snip, a code sidebar, and local logs; the original PowerShell mouse-jiggler script remains available.

## Download

Get the latest Windows x64 executable from [GitHub Releases](https://github.com/samsonmusyoka/PhantomMotion/releases/latest).

1. Download and extract `PhantomMotion-1.7.0-win-x64.zip`.
2. Run `PhantomMotion.exe`.
3. Configure movement and/or the Auto Typer, then click **Start automation**.
4. Click **Stop automation** when finished, or press the stop hotkey shown in the footer.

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
- Explicit minimize button and tray-menu minimize action
- Toggleable always-on-top, click-through privacy overlay
- Full-window floating overlay mode with drag, resize, and pre-show capture exclusion
- Opaque overlay styling with taskbar and Alt+Tab hiding
- Windows `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` support on Windows 10 2004+
- Automatic GitHub release checks with SHA-256-verified self-update
- Assistant tab with visible screenshot capture and saved preview
- Gemini image/question requests with a locally DPAPI-protected API key
- Copyable AI answers and a controlled handoff to Auto Typer
- Compact Assistant layout with one-step **Capture & ask**
- Gemini 3.5 Flash-Lite default model and actionable API errors
- Header quick-toggle for full-window overlay mode
- Saved multi-chat sessions with new, previous, next, and delete controls
- Drag-and-drop image, text, and code attachments
- Visible region-snip capture
- Multi-image and text-only Gemini requests
- Code sidebar with copy and Auto Typer handoff
- About window with local operational logs

## Privacy overlay

Open the **OVERLAY** tab and enable **Show capture-excluded overlay**. A compact status panel appears in the top-right corner and remains above full-screen applications. It is click-through, takes no keyboard focus, is hidden from the taskbar and Alt+Tab, and is excluded from supported screen-capture APIs on Windows 10 version 2004 and later.

The overlay shows automation state, move count, typed-character count, and elapsed time. Toggle it from the OVERLAY tab or the system-tray menu. If Windows does not support capture exclusion, PhantomMotion reports that the overlay is visible but not capture-excluded.

## Full-window overlay mode

Enable **Use entire tool as a floating overlay** in the OVERLAY tab, or click the **▣** header button, to turn the complete PhantomMotion window into a borderless, resizable, always-on-top workspace. Drag the header to move it, resize from the edges, and use the **×** button to return to normal window mode. Movement, Auto Typer, Overlay, and Assistant tabs all remain available in overlay mode.

The window is hidden while capture exclusion and safe extended styles are applied, then shown. Full-overlay mode uses an opaque background rather than a transparent/layered window, is hidden from the taskbar and Alt+Tab, and remains fully interactive. Capture exclusion is OS-dependent and does not hide the PhantomMotion process or bypass application policies.

## Screen Assistant

Open the **ASSISTANT** tab to capture the primary screen with a visible red capture indicator. The screenshot is saved under `%LOCALAPPDATA%\PhantomMotion\captures` and shown as a preview inside the overlay.

Save a Gemini API key to protect it with Windows DPAPI for the current user. The key is never written to `settings.json`, the repository, or release assets. The default model is `gemini-3.5-flash-lite`; you can also choose `gemini-3.5-flash` or `gemini-3.1-flash-lite`. Enter a prompt, then choose **Capture & ask** for a one-step screenshot and Gemini request, or use **Capture screen** followed by **Ask Gemini**.

Answers appear in a read-only, copyable panel. **Copy answer** places the text on the clipboard. **Use in Auto Typer** loads the answer into the existing typer, disables repeat, and selects the AUTO TYPER tab. Nothing is typed until you click **Start automation**, which runs the existing three-second countdown.

### Saved chats and context

Use **+**, **&lt;**, **&gt;**, and **Delete** to manage saved chats. Chats are stored locally in `%LOCALAPPDATA%\PhantomMotion\chats.json`; prompts, answers, and API keys are not written to the operational log.

Drag images or text/code files onto the attachment area to include them with your next question. Gemini requests can combine the current screenshot with up to eight images and extracted text/code context. **Snip region** opens a visible selection overlay for capturing a specific part of the screen.

### Code sidebar and logs

Fenced code blocks in an answer are extracted into the **Code sidebar**. Copy a block or send it directly to Auto Typer. The header **i** button opens About and local logs; logs contain operational events only and can be refreshed or cleared.

The assistant does not hide capture from screen sharing, bypass monitoring, or emulate hardware input. Live Gemini calls require your own API key and network access. Gemini errors now explain invalid keys, missing models, permission/quota problems, rate limits, and service outages.

## Automatic updates

PhantomMotion checks the latest GitHub release on startup and every six hours when **Check GitHub for updates automatically** is enabled. If a newer version is found, you can review the release notes and choose to install it. The executable is downloaded over HTTPS, checked against the release `SHA256SUMS.txt`, and installed through a temporary updater process that restarts PhantomMotion.

Use **Check for updates** in the OVERLAY tab for a manual check. No PowerShell or .NET installation is needed for updating.

## Auto Typer

1. Open the **AUTO TYPER** tab.
2. Enable **Enable background auto typer**.
3. Enter or paste the text to type. Line breaks and tabs are supported.
4. Adjust **Typing speed** from 20 to 300 words per minute, **Key dwell time** from 10–150 ms, burst/rest behavior, and the corrected-typo rate from 0–10%.
5. Click **Start automation**, then switch to the target application within the three-second countdown.

PhantomMotion sends Unicode key-down/key-up events with adjustable dwell time, randomized inter-key gaps, extra pauses after punctuation and capitals, optional bursts followed by rest periods, and optional corrected typos. It types only while another application is in the foreground and automatically waits when you return to PhantomMotion. Enable **Repeat the text until stopped** to loop the text.

Press the stop hotkey shown in the footer to stop automation from any application. PhantomMotion prefers **Ctrl+Alt+Shift+F9** and automatically falls back to F10, F11, F12, or Pause if another application owns that shortcut. Applications running with higher privileges than PhantomMotion may reject injected input for security reasons.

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

Overlay, update, minimize, and hotkey checks are also available:

```powershell
.\publish\PhantomMotion.exe --overlay-test
.\publish\PhantomMotion.exe --full-overlay-test
.\publish\PhantomMotion.exe --full-overlay-render-test
.\publish\PhantomMotion.exe --assistant-test
.\publish\PhantomMotion.exe --assistant-render-test
.\publish\PhantomMotion.exe --assistant-handoff-test
.\publish\PhantomMotion.exe --productivity-test
.\publish\PhantomMotion.exe --update-test
.\publish\PhantomMotion.exe --check-update
powershell -ExecutionPolicy Bypass -File .\tools\smoke-minimize.ps1 -Executable .\publish\PhantomMotion.exe
powershell -ExecutionPolicy Bypass -File .\tools\smoke-hotkey.ps1 -Executable .\publish\PhantomMotion.exe
powershell -ExecutionPolicy Bypass -File .\tools\smoke-full-overlay.ps1 -Executable .\publish\PhantomMotion.exe
powershell -ExecutionPolicy Bypass -File .\tools\smoke-assistant.ps1 -Executable .\publish\PhantomMotion.exe
powershell -ExecutionPolicy Bypass -File .\tools\smoke-productivity.ps1 -Executable .\publish\PhantomMotion.exe
powershell -ExecutionPolicy Bypass -File .\tools\smoke-updater.ps1 -Executable .\publish\PhantomMotion.exe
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
| `SetWindowDisplayAffinity` | Exclude the privacy overlay from supported screen captures |
| `WindowStyle=None` + opaque background | Provide a full-window floating overlay without layered transparency |
| `WS_EX_TOPMOST` / `WS_EX_TRANSPARENT` / `WS_EX_NOACTIVATE` | Keep the overlay above apps without taking focus or clicks |
| GitHub Releases API + SHA-256 | Detect, download, verify, and install updates |
| Windows DPAPI | Protect the saved Gemini API key for the current Windows user |
| Gemini `generateContent` + inline PNG data | Send a visible screenshot and prompt to Gemini |
| `Graphics.CopyFromScreen` | Capture the primary screen with a visible indicator and local preview |
| ` chats.json` | Persist local multi-chat sessions on the user's drive |
| Attachment loader | Convert dropped images to PNG and extract text/code context |
| Code extractor | Move fenced code blocks into a copyable sidebar |
| Region capture window | Select a visible screen region for capture |
| Local logs | Record operational events without prompts, answers, or keys |
| Quadratic Bézier + smoothstep | Generate natural acceleration, travel, and deceleration |
| Target history | Enforce destination separation and avoid recent targets |

## License

[MIT](LICENSE) — Copyright © 2027 Samson Musyoka (SKMusyoka).
