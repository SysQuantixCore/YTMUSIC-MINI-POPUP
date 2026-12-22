# YT Music Mini Pop-up

<p align="center">
  <img src="https://i.ibb.co/JjjLJH5m/YOUTUBE-MINI-POP-UP.jpg" alt="YT Music Mini Pop-up" width="850" />
</p>

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![Engine](https://img.shields.io/badge/Engine-WebView2-0A7CFF?style=for-the-badge&logo=microsoftedge&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-green?style=for-the-badge)

A lightweight YouTube Music desktop player for Windows. It runs as a small always-on-top pop-up with a system-tray interface, keyboard shortcuts, screenshot capture, and optional album-art wallpaper synchronization.

---

## Table of contents

- [Features](#features)
- [Album-Art Wallpaper](#album-art-wallpaper)
- [Requirements](#requirements)
- [Build](#build)
- [Usage](#usage)
- [Configuration](#configuration)
- [Project structure](#project-structure)
- [Architecture notes](#architecture-notes)
- [Troubleshooting](#troubleshooting)
- [Known limitations](#known-limitations)
- [License](#license)

---

## Features

- **Compact pop-up player** — 390 × 540 window with a minimal dark chrome, rounded corners, and a unified `en-US` UI. Opens on the **Video** tab by default.
- **System tray integration** — left-click to show/hide, right-click for a context menu with playback and account controls. Tray icon is loaded from `favicon.ico` in the executable folder (with a generated fallback) and shared as the application icon.
- **Playback shortcuts** — arrow keys and PrintScreen while the pop-up is focused; optional `Ctrl + arrow` shortcuts while minimized to the tray.
- **Account state** — detects the signed-in session, keeps the last known state between launches, and exposes Sign In / Sign Out in both the tray menu and the title bar.
- **Screenshots** — 📷 button or PrintScreen captures the pop-up to `ScreenShots\Screen(MM_DD-HH-MM)-0000.jpg` next to the executable, with a Material-style toast confirmation.
- **Album-art wallpaper** — automatic or manual ("Set wallpaper" button) synchronization using the track artwork exposed by the browser Media Session, with high-resolution thumbnail lookup and toast confirmations. See [Album-Art Wallpaper](#album-art-wallpaper) for details.
- **Settings window** — configurable shortcuts, always-on-top behavior, graphics acceleration mode, and wallpaper options; preferences persist as JSON.
- **Dual build profiles** — a robust x64 build and a low-RAM x86 "lite" build, selectable at build time.
- **Easter egg** — a Porsche-style **NITRO** button appears in Settings while *"2 MUCH $"* by Don Toliver is playing; clicking it triggers a NITRO toast.

---

## Album-Art Wallpaper

YT Music Mini Pop-up can synchronize your Windows desktop wallpaper with the artwork of the track currently playing on YouTube Music, either automatically on every track change or manually on demand.

### Modes & Controls

| Mode | How to use |
| :--- | :--- |
| **Automatic sync** | Enable `UseAlbumArtAsWallpaper` in **Settings** to update the wallpaper automatically whenever the track changes. |
| **Manual ("Set wallpaper" button)** | Click **Set wallpaper** in **Settings** to apply the most recent track artwork once without turning on automatic synchronization. Click it again to restore the original wallpaper. |

- **Toast confirmations** — reuses the Material-style screenshot toast notification system to confirm both **apply** and **restore** events.
- **No automatic restore on exit** — closing the app no longer reverts the wallpaper automatically. Restoration happens only by disabling the option or clicking the **Set wallpaper** button again in **Settings**.

### How It Works

1. The embedded browser sends the **Media Session** artwork URL and video ID to the host via `WebMessage`.
2. The host looks up high-resolution thumbnail variants and renders the best image at the primary screen resolution.
3. The wallpaper path and style are written directly to `HKCU\Control Panel\Desktop` **before** calling `SPI_SETDESKWALLPAPER` (`SystemParametersInfo`), ensuring Windows **Personalization** recognizes it as the current background.

### Generated Files

- Current wallpaper image: `%LOCALAPPDATA%\YTMusicPopup\Wallpapers\current.jpg`
- Diagnostics log: `%LOCALAPPDATA%\YTMusicPopup\Wallpapers\wallpaper.log`

---

## Requirements

| Component | Requirement |
| :--- | :--- |
| OS | Windows 10 (1809+) or Windows 11 |
| Runtime | [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |
| Web runtime | [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Network | Internet connection for YouTube Music and account sign-in |

The published executable is **framework-dependent** and single-file; the .NET 8 Desktop Runtime must be installed on the target machine.

---

## Build

Run the batch script from the project root:

```bat
build.bat
```

| Option | Architecture | Output |
| :--- | :--- | :--- |
| `1` | x64 — light and robust | `Release_App\x64\YTMusicPopup.exe` |
| `2` | x86 — lite / optimized for low RAM | `Release_App\x32\YTMusicPopup.exe` |
| `3` | Both | both folders |

Arguments skip the interactive menu:

```bat
build.bat x64
build.bat x86
build.bat both
```

> Do not run `build.bat` and `dotnet build` at the same time: the script deletes `bin` and `obj` while cleaning.

---

## Usage

### System tray

| Action | Result |
| :--- | :--- |
| Left-click tray icon | Show / hide the player |
| Right-click tray icon | Context menu: Show/Hide, Sign In/Out, Play/Pause, Next, Exit |

### Pop-up title bar

| Control | Action |
| :--- | :--- |
| `Sign In / Sign Out` | Open the sign-in page or end the Google session |
| ⚙ | Open Settings |
| 📷 | Capture a screenshot |
| ⌂ | Return to the YouTube Music home view (in-page navigation) |
| — | Minimize to the tray |

### Keyboard shortcuts

| Key | Context | Action |
| :--- | :--- | :--- |
| `→` | Pop-up focused | Next track |
| `←` | Pop-up focused | Previous track |
| `↑` / `↓` | Pop-up focused | Volume +5% / −5% |
| `PrtSc` | Pop-up focused | Take screenshot |
| `Ctrl + → / ← / ↑ / ↓` | Standby (tray) | Same controls without focusing the pop-up |

Shortcuts can be disabled independently for the active and standby modes in Settings.

---

## Configuration

Preferences are stored in:

```
%LOCALAPPDATA%\YTMusicPopup\settings.json
```

| Setting | Default | Description |
| :--- | :--- | :--- |
| `ShortcutsWhenActive` | `true` | Arrow keys and PrintScreen while the pop-up is focused |
| `ShortcutsInStandby` | `false` | `Ctrl + arrow` shortcuts while minimized |
| `AlwaysOnTop` | `true` | Keep the pop-up above other windows |
| `UseAlbumArtAsWallpaper` | `false` | Automatically change the Windows wallpaper on every track |
| `GraphicsAcceleration` | `Auto` | `Auto`, `Disabled` (software), or `Forced` |
| `LastKnownLoggedIn` | `false` | Cached session state used at startup |
| `OriginalWallpaperPath` | `""` | Path to the original wallpaper saved before album-art synchronization |

Generated files:

- Screenshots: `<exe folder>\ScreenShots\`
- Wallpaper image: `%LOCALAPPDATA%\YTMusicPopup\Wallpapers\current.jpg`
- Wallpaper diagnostics: `%LOCALAPPDATA%\YTMusicPopup\Wallpapers\wallpaper.log`

---

## Project structure

| File | Responsibility |
| :--- | :--- |
| `Program.cs` | Entry point, single-instance mutex, system tray, icon resource handling |
| `PopupWindow.cs` | Main window, WebView2 host, shortcuts, screenshot, wallpaper, login detection |
| `SettingsWindow.cs` | Standalone settings window (including one-shot wallpaper toggle and easter egg) |
| `ToastWindow.cs` | Reusable toast notification window (screenshots, wallpaper apply/restore, easter egg) |
| `AppSettings.cs` | JSON-backed preference storage |
| `BuildProfile.cs` | Runtime differences between x64 and x86 builds |
| `favicon.ico` | 16×16 application and system tray icon |
| `build.bat` | Build menu for x64 / x86 / both |
| `changelog.txt` | Change history |

---

## Architecture notes

- **WebView2 airspace** — WebView2 renders in a child HWND that is always painted above WPF content. Settings and toast notifications therefore use their own top-level windows instead of overlays inside the pop-up.
- **Navigation & rendering** — the Home button uses in-page navigation to avoid the browser's unsaved-changes dialog. The deprecated `--media-cache-size` flag and request blocking that caused rendering artifacts have been removed.
- **Icons & resource cleanup** — `favicon.ico` (16×16) is embedded as `ApplicationIcon` for Explorer and file properties, and loaded at runtime for the tray icon. Temporary `HICON` handles, the mutex, and the tray icon are properly released on exit. Folder icons use the Windows default (no `desktop.ini` is generated).
- **Keyboard input** — a low-level keyboard hook captures shortcuts regardless of which child window has focus; in standby mode only `Ctrl + arrow` is consumed to avoid interfering with other applications.
- **Login detection** — checks Google session cookies with a DOM fallback, then caches the result to avoid showing the wrong button at startup.
- **Wallpaper synchronization** — the browser posts the Media Session artwork URL, video ID, and track metadata to the host via `WebMessage`. The host tries high-resolution thumbnail variants, renders the best image at the current screen resolution, writes the wallpaper path/style to `HKCU\Control Panel\Desktop`, and applies it via `SPI_SETDESKWALLPAPER` (`SystemParametersInfo`) so Windows Personalization recognizes it as the current background. The wallpaper is not restored automatically on exit; restoration is triggered manually via Settings.
- **Build profiles** — the x86 build reduces the HTTP disk cache and renderer process count, and disables extra background features for low-memory devices.

---

## Troubleshooting

| Symptom | What to check |
| :--- | :--- |
| Pop-up stays black | Install the Edge WebView2 Runtime and restart the app |
| Wallpaper looks blurry | Inspect `wallpaper.log` for the selected source thumbnail resolution |
| Wallpaper did not return to normal | Disable the option or click **"Set wallpaper"** again in Settings to restore the saved wallpaper (it is no longer restored automatically on exit) |
| Screenshot was not saved | The executable folder may be read-only (for example under `Program Files`) |
| Shortcuts do nothing | Confirm they are enabled in Settings |
| Build fails with a missing `obj\...editorconfig` | A parallel build deleted `obj`; run only one build at a time |
| Player controls do not appear | Use the ⌂ Home button to reload the YouTube Music view |

---

## Known limitations

- Mica/Acrylic backdrop, Windows SMTC integration, and ARM64 builds are **not** implemented.
- The app is framework-dependent and requires the .NET 8 Desktop Runtime.
- Playback controls, login detection, and track-based triggers rely on YouTube Music's DOM/Media Session and may need updates if the site changes its markup.
- Wallpaper replacement applies one image to all monitors and uses the primary screen resolution.

---

## License

Distributed under the MIT License. See [LICENSE](LICENSE) for details.
