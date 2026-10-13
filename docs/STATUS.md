# Status

_Last updated: 2026-10-12 by orchestrator_

## Current state
Step 1 (Scaffold) done and committed. Round-2 design received and adopted; PLAN.md rewritten for
full v1 (14 steps). The orchestrator runs the cycle autonomously (DECISIONS 2026-10-12).

## Plan progress
| Step | State | Notes |
|------|-------|-------|
| 1 | done (2026-10-12) | Scaffold |
| 2–14 | not started | |

## For the next role
- UI spec: `design/handoff/2026-10-12-start-menu-round2/design_handoff_otto_start_menu/README.md`
  plus `design/notes/2026-10-12-round2-overrides.md` (the overrides file wins). The 2026-09-20 handoff
  is superseded.
- Code layout: put code under `src/OttoStart.Core/<Folder>/` with matching namespaces, and mirror
  the folders in the test project. `ScaffoldTests.cs` can be deleted once real tests exist.
- Core targets `net10.0-windows` so it can use shell COM APIs (DECISIONS 2026-10-12). No WPF or
  WinForms in Core.
- SDK: `global.json` = 10.0.300 + latestFeature, which resolves to 10.0.401 today.
- A short-lived second `OttoStart.exe` was seen during step 1 launches (likely an antivirus scan).
  Remember it for the step 7 single-instance tests.

## Known issues
- None.
