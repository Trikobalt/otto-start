# Status

_Last updated: 2026-11-22 by implementer_

## Where things stand
- v1 done and approved (2026-10-18); installed copy = 7a32a05. Old notes: `docs/HISTORY.md`.
- **Round 3 in progress (overnight, 2026-11-21):** strip + settings window + layout settings + Start-button takeover.
  Plan: `docs/PLAN.md` (R1–R4). Spec: round-3 handoff + `design/notes/2026-11-21-round3-overrides.md`.

## Rules in force
- Batch mode for hands-on rounds (Otto tests, orchestrator logs, one fix round).
- Agents never touch the installed copy or Otto's real state.json/settings.json; tests never leave hooks installed.

## Progress
- R1 settings + geometry + window: done (e8bdcc2)
- R2 strip + row reduction + search view: done (06f0164)
- R3 takeover: done (b4342df). Live-checked: hooks install/remove, Start rects, lone Win fires the toggle. Not yet seen live: dummy key keeping Windows Start shut, panel activation after a hook open (AttachThreadInput fallback) — Otto to check
- R4 review fixes done f51029d; install pending (takeover live-checked 2026-11-22: lone Win, Win+E/D/X, Ctrl+Esc, Ctrl+Shift+Esc, Start click/right-click, strip button, takeover off)

## Next
- Otto: switch on "Replace the Windows Start button" in Settings and test (after R4 install).
