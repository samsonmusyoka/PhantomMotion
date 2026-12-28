<!--
SEO Keywords: mouse jiggler, powershell mouse jiggler, powershell keep awake,
SetThreadExecutionState, RDP mouse jiggler, human mouse movement, bezier mouse mover,
user32 mouse_event, SKMusyoka, Samson Musyoka, PhantomMotion, samsonmusyoka,
windows idle reset, mouse mover script, prevent screen lock powershell,
cursor automation powershell, win32 mouse automation
-->

# PhantomMotion

### PowerShell Mouse Jiggler & Windows Keep-Awake Utility

**Created and developed by Samson Musyoka (SKMusyoka)**

[![Author](https://img.shields.io/badge/author-Samson%20Musyoka%20(SKMusyoka)-blue)](https://github.com/samsonmusyoka)
[![GitHub](https://img.shields.io/badge/github-samsonmusyoka-181717?logo=github)](https://github.com/samsonmusyoka)
[![Platform](https://img.shields.io/badge/platform-Windows-0078D6)](https://www.microsoft.com/windows)
[![Language](https://img.shields.io/badge/language-PowerShell%20%2B%20C%23-5391FE)](https://docs.microsoft.com/powershell/)
[![Version](https://img.shields.io/badge/version-1.0-green)](https://github.com/samsonmusyoka/PhantomMotion)
[![License](https://img.shields.io/badge/license-MIT-yellow)](LICENSE)

---

## About PhantomMotion

**PhantomMotion** is a free, single-file PowerShell mouse jiggler and Windows keep-awake utility created by **Samson Musyoka (SKMusyoka)**. It moves the mouse along **smooth quadratic Bézier paths** with **smoothstep easing**, randomizes destinations across the full screen, avoids recently visited targets, and keeps Windows awake using the native **`SetThreadExecutionState`** Win32 API.

Unlike basic jigglers that shake the cursor by a few pixels, PhantomMotion simulates **human-like cursor motion** — variable duration, occasional mid-path pauses, positional jitter, and destination separation — making it suitable for **desktop automation testing, Remote Desktop (RDP) experimentation, PowerShell/Win32 learning, and legitimate system-availability scenarios**.

Built with **PowerShell 5+, embedded C#, and native Win32 APIs** (`user32.dll`, `kernel32.dll`). **Zero dependencies. No installer. No admin required.**

---

## ✨ Key Features

- ✅ **Smooth Bézier mouse movement** — quadratic Bézier curves with smoothstep easing
- ✅ **Human-like behavior** — randomized speed, pauses, jitter, and target selection
- ✅ **No-repeat destination tracking** — remembers the last 8 targets and enforces minimum separation
- ✅ **Keep-awake via `SetThreadExecutionState`** — prevents automatic system sleep & display power-off
- ✅ **Remote Desktop (RDP) compatible** — absolute cursor positioning via `SetCursorPos`
- ✅ **Pure PowerShell + C# Win32** — no third-party modules, no installers
- ✅ **Single `.ps1` file** — portable, auditable, easy to review
- ✅ **Screen-boundary safe** — 5% edge margin, clamped coordinates
- ✅ **Idle-timer reset pings** — `mouse_event(MOVE, 0, 0)` keeps Windows active between moves
- ✅ **~15-second randomized cadence** — configurable travel distance & separation

---

## 🧠 How It Works

| Component | Purpose |
|-----------|---------|
| `GetCursorPos` | Reads the current cursor position |
| `SetCursorPos` | Absolute cursor positioning (works in RDP) |
| `GetSystemMetrics` | Detects screen resolution (SM_CXSCREEN / SM_CYSCREEN) |
| `mouse_event` | Sends a 0,0 move to reset the Windows idle timer |
| `SetThreadExecutionState` | Requests the OS to stay awake (system + display) |
| **Quadratic Bézier** | Generates curved, human-like cursor paths |
| **Smoothstep easing** | Gives acceleration & deceleration to each move |

PhantomMotion uses **`ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED`** to keep both the system and the display awake. It polls the cursor position before each move and — on local consoles only — aborts the current move if the user grabs the mouse (anti-hijack protection).

---

## 🖥️ Remote Desktop Compatibility

PhantomMotion detects RDP sessions via the `SESSIONNAME` environment variable and uses **absolute cursor positioning** (`SetCursorPos`) so movement remains reliable inside Remote Desktop — even when applications like **Microsoft Word** capture the I-beam cursor.

The user-hijack check is **automatically disabled in RDP sessions**, since cursor position reporting differs across remote sessions.

> **Note:** PhantomMotion does not guarantee that minimized RDP sessions will continue rendering normally in screen-recording applications, nor that third-party time-tracking or employee-monitoring software will classify generated movement as human activity. Behavior depends on Windows configuration, application policies, and remote-session settings.

---

## 📦 Installation

**No installation required.** PhantomMotion is a single PowerShell script.

### Option A — Clone the repository

```powershell
git clone https://github.com/samsonmusyoka/PhantomMotion.git
cd PhantomMotion
