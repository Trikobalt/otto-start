# Status

_Last updated: 2026-10-12 by implementer_

## Current state
Step 1 (Scaffold) done, not committed. Solution builds with 0 warnings, the one smoke test passes,
and the empty WPF window ("Otto Start") opens and closes cleanly (exit code 0). Build/Run/Test
commands, layout, and conventions are now in `CLAUDE.md`.

## Plan progress
| Step | State | Notes |
|------|-------|-------|
| 1 | done (2026-10-12) | Scaffold; see notes below |
| 2–10 | not started | |

## Step 1 notes
- **Files:** `OttoStart.sln` (classic .sln, not .slnx — the .NET 10 default is .slnx, so it was
  created with `--format sln`), `global.json`, `src/OttoStart/` (WPF template, window title
  "Otto Start", unused template usings removed), `src/OttoStart.Core/` (empty; template `Class1.cs`
  removed), `tests/OttoStart.Core.Tests/` (xUnit 2.9.3; `ScaffoldTests.cs` checks that Core loads).
  App → Core and Tests → Core project references. Nullable and implicit usings on everywhere.
- **Core targets `net10.0-windows` (not `net10.0`), with no `UseWPF`/`UseWindowsForms`.** Why:
  the app is Windows-only, and steps 2–3 likely need Windows shell APIs on the logic side (IShellLink
  to resolve .lnk targets for identity, shell:AppsFolder/AUMIDs). Keeping that in Core lets the
  step 2 tests resolve real broken/duplicate .lnk fixtures in temp dirs. Core still stays UI-free:
  the conventions in CLAUDE.md forbid WPF/WinForms references there. The test project therefore also
  targets `net10.0-windows`.
- **SDK pin:** `global.json` = `10.0.300` + `rollForward: latestFeature`. Installed SDKs are 10.0.303
  and 10.0.401 (different feature bands, 3xx vs 4xx), so this resolves to **10.0.401** today; it
  allows any 10.0 SDK at or above the 3xx band and never rolls to 11. To pin one band strictly, use
  `latestPatch` with the chosen band.

## For the next role
- UI spec: `design/handoff/2026-09-20-start-menu-redesign/` (base) — round 2 pending, see
  `design/notes/2026-10-12-brief-for-claude-design.md`. Don't build the round-2 pieces yet.
- Step 2: put inventory code under `src/OttoStart.Core/<Folder>/` with matching namespaces and
  mirror the folders in the test project. `ScaffoldTests.cs` can be deleted once real tests exist.
- When launching the exe for verification, a second, short-lived `OttoStart.exe` process appeared
  that this user can't inspect (no path, access denied), and it went away by itself within seconds.
  Probably an AV/OS scan of a freshly built exe, not our code. Worth remembering when step 7 tests
  single-instance behaviour.

## Known issues
- Waiting on Claude Design round 2: Newly installed section, power button, context menu, rename,
  pinned drag interactions.
