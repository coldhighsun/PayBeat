# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Prerequisites

- .NET 11 SDK
- Windows 10/11 x64 is the supported and tested platform. The UI is Avalonia, so macOS/Linux should build, but they are untested and the platform-specific features fall back to no-ops there.

## Build & Run

```bash
# Build
dotnet build

# Run
dotnet run --project src/PayBeat.App/PayBeat.App.csproj

# Test
dotnet test tests/PayBeat.App.Tests

# Publish (portable, requires the .NET 11 Runtime on target machine)
dotnet publish src/PayBeat.App/PayBeat.App.csproj -c Release

# Publish (self-contained, no runtime prerequisite)
dotnet publish src/PayBeat.App/PayBeat.App.csproj -c Release -r win-x64 --self-contained
```

Output goes to `artifacts/bin/PayBeat.App/release/`.

## Architecture

Avalonia floating widget app (.NET 11, MVVM). Shows real-time earnings as a borderless, always-on-top window, plus a system tray icon for display-mode switching, Settings/About, and Exit. Toast notifications are drawn by the app itself.

**Data flow:**
`DispatcherTimer` (configurable interval) → `MainViewModel.Refresh()` → `EarningsCalculator.Calculate()` → bound properties update the active view.

**Display modes:** `DisplayMode` has `None`, `Normal`, `Mini`, and `Flex`. `MainWindow` stacks `NormalView`, `MiniView` and `FlexView` in one `Panel` and toggles `IsVisible` from `MainViewModel.IsNormalMode/IsMiniMode/IsFlexMode` (`None` hides the window; only the tray icon remains). Double-clicking the widget (detected via the `PointerPressed` click count) opens the settings window. Windows are dragged by `Helpers/WindowDrag` (used by the widget and the Settings/About/Message windows): it captures the pointer and moves the window by hand, keeping the grab point as a *fraction* of the window size, instead of calling `BeginMoveDrag` — the native move loop keeps a fixed pixel offset, so the pointer drifts on the window when it is resized by a scaling change while crossing monitors of different DPI. `MainWindow` uses the drag-ended callback to re-fill the monitor in Flex mode (only if the window actually moved). The mini view's progress bar is a render-transform-scaled `Border` (`MiniView.axaml.cs`), not a `ProgressBar`: the stock indicator's width counts towards the desired width and makes an auto-sized window shrink in steps from its initial size. Each mode saves its last position independently per screen (`NormalPosition`, `MiniPosition`, `FlexPosition` in `SalarySettings`). `Flex` is a fullscreen "show-off" view (`FlexView`) with a huge earnings figure, full workday stats, and a decorative animated background/glow pulse; the looping animations are declared as `Style.Animations` in `FlexView.axaml` (Avalonia pauses them while the view is not effectively visible) and the code-behind only applies the theme colors. Manually started `Animation.RunAsync` loops did not tick in this setup, so avoid that approach here.

**Auto-update:** `Services/UpdateService.cs` wraps GitHubReleaseUpdater (`ReleaseUpdater` + `UpdateController`). Only official builds (`-p:OfficialBuild=true`, set by the release workflow and recorded as `AssemblyMetadata`) check on their own, 5 s after start and then hourly, throttled to once per 24 h via `SettingsLastCheckStore` (`LastUpdateCheckUtc`); the About window does a manual check on open. On Windows it downloads `PayBeat-<tag>-setup-<rid>.exe`, verifies it against the release's `SHA256SUMS.txt` and runs it with `/SILENT /CLOSEAPPLICATIONS /RELAUNCH=1`; the installer closes the app and starts the new version (`PrepareForInstallAsync` saves the window position first). Elsewhere (macOS, Linux, and a portable Windows copy, detected by the missing `unins000.exe` next to the exe in `UpdateService.IsSetupInstall`) it only reports the version and the About window links to the release page; the update toast is raised on every platform and opens About (installable) or the release page.

