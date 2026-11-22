# Status

_Last updated: 2026-11-21 by orchestrator_

## Where things stand
- **v1 done and approved by Otto** (2026-10-18). Installed copy = 7a32a05 (`%LOCALAPPDATA%\Programs\OttoStart`).
  Layout: 8 columns at 106 DIP (884 wide), opens on the left, 75 % height, Show all after 32 pins.
- Old status notes (v1 steps, hands-on rounds 1–3) are in `docs/HISTORY.md`.

## Rules in force
- Hands-on rounds use **batch mode**: Otto tests, the orchestrator logs issues here and in DECISIONS, then one fix
  round (implementer → reviewer → commit → `install\install.ps1 -NoExplorer`). Blockers fixed at once.
- Agents never touch the installed copy or Otto's real `state.json` (see CLAUDE.md install rules).

## Current work: round 3 — Start-button takeover, side strip, settings (started 2026-11-21)
See DECISIONS 2026-11-21. Order:
1. **Design (waiting on Otto):** Otto pastes `design/notes/2026-11-21-brief-round3.md` into Claude Design with the
   round-2 handoff and a screenshot; the handoff goes into `design/handoff/2026-11-21-.../`.
2. **Plan:** orchestrator rewrites PLAN.md steps from the handoff (strip, settings window + settings file, takeover hooks).
3. Build → review → Otto hands-on.

## Open items
- Awaiting the Claude Design handoff for round 3.
