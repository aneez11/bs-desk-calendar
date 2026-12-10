# Full Project Audit — BSCalendar / TaskbarNepaliCalendar

**Date:** 2026-12-11
**Scope:** Entire tree — `BSCalendar.Core`, `BSCalendar.Core.Tests`, `BSCalendar.DesktopWidget` (WinUI 3), `BSCalendar.WidgetProvider`, `BSCalendar.Package` (MSIX), plus the legacy WPF tray app at the root (`TaskbarNepaliCalendar.csproj`, `Services/`, `Models/`, `Utils/`, `UI/`). ~1,234 lines of new-solution source; no lines were changed — this is an audit only.

**Method:** Every source file read in full; `dotnet test` and `dotnet build` executed for all four projects; a probe program run against `BSCalendar.Core` to test edge cases; holiday dates cross-checked against published 2026/2083 sources (timeanddate, Nepal Panchanga Nirnayak Samiti via multiple calendars).

---

## 1. Executive summary

This repository contains **two competing applications in one folder tree**, and the situation is worse than "half migrated":

| Project | Builds? | Tests? |
|---|---|---|
| `BSCalendar.Core` (net10.0) | ✅ | ✅ 28/28 passed, 360 ms |
| `BSCalendar.Core.Tests` (xunit) | ✅ | ✅ |
| `BSCalendar.DesktopWidget` (WinUI 3) | ❌ **CS0246 + WMC9999** | n/a |
| `BSCalendar.WidgetProvider` | ❌ **CS0535 + CS0246** | n/a |
| `TaskbarNepaliCalendar` (legacy WPF, root) | ❌ **MC3074/MC3072** (globs WinUI XAML) | none exist |
| `BSCalendar.Package` (wapproj) | ❌ not in solution; logo PNGs missing | n/a |

**Verdict:** The calendar conversion engine (`Core`) is genuinely solid — correct table, full-range round-trip verified. Everything that consumes it is broken at compile time, the package can't be produced, the legacy app can't build, and the holiday dataset displays materially wrong dates for Nepal's biggest festivals right now. Against `plan.md`'s own phase gates and `AGENTS.md` rules, **Phase 2/3 acceptance criteria are not met and the build gate is red**. No `.git`, no `.gitignore`, no CI, no `global.json`/`Directory.Build.props`/`.editorconfig` exist, so none of the stated gates are actually enforced.

---

## 2. P0 — Build blockers (verified by execution)

### 2.1 DesktopWidget doesn't compile

`dotnet build BSCalendar.DesktopWidget` → `error CS0246: 'Point' could not be found` at `MainWindow.xaml.cs:23` (`private Point _lastPointer;`), cascading into `WMC9999 Object reference not set` from the XAML compiler. The file imports `Windows.Graphics` (which has `PointInt32`, not `Point`); `Pointer.Position` is `Windows.Foundation.Point`, which is never imported. One-line fix (`using Windows.Foundation;`), but as committed the app cannot launch.

### 2.2 WidgetProvider doesn't compile — written against the wrong API surface

`dotnet build BSCalendar.WidgetProvider` → `CS0535: 'BSWidgetProvider' does not implement 'IWidgetProvider.CreateWidget(WidgetContext)'` and `CS0246: 'Widget' could not be found` (`BSWidgetProvider.cs:21,27,29`). The implementation uses `CreateWidget(WidgetContext, string state)` and `WidgetManager.GetWidget(...).SetContent(...)` — an older/preview Widgets SDK shape. SDK 1.8's `IWidgetProvider.CreateWidget` takes only `WidgetContext`. This needs rework against the current `Microsoft.Windows.Widgets` API, not a tweak.

### 2.3 Legacy WPF project is destroyed by co-location

`dotnet build TaskbarNepaliCalendar.csproj` → `MC3074: 'XamlControlsResources' does not exist` (from `BSCalendar.DesktopWidget\App.xaml:10`). The root SDK-style project globs `**/*.xaml` recursively and swallows the WinUI XAML in subfolders. The legacy app built fine historically (stale `obj/Debug/net6.0-windows` artifacts remain) — it stopped building the day `BSCalendar.*` folders were added beside it. Fix: move legacy out, or add `<DefaultItemExcludes>` / explicit `Compile`/`Page` excludes in the root csproj. As long as both live in one tree, at least one is broken.

