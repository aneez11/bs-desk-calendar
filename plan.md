# PLAN.md — BS Calendar for Windows 11 (Native, No Electron)

> **Status:** Implemented. The stack below was reconciled with reality
> (.NET 10 / `BSCalendar.slnx`) during audit remediation — see
> `docs/AUDIT.md` and `docs/AUDIT-REMEDIATION-PLAN.md`.

## 1. Objective

Build a native Windows 11 Bikram Sambat (BS) calendar with two delivery
surfaces sharing one core library:

1. **Desktop Widget** — always-on-top, frameless, draggable floating window
   showing today's BS date, AD date, and tithi.
2. **Widgets Board Provider** — a real entry in the Win+W Widgets panel,
   powered by Adaptive Cards.

Both ship from a single MSIX package. No Electron, no Chromium, no Node
runtime dependency.

**Non-goals for v1:** Store publishing, lock-screen widget variant,
multi-monitor widget instances, settings UI (hardcode sensible defaults;
settings screen is v2).

---

## 2. Stack

- .NET 10 (SDK pinned by `global.json`), latest C#
- Windows App SDK 1.8 + WinUI 3 (DesktopWidget); `Microsoft.WindowsAppSDK.Widgets` 1.8 (WidgetProvider)
- MSIX packaging, self-signed cert for local/sideload distribution
- No third-party NuGet packages unless justified in an ADR comment

---

## 3. Solution Structure

```
BSCalendar.slnx
├── BSCalendar.Core/                  # class library, zero UI references
│   ├── BsDate.cs                     # immutable BS date value type
│   ├── BsConverter.cs                # AD <-> BS conversion
│   ├── TithiCalculator.cs            # lunar day calculation
│   ├── HolidayData.cs                # embedded holiday/event dataset
│   ├── HolidayData.json              # embedded resource
│   └── BSCalendar.Core.Tests/        # xunit, no UI deps
│
├── BSCalendar.DesktopWidget/         # WinUI 3 app, floating window
│   ├── App.xaml / App.xaml.cs
│   ├── MainWindow.xaml / .xaml.cs
│   ├── Interop/
│   │   └── WindowStyleHelper.cs      # P/Invoke: strip chrome, set topmost
│   └── Assets/
│
├── BSCalendar.WidgetProvider/        # Widgets board COM provider (EnableComHosting)
│   ├── BSWidgetProvider.cs           # IWidgetProvider (COM host shim)
│   ├── CardBuilder.cs                # Adaptive Card JSON built in code
│   └── AppExtension registration
│
└── BSCalendar.Package/               # MSIX packaging project
    ├── Package.appxmanifest
    └── Images/ (tile/icon assets)
```

Dependency direction is one-way: `DesktopWidget` and `WidgetProvider` both
depend on `Core`. `Core` depends on nothing UI-related — this is the
enforceable boundary, and CI should fail if that's violated.

---

## 4. AGENTS.md rules (create alongside this plan)

- `BSCalendar.Core` must remain UI-framework-agnostic and 100% unit
  testable without a UI test host.
- Every public method in `BsConverter` and `TithiCalculator` needs a
  matching xunit test before being called from either UI project.
- No hardcoded AD-BS offset tables inline in UI code — all calendar data
  lives in `Core`.
- P/Invoke usage is confined to `Interop/` — do not scatter
  `DllImport` calls through UI code-behind.
- Every phase below ends with a build + test gate. Do not proceed to the
  next phase on a red build.
- Commit after each phase, not each file.

---

## 5. Phases

### Phase 0 — Scaffolding
- `dotnet new winui3` for `DesktopWidget`; class library for `Core`;
  Windows App SDK class library template for `WidgetProvider`.
- Wire up the `.sln`, project references, xunit test project.
- Acceptance: solution builds clean, empty WinUI window launches.

### Phase 1 — Core calendar engine
- Implement `BsDate` (year/month/day + `ToString`/formatting incl.
  Devanagari numeral rendering).
- Implement `BsConverter.ToBs(DateTime)` / `ToAd(BsDate)` using a
  reference epoch + per-year month-length table (port from existing
  iBiz/HMS BS logic if available; otherwise use a public BS calendar
  dataset covering at least 2000–2090 BS).
