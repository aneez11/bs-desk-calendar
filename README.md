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
2. **Detail calendar** (in `BSCalendar.DesktopWidget`) — full month grid
   (42 cells, Sunday-first, other-month days dimmed, today accented),
   month/year navigation, selected-day detail (BS/AD/weekday/tithi/
   holiday), Devanagari numeral toggle, follows system light/dark.
3. **Widgets board provider** (`BSCalendar.WidgetProvider`) — a real entry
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
├── BSCalendar.WidgetProvider/        # Widgets-board COM provider (SDK 1.8)
├── BSCalendar.WidgetProvider.Tests/  # xunit for CardBuilder
└── BSCalendar.Package/               # MSIX wapproj + manifest + logo assets
legacy/                               # quarantined pre-remediation WPF app — do not build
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

The `BSCalendar.Package` wapproj requires Visual Studio (or an install
with the DesktopBridge/MSIX targets) plus the Windows SDK — it is
intentionally not built in headless CI.

1. Build `BSCalendar.DesktopWidget` and `BSCalendar.WidgetProvider` (x64).
2. Build the package project; signing uses a self-signed certificate
   whose subject matches `Publisher="CN=BSCalendar"` in
   `Package.appxmanifest` — trust that cert on the target machine first.
3. Install:
   ```powershell
   Add-AppxPackage -Path .\BSCalendar.Package_1.0.0.0_x64.msix
   ```

The package declares `runFullTrust` (required for the full-trust widget
app + in-process COM widget provider) — see `docs/AUDIT.md` §9.

## Project history

`docs/AUDIT.md` is the full-project audit (2026-12-11) and
`docs/AUDIT-REMEDIATION-PLAN.md` is the phase-gated plan that closed it.
The legacy WPF tray app that previously lived at the repository root is
quarantined under `legacy/` (see `legacy/QUARANTINED.md`) — it is not
part of the solution and must not be built.
