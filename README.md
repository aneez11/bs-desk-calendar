# BSCalendar — Bikram Sambat (BS) calendar for Windows 11

A native Windows 11 Bikram Sambat calendar with three surfaces sharing one
core library. No Electron, no network dependency at runtime: all calendar
data is embedded in `BSCalendar.Core`.

## Surfaces

1. **Taskbar/desktop widget** (`BSCalendar.DesktopWidget`, WinUI 3) —
   frameless, always-on-top floating window showing today's BS date
   (Devanagari), AD date, tithi and today's/next holiday. Draggable
   (DPI-correct), position persisted, close via toolbar button, right-click
   menu or tray icon, tray icon with tooltip and context menu.
2. **Detail calendar** (in `BSCalendar.DesktopWidget`) — Hamro-Patro-style
   full month grid: per cell, holiday name (red), AD day corner, big BS
   day (red on Saturdays/holidays, green on today), tithi line; other-month
   days dimmed. Month title with Gregorian range, Today/prev/next
   navigation, selected-day detail card (BS/AD/weekday/tithi/holiday,
   today badge), follows system light/dark.
3. **Settings page** (gear button on widget + calendar) — persisted
   Devanagari-numerals preference (applies live to both windows) and
   launch-at-Windows-startup registration, plus an About card.
4. **Widgets board provider** (`BSCalendar.WidgetProvider`) — a real entry
   in the Windows 11 Widgets panel (Win+W) rendering an Adaptive Card,
   built against Windows App SDK 1.8 (`Microsoft.Windows.Widgets`).

All three ship from a single MSIX package (`BSCalendar.Package`).

## Solution layout

```
BSCalendar.slnx
├── BSCalendar.Core/                  # BS↔AD conversion (BS 2000–2090),
│                                     #   tithi, holidays, Hamro Patro port.
│                                     #   UI-agnostic, zero NuGet deps, offline.
├── BSCalendar.Core.Tests/            # xunit (net10.0, headless)
├── BSCalendar.DesktopWidget/         # WinUI 3 app (taskbar widget + detail calendar)
├── BSCalendar.WidgetProvider/        # Widgets-board COM server exe (SDK 1.8)
├── BSCalendar.WidgetProvider.Tests/  # xunit for CardBuilder
├── BSCalendar.Package/               # MSIX wapproj + manifest + logo assets
└── scripts/Package-Msix.ps1          # manual headless MSIX build/sign/install
```

Dependency direction is one-way (`DesktopWidget`/`WidgetProvider` →
`Core`); P/Invoke is confined to `BSCalendar.DesktopWidget/Interop/`.
See `AGENTS.md` for the enforced rules and `plan.md` for the design.

## Supported range & data

- **BS 2000-01-01 (AD 1943-04-14) → BS 2090-12-30 (AD 2034-04-13).**
  Conversions outside this range throw `ArgumentOutOfRangeException`.
- The month-length table is the community-verified `nepkit` dataset
  (BS 2062 uses the Hamro Patro composition; BS 2088–2090 follow the
  adopted table, one day earlier than Hamro's served projection).
- Holidays: BS 2083 gazetted dates are seeded in
  `BSCalendar.Core/HolidayData.json`; fixed-date holidays
  (`"annual": true`) recur yearly. Lunar festivals must be re-seeded per
  BS year — the silent Hamro Patro parser/validator/extractor in
  `BSCalendar.Core/HamroPatro/` does this offline from RSC payloads.
- Tithi is a mean-motion approximation sampled at Nepal local noon; it
  can differ by one from an exact panchanga near boundaries.

## Build & test

Requires the .NET 10 SDK (pinned by `global.json`).

```powershell
# Whole solution (headless; the .wapproj is not in the .slnx - see
# BSCalendar.slnx comment). Plain form: per-project x64 mappings apply.
dotnet build BSCalendar.slnx

# Core + tests (any machine with the .NET SDK):
dotnet test BSCalendar.Core.Tests/BSCalendar.Core.Tests.csproj

# UI/provider (Windows + Windows App SDK; x64):
dotnet build BSCalendar.DesktopWidget/BSCalendar.DesktopWidget.csproj -p:Platform=x64
dotnet build BSCalendar.WidgetProvider/BSCalendar.WidgetProvider.csproj -p:Platform=x64
dotnet test  BSCalendar.WidgetProvider.Tests/BSCalendar.WidgetProvider.Tests.csproj -p:Platform=x64
```

CI (`.github/workflows/build.yml`, `windows-latest`) runs the Core tests,
the CardBuilder tests and both UI builds on every push/PR. Warnings are
errors (`Directory.Build.props`).

## Packaging (MSIX sideload)

Two routes; the manual script is the supported headless path (the wapproj
needs Visual Studio DesktopBridge targets and is intentionally not built
in CI).

### Manual route (recommended here): `scripts/Package-Msix.ps1`

Requires the Windows SDK x64 tools (`makeappx` / `makepri` / `signtool`,
default `C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64`) and
a self-signed `CN=BSCalendar` code-signing certificate (create once, trust
the `.cer` in `LocalMachine\TrustedPeople`; Developer Mode on):

```powershell
$c = New-SelfSignedCertificate -Type Custom -Subject "CN=BSCalendar" `
  -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My `
  -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3","2.5.29.19={text}")
Export-Certificate -Cert $c -FilePath BSCalendar.cer
Import-Certificate -FilePath BSCalendar.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople  # admin
```

Then build, sign and (optionally) reinstall in one step:

```powershell
.\scripts\Package-Msix.ps1 -Install
```

The script publishes the app in packaged mode (`-p:BSCalendarPackaged=true`),
overlays the provider's out-of-process COM server exe (manifest
`com:ExeServer`; the broker launches `BSCalendar.WidgetProvider.exe
-RegisterProcessAsComServer`), stages the compiled `.xbf` payloads, runs
`makepri` / `makeappx pack` / `signtool sign`, and with `-Install` swaps
the installed package. Output: `.\BSCalendar.msix` (git-ignored). Manual
install equivalent: `Add-AppxPackage -Path .\BSCalendar.msix`. To use the
board widget: open the Widgets board (Win+W) → **＋** → **BSCalendar** →
**Bikram Sambat Calendar** → **Add widget**.

**Framework prerequisite:** the manifest declares a
`Microsoft.WindowsAppRuntime.1.8` package dependency
(`MinVersion 8000.946.1701.0`, the runtime of WASDK 1.8.260804001), so the
target machine needs the Windows App Runtime 1.8 framework installed —
without it the install fails cleanly with a named missing dependency
instead of the app crashing in `Microsoft.UI.Xaml.dll` (see
`docs/AUDIT-2.md` §2.1). Both the app and the widget provider ship with a
self-contained .NET runtime, so no machine-wide .NET install is needed.

### Visual Studio route

Open `BSCalendar.Package\BSCalendar.Package.wapproj` in Visual Studio
(with the DesktopBridge/MSIX workloads) and build the package project;
signing uses the same self-signed `CN=BSCalendar` certificate.

The package declares `runFullTrust` (required for the full-trust widget
app + in-process COM widget provider) — see `docs/AUDIT.md` §9.

## Project history

`docs/AUDIT.md` is the first full-project audit (2026-12-11) and
`docs/AUDIT-REMEDIATION-PLAN.md` is the phase-gated plan that closed it;
`docs/AUDIT-2.md` is the follow-up audit (packaged-launch crash, provider
COM server hosting, solution build) and its fixes. The legacy WPF tray app that
previously lived at the repository root was deleted in the Audit #2 pass
(it remains in git history) — nothing in the solution, build or CI
referenced it.