**Key entry points:**
- `Program.cs` — Avalonia `AppBuilder` setup.
- `App.axaml.cs` — owns the object graph (`SettingsService`, `AppWindowService`, `MainViewModel`, `MainWindow`, `IHotkeyService`, `TrayIconService`, `ToastService`); enforces single-instance via a named `Mutex`; saves window position on shutdown.
- `MainViewModel.cs` — owns the `DispatcherTimer` and all earnings/display state; `ReloadSettings()` (via `ISettingsApplier`) is called by `SettingsViewModel` after save.
- `MainWindow.axaml` — borderless transparent `Window` hosting the three views.
- `Services/AppWindowService.cs` — `IWindowService` implementation; the only place that creates the Settings/About windows, so view models never reference views.

**Important patterns:**
- **Platform seam (`Platform/`)**: everything OS-specific sits behind an interface created by `PlatformServices` — `IHotkeyService` (Win32 `RegisterHotKey` via `Win32Properties.AddWndProcHookCallback`; `NullHotkeyService` elsewhere, which also hides the hotkey section of the settings), `IStartupService` (HKCU `Run` registry entry on Windows), `ITopmostEnforcer` (Win32 `SetWindowPos` + foreground event hook that re-asserts the topmost z-order on Windows), `IMenuBarTitle` (on macOS, writes the earnings next to the tray icon through the Objective-C runtime, because Avalonia has no status item title API; it relies on the AppKit-internal `NSStatusBarWindow.statusItem` and does nothing if that is missing). Windows classes carry `[SupportedOSPlatform("windows")]` and are only constructed behind `OperatingSystem.IsWindows()`.
- `HotkeyKeyMap` converts between Avalonia `Key` and the Win32 virtual-key codes that `settings.json` stores (kept for compatibility with files written by the old WPF build) and formats hotkeys for display.
- `ScreenHelper` + `WindowPlacement` use Avalonia `Screens` in **device pixels**; `WindowPlacement` is pure geometry (clamp, center, dock, nearest screen) and unit tested. Saved `WindowPosition` values are device pixels; values written by the WPF build were logical units and are simply clamped to the screen. "Device pixels" holds on Windows; on macOS these coordinates are points, so convert to and from window sizes with `DesktopScaling`, never `RenderScaling`.
- `TrayIconService` uses Avalonia `TrayIcon` + `NativeMenu` (no balloon tips). `ToastService` + `ToastWindow` show notifications as small non-activating topmost windows stacked bottom-right (`ToastLayout` is the pure stacking math).
- Dialogs use `MessageWindow` (a themed replacement for `MessageBox`), shown non-modally.
- `LocalizationService` copies the keys of `Strings.en.axaml` / `Strings.zh-CN.axaml` into `Application.Resources` (overwriting, so `DynamicResource` refreshes); UI strings use `{DynamicResource}`. `"auto"` resolves from `Platform/SystemLanguage`: the CoreFoundation preferred language on macOS (there `CultureInfo.CurrentUICulture` follows the `LANG` variable set by terminals and IDEs), `CultureInfo.CurrentUICulture` elsewhere. `Get(key)` returns the key when no application is running (unit tests).
- `ThemeService` sets `Application.RequestedThemeVariant`; the palette lives in `Resources/Theme.axaml` as `ThemeDictionaries` (`Dark`/`Light`) which also override the Fluent control resources (TextBox/ComboBox/Slider/accent) so stock controls follow the palette. `"auto"` maps to `ThemeVariant.Default` (follows the OS).
- `SettingsViewModel` implements `INotifyDataErrorInfo` (per-field validation shown by Avalonia's `DataValidationErrors`); its collaborators (`ISettingsApplier`, `IStartupService`, `IWindowService`, `IAppearanceService`) are injected so it is unit testable.
- Number/percent text is formatted in view models (`EarnedFormatted`, `DailySalaryFormatted`, `ProgressFormatted`, `OpacityFormatted`) rather than via binding `StringFormat`, so it always follows the current culture.
- Bindings are reflection-based (`AvaloniaUseCompiledBindingsByDefault=false`), so XAML does not need `x:DataType`.

**Models:**
- `SalarySettings` — immutable `record`; defaults: `DailySalary=500`, `WorkStart=09:00`, `WorkEnd=18:00`, `Currency="¥"`, `DisplayMode=Normal`, `AlwaysOnTop=true`, `Opacity=0.8`, `RefreshInterval=1`, `Language="auto"`, `HotkeyModifiers=0x0003` (Ctrl+Alt), `HotkeyVirtualKey=0x58` (X). `MaxDailySalary` caps input at 99,999,999. Stores per-mode `WindowPosition` (Left, Top, ScreenDeviceName). Also carries `LunchBreakEnabled`/`LunchBreakStart`/`LunchBreakEnd`, `WorkOnWeekends`, and notification toggles (`EnableEndOfDayReminder`/`EndOfDayReminderMinutes`, `EnableMilestoneNotifications`/`MilestoneAmount`).
- `EarningsCalculator` — all earnings math is a pure function of `SalarySettings` + `DateTime`; `IsWorkday()` gates weekends, and `EffectiveWorkSeconds()`/`EffectiveElapsedSeconds()` subtract the lunch break window (elapsed time holds steady during the break) before `Calculate()`/`RatePerSecond()`/`WorkdayProgress()` divide by it.

**UI theme:** Catppuccin-derived palette (dark: background `#1E1E2E`, surface `#313244`, text `#CDD6F4`, green accent `#A6E3A1`, blue accent `#89B4FA`) defined per theme variant in `Resources/Theme.axaml`; structural styles (flat buttons, text boxes, tabs, section headers) live in `Resources/Styles.axaml` and reference the palette via `{DynamicResource}`. Controls use Fluent as the base and only override what differs; the flat `Button` replaces its template so Fluent's hover colors do not override local backgrounds.

## Solution Configuration

`PayBeat.slnx` (new XML-based solution format) references the app project and the test project.

| File | Purpose |
|------|---------|
| `global.json` | Pins SDK to `11.0.100` with `rollForward: latestMinor` |
| `Directory.Build.props` | Shared build properties: `Nullable`, `ImplicitUsings`, `LangVersion`, `UseArtifactsOutput`, `TreatWarningsAsErrors`, `SatelliteResourceLanguages` (en;zh-CN), `DebugType=embedded`, `MinVerTagPrefix=v`. Imports optional `Directory.Build.user` for local, gitignored overrides (e.g. a custom `ArtifactsPath`). |
| `Directory.Packages.props` | Central package versions (`ManagePackageVersionsCentrally=true`) |
| `nuget.config` | Restricts package sources to nuget.org only (`<clear/>` overrides global config) |

`PayBeat.App.csproj` targets plain `net11.0` (`OutputType=WinExe`), references `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, uses `AvaloniaResource` items for the icon/screenshots, a custom `AssemblyName=PayBeat` (differs from the project name), and strips the ~100 MB of native `.pdb` files from publish output.

Artifacts output to `artifacts/bin/<ProjectName>/<config>/` (SDK artifacts layout via `UseArtifactsOutput=true`).

`TreatWarningsAsErrors` is enabled globally — all warnings are build errors.

## Tests

`tests/PayBeat.App.Tests` uses xUnit v3 (required by `Avalonia.Headless.XUnit`) + AwesomeAssertions. Pure logic (earnings, settings persistence, placement/toast math, hotkey key map, view models) uses plain `[Fact]`; UI code uses `[AvaloniaFact]`/`[AvaloniaTheory]` with a headless Skia platform (`TestAppBuilder` boots the real `App`). `ViewSmokeTests` renders every window; set the `PAYBEAT_TEST_SHOTS` environment variable to a directory to also save the rendered frames as PNGs for visual inspection. `ReadmeScreenshotTests` regenerates the README screenshots (`docs/screenshots/<lang>/`) when `PAYBEAT_README_SHOTS` points at `docs/screenshots`; it is a no-op otherwise. (`Resources/Screenshots/` is separate: those three images are the in-app display-mode previews in the Settings window.) Tests never touch the real settings file: `SettingsService` takes an optional file path.

## CI / Release

`.github/workflows/ci.yml` has five jobs (.NET 11). `build` (Windows) runs on every push and just compiles and tests. `package-mac` (`macos-latest`, `needs: build`, tag-only) runs `scripts/build-mac-app.sh` for `osx-arm64` only (the script also accepts `osx-x64`, but Intel builds are not shipped) to produce `PayBeat-<tag>-macos-<rid>.dmg` — a self-contained `PayBeat.app` with a generated `.icns`, an `Info.plist` (`LSUIElement=true`, so no Dock icon), and an ad-hoc `codesign` — and uploads it as an artifact. The app is not notarized, so users must right-click → Open or run `xattr -cr PayBeat.app` (documented in the README). `package-windows` (Windows, `needs: build`, tag-only) runs in parallel with `package-mac`: it publishes a portable (`--no-self-contained`) and a self-contained `win-x64` build, both with `-p:PublishSingleFile=true` (the property is deliberately not set in the csproj), zip each (`PayBeat-<version>-portable-runtime-required-win-x64.zip`, `PayBeat-<version>-portable-standalone-win-x64.zip`), publish a separate regular (multi-file, not single-file) self-contained build into `publish-selfcontained/`, compile `installer/PayBeat.iss` with Inno Setup (installed via winget) into `PayBeat-<version>-setup-win-x64.exe`, and write `SHA256SUMS.txt` for the setup exe (the in-app updater requires it), and upload them all as the `windows-win-x64` artifact. `release` (ubuntu, `needs: [package-windows, package-mac]`, tag-only) is the only job that creates the GitHub Release: it downloads both platforms' artifacts and attaches the zips, the setup exe, `SHA256SUMS.txt` and the macOS dmg via `softprops/action-gh-release`. `homebrew` (ubuntu, `needs: release`, skipped for pre-release tags containing `-`) downloads the dmg artifact, rewrites `Casks/paybeat.rb` (version + sha256) in `coldhighsun/homebrew-tap` and pushes it; it needs the repo secret `HOMEBREW_TAP_TOKEN` (a PAT with contents write access to the tap). Users install with `brew install --cask coldhighsun/tap/paybeat`; the cask's `postflight` strips the quarantine flag since the app is not notarized. All Windows publish steps pass `-p:OfficialBuild=true`, which enables the in-app automatic update check. The installer is actually named `PayBeat-v<version>-setup-win-x64.exe` (matched by `UpdateService.SetupPattern`). Versioning is derived from git tags via MinVer (e.g. `v1.2.0`); locally, ensure the tag is reachable from HEAD for a meaningful version. The installer script itself takes its version from `/DAppVersion=<version>` (tag name with the `v` prefix stripped), not MinVer. Publish output contains `PayBeat.exe` plus the native SkiaSharp/HarfBuzz/ANGLE DLLs, so the installer packages the whole multi-file publish folder; the zips contain the single-file exe plus the native DLLs that cannot be bundled.

`installer/PayBeat.iss` packages the self-contained publish output into a per-user installer (`PrivilegesRequired=lowest`, installs under `{localappdata}\Programs\PayBeat`, no UAC prompt). It closes the running app itself on a silent update (`CloseApplications=yes`, `/RELAUNCH=1` starts the app again via a `[Run]` entry), and in interactive mode refuses to install/uninstall while the app is running (checks the `PayBeat_SingleInstance` mutex from `App.axaml.cs`) and cleans up `%APPDATA%\PayBeat` and the HKCU `Run` startup entry on uninstall. Build the publish output first (`dotnet publish ... --self-contained -o publish-selfcontained/`), then compile with `ISCC.exe installer\PayBeat.iss /DAppVersion=<version>`.

User settings are persisted to `%APPDATA%\PayBeat\settings.json` (`~/.config/PayBeat` / `~/Library/Application Support/PayBeat` on other platforms).