### 2.4 Package project can't produce an MSIX

- `BSCalendar.Package.wapproj` is **not referenced in `BSCalendar.slnx`** — building the solution never builds the package.
- `Package.appxmanifest` references `Images\StoreLogo.png`, `Square150x150Logo.png`, `Square44x44Logo.png`, `Wide310x150Logo.png` — `BSCalendar.Package\Images\` contains only a `README.md`. WAP build fails on missing assets.
- The wapproj hardcodes `ProjectReferenceGuid` values (`{...0002}`, `{...0003}`) for SDK-style projects that define no GUIDs — fragile/invented references.

---

## 3. P0 — Holiday data is wrong (user-visible misinformation)

`BSCalendar.Core\HolidayData.json` contains 10 entries, **all pinned to BS 2083**, and the lunar-festival dates are placeholders, not gazetted dates (four of ten fall on day "15"). Cross-checked against 2026 sources:

| Holiday | Dataset (BS → AD) | Actual 2026 | Verdict |
|---|---|---|---|
| Nepali New Year | 2083-01-01 → Apr 14 | Apr 14 ✅ | Correct |
| Republic Day | 2083-02-15 → May 29 | May 29 ✅ | Correct |
| Buddha Jayanti | 2083-04-15 → Jul 31 | **May 1 (2083-01-18)** | ❌ off by ~3 months |
| Gai Jatra | 2083-06-15 → Oct 1 | **Aug 29** | ❌ |
| Ghatasthapana | 2083-08-01 → Nov 17 | **Oct 11 (2083-06-25)** | ❌ |
| Vijaya Dashami | 2083-08-10 → Nov 26 | **Oct 21 (2083-07-04)** | ❌ |
| Laxmi Puja | 2083-09-14 → Dec 29 | **Nov 8 (2083-07-22)** | ❌ |
| Bhai Tika | 2083-09-15 → Dec 30 | **Nov 11 (2083-07-25)** | ❌ |

Right now (11 Dec 2026) the widget would announce *"next: Laxmi Puja — Dec 29"*, nearly two months after it actually happened. Deeper design flaw: Dashain/Tihar/Holi/Buddha Jayanti are **lunar** observances whose BS dates shift yearly; a fixed `bs: "2083-09-14"` string can never represent them correctly beyond one year (and here not even 2083). Correct approach: compute from tithi (which the codebase already approximates) or ingest the Ministry of Home Affairs gazetted table per BS year. Also: dataset ends at 2083-12-15, so `GetUpcoming` returns `null` from mid-Apr 2027 onward and the holiday line goes permanently blank; fixed-date holidays (New Year, Republic Day, Maghe Sankranti) have no recurrence concept.

---

## 4. Core library audit (`BSCalendar.Core`) — the strong part, with sharp edges

**What's good (verified):** Conversion table BS 2000–2090 anchored at 2000-01-01 = 1943-04-14 AD; every year's total is 365/366 days (probe-checked all 91 years); `RoundTrip_AllDatesInRange` sweeps the full 33,238-day span losslessly; `MaxAd = 2034-04-13` exactly matches the test's upper bound; Core has zero UI dependencies (AGENTS boundary holds); zero NuGet dependencies; holiday loading is embedded-resource only, no network.

**Findings:**

1. **`BsDate` allows impossible dates.** Constructor validates only `day 1–32` (`BsDate.cs:19-20`), so `new BsDate(2083,2,32)` succeeds (probe-verified) and only fails later in `BsConverter.ToAd` with `ArgumentException`. Any code constructing/comparing/sorting `BsDate` directly can hold nonsense values (e.g. an invalid-date holiday sorts wrongly and only explodes when converted). `IsValidBsDate` exists but nothing enforces it at the type level.
2. **`default(BsDate)` is a landmine.** `MonthNameNepali` on a default struct throws `IndexOutOfRangeException` (probe-verified: Month=0 indexes `NepaliMonths[-1]`). No guard.
3. **`BsDate.Parse` is brittle.** `Parse(null)` → `NullReferenceException`; uses raw `int.Parse` (format/overflow exceptions leak undocumented); no `TryParse`/`IParsable<BsdDate>`; relies on callers never passing surprise input — `HolidayData.Load` feeds it straight from JSON.
4. **`ToDevanagari(int.MinValue)` throws `OverflowException`** (`Math.Abs` edge, `BsDate.cs:48`, probe-verified). Unlikely via widget paths, trivial to fix with `long`.
5. **`HolidayData.Load` has no validation and a poisoning failure mode.** Missing JSON keys throw `KeyNotFoundException`; duplicate dates throw in `ToDictionary` (`HolidayData.cs:34`) during `Lazy` initialization, permanently poisoning `HolidayData.Default` with `TypeInitializationException`. No schema check that dates exist in the BS table (finding §3 slipped through precisely because nothing validates semantics).
6. **Tithi calculation is knowingly approximate, and the comment lies.** `TithiCalculator.cs:54-55`: comment says "local noon" but code constructs **UTC noon** (`DateTimeKind.Utc`, 12:00). For Nepal (UTC+5:45) local noon is 06:15 UTC; sampling at 17:45 NPT systematically mislabels days when tithi rolls over in the afternoon. Mean-motion drift (acknowledged in the doc comment) compounds this near boundaries. Also `GetTithiIndex` silently discards time-of-day/timezone — undocumented.
7. **Performance is fine for a widget, sloppy in general.** `ToBs` calls `MaxBsDate_Ad()` (a full 91-year summation) up to three times per call (`BsConverter.cs:164-166`); `DaysInYear` re-sums 12 months on every step. At 60-second cadence irrelevant; as a library API it should cache prefix sums / a `static readonly MaxAdDate`. 28 warnings suppressed: `GenerateDocumentationFile=true` + explicit `TreatWarningsAsErrors=false` (`BSCalendar.Core.csproj:10`) yields 28× CS1591 warnings on every build — noise that hides real warnings forever.

---

## 5. Tests vs `AGENTS.md`/plan compliance

`AGENTS.md` requires a test for **every public method** in `BsConverter`/`TithiCalculator` before UI use; `plan.md` Phase 1 requires ~10 known pairs + >90% coverage ambition. Reality: 28 tests, all green, but coverage gaps:

- No direct test: `DaysInYear`, `DaysInMonth` invalid-year/month throws, `ToAd` out-of-range (either end), `ToBs` above max, `IsValidBsDate` month edges, `GetUpcoming` past-end → `null`, `Parse` failure modes, `ToDevanagari` negative, tithi pre-2024 dates, Nepali tithi names (only English `"Purnima"` asserted).
- Distinct anchored AD↔BS pairs: ~8 (anchor + 5 New Years + 2 nepkit points) vs plan's "at least 10"/"~20 regression list". The full-range round-trip sweep compensates for self-consistency but **cannot detect a systematically wrong table** — it only proves the code agrees with itself.
- `HolidayDataTests` lives inside `BsDateTests.cs`; test named `Today_Converts_ToBsYear2083` uses a fixed 2026-08-22 date (name lies); `YearWith29DayMonth_Handled` comment contradicts its own body.
- **No UI/provider/package tests at all** (acceptable per plan for v1 UI, but `CardBuilder` is pure logic sitting untested — and untestable-in-CI until §2.2 is fixed anyway).

---

## 6. DesktopWidget audit (WinUI 3)

Beyond not compiling (§2.1):

- **No way to close or control the window.** Borderless, title-bar-less, non-resizable, always-on-top, no context menu, no tray icon, no keyboard shortcut. The only exit is killing the process in Task Manager. For an always-on-top utility this is a release-blocking UX defect.
- **Drag logic is wrong on scaled displays.** `MainWindow.xaml.cs:111-121` mixes `Pointer.Position` (DIPs, element-relative) with `AppWindow.Position` (physical pixels). At 125%/150% scaling the window lags the cursor by the scale factor. Position is also never persisted (plan Phase 5, but combined with "no close button" users can't even reset it).
- **Silent failure everywhere.** `Refresh()` has a bare `catch` (`:98-101`) that sets one label and leaves AD/tithi/holiday text stale. There is no logging anywhere in the new solution. `StartupRegistration.RegisterOnFirstRun()` runs synchronously on the UI thread at launch and does late-bound COM (`WScript.Shell`) activation + file I/O inside a swallowed catch — jank at best, invisible failure at worst; shortcut target under MSIX (`WindowsApps` path, virtualized `%LOCALAPPDATA%`) will likely fail silently when packaged, and there is no unregister path.
- **`ApplyRoundedCorners` likely no-ops.** Called from the constructor (`:63`, before `Activate()`/HWND display) via `WindowStyleHelper`, and the `HRESULT` is discarded (`WindowStyleHelper.cs:33`). If the HWND is zero or DWM rejects at that stage, corners silently never apply.
- **Timer lifecycle:** `DispatcherQueueTimer` started in ctor, never stopped (no `Closed` handler) — harmless at process exit, sloppy regardless. 60 s tick means the date can be stale up to a minute past midnight (plan wanted midnight recompute; acceptable but note sleep/resume relies on the same tick).
- **Accessibility/DPI:** fixed 260×160 *physical* pixels (shrinks relatively on high-DPI), fixed font sizes, `Opacity=0.7` AD text, mouse-only drag interaction, no `AutomationProperties` names. Multi-monitor ignored (DisplayArea.Primary only) — declared non-goal, noted for completeness.
- **Compliant where it counts:** P/Invoke confined to `Interop/` ✅; all conversion via `Core` ✅; no offset tables in UI ✅.

## 7. WidgetProvider audit

Beyond not compiling (§2.2):

- **Thread-unsafe state:** plain `Dictionary<string,Widget>` (`BSWidgetProvider.cs:27`) mutated from COM callbacks that may arrive off the UI thread.
- **Refresh silently no-ops after process restart:** `OnActionInvoked`/`OnWidgetContextChanged` call `UpdateWidget`, which no-ops if the ID isn't in `_widgets` — and after a Widgets-host restart the dictionary is empty until `Activate` happens to fire. User taps refresh, nothing happens, no error.
- **No error handling at all:** `BsConverter.ToBs` throws for AD > 2034-04-13; `SetContent` throws for concurrently deleted widgets. In a COM server both are crash-the-provider risks.
- **Dead/duplicated artifacts:** `Widgets/bs-calendar.json` is never loaded (`CardBuilder` builds JSON in code); "आज/अर्को/तिथि" formatting strings are copy-pasted between `CardBuilder.cs:30-36` and `MainWindow.xaml.cs:91-96` instead of living in `Core` (conversion logic is correctly centralized; presentation logic is duplicated).
- **`UseWinUI=true`** on a COM library with zero XAML pulls the full WinUI stack into the Widgets host process for no benefit.
- Manifest↔code wiring that *is* right: class GUID `{6E3B4A12-…-0000000000A1}` matches between `[Guid]` and `Package.appxmanifest` ✅; `runFullTrust` declared ✅.

## 8. Legacy WPF tray app audit (root project)

This app should be deleted or quarantined (§2.3) — it is not a fallback, it is a liability:

- **It was never a tray app.** No `NotifyIcon` exists anywhere in code (grep-verified); `App.xaml.cs:24-29` just opens `CalendarWindow`. `README.md`'s headline feature does not exist.
- **Guaranteed-empty date display:** `CalendarWindow.xaml.cs:43-47` constructs a *second* `NepaliCalendarService` (the one from `App` is discarded), calls fire-and-forget `Start()`, then synchronously reads `GetCurrentTooltip()` before the async fetch completes → always "Calendar data unavailable"; nothing ever refreshes it.
- **`async void Start()` + bare catch + unbounded recursive retry** (`NepaliCalendarService.cs:20,45-50`): 10-minute `Task.Delay` then recurse forever; exceptions vanish; no cancellation.
- **Hardcoded stale year:** `nepaliYear = "2082"` (`:31`) — BS 2082 ended April 2026; today is 2083, so lookups miss and the app silently degrades to showing the AD date. (Unused `year` variable beside it.)
- **`new HttpClient()` per load** (`:35`) with no timeout/size limit on untrusted remote JSON — socket exhaustion + DoS surface, mitigated only by the recursive-retry catch-all.
- **Stringly-typed fragile models** (`CalendarModels.cs`: Year/Month/Day as `string`); `DateMatcher` `PadLeft` NREs on null API fields, `ToDictionary` throws on dupes; `WeekCalculator` uses culture-sensitive `DateTime.Parse` + O(n) `IndexOf` per call; `GetCalendarData()` exposes the mutable internal list and NREs before load. `MainWindow` is dead code (never instantiated). Zero tests. TFM drifted net6→net10 leaving stale artifacts.

## 9. Security summary

- **New solution:** offline/embedded data only ✅; no secrets anywhere in tree ✅; MSIX `runFullTrust` inherent to widget+COM design (document it, sign properly); startup-shortcut COM is user-scope only, low risk.
- **Legacy app:** the only network code in the repo — HTTPS but no timeout, no response-size cap, no validation of deserialized payload, infinite retry loop. If legacy is kept alive for any reason, this needs `IHttpClientFactory`-style single client + bounded retry + schema validation. Realistically: delete it (§2.3).

## 10. Repository hygiene & documentation drift

- **Not a git repository** (`.git` absent), no `.gitignore`, `bin/`/`obj/` littered throughout (including stale net6.0 legacy artifacts). `plan.md`'s "commit after each phase" never happened; initializing git today would commit build outputs.
- **No CI** (`.github` absent) despite `AGENTS.md` mandating build-fail gates; no `global.json` (net10.0 SDK unpinned — builds will surprise on other machines), no `Directory.Build.props`, no `.editorconfig`, no analyzer rules; `TreatWarningsAsErrors=false` explicitly disables the one cheap gate that was configured.
- **`README.md` describes the legacy app only** (WPF tray, simplepatro API, .NET 6) and contradicts both the current csproj (net10.0-windows) and the entire `BSCalendar.*` solution. `plan.md` §2 says .NET 8/C#12/.sln; reality is net10.0/.slnx. `AGENTS.md` mentions the MSIX `Package` project that the solution file excludes.
- Windows App SDK pinned `1.8.260804001` in both UI projects (consistent ✅) but with no `global.json`/lockstep policy.

---

## 11. Prioritized remediation

**P0 — make it build and stop lying**

1. Fix `MainWindow.xaml.cs:23` Point import; fix `BSWidgetProvider` against SDK 1.8 `IWidgetProvider` signatures (or pin the SDK the code was written for — pick one deliberately).
2. Resolve the root-project collision: move legacy app to `legacy/` with excluded globs, or delete it (recommended — superseded). Add `.gitignore`, init git.
3. Replace `HolidayData.json` generation with gazetted MoHA dates or tithi-derived computation; validate every entry against `BsConverter` in tests (fail CI on invalid/wrong-year data); add recurrence for fixed holidays.
4. Supply package logo PNGs; add `BSCalendar.Package` to the solution (or document build steps); fix wapproj GUID references.

**P1 — make it shippable**

5. DesktopWidget: close affordance (context menu/tray/…) + persisted position, DPI-correct drag (screen coordinates), log instead of bare catch, rounded corners after `Activate`, move startup registration off UI thread with packaged-app handling.
6. WidgetProvider: ConcurrentDictionary or lock, rehydrate-on-miss in `UpdateWidget`, try/catch around `SetContent`/conversion, delete dead `bs-calendar.json`, drop `UseWinUI`.
7. Core hardening: enforce month-length in `BsDate` ctor (or make construction private + factory), guard `default(BsDate)`, `TryParse`, `ToDevanagari(long)`, cached `MaxAdDate` + prefix sums, validate `HolidayData` on load, fix tithi noon comment/sample (NPT noon) or document UTC sampling honestly.
8. Tests: close the AGENTS-required gaps (§5), add `CardBuilder` unit tests once provider compiles, add a wrong-table guard (independent anchor set ≥20 pairs).

**P2 — hygiene**

9. `Directory.Build.props` (`TreatWarningsAsErrors`, LangVersion, analyzers), `global.json`, `.editorconfig`, GitHub Actions CI running `dotnet test` on Core (the only headless-buildable part) + building UI projects on `windows-latest`.
10. Rewrite `README.md` for the `BSCalendar` solution; reconcile `plan.md` stack versions; document MSIX sideload/cert steps and the 2034-04-13 support horizon in user-facing docs.

**Bottom line:** `BSCalendar.Core`'s conversion engine is production-quality and its tests pass — but right now nothing that uses it compiles, the package can't be built, the legacy app actively interferes with the build, and the holiday feature shows wrong dates for Dashain/Tihar. Fix §11-P0 before any feature work; the phase-gate discipline in `AGENTS.md` is the right idea, it just needs git + CI to exist.
