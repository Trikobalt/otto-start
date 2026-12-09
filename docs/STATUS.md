# Status

_Last updated: 2026-12-08 by orchestrator_

## Where things stand
- **1.0.4 (2026-12-08): released on devlab (Otto: "release 1.0.4"), tag v1.0.4, pushed.** Start-button locator searches
  again while a taskbar's Start button is missing (after a Windows update the primary one wasn't in the UIA tree at start-up,
  so mouse clicks on Start went to Windows). Installed on the home PC 2026-12-08 (sign-in start kept; Start click works).
- **1.0.3 (2026-12-03): released on devlab (Otto: "Upload it"), tag v1.0.3, pushed; installed on the home PC 2026-12-03. Otto tested with full-screen RDC on his work PC 2026-12-03: PASS.** Otto, on 1.0.1 with Remote Desktop Connection in full screen, clicked
  the remote's Start button and got the host's Otto Start. Fix (Takeover/ScreenProbe.cs): a Start-button click only counts
  when the taskbar is the window under the pointer (WindowFromPoint root = Shell_TrayWnd/Shell_SecondaryTrayWnd), which also
  covers full-screen games/videos; Win and Ctrl+Esc pass untouched while full-screen mstsc (TscShellContainerClass) is in front.
  Unit tests added.
- **GitHub:** public at https://github.com/Trikobalt/otto-start since 2026-12-01 (history rewritten to the noreply email).
- **1.0.2 fixes upgrade rollback and bracketed paths, sign-in and shortcut preservation, retryable uninstall, x64 runtime detection, PowerShell command paths, elevated launches and start-up failure handling, settings file protection, and icon index parsing. It adds checksum instructions. Orchestrator-checked 2026-11-26: build 0 warnings, tests 437 Core + 958 app pass (watcher timing test flaky, 3/3 alone); package install tests in a temp folder with test key/shortcut names (1.0.1 -> 1.0.2 upgrade from a bracketed folder, variant switch, locked-file upgrade fails with the old install intact, locked-file uninstall keeps the Apps entry then retry, foreign shortcut kept); real Otto Start untouched. Test packages: `test-builds.0.2\`. Not tested: elevated launch (needs UAC). **Installed on Otto's PC 2026-11-26 (self-contained, over 1.0.1; Run value kept).** The first try found a real-world bug: apps opened from Otto Start 1.0.1 inherit the install folder as working folder (launcher sets it) and keep it open, so the folder swap failed (old install kept). Fixed: Otto Start now works from the user profile folder, and the installer replaces files in place (with backup + restore) when the folder cannot be renamed; tested with a process holding the folder. **Released 2026-11-26 on devlab (Otto's go): both zips, SHA-256 on the page, tag v1.0.2.**
- **Round 3 built, reviewed, fixed and installed (2026-11-22, installed copy = ceb1373):** left strip beside All
  (Settings / Windows Start menu / Power), search full width, settings window (tray "Settings…" or the gear), layout
  settings with automatic Pinned row reduction, Newly installed as one row, hidden-pin fix, Start-button takeover
  (**off** until Otto turns it on). Spec: round-3 handoff + `design/notes/2026-11-21-round3-overrides.md`.
- Takeover verified live on an isolated dev instance (lone Win, Win+E/D/X, Ctrl+Esc, Ctrl+Shift+Esc, Start
  left/right click, strip "Windows Start menu", takeover off) — all PASS; see DECISIONS `## 2026-11-22`.
- **Release packages 1.0.0 (2026-11-22):** `pwsh install\package.ps1` -> `artifacts/` (self-contained + runtime zips, SHA256SUMS); version in
  `Directory.Build.props`; tested via temp installs (install, version in log, uninstall, cross-variant). See install/README.md.
- **1.0.1 (2026-11-22):** app icons from `design/handoff/2026-11-22-icons/` (exe, launcher, Settings window, tray with
  light/dark glyph by taskbar theme, swapped on theme/HC/display change). Released 2026-11-22: devlab startmenu page + downloads (tag v1.0.1).
- **Fix (1.0.1):** menu stayed open after a click elsewhere when opened from the Start button (AttachThreadInput
  fallback; no Deactivated). Panel/ForegroundWatch.cs closes it when another app's window takes the foreground. Otto tested: fixed.
- **1.0.2 changes**
  - Stage upgrades before swapping folders, preserve sign-in and existing shortcuts, and allow uninstall to be retried after a file lock.
  - Use Windows PowerShell by full path, require a released x64 Desktop Runtime for the runtime package, and document SHA-256 verification.
  - Refuse elevated launches, exit cleanly on start-up errors, preserve locked settings, and parse shortcut icon indices consistently across locales.
- v1 notes: `docs/HISTORY.md`. Latest review: `docs/REVIEW.md` (all 8 findings fixed in f51029d).

## Rules in force
- Batch mode for hands-on rounds: Otto tests, orchestrator logs issues here + DECISIONS, one fix round when Otto says done.
- Agents never touch the installed copy or Otto's real state/settings. Live dev tests use `OTTOSTART_INSTANCE_SUFFIX`
  + `OTTOSTART_DATA_DIR` (isolated instance).

## Hands-on round 3 (Otto) — checklist
1. Open the menu with the pin: strip at the bottom-left of All, search full width, layout as before.
2. Settings (gear or tray): each control applies at once; Restore defaults; Close / Esc.
3. Turn on "Replace the Windows Start button": Win key, Ctrl+Esc, left-click on Start open/close Otto Start with focus;
   Win+E / Win+X / right-click on Start behave normally; the strip's middle button opens the real Start menu.
4. Scroll into All: buttons stay at the bottom. Power menu opens to the right.
5. Pin an app that lands behind "Show all": the grid opens to show it.

## Known limits
- With an elevated window in front, Windows' own Start opens (hooks can't see that input).
- Hook thread start-up/shutdown has no automated tests (timeout path, double Dispose).

## Issues logged (round 3)
1. FIXED 2026-11-22 — Strip "Windows Start menu" button: use the Windows 11 Start icon (four squares in a 2×2 grid, **blue like Windows**; high contrast uses system colours) instead of the handoff's list glyph (Otto 2026-11-22, screenshot of the taskbar Start icon).
- 2026-12-08 (Otto, 1.0.3 on home PC): Otto Start became unresponsive; Otto had to exit it from the system-tray menu (tray
  still worked) and then restarted the PC. Not investigated yet: ask what he was doing, check the app log / Windows event log.
- 2026-12-08 (Otto, after a Windows update): mouse click on Start stopped opening Otto Start (Win key still worked). Log:
  "no StartButton under taskbar" for the primary taskbar at start-up (taskbar not built yet); the locator never searched
  again. Fixed in 5cd9f56 (not released): StartButtonLocator re-searches while a Start button is missing. Workaround on 1.0.3:
  exit Otto Start from the tray and start it again. Needs a version bump + release when Otto wants it.