- Implement `TithiCalculator` (lunar day for a given AD/BS date).
- Implement `HolidayData` loader reading `HolidayData.json`
  (public holidays + notable events, Nepali + English labels).
- Acceptance: xunit suite covers month-boundary dates, leap-month years,
  and at least 10 known AD↔BS reference pairs. All green.

### Phase 2 — Desktop widget shell
- `MainWindow`: transparent background, Mica/Acrylic backdrop, rounded
  corners via `CornerRadius` + custom `SystemBackdrop`.
- `WindowStyleHelper`: P/Invoke to strip `WS_CAPTION`/`WS_THICKFRAME`,
  set `HWND_TOPMOST`.
- `AppWindow.Presenter` = `OverlappedPresenter` configured
  `IsAlwaysOnTop = true`, no title bar, fixed size ~260x160.
- Position window using `DisplayArea.Primary.WorkArea`, default top-right
  corner with configurable offset constants.
- Drag-to-move via `PointerPressed`/`PointerMoved` on root grid.
- Bind `BsDate`/tithi/holiday output from `Core` into XAML TextBlocks,
  refresh on a `DispatcherTimer` (60s tick, recompute at local midnight).
- Acceptance: widget launches, shows correct today's BS date, stays on
  top over a maximized app, is draggable, survives sleep/resume without
  drifting to a stale date.

### Phase 3 — Widgets board provider
- Implement `IWidgetProvider` (`CreateWidget`, `Activate`, `Deactivate`,
  `DeleteWidget`, `OnActionInvoked`, `OnWidgetContextChanged`).
- Build the Adaptive Card JSON in code (`CardBuilder`) — BS date large,
  AD date subtle, tithi + next holiday line. (No separate template file.)
- Register `com.microsoft.windows.widgets` app extension in the package
  manifest, define widget metadata (title, description, icon).
- Wire `UpdateWidget` to call into `Core` the same way the desktop
  widget does — no duplicated conversion logic.
- Acceptance: widget is installable/testable via Widgets board on a dev
  machine, renders correct card, updates content on manual refresh.

### Phase 4 — Packaging
- Single MSIX (`BSCalendar.Package`) bundling `DesktopWidget` exe +
  `WidgetProvider` COM server + manifest declaring both. The manifest
  declares the `Microsoft.WindowsAppRuntime.1.8` framework dependency —
  without it the packaged app failfasts in `Microsoft.UI.Xaml.dll`
  (`docs/AUDIT-2.md` §2.1).
- Self-signed cert for sideload; document install steps
  (`Add-AppxPackage`, trust the cert). Headless machines use
  `scripts/Package-Msix.ps1` (manual MakeAppx route) instead of the
  wapproj.
- Register desktop widget for auto-start (Startup folder shortcut or
  Task Scheduler entry created on first run, not install-time).
- Acceptance: clean install on a fresh Windows 11 VM produces both a
  running desktop widget and an installable Widgets-board entry.

### Phase 5 — Polish (only after 0–4 are green)
- Dark/light theme follow-system.
- Holiday tooltip/next-upcoming-event line.
- Config file (`%LOCALAPPDATA%\BSCalendar\settings.json`) for corner
  position + opacity, read by both UI projects via `Core`.

---

## 6. Testing strategy

- `Core`: xunit, target >90% coverage on `BsConverter`/`TithiCalculator`
  given these are the correctness-critical, non-visual parts.
- UI projects: manual acceptance checklist per phase (above) — full UI
  automation is out of scope for v1.
- Regression check: a fixed list of ~20 known AD/BS date pairs
  (include at least one BS leap-month year) run in CI on every PR.

---

## 7. Open questions for the human before Phase 1 starts

- Is there an existing BS↔AD conversion module/dataset from the
  iBiz/HMS Nepal-compliance work that should be ported in directly,
  rather than re-deriving the epoch/month-length table from scratch?
- Preferred holiday dataset source (government calendar, Nepal Sambat
  community datasets, or a hand-maintained JSON)?
- Desktop widget default corner: top-right assumed above — confirm.