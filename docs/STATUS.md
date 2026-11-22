# Status

_Last updated: 2026-11-21 by orchestrator_

## Where things stand
- v1 done and approved (2026-10-18); installed copy = 7a32a05. Old notes: `docs/HISTORY.md`.
- **Round 3 in progress (overnight, 2026-11-21):** strip + settings window + layout settings + Start-button takeover.
  Plan: `docs/PLAN.md` (R1–R4). Spec: round-3 handoff + `design/notes/2026-11-21-round3-overrides.md`.

## Rules in force
- Batch mode for hands-on rounds (Otto tests, orchestrator logs, one fix round).
- Agents never touch the installed copy or Otto's real state.json/settings.json; tests never leave hooks installed.

## Progress
- R1 settings + geometry + window: done (commit pending; see git log)
- R2 strip + row reduction: not started
- R3 takeover: not started
- R4 review + fixes + install: not started

## Next
- Otto: switch on "Replace the Windows Start button" in Settings and test (after R4 install).
