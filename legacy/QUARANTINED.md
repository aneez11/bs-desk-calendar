# Legacy WPF tray app — QUARANTINED

This is the superseded legacy WPF application (root `TaskbarNepaliCalendar`
project, `Services/`, `Models/`, `Utils/`, `UI/`). It has been moved out of
the repository root into `legacy/` as part of audit remediation
(`docs/AUDIT.md` §2.3, §8):

- As long as it lived at the root, its SDK-style project globbed
  `**/*.xaml` recursively and swallowed the WinUI 3 XAML in
  `BSCalendar.DesktopWidget/`, breaking its build (`MC3074`). At least one
  of the two apps in the tree was always broken.
- It was never actually a tray app (no `NotifyIcon` anywhere), fetched its
  data from a remote API with an unbounded retry loop and a hardcoded
  BS 2082 year, and has no tests. See `docs/AUDIT.md` §8 for the full list.

**Do not build or ship this code.** It is kept only as history/reference.
The supported product is the `BSCalendar.*` solution at the repository
root (`BSCalendar.Core`, `BSCalendar.DesktopWidget`,
`BSCalendar.WidgetProvider`, `BSCalendar.Package`). It is deliberately
excluded from `BSCalendar.slnx` and CI. Delete this folder once the
MSIX package is shipping.
