<div align="center">

<img src="src/PayBeat.App/Resources/Icons/PayBeat.png" alt="PayBeat icon" width="128">

# PayBeat

[![CI / Release](https://img.shields.io/github/actions/workflow/status/coldhighsun/PayBeat/ci.yml?label=CI%20%2F%20Release)](https://github.com/coldhighsun/PayBeat/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/coldhighsun/PayBeat?label=release)](https://github.com/coldhighsun/PayBeat/releases/latest)
[![Pre-release](https://img.shields.io/github/v/release/coldhighsun/PayBeat?include_prereleases&sort=semver&label=pre-release)](https://github.com/coldhighsun/PayBeat/releases)
[![Downloads](https://img.shields.io/github/downloads/coldhighsun/PayBeat/total?label=downloads)](https://github.com/coldhighsun/PayBeat/releases)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/11.0)
[![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20macOS-0078D6)](https://github.com/coldhighsun/PayBeat/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![Issues](https://img.shields.io/github/issues/coldhighsun/PayBeat?label=issues)](https://github.com/coldhighsun/PayBeat/issues)
[![Pull requests](https://img.shields.io/github/issues-pr/coldhighsun/PayBeat?label=PRs)](https://github.com/coldhighsun/PayBeat/pulls)
[![Last commit](https://img.shields.io/github/last-commit/coldhighsun/PayBeat?label=last%20commit)](https://github.com/coldhighsun/PayBeat/commits/main)
[![Stars](https://img.shields.io/github/stars/coldhighsun/PayBeat?style=flat&label=stars)](https://github.com/coldhighsun/PayBeat/stargazers)

English | [简体中文](README.zh-CN.md)

</div>

---

Real-time salary progress widget for Windows and macOS

## Introduction

PayBeat is a borderless, always-on-top desktop widget (Windows and macOS) that shows your real-time daily earnings down to the second. It lives in a corner of your screen and stays out of your way.

## Features

- Linearly calculates earnings per second from your daily salary and work hours, including overnight shifts that cross midnight (e.g. 22:00–06:00)
- Four display modes (None / Normal / Mini / Flex) — double-click to open Settings
- Flex mode is a fullscreen "show-off" view with a huge earnings figure, full workday stats, and a decorative animated background
- Each mode remembers its last position independently, with multi-monitor support
- System tray icon with a context menu (display mode, Settings, About, Exit); left-click brings the widget to the front with a brief scale-up flash
- On macOS the current earnings are shown next to the menu bar icon (can be toggled from the icon menu or under Settings → Display)
- Global hotkey to show / hide all windows (default `Ctrl+Alt+X`, Windows only)
- Optional lunch break deduction and weekend earnings
- Tray balloon notifications for an end-of-day reminder, earnings milestones, and available updates — clicking an update notification opens the About window
- Checks GitHub Releases for updates on startup (throttled to once per day). On Windows the installed build can download, verify (SHA-256) and install an update from the About window, then restarts itself; portable copies (and macOS) only show the new version with a link to the release page
- English and Simplified Chinese UI, auto-detected from the OS locale
- Light and dark themes, auto-detected from the OS appearance setting
- Configurable opacity, refresh interval, and currency symbol; numbers follow your system region format (decimal/thousands separators)
- Optional run-at-startup registration (Windows only)

## Screenshots

| Flex | Normal | Mini |
|------|--------|------|
| ![Flex](docs/screenshots/en/flex.png) | ![Normal](docs/screenshots/en/normal.png)<br>![Normal light](docs/screenshots/en/normal-light.png) | ![Mini](docs/screenshots/en/mini.png)<br>![Mini light](docs/screenshots/en/mini-light.png) |

Settings window (dark theme shown; the light theme follows the OS):

| Salary | Notifications | Display | System |
|---|---|---|---|
| ![](docs/screenshots/en/settings-salary.png) | ![](docs/screenshots/en/settings-notifications.png) | ![](docs/screenshots/en/settings-display.png) | ![](docs/screenshots/en/settings-system.png) |

| About | Toast notification |
|---|---|
| ![](docs/screenshots/en/about.png) | ![](docs/screenshots/en/toast.png) |

## Requirements

- Windows 10 / 11 (x64), or macOS 14+ (Apple Silicon only, experimental)
- Portable download: [.NET 11 Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) must be installed
- Self-contained download: no runtime installation needed, everything is bundled

PayBeat is built on [Avalonia](https://avaloniaui.net/), so the code base is cross-platform. Official release packages cover Windows and (experimental, untested) macOS; Linux builds are untested. The platform-specific features (global hotkey, "run at startup", z-order enforcement) fall back to no-ops outside Windows.

## Download

Grab the latest release from the [Releases page](https://github.com/coldhighsun/PayBeat/releases/latest). Three `win-x64` packages are published per version:

- `PayBeat-<version>-portable-runtime-required-win-x64.zip` — smaller, requires the .NET 11 Runtime
- `PayBeat-<version>-portable-standalone-win-x64.zip` — larger, runs standalone with no prerequisites
- `PayBeat-<version>-setup-win-x64.exe` — self-contained installer (no runtime prerequisite); installs per-user, adds a Start Menu shortcut, and registers for uninstall

On Windows you can also install with [winget](https://learn.microsoft.com/windows/package-manager/winget/):

```powershell
winget install --id coldhighsun.PayBeat -e
```

Update with `winget upgrade --id coldhighsun.PayBeat -e`.

Experimental macOS packages (self-contained `.app` bundles in `.dmg` images, no Dock icon — the app lives in the menu bar):

- `PayBeat-<version>-macos-osx-arm64.dmg` — Apple Silicon

On macOS you can install with [Homebrew](https://brew.sh) (Apple Silicon):

```bash
brew install --cask coldhighsun/tap/paybeat
```

The app is not notarized, so the cask removes the macOS quarantine flag (bypassing Gatekeeper's check) after installing — you are trusting this tap and the release assets; no extra steps are needed. Update with `brew upgrade --cask paybeat`.

Or install manually. The macOS app is not notarized, so Gatekeeper blocks it on first launch. Open the `.dmg`, drag `PayBeat.app` to Applications, then either right-click `PayBeat.app` and choose **Open**, or clear the quarantine flag once:

```bash
xattr -cr PayBeat.app
```

"Run at startup" is not available on macOS; add `PayBeat.app` under System Settings → General → Login Items instead.

## Build

```bash
# Build
dotnet build

# Run
dotnet run --project src/PayBeat.App/PayBeat.App.csproj

# Publish (portable)
dotnet publish src/PayBeat.App/PayBeat.App.csproj -c Release

# Publish (self-contained)
dotnet publish src/PayBeat.App/PayBeat.App.csproj -c Release -r win-x64 --self-contained

# Build installer (requires Inno Setup 7 and a self-contained publish at publish-selfcontained/)
dotnet publish src/PayBeat.App/PayBeat.App.csproj -c Release -r win-x64 --self-contained -o publish-selfcontained/
ISCC.exe installer\PayBeat.iss /DAppVersion=1.2.3
```

Output goes to `artifacts/bin/PayBeat.App/release/`. CI tags produce a `PayBeat-<version>-portable-runtime-required-win-x64.zip`, a `PayBeat-<version>-portable-standalone-win-x64.zip`, and a `PayBeat-<version>-setup-win-x64.exe` release artifact, plus an Apple Silicon macOS `.dmg` built by `scripts/build-mac-app.sh <osx-arm64> <version> <output.dmg>` (run it on a Mac).

## Usage

1. On launch, the widget appears in the bottom-right corner
2. **Double-click** the widget to open Settings
3. **Drag** the widget anywhere; position is saved on exit
4. **Right-click** for a context menu with Settings and About
5. Use the **tray icon** for the same menu, plus display mode switching and Exit — left-click it to bring the widget to the front with a brief scale-up flash
6. Enter your daily salary, work hours, and currency symbol in Settings — changes apply immediately

## Settings Reference

| Option | Default | Description |
|--------|---------|-------------|
| Daily salary | 500 | Pre-tax gross salary per workday (decimals supported, max 99,999,999) |
| Work start | 09:00 | Time when earnings begin accruing |
| Work end | 18:00 | Time when earnings are capped at the daily total; set earlier than Work start for an overnight shift |
| Currency symbol | ¥ | Prefix shown before the amount |
| Display mode | Normal | Initial widget size (None / Normal / Mini / Flex) |
| Refresh interval | 1 s | UI update frequency (1–60 seconds) |
| Opacity | 0.8 | Widget background opacity when the mouse is not hovering (0.1–1.0); text stays opaque |
| Theme | Auto | UI color theme (Auto / Light / Dark); Auto follows the OS appearance setting |
| Global hotkey | Ctrl+Alt+X | Toggle visibility of all windows |
| Run at startup | Off | Launch automatically at login (Windows only) |
| Deduct lunch break | Off | Excludes a daily break window from earnings (default 12:00–13:00) |
| Earn on weekends | Off | When off, Saturdays and Sundays earn nothing |
| End-of-day reminder | Off | Tray balloon a configurable number of minutes before work end (default 5) |
| Milestone notifications | Off | Tray balloon each time earnings cross an amount increment (default ¥100) |

## License

MIT
