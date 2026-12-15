# PayBeat Privacy Policy

Last updated: 15 December 2026

PayBeat is a free, open-source desktop widget that shows your earnings
accruing in real time during the workday. It runs entirely on your own
computer. The developer does not operate a server for PayBeat, does not
collect your data, and has no access to anything the app stores.

## Data stored on your device

PayBeat stores your settings locally in a single JSON file,
`%APPDATA%\PayBeat\settings.json` on Windows (`~/.config/PayBeat` on Linux
and `~/Library/Application Support/PayBeat` on macOS). The file contains
only the configuration you enter or choose in the app:

- **Salary and schedule**: your daily salary amount, currency symbol, work
  start and end times, lunch-break times (if enabled), and whether earnings
  accrue on weekends.
- **Display and behaviour**: display mode, window positions (including the
  monitor name for Flex mode), always-on-top, auto-hide at screen edge,
  opacity, refresh interval, language, and theme.
- **Hotkey and notifications**: the global show/hide hotkey, and your
  end-of-day and milestone reminder settings.
- **Update check**: the time of the last automatic update check, used to
  limit checks to at most once per day.

This file is plain, unencrypted JSON, readable by any program running as
your user. Your salary and schedule are used only to compute the earnings
display on your device. They are never transmitted anywhere.

If you enable "start with Windows", PayBeat adds a `PayBeat` entry under
the `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` registry key.

When you choose to install an update, the setup program is downloaded to
an `updates` subfolder next to the settings file; older files in that
folder are deleted.

## Deleting your data

Uninstalling PayBeat on Windows deletes the `%APPDATA%\PayBeat` folder
(including `settings.json` and any downloaded update) and removes the
startup registry entry. You can also delete the folder yourself at any
time; PayBeat recreates it with default settings on the next start.

## Network connections

PayBeat's only network activity is checking for updates. In official
release builds, the app asks GitHub for the latest release of
`coldhighsun/PayBeat` at most once every 24 hours (you can also check
manually). This request sends GitHub only what any HTTPS request sends —
your IP address and standard HTTP headers. It does not send your salary,
schedule, settings, or any identifier. GitHub may log the request under
its own privacy policy.

If a newer version is available and you choose to update, PayBeat
downloads the setup program from the GitHub release, verifies it against
the release's `SHA256SUMS.txt`, and starts it. Nothing is downloaded or
installed without your action.

## Telemetry and sharing

PayBeat contains no telemetry, analytics, advertising, or crash reporting.
No data is sold, shared, or sent to the developer or any third party,
other than the GitHub update check described above.

## Contact

Questions about this policy: please open an issue at
<https://github.com/coldhighsun/PayBeat/issues>.
