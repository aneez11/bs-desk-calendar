# Full Audit #2 — BSCalendar / TaskbarNepaliCalendar

**Date:** 2026-12-11
**Base:** `main` @ `daa3fe5` ("Fix widgets extension namespace in Package.appxmanifest")
**Scope:** Entire tree — `BSCalendar.Core` (+ `HamroPatro`), `BSCalendar.Core.Tests`,
`BSCalendar.DesktopWidget` (incl. `Interop/`), `BSCalendar.WidgetProvider`
(+ tests), `BSCalendar.Package`, solution/CI, docs, git hygiene. Plus the
installed MSIX on this machine and a live packaged-launch reproduction.
**Method:** Every source file read in full; baseline gates executed
(`dotnet test BSCalendar.Core.Tests` → 76/76 green;
`dotnet test BSCalendar.WidgetProvider.Tests -p:Platform=x64` → 3/3 green;
`dotnet build` DesktopWidget + WidgetProvider x64 → clean, 0 warnings);
packaged app launched via `shell:AppsFolder\BSCalendar.DesktopWidget_…!App`
and crash events read from the event log; WASDK 1.8 NuGet targets inspected
in the local package cache to pin exact framework-package versions.

---

## 1. Executive summary

The prior remediation (`docs/AUDIT.md` + `docs/AUDIT-REMEDIATION-PLAN.md`)
holds up under re-audit: Core is hardened and correct, holidays are the
gazetted BS 2083 dates, both UI projects compile clean with
warnings-as-errors, P/Invoke is confined to `DesktopWidget/Interop/`, UI code
calls only `Core`, and CI exists. What the prior pass could not catch is
below the compile line — **the shipped package does not work**:

| Surface | State | Evidence |
|---|---|---|
| `BSCalendar.Core` + tests | ✅ 76/76 green | `dotnet test` baseline |
| `BSCalendar.WidgetProvider.Tests` | ✅ 3/3 green | `dotnet test -p:Platform=x64` baseline |
| DesktopWidget / WidgetProvider builds | ✅ clean (0 warnings) | `dotnet build -p:Platform=x64` baseline |
| **Packaged MSIX app launch** | ❌ **crashes instantly** | §2.1 (reproduced 2026-12-11 09:10) |
| **Widgets-board provider activation** | ❌ **cannot activate** | §2.2 |
| `dotnet build BSCalendar.slnx` | ❌ **fails headless** | §2.3 |
| `legacy/` | ⚠️ still present | §2.4 — nothing requires it; delete |

**Verdict:** Two P0 packaging defects (missing Windows App Runtime framework
dependency → fullscreen XAML failfast in the packaged app; managed DLL
registered directly as an AppX in-process COM server with no COM host →
provider can never activate) plus a P1 solution-build break. All three are
fixable in-repo; the fixes, gates and the manual MakeAppx repack are tracked
in §4. Everything else is P2/P3 hygiene. No P0 was found in Core logic.

---

## 2. P0 findings

### 2.1 Packaged app crashes on launch — no Windows App Runtime framework dependency

**Reproduced.** Launching the installed package
(`BSCalendar.DesktopWidget_1.0.0.0_neutral__9evjfdj42vzga`) creates and
destroys the Desktop AppX container in the same second
(`Microsoft-Windows-AppModel-Runtime/Admin` ids 210/201/217, 09:10:36), the
process exits immediately, and the Application Error event (2026-12-11
09:02:49, same failure mode as `docs/AUDIT.md` follow-up notes) records:

```
Faulting application name: BSCalendar.DesktopWidget.exe
Faulting module name:      Microsoft.UI.Xaml.dll, version: 3.1.8.0
Exception code:            0xc000027b
Faulting module path:      C:\Program Files\WindowsApps\Microsoft.WindowsAppRuntime.1.8_8000.994.2142.0_x64__8wekyb3d8bbwe\Microsoft.UI.Xaml.dll
```

Root-cause chain (verified, not conjecture):

1. `BSCalendar.DesktopWidget.csproj` sets `WindowsPackageType=None` +
   `WindowsAppSDKSelfHost=true`, and the manual staging published
   self-contained/unpackaged. `BSCalendar.Package/Package.appxmanifest`
   declares **no `PackageDependency`** on the Windows App Runtime framework
   package — only `TargetDeviceFamily`.
