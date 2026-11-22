# Plan

_Last updated: 2026-11-21 by orchestrator (round 3)_

## Goal
Round 3: the left menu strip beside All (Settings, Windows Start menu, Power), a settings window, configurable layout
with automatic Pinned row reduction, and the Start-button takeover (off by default).
v1 (steps 1–15) is done; its plan is in git history (PLAN.md before 2026-11-21).

**UI spec:** `design/handoff/2026-11-21-start-menu-round3/README.md` (+ screenshots, prototype), as modified by
`design/notes/2026-11-21-round3-overrides.md` (overrides win). Round 2 handoff + overrides still apply to everything
round 3 doesn't change.

## Steps
Each step: implementer → tests pass → commit. One independent review after R3, then fixes, then install.

**R1 — Settings + geometry + settings window**
- Core: `Settings` model + `SettingsStore` (load tolerant of missing/corrupt, clamp ranges, atomic save), defaults per
  schema; unit tests.
- Panel geometry from settings: width = columns × 106 + 36 (capped), height = % of work area (capped), left/centred
  (README §1, override 3). Pinned grid column count and NavSection column counts from settings. Newly installed:
  1 row of floor(columns/2) equal cells, newest n shown (README §4).
- Settings window (README §7): single instance, dark caption, controls (toggle, stepper, slider, combo), apply + save
  at once, Restore defaults, Esc/Close, high contrast. Start-at-sign-in toggle wired to the Run value (override 2).
  The "Replace the Windows Start button" toggle is saved; R3 wires its effect.
- Tray menu: "Settings…" above "Exit".
- Remove Ink45/Ink42 if still present (all text ≥ Ink50).

**R2 — Menu strip + row reduction + search view**
- Header: search full width; power button moves into the strip. Strip beside All (README §5): 48 wide, line, buttons
  Settings / Windows Start menu / Power, sticky to the viewport bottom, min block height 154, power menu to the right
  bottom-aligned. Search view keeps the strip.
- Automatic Pinned row reduction (README §6). Hidden-pin fix (override 6).
- Keyboard: tab order ending in the strip, Shift+Tab from search → Power, Up/Down in the strip; automation names,
  ExpandCollapse on Power, high contrast (README §10).
- "Windows Start menu" button: close the menu, inject tagged Ctrl+Esc (README §8).

**R3 — Start-button takeover**
- LL keyboard + mouse hooks on a dedicated thread (override 5), installed only while the setting is on, (un)installed
  when it changes. Lone Win (dummy VK 0xE8), Ctrl+Esc, left-click on the Start button rect (UIA `StartButton` on
  `Shell_TrayWnd`/`Shell_SecondaryTrayWnd`, refreshed on taskbar change/DPI/`TaskbarCreated`); right-click passes;
  ignore our own tagged injected input. Toggle semantics + race guard (override 4). Log hook install/remove.
- Pure decision logic (lone-Win state machine, hit-test) in testable classes with unit tests. Never leave a hook
  installed by tests on the real desktop.

**R4 — Review, fixes, install**
- Independent reviewer over R1–R3 against the handoff acceptance criteria. Fix findings. Full build + tests.
  `install\install.ps1 -NoExplorer` (keeps state.json; takeover off by default).

## Risks
- LL hooks: Windows removes a hook whose callback exceeds LowLevelHooksTimeout; keep callbacks tiny, own thread.
- A stuck Win key or swallowed click would make the desktop unusable: the lone-Win logic must never swallow Win
  key-up, and must always pass through anything it doesn't handle.
- Row reduction must use real measured heights (fonts/DPI), and not run during a drag.
