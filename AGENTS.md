# AGENTS.md — BSCalendar

Rules enforced for this repository (see plan.md §4). CI should fail the build
if these are violated.

## Architecture boundary
- `BSCalendar.Core` MUST remain UI-framework-agnostic and 100% unit-testable
  without a UI test host. It has no dependency on WinUI/WPF/Windows App SDK.
- Dependency direction is one-way: `DesktopWidget` and `WidgetProvider` depend
  on `Core`. `Core` depends on nothing UI-related.
- The Widgets provider MUST call into `Core` for AD↔BS conversion, tithi and
  holiday data. Never duplicate conversion logic in UI/provider code.
- No hardcoded AD-BS offset tables in UI code — all calendar data lives in
  `Core` (`BsConverter.BsMonthLengths`, `HolidayData.json`).

## Testing
- Every public method in `BsConverter` and `TithiCalculator` needs a matching
  xunit test before being called from a UI project.
- `Core` test project: xunit, run `dotnet test` against `BSCalendar.Core.Tests`.
- A fixed regression list of known AD/BS date pairs (anchored on the verified
  `nepkit` dataset, BS 2000-01-01 = AD 1943-04-14) runs on every build.

## Interop
- P/Invoke usage is confined to `BSCalendar.DesktopWidget/Interop/`. Do NOT
  scatter `DllImport` declarations through UI code-behind.

## Phases & gates
- Each phase ends with a build + test gate. Do not proceed to the next phase on
  a red build.
- Commit after each phase, not each file.

## Git & commits
- Remote: `https://github.com/aneez11/bs-desk-calendar.git` (branch `main`).
- Commits MUST NOT include a `Co-authored-by: Copilot ...` trailer or any
  AI-agent co-author attribution. Commit only under the repository owner's
  git identity.
- Commit after each phase/milestone, not each file. Never commit
  `bin/`/`obj/` (see `.gitignore`).

## Environment note
- `Core` + its tests build and run with the .NET SDK only (plain `net10.0`).
- The WinUI 3 `DesktopWidget`, `WidgetProvider` and the MSIX `Package` require
  the **Windows App SDK** + **Windows SDK** + **Visual Studio** workloads to
  build/pack (not available in the headless sandbox). Build those on a Windows
  11 dev machine with the Windows App SDK installed.
