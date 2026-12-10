# Audit Remediation Plan — fix `docs/AUDIT.md` end-to-end

**Goal (session):** Every P0/P1/P2 finding in `docs/AUDIT.md` (§11) closed and
verified: green Core tests, compiling DesktopWidget + WidgetProvider, correct
holiday data, silent Hamro Patro validator/extractor ported from the
`nepali-bs-calendar` npm package, taskbar + desktop widgets and a WinUI 3
detail calendar, buildable MSIX assets, and the milestone pushed to
`aneez11/bs-desk-calendar` (no AI co-author trailers, per `AGENTS.md`).

**Surfaces (WinUI 3 design principles — Mica backdrop, ThemeResources,
rounded corners, spacing scale, SymbolIcons, AutomationProperties):**
1. **Taskbar widget** — frameless always-on-top floating window (BS date big,
   AD + tithi + today/next holiday), tray icon with tooltip + context menu,
   close affordance, persisted position, DPI-correct drag.
2. **Desktop widget** — same floating widget is the desktop surface; the
   Windows 11 Widgets-board Adaptive Card provider is fixed to SDK 1.8.
3. **Detail calendar app** — full month grid (port of npm `grid.ts`:
   42 cells, Sunday-first, other-month dimmed, today accented), month/year
   navigation, selected-day detail (BS/AD/weekday/tithi/holidays), Devanagari
   numeral toggle, light/dark follows system.

## Phases (each ends at a green gate before the next starts)

| # | Work | Audit refs | Gate |
|---|------|-----------|------|
| 1 | **Core hardening** — `BsDate.Create/TryParse/IsDefault`, Devanagari `long`, `default` guards; `BsConverter` cached offsets + `MaxAdDate`, BS 2062 Hamro composition `[31,31,31,32,…]`; tithi sampled at NPT noon (honest comment) | §4.1–4.7, §11-P1.7 | `dotnet test` green |
| 2 | **Silent Hamro Patro port** (`BSCalendar.Core/HamroPatro/`) — pure regex parser for RSC payloads (month `daysInMonth` + day records + `patroEvent` + panchanga tithi), `BsDataValidator` (core-table checks + fixture diff incl. BS 2087 override/shift, mirroring npm `verify-data.ts`), `HamroHolidayExtractor` → `Holiday` list. No network in Core; never throws on bad input (returns issues) | user req; §3, §5 | new xunit tests green |
| 3 | **Holiday data fix** — corrected BS 2083 gazetted dates (Buddha Jayanti 01-18, Gai Jatra 05-13, Ghatasthapana 06-25, Dashami 07-04, Laxmi Puja 07-22, Bhai Tika 07-25), `annual` recurrence for fixed holidays (New Year, Republic Day, Maghe Sankranti), load-time validation (valid BS date, dupes = clear error) | §3, §11-P0.3 | tests assert every 2083 AD date |
| 4 | **DesktopWidget fix + 3 surfaces** — `Windows.Foundation.Point`, close/open-calendar buttons + right-click menu, tray (Win32 `Shell_NotifyIcon` in `Interop/`), DPI drag, settings persistence, logging (no bare catch), rounded corners after `Activate`, async startup registration | §2.1, §6, §11-P1.5 | `dotnet build` green |
| 5 | **WidgetProvider fix** — SDK 1.8 `IWidgetProvider` signatures, `ConcurrentDictionary`, rehydrate-on-miss, try/catch + provider log, drop `UseWinUI`, refresh action, delete dead template JSON | §2.2, §7, §11-P1.6 | `dotnet build` green |
| 6 | **Package + hygiene** — generate logo PNGs, fix wapproj GUID refs, add package to `BSCalendar.slnx`; quarantine legacy WPF app to `legacy/`; `.gitignore`, `global.json`, `Directory.Build.props` (warnings-as-errors), CI workflow, README/plan rewrite | §2.3–2.4, §10, §11-P0.2/P0.4/P2 | package builds on VS machine; CI yaml valid |
| 7 | **Verify + push** — full `dotnet test`, build all projects, `git push` milestone to `main` with **no** `Co-authored-by: Copilot/AI` trailer | §11, user req | remote `main` at milestone commit |

## Architecture invariants (unchanged, now enforced)

- `BSCalendar.Core` stays UI-agnostic, zero NuGet deps, offline; Hamro parsing
  is pure string→data (fetching, if ever needed, lives outside Core).
- UI/provider projects only call `Core`; no conversion logic duplicated.
- P/Invoke confined to `BSCalendar.DesktopWidget/Interop/`.
- Every new public `Core` API ships with xunit tests (AGENTS.md rule).

## Known limits (documented, not hidden)

- Tithi remains mean-motion approximate (±1 near boundaries); exact panchanga
  comes from the Hamro extractor when payloads are available offline-seeded.
- Lunar holidays are seeded per-year (2083 gazetted); extend yearly via the
  extractor — fixed-date holidays recur annually.
- BS 2088–2090 follow the adopted (corrected) table, 1 day earlier than
  Hamro's currently served projection (npm package decision, kept).
- Supported range ends BS 2090-12-30 = AD 2034-04-13.