2. `Microsoft.UI.Xaml.dll` is not in the app output at all (build output
   contains `Microsoft.WinUI.dll` and the projections; the native XAML
   engine lives in the `Microsoft.WindowsAppRuntime.1.8` framework package
   and is bound via Dynamic Dependency/DDLM). The event above proves the
   process loads XAML from `…\Microsoft.WindowsAppRuntime.1.8_8000.994.2142.0_x64__…`.
3. Unpackaged, the bootstrapper auto-initializer finds the framework package
   on the machine and everything works. Packaged, AppX does not bind a
   framework package the manifest never declared, XAML initialization
   failfasts (`0xc000027b`), and the container is torn down the same second.

**Correction during remediation (same symptom, second defect):** after the
framework dependency was added and the package repacked, the app *still*
failfasted at the identical offset (`0x3a7515`) though the bootstrapper now
bound cleanly (no more `0x80070032` event; `Dependencies` shows the 1.8
framework bound). Root cause #2: **`dotnet publish` in MSIX mode does not
copy the compiled XAML payloads** (`App.xbf`, `MainWindow.xbf`,
`CalendarWindow.xbf`, `BSCalendar.DesktopWidget.pri`) to the publish
directory — the wapproj normally collects them from the RID build output.
Staging the `.xbf` files from `bin\x64\Release\…\win-x64\` (and letting
`makepri` index them into `resources.pri`; a loose app `.pri` makes makepri
fail PRI175 "Duplicate Entry") fixed the launch: process alive, responding,
window open, AppX container retained, zero crash events. Both defects are
required fixes; the packaging script stages both.

**Fix:** packaged publish configuration + manifest dependency + staged XBF.

- Add a packaged mode to `BSCalendar.DesktopWidget.csproj` (conditional
  properties): unpackaged dev builds keep
  `WindowsPackageType=None` + `WindowsAppSDKSelfHost=true`; packaged builds
  use `WindowsPackageType=MSIX` + `WindowsAppSDKSelfHost=false` published
  self-contained for the .NET runtime only (`-r win-x64 --self-contained`),
  so WASDK native binaries come from the framework package, not loose copies.
- Add the framework dependency to `BSCalendar.Package/Package.appxmanifest`
  `<Dependencies>`:
  `PackageDependency Name="Microsoft.WindowsAppRuntime.1.8"`,
  Publisher `CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US`,
  `MinVersion="8000.946.1701.0"` (the schema defines no
  `ProcessorArchitecture` attribute on `PackageDependency` — verified by
  `makeappx` error C00CE015 during the repack; x64 is carried by
  `<Identity ProcessorArchitecture="x64">` instead).
  The version is pinned from the referenced WASDK itself
  (`Microsoft.WindowsAppSDK.Runtime` 1.8.260804001 →
  `WindowsAppSDK-VersionInfo.json`: runtime `8000.946.1701.0`; also
  `MicrosoftWindowsAppSDKFoundationAppXVersion.props`). The machine's
  installed framework is `8000.994.2142.0` (newer, satisfies `>=`).
  Deployment note: target machines need the Windows App Runtime 1.8
  framework (or the WASDK bootstrapper/installer equivalent) present —
  with the declared dependency, a missing framework now fails cleanly at
  install/activation with a named dependency instead of a XAML crash.

### 2.2 WidgetProvider cannot activate in the Widgets host — no COM hosting

`BSCalendar.WidgetProvider` is a plain COM-visible .NET library.
`Package.appxmanifest` registers it as
`<com:InProcessServer><com:Path>BSCalendar.WidgetProvider.dll</com:Path>…`.
A managed DLL exports no `DllGetClassObject`; the Widgets host's
`LoadLibrary` + class-object lookup cannot succeed. The staged package
inspection confirms the missing pieces: the package contains
`BSCalendar.WidgetProvider.dll` (8.7 KB) and nothing else for the provider —
no `*.comhost.dll`, no `BSCalendar.WidgetProvider.runtimeconfig.json`, no
provider `deps.json`. Even if the host could load the managed DLL, there is
no runtimeconfig to start CoreCLR from.

**Fix (verified feasible on this machine):** `<EnableComHosting>true</EnableComHosting>`
on the provider project. A probe build (`-p:EnableComHosting=true`) produces
`BSCalendar.WidgetProvider.comhost.dll`, `BSCalendar.WidgetProvider.runtimeconfig.json`,
`BSCalendar.WidgetProvider.deps.json`, and copies
`Microsoft.Windows.Widgets.Projection.dll` / `Microsoft.Windows.SDK.NET.dll` /
`WinRT.Runtime.dll` next to it. The manifest `InProcessServer` path then
points at the **comhost** DLL; the managed DLL + runtimeconfig + deps +
projection assemblies + `BSCalendar.Core.dll` are staged alongside (they
already ship in the app publish output). Add
`[ComDefaultInterface(typeof(IWidgetProvider))]` to the provider class so
the default COM interface is unambiguous.

CsWinRT (`CsWinRTComponent`) was considered and rejected as heavier than
needed: the class already implements the projection's `IWidgetProvider`, and
.NET COM hosting is the documented activation path for exactly this shape.

**Probe results (remediation):** activating the comhost CLSID out-of-package
via a manual `HKCU\Software\Classes\CLSID` registration + a .NET probe
(create → cast to `IWidgetProvider` → `Deactivate` call) **passes** with a
framework-dependent provider runtimeconfig. Two traps were found and fixed
along the way: (1) a self-contained provider publish produces an
`includedFrameworks` runtimeconfig that COM hosting rejects (NETSDK1128;
activation fails `0x80008093`) — the provider must publish
framework-dependent; (2) framework-dependent then needs a
`Microsoft.NETCore.App` runtime — with `DOTNET_ROOT` emptied, activation
fails `0x80008083`, but staging a local dotnet-root layout in the package
(`shared\Microsoft.NETCore.App\<ver>` + `host\fxr\<ver>\hostfxr.dll`, copied
from the machine's installed runtime by the packaging script) restores
activation (probe reaches the typelib stage in a Framework-CLR host and
fully succeeds in a CoreCLR host). The script therefore stages that layout
(+~76 MB uncompressed) so the provider activates even on machines without
a machine-wide .NET 10 runtime.

### 2.3 `dotnet build BSCalendar.slnx` fails outside Visual Studio

`BSCalendar.slnx` includes `BSCalendar.Package/BSCalendar.Package.wapproj`.
The SDK's solution parser rejects it headless:

```
error MSB4025: ProjectType '' not found (BSCalendar.slnx(15,4))
```

So the natural dev gate (`dotnet build BSCalendar.slnx`) is red on any
machine without VS solution-persistence knowledge of `.wapproj` — including
CI if anyone adds a solution build later. Prior remediation added the
wapproj to the solution ("package builds on VS machine" gate), but the
trade-off was never re-checked against a headless build.

**Fix:** remove the wapproj from `BSCalendar.slnx` (the `.wapproj` file
stays in the repo and is opened directly in VS). The solution then builds
headless end-to-end, which is the gate `AGENTS.md` actually enforces.
Document the wapproj/manual-MakeAppx routes in the README packaging section.

### 2.4 `legacy/` is deletable — no consumer requires it

`legacy/QUARANTINED.md` itself says "Delete this folder once the MSIX
package is shipping." Verified references to `legacy/` outside the folder:
`README.md` (layout tree + history paragraph) and historical mentions in
`docs/AUDIT.md` / `docs/AUDIT-REMEDIATION-PLAN.md` (accurate as history,
left untouched). No project reference, solution entry, CI step, package
manifest or build target references it; it is excluded from
`BSCalendar.slnx` and CI. It also remains a trap: its SDK-style csproj globs
recursively if anyone builds it in-tree (the original §2.3 collision).

**Fix:** `git rm -r legacy`, update `README.md` (and the one stale structure
line in `plan.md`, §3-P3 below). Git history retains the code.

---

## 3. P1/P2/P3 findings

### P1 — packaging/manifest correctness

- **Identity has no `ProcessorArchitecture`** (`Package.appxmanifest`):
  the installed package is `…_neutral__…` while every binary is x64-only.
  On an ARM64 machine the neutral package would install and then fail to
  launch the x64 exe. Fix: `ProcessorArchitecture="x64"` on `<Identity>`
  (matches the framework `PackageDependency` above; makeappx then produces
  an `_x64_` package).
- **`MaxVersionTested="10.0.22000.0"`** is four years stale (build machine
  is OS 26300; Windows SDK 26100 is the packaging SDK). Fix: `10.0.26100.0`.
  `MinVersion` stays `10.0.22000.0` (WASDK 1.8 floor is lower; 22000 is the
  product's stated Windows 11 floor).
- **Prior manual staging included junk**: `pack2.log` shows
  `Images\README.md` and `BSCalendar.Core.xml` (52 KB of XML docs) packed
  into the MSIX. Harmless but sloppy; the repack script stages an explicit
  allowlist.
- **Logo assets are correct** (verified pixel dims: StoreLogo 50×50,
  Square44 44×44, Square150 150×150, Wide310x150 310×150) and GUIDs match
  (`[Guid("…0000000000A1")]` ↔ manifest `Class Id`; wapproj
  `ProjectReferenceGuid`s ↔ csproj `ProjectGuid`s `…0002`/`…0003`). The
  widgets extension namespace fix from `daa3fe5` is in place. No change.

### P1 — docs that now lie

- `README.md` "Packaging" describes only the VS wapproj path, which cannot
  build on this machine (no DesktopBridge targets; VS setup dies on OS
  build 26300). The working manual MakeAppx route must be documented there
  (publish props, `makepri`, `makeappx pack`, `signtool`, cert trust,
  `Add-AppxPackage`), including the new framework-package prerequisite from
  §2.1. Fix: rewrite that section; ship `scripts/Package-Msix.ps1` so the
  route is one command, not lore.
- `README.md` layout still lists `legacy/` (fixed with §2.4) and calls the
  provider "COM provider (SDK 1.8)" without the comhost detail (updated in
  the same pass).

### P2 — code hygiene (small, provable)

- **Tray icon ignores the shipped icon asset.**
  `BSCalendar.DesktopWidget/Assets/tray.ico` (41 KB) is copied to output by
  the SDK glob but `Interop/TrayIcon.cs` loads the stock `IDI_APPLICATION`
  icon. Fix: `LoadImage(…, LR_LOADFROMFILE)` from `AppContext.BaseDirectory\Assets\tray.ico`
  (works packaged and unpackaged — same relative layout), fall back to the
  stock icon, log either way. P/Invoke stays inside `Interop/`.
- **`HolidayData.Default` is not thread-safe.**
  `??=` on a plain static: under concurrent first-touch (COM callbacks in
  the provider, UI thread in the app) the embedded JSON can be parsed more
  than once. Benign (same data, atomic ref publish) but sloppy for a
  library whose whole point is deterministic offline data. Fix:
  `Lazy<HolidayData>` with `ExecutionAndPublication`.
- **`BsDataValidator` "never throws" claim is false for nulls.**
  `ValidateMonthLengths` handles a null list, but `DiffAgainstFixture(null, …)`
  / `(fixture, null)` throw `NullReferenceException`, and a null override
  row throws on index. Fix: guard + report as issues (the type's contract),
  add tests. While there: the happy-path `DiffAgainstFixture` has no test
  (only the missing-year path). Add one.
- **`BsDate.ToDevanagari(string)` overload has no test** (int overload is
  tested incl. `int.MinValue`). `AGENTS.md` requires a test per new public
  Core API; this one predates the current suite. Add coverage for
  digits-inside-text and empty/null passthrough.
- **No `UnhandledException` logging in the WinUI app.**
  `App.xaml.cs` has no handler; a XAML-init failfast (exactly the §2.1
  symptom) leaves zero diagnostics in `log.txt`. Fix: subscribe
  `Application.UnhandledException`, log via `AppLog`, mark handled only
  where the app can actually continue (it generally cannot — log and let
  it fail loudly in the log instead of silently).
- **Misleading test name/comment** (carried over from `AUDIT.md` §5, still
  present): `Today_Converts_ToBsYear2083` tests a fixed 2026-08-22 date;
  `BsConverterTests.cs:17-19` duplicates the "independently-known anchors"
  comment; `RoundTrip_AllDatesInRange` hardcodes `2034-04-13` instead of
  using the public `BsConverter.MaxAdDate`. Cosmetic but free to fix while
  touching the files.

### P3 — noted, fixed opportunistically or accepted

- `CalendarWindow.ShiftDays` clamps AD into range, so the leading/trailing
  cells of the boundary months (BS 2000-01, BS 2090-12) repeat the clamp
  date. Pre-existing behavior, only visible at range edges in 1943/2034.
  Accepted; documented here rather than redesigned.
- `MainWindow._lastPointer` is written on every pointer event and never
  read (dead field). `IsFromButton` only inspects one parent level —
  correct for today's XAML (FontIcon directly inside Button) but fragile.
  Fix both cheaply (drop the field; walk ancestors by name).
- Persisted window position is restored without checking it is still on a
  connected monitor (unplug a display → widget restores off-screen).
  Fix: validate against `DisplayArea` work areas, fall back to the default
  corner. Small guard in `PositionAndSizeWindow`.
- `StartupRegistration` in the packaged app logs "skipped" on *every*
  launch (flag file is never written on the packaged path, by design).
  Cosmetic; leave the behavior, it is honest logging of a deliberate skip.
  (A proper packaged auto-start would be a `windows.startupTask`
  extension — out of scope for this audit; noted as future work.)
- `plan.md` §3 still lists `Widgets/bs-calendar.json` (deleted in prior
  remediation; `CardBuilder` builds JSON in code). One-line doc fix.
- `BSCalendar.WidgetProvider.Tests.csproj`'s
  `WindowsAppSdkSelfContained=true` looks like a typo for the
  `WindowsAppSDKSelfHost` family but is in fact the real WASDK Base-targets
  property and is load-bearing (removing it fails the build: "requires a
  package reference to Microsoft.WindowsAppSDK.Runtime… or set
  <WindowsAppSdkSelfContained>"). Kept, with a clarifying comment. (An
  initial remediation attempt removed it; the phase gate caught the error
  and it was restored.)
- Historical docs (`docs/AUDIT.md`, `docs/AUDIT-REMEDIATION-PLAN.md`)
  mention `legacy/` as past fact. Intentionally **not** rewritten —
  they are the record of the prior pass; this file supersedes them.

### Verified compliant (no change)

- Core: zero NuGet, zero UI refs, offline; offset caching; `BsDate.Create`
  enforces real month lengths; `default(BsDate)` guarded; tithi sampled at
  NPT noon with an honest comment; holiday loader validates and never
  poisons `Default` (modulo the P2 race above, which the `Lazy` fix closes).
- P/Invoke confined to `DesktopWidget/Interop/` (grep-verified; the only
  other `DllImport` mentions are doc comments/rules).
- UI → Core only; no conversion tables or offsets in UI/provider code
  (the duplicated आज/अर्को presentation strings between `CardBuilder` and
  `MainWindow` are presentation, not conversion — accepted from prior audit).
- Hamro Patro port stays pure/offline/silent-failure-as-issues; no network
  types anywhere in the new solution (grep: only the Adaptive Cards
  `$schema` URL string).
- CI (`.github/workflows/build.yml`) gates Core tests, provider tests and
  both UI builds on `windows-latest`; warnings-as-errors via
  `Directory.Build.props`; `global.json` pins SDK 10.0.400 +
  `latestFeature` and the machine resolves exactly that SDK.
- `git` hygiene: clean tree at `daa3fe5` == `origin/main`; `.gitignore`
  covers `bin/obj/*.msix`; owner identity configured (`Jatayu Desk`),
  no co-author trailers in history. New commits in this pass follow the
  same rule.

---

## 4. Remediation plan (this pass, phase-gated)

| # | Milestone | Gate before next |
|---|---|---|
| 1 | This audit (`docs/AUDIT-2.md`) | — |
| 2 | §2.1/§2.2 packaging config: conditional packaged publish props (DesktopWidget), `EnableComHosting` + `ComDefaultInterface` (WidgetProvider), manifest framework dependency + `ProcessorArchitecture="x64"` + `MaxVersionTested` + comhost path | Core tests + provider tests green; both builds clean |
| 3 | Manual repack via new `scripts/Package-Msix.ps1` (publish → stage → `makepri` → `makeappx pack` → `signtool sign` → `Add-AppxPackage`); verify packaged launch stays alive with no new crash event; provider comhost activation probe | Process alive ≥10 s, no Application Error 1000 for the new run |
| 4 | §2.4 `legacy/` removal + README/plan updates (incl. manual packaging route) | solution builds headless (post-§2.3), tests green |
| 5 | §2.3 slnx wapproj removal; P2/P3 code fixes (tray icon asset, `Lazy<HolidayData>`, validator guards + tests, Devanagari-string test, `UnhandledException` logging, dead-field/ancestor fixes, off-screen position guard, test-name/comment cleanup, inert test-csproj property) | full gates green (below) |
| 6 | Final gates, commits per milestone (no AI trailers), push `HEAD:main` | remote `main` at final commit |

**Final gates:** `dotnet test BSCalendar.Core.Tests` green ·
`dotnet test BSCalendar.WidgetProvider.Tests -p:Platform=x64` green ·
`dotnet build` DesktopWidget + WidgetProvider x64 clean (warnings are
errors) · packaged MSIX launches and stays alive.

---

## 5. Residual risks / honest unknowns

- **Provider activation is proven by COM probe, not yet by the Widgets
  board UI.** The comhost activates, casts to `IWidgetProvider`, and takes
  calls out-of-package (see §2.2 probe results); the packaged app launch is
  verified live. The board itself (Win+W → pin "Bikram Sambat Calendar")
  is a human-interaction surface that was not automated. If the board
  still refuses the provider, the escalation is a CsWinRT component
  (`CsWinRTComponent=true` + activatable class registration).
- **Clean-machine runtime resolution is layout-proven, not machine-proven.**
  The staged `shared\` + `host\fxr\` layout activated the provider with
  `DOTNET_ROOT` pointed at the staged root; a truly runtime-less machine
  (no registry install, no env) was not available to test end-to-end.
- **Framework prerequisite is now explicit.** Machines without the
  Windows App Runtime 1.8 framework package will fail MSIX install with a
  named missing dependency instead of crashing at launch. Shipping the
  framework package alongside (WASDK `tools\MSIX\win10-x64\*.msix` exists
  in the NuGet cache) is a distribution decision for the owner, documented
  in the README packaging section.
- **wapproj remains VS-only** by design; `scripts/Package-Msix.ps1` is the
  supported headless route on this machine class (no DesktopBridge
  targets, VS setup dies on OS build 26300).
- Tithi remains a mean-motion approximation (±1 near boundaries) and lunar
  holidays are seeded per BS year (2083 gazetted) — unchanged from prior
  audit, documented in README/plan, not findings of this pass.

---

## 6. Outcome (remediation applied in this pass)

All §4 milestones landed with green gates; final verification on the
finished tree:

- `dotnet test BSCalendar.Core.Tests` — **79/79 passed** (76 prior + 3 new:
  Devanagari-string overload, fixture-diff happy path, validator nulls).
- `dotnet test BSCalendar.WidgetProvider.Tests -p:Platform=x64` — **3/3**.
- `dotnet build` DesktopWidget x64, WidgetProvider x64, and
  `dotnet build BSCalendar.slnx` — **clean, 0 warnings** (warnings are errors).
- **Packaged MSIX** rebuilt via `scripts/Package-Msix.ps1 -Install`
  (80,750,491 bytes signed): installed package binds the
  `Microsoft.WindowsAppRuntime.1.8_8000.994.2142.0_x64` framework, launches,
  stays alive and responding with its window open, AppX container
  retained, and **zero** Application Error / .NET Runtime events for the
  launch. (Pre-fix package crashed same-second every launch.)
- **Provider activation probe** against the staged comhost: create → cast
  to `IWidgetProvider` → `Deactivate` call all succeed (see §2.2).

**Addendum — Widgets board pinning (follow-up fix):** the probe-proven
in-proc comhost proved insufficient in the real board: the provider was
invisible in the picker, and after migrating the manifest to the current
`uap3` AppExtension model it listed but pinning failed ("Error adding
your widget") with no managed code ever running in the host. Root causes
found by elimination: the legacy `windows.widgets` extension category
(ignored by current hosts), the `com/windows10/2021` namespace with a
braced `ProgId`/`Class Id` (broker requires base `com/windows10`
namespace, bare GUIDs, no `ProgId` attribute — verified against
Microsoft's samples), and in-proc activation itself. Final architecture:
out-of-process `com:ExeServer` (`BSCalendar.WidgetProvider.exe
-RegisterProcessAsComServer`, `WinRT.ComWrappersSupport` +
`MarshalInspectable<IWidgetProvider>.FromManaged` factory — the
documented C# pattern). Broker launch, `CreateInstance`, pinning, and card
rendering in the board were all verified live by UI automation
(screenshot: pinned card showing today's BS date/tithi/next holiday).
- `legacy/` deleted; README/plan reconciled; historical audit docs left
  as the record of their pass.
