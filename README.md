<div align="center">

<img src="./resources/assets/thumbnail.png" width="100%" alt="RixorTill — Auto-Tile Everything" />

<br />

<img src="./resources/assets/icon.png" width="96" alt="RixorTill icon" />

# RixorTill

**A fast, multi-mode tiling window manager for Windows with smooth animated layouts, glowing focus borders, and full GlazeWM-compatible shortcuts.**

[![Release](https://img.shields.io/github/v/release/xynextrixor/rixortill?color=22d3ee&label=Download)](https://github.com/xynextrixor/rixortill/releases/tag/v1.1.0)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0ea5e9)](#installation)
[![Modes](https://img.shields.io/badge/tiling%20modes-14-34d399)](#all-14-tiling-modes)
[![License](https://img.shields.io/badge/license-GPL--3.0-a78bfa)](./LICENSE.md)
[![Based on GlazeWM](https://img.shields.io/badge/based%20on-GlazeWM-38bdf8)](https://github.com/glzr-io/glazewm)

[Installation](#installation) •
[14 Tiling Modes](#all-14-tiling-modes) •
[Shortcuts](#keyboard-shortcuts) •
[Visual Effects & Animations](#visual-effects--animations) •
[How It Works](#how-it-works) •
[Uninstall](#uninstall)

</div>

> [!IMPORTANT]
> ### 🙏 Big Shoutout to [GlazeWM](https://github.com/glzr-io/glazewm)
> Huge thanks to the **[GlazeWM](https://github.com/glzr-io/glazewm)** team and contributors for open-sourcing their awesome tiling window manager! **RixorTill** is built as an advanced, extended version on top of GlazeWM's open-source foundation — adding **14 tiling modes**, **120Hz smooth spring animations**, **glowing focused window borders**, **6 color themes**, **corner rounding**, **optional unfocused dimming**, and a **ready-to-install standalone Windows desktop app**.
>
> ⭐ Please check out and star the original project: **https://github.com/glzr-io/glazewm**

---

## ✨ What Is RixorTill?

RixorTill automatically organizes your open Windows apps into neat, non-overlapping layouts the moment they open — with **smooth spring animations**, a **glowing border around the active window**, **unfocused window dimming**, **rounded/sharp corners**, and **9 virtual workspaces**.

It ships in two ways inside this repository:
- **Ready-to-install Windows Desktop App** ([`RixorTill-Setup.exe`](https://github.com/xynextrixor/rixortill/releases/tag/v1.1.0)) — zero extra tools required. Works out of the box on Windows 10 & 11.
- **Rust Window Manager Core** (`packages/`) — multi-crate workspace forked from [GlazeWM](https://github.com/glzr-io/glazewm) with all 14 `TilingMode` layouts implemented.

---

## 🚀 Installation

### Quick Install (Recommended)

```mermaid
flowchart LR
    A["1. Download\nRixorTill-Setup.exe"] --> B["2. Double-click\n& click Install"]
    B --> C["3. Desktop icon\n+ Start Menu\n+ Auto-start"]
    C --> D["4. Runs silently\nin System Tray"]
    D --> E["5. Press Alt+Ctrl+1..0\nto switch layouts!"]
```

1. Download **`RixorTill-Setup.exe`** from the [**v1.1.0 Release Page**](https://github.com/xynextrixor/rixortill/releases/tag/v1.1.0).
2. Double-click **`RixorTill-Setup.exe`**.
   - If Windows SmartScreen appears (unsigned local build), click **More info → Run anyway**.
3. Leave the checkboxes selected and click **Install**:
   - ✅ Show **RixorTill** shortcut on **Desktop**
   - ✅ Add **RixorTill** to **Start Menu**
   - ✅ Run in background on **Windows startup** (`--background`)
   - ✅ Launch **RixorTill** right after installation
4. Done! RixorTill installs to `%LOCALAPPDATA%\RixorTill\RixorTill.exe` and starts auto-tiling immediately.

> **Tip:** Closing (`X`) or minimizing RixorTill sends it to the **System Tray** so it keeps tiling your windows quietly in the background. Press **`Alt + Shift + O`** (or double-click the tray icon) anytime to reopen the panel.

---

## 🧩 All 14 Tiling Modes

Switch layouts **instantly** from anywhere with `Alt + Ctrl + <key>`, from the control panel cards, or from the System Tray menu.

### 1. Equal & Classic Layouts

```text
columns (Alt+Ctrl+0)   rows (Alt+Ctrl+R)      grid (Alt+Ctrl+8)      three_column (Alt+Ctrl+7)
┌───┬───┬───┐          ┌───────────┐          ┌─────┬─────┐          ┌───┬───┬───┐
│ 1 │ 2 │ 3 │          │     1     │          │  1  │  2  │          │ 1 │   │   │
│   │   │   │          ├───────────┤          ├─────┴─────┤          ├───┤ 2 │ 3 │
│   │   │   │          │     2     │          │     3     │          │ 4 │   │   │
└───┴───┴───┘          ├───────────┤          └───────────┘          └───┴───┴───┘
                       │     3     │
                       └───────────┘

monocle (Alt+Ctrl+9)   split (Alt+Ctrl+S)
┌───────────┐          ┌─────┬─────┐
│           │          │     │     │
│  1 (full) │          │  1  │  2  │
│  2,3 hid  │          │     │     │
└───────────┘          └─────┴─────┘
```

| Mode | Shortcut | Best For |
| --- | --- | --- |
| `columns` | `Alt + Ctrl + 0` | Ultrawide monitors & side-by-side comparisons |
| `rows` | `Alt + Ctrl + R` | Stacked terminals, logs, or vertical monitors |
| `grid` | `Alt + Ctrl + 8` | Dashboards & 3–9 equal-ish panes (incomplete row stretches wide) |
| `three_column` | `Alt + Ctrl + 7` | 3 balanced columns (extra windows stack round-robin) |
| `monocle` | `Alt + Ctrl + 9` | Distraction-free full-pane focus (`Alt + Space` cycles windows) |
| `split` | `Alt + Ctrl + S` | Classic side-by-side / manual tree splits (Rust core) |

### 2. Master-Based Layouts *(adjustable with `Master Ratio` slider or `Alt + U` / `Alt + P`)*

```text
master_stack (Alt+Ctrl+1)  master_right (Alt+Ctrl+2)  master_top (Alt+Ctrl+3)
┌────────┬───┐             ┌───┬────────┐             ┌───────────┐
│        │ 2 │             │ 2 │        │             │     1     │
│   1    ├───┤             ├───┤   1    │             ├─────┬─────┤
│        │ 3 │             │ 3 │        │             │  2  │  3  │
└────────┴───┘             └───┴────────┘             └─────┴─────┘

master_bottom (Alt+Ctrl+4) centered_master (Alt+Ctrl+5) deck (Alt+Ctrl+6)
┌─────┬─────┐              ┌───┬─────┬───┐              ┌────────┬───┐
│  2  │  3  │              │   │     │ 2 │              │        │2/3│
├─────┴─────┤              │ 3 │  1  ├───┤              │   1    │ / │
│     1     │              │   │     │ 4 │              │        │ 4 │
└───────────┘              └───┴─────┴───┘              └────────┴───┘
```

| Mode | Shortcut | Description |
| --- | --- | --- |
| `master_stack` | `Alt + Ctrl + 1` | Primary window left (`55%` default), others stacked vertically on right |
| `master_right` | `Alt + Ctrl + 2` | Mirrored — primary window right, stack left |
| `master_top` | `Alt + Ctrl + 3` | Primary window across top, others in a row below *(bstack)* |
| `master_bottom` | `Alt + Ctrl + 4` | Secondary row across top, primary window spanning bottom |
| `centered_master` | `Alt + Ctrl + 5` | Primary centered, secondary windows alternate right & left |
| `deck` | `Alt + Ctrl + 6` | Primary left, all secondary windows layered in one right deck |

### 3. Recursive Partition Layouts

```text
dwindle (Alt+Ctrl+D)       bsp (Alt+Ctrl+B)
┌──────┬──────┐            ┌──────┬──────┐
│      │   2  │            │  1   │  3   │
│  1   ├───┬──┤            ├──────┼──────┤
│      │ 3 │4 │            │  2   │  4   │
└──────┴───┴──┘            └──────┴──────┘
```

| Mode | Shortcut | How It Splits |
| --- | --- | --- |
| `dwindle` | `Alt + Ctrl + D` | Fibonacci spiral — alternates horizontal & vertical halves toward bottom-right |
| `bsp` | `Alt + Ctrl + B` | Binary Space Partitioning — always splits the **largest** current pane along its longer side |

---

## ⌨️ Keyboard Shortcuts

<p align="center">
  <img src="./resources/assets/cheatsheet.png" alt="RixorTill Commands & Shortcuts Cheatsheet" width="100%" />
</p>

### Layout Switching *(direct, always active)*
| Shortcut | Action |
| --- | --- |
| `Alt + Ctrl + 1` | Master Stack |
| `Alt + Ctrl + 2` | Master Right |
| `Alt + Ctrl + 3` | Master Top |
| `Alt + Ctrl + 4` | Master Bottom |
| `Alt + Ctrl + 5` | Centered Master |
| `Alt + Ctrl + 6` | Deck |
| `Alt + Ctrl + 7` | Three Column |
| `Alt + Ctrl + 8` | Grid |
| `Alt + Ctrl + 9` | Monocle |
| `Alt + Ctrl + 0` | Columns |
| `Alt + Ctrl + R` | Rows |
| `Alt + Ctrl + D` | Dwindle |
| `Alt + Ctrl + B` | BSP |
| `Alt + Ctrl + S` | Split |
| `Alt + Shift + G` | Cycle to next layout |

### Focus & Move Windows *(GlazeWM-compatible)*
| Shortcut | Action |
| --- | --- |
| `Alt + H` / `Left` | Focus window left |
| `Alt + L` / `Right` | Focus window right |
| `Alt + K` / `Up` | Focus window up |
| `Alt + J` / `Down` | Focus window down |
| `Alt + Space` | Cycle focus across open windows |
| `Alt + Shift + H` / `Left` | Swap / move window left |
| `Alt + Shift + L` / `Right` | Swap / move window right |
| `Alt + Shift + K` / `Up` | Swap / move window up |
| `Alt + Shift + J` / `Down` | Swap / move window down |

### Resize & Gaps
| Shortcut | Action |
| --- | --- |
| `Alt + U` | Shrink master ratio (`-5%`) |
| `Alt + P` | Grow master ratio (`+5%`) |
| `Alt + I` | Shrink inner gap (`-2 px`) |
| `Alt + O` | Grow inner gap (`+2 px`) |

### Window State
| Shortcut | Action |
| --- | --- |
| `Alt + V` | Rotate layout orientation (`MasterStack → Top → Right → Bottom` / `Columns ↔ Rows`) |
| `Alt + Shift + Space` | Toggle floating (centered) |
| `Alt + T` | Toggle tiling / floating |
| `Alt + F` | Toggle maximize / fullscreen |
| `Alt + M` | Minimize focused window |
| `Alt + Shift + Q` | Close focused window |
| `Alt + Enter` | Launch Windows Terminal (`wt.exe`) or CMD |

### Virtual Workspaces (1–9)
| Shortcut | Action |
| --- | --- |
| `Alt + 1` .. `Alt + 9` | Switch to workspace `1`–`9` (each remembers its own layout!) |
| `Alt + Shift + 1` .. `9` | Move focused window to workspace `1`–`9` & follow |
| `Alt + S` / `Alt + A` | Next / Previous workspace |
| `Alt + D` | Most recent workspace |

### RixorTill Controls
| Shortcut | Action |
| --- | --- |
| `Alt + Shift + O` | Show / Hide RixorTill panel |
| `Alt + Shift + P` | Pause / Resume auto-tiling |
| `Alt + Shift + T` / `W` | Tile / Redraw all windows now |
| `Alt + Shift + R` | Reload `gui-config.json` |
| `Alt + Shift + E` | Exit safely (restores all hidden windows & effects) |

---

## 🎨 Visual Effects & Animations

| Feature | Details |
| --- | --- |
| **Glowing Focused Border** | Combines Windows 11 `DWMWA_BORDER_COLOR` with a click-through, per-pixel alpha `GlowBorderOverlay` (`UpdateLayeredWindow`). Auto-hides on maximized/fullscreen windows. |
| **6 Accent Themes** | `Cyan`, `Lavender`, `Emerald`, `Amber`, `Rose`, `Sky` — styles both the desktop border glow and the RixorTill UI. |
| **Corner Style** | Toggle `Default`, `Sharp`, `SmallRounded`, or `Rounded` via Windows 11 `DWMWA_WINDOW_CORNER_PREFERENCE`. |
| **Unfocused Dimming** | Optional fade for inactive windows (`60%–100%` opacity; **off by default**, `96%` when enabled) while keeping the active window crisp at `100%`. |
| **Fast 120Hz-Paced Animations** | Batched atomic `BeginDeferWindowPos` / `EndDeferWindowPos` frames, cached `BorderDelta`, `SWP_FRAMECHANGED` sent **only once** at settle, and `timeBeginPeriod(1)` enabled only while animating. |
| **6 Animation Styles** | `SmoothSpring` *(default, 190 ms)*, `EaseOutCubic`, `SpringPop`, `ZoomFromCenter`, `SlideUp`, `LinearGlide` — plus configurable per-window **Stagger** (`0–60 ms`, default `10 ms`). |

---

## ⚙️ How It Works

```mermaid
flowchart TB
    subgraph Events["Input & Window Events"]
        HK["Global Hotkeys\n(RegisterHotKey)"]
        WT["Window Watcher\n(120ms EnumWindows)"]
        UI["Control Panel & Tray\n(WinForms UI)"]
    end

    subgraph Core["RixorTill Engine"]
        WS["Workspace Manager\n(Workspaces 1–9)"]
        TE["TilingEngine\n(14 Layout Algorithms)"]
        AE["Animation Engine\n(SmoothSpring + Stagger)"]
        FX["Visual Effects Sync\n(Glow Overlay, Corners, Dim)"]
    end

    subgraph Win32["Windows Native APIs"]
        DWP["BeginDeferWindowPos\n(Atomic Multi-Window Move)"]
        DWM["DWM API\n(Borders, Corners, Frame Bounds)"]
        ULW["UpdateLayeredWindow\n(Click-Through Glow Overlay)"]
    end

    HK --> WS
    HK --> TE
    WT --> TE
    UI --> TE
    UI --> FX
    WS --> TE
    TE --> AE
    AE --> DWP
    AE --> ULW
    FX --> DWM
    FX --> ULW
```

### Smart Fullscreen Behavior
- Newly opened apps that launch maximized are gently unmaximized during their first **`2.2 s` launch grace period** so they animate cleanly into their tiled slot.
- Once running, if you intentionally **Maximize**, press **`Win + Up`**, press **`F11`**, or watch a fullscreen video/game, RixorTill **leaves it fullscreen** and hides the glowing border.
- Pressing **`Alt + Shift + T`** or choosing any layout pulls windows back into the grid anytime.

---

## 📁 Project Structure

```text
rixortill/
├── desktop-app/
│   ├── RixorTill.cs          # Native Windows app (14 modes, animations, hotkeys, glow, workspaces)
│   ├── RixorTillSetup.cs     # Single-file installer with embedded payload & uninstall support
│   ├── rixortill.ico         # Multi-resolution app icon (16–256px)
│   └── build.ps1             # Zero-dependency build script using Windows' built-in csc.exe
├── dist/
│   └── RixorTill-Setup.exe   # Ready-to-run single-file Windows installer
├── packages/                 # Rust multi-crate core (forked from GlazeWM)
│   ├── wm/                   # Core window manager + layouts.rs
│   ├── wm-common/            # Shared types, CLI commands, and TilingMode enum
│   ├── wm-cli/               # CLI client
│   ├── wm-ipc-client/        # WebSocket IPC client
│   ├── wm-platform/          # Windows & macOS platform wrappers
│   ├── wm-macros/            # Procedural macros
│   └── wm-watcher/           # Windows crash recovery watchdog
└── resources/
    └── assets/               # icon.ico, icon.png, sample-config.yaml
```

---

## 🛠️ Building From Source

### Desktop App (`RixorTill-Setup.exe`) — No downloads needed
Uses Windows' built-in .NET Framework C# compiler (`csc.exe`):
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\desktop-app\build.ps1
```
Output: `dist\RixorTill-Setup.exe` (single file, icon & app embedded).

### Rust Core (`packages/`)
Requires a Rust toolchain matching [`rust-toolchain.toml`](./rust-toolchain.toml):
```sh
cargo test -p wm-common
cargo test -p wm
cargo build --release
```

Default Rust config path: `%USERPROFILE%\.rixortill\config.yaml` (override with `--config` or `RIXORTILL_CONFIG_PATH`).
Default Desktop App config path: `%USERPROFILE%\.rixortill\gui-config.json`.

---

## 🗑️ Uninstall

Pick whichever is easiest:
1. **Inside the app:** Open RixorTill → scroll down → click **Uninstall RixorTill**.
2. **System Tray:** Right-click the RixorTill tray icon → **Uninstall RixorTill...**
3. **Windows Settings:** **Settings → Apps → Installed apps → RixorTill → Uninstall**.

All three restore hidden workspace windows, reset window borders/corners/opacity back to normal, remove the startup entry, delete Desktop & Start Menu shortcuts, remove `%USERPROFILE%\.rixortill`, and delete `%LOCALAPPDATA%\RixorTill`.

---

## 📜 Credits & License

- Licensed under [GPL-3.0](./LICENSE.md).
- Rust workspace forked from [GlazeWM](https://github.com/glzr-io/glazewm).
