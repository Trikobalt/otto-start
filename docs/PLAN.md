# Plan

_Last updated: 2026-10-12 by orchestrator_

## Goal
Phase 1 of Otto Start: a resident WPF app that Otto pins to the taskbar. Clicking the pin opens the
base menu panel from the 2026-09-20 design at once. The panel has search, Pinned, and All, filled
with the real installed apps and their real icons, and clicking or pressing Enter launches the app.
Phase 1 also builds all the data logic for the round-2 features (renames, pins, newly installed),
so that when the round-2 design arrives, only UI work is left.

Out of phase 1 (waiting on Claude Design round 2): Newly installed UI, power button, right-click
menu, rename UI, pinned drag-and-drop. Start-button/Win-key takeover is deferred further (see
DECISIONS 2026-10-12).

## Approach
- **Resident process, pre-built window.** Started at login (HKCU Run key). The panel window is
  created and laid out once, then shown and hidden. The app inventory and icons stay in memory and
  a FileSystemWatcher keeps them current. The menu never reads the disk while opening.
- **Single instance.** Clicking the taskbar pin starts a second process. It signals the running
  instance (named EventWaitHandle) and exits at once. The running instance toggles the panel.
- **Two projects, so the logic is testable.** `OttoStart.Core` holds no UI: inventory model,
  merge/flatten, search, config, the newly-installed rule, and an injectable clock and file system.
  `OttoStart` (WPF) holds the window, Win32 interop, icons, and launching. Unit tests cover Core.
- **Our own config, never the shortcuts.** `%LocalAppData%\OttoStart\config.json` stores pins
  (an ordered list whose entries are an app or a folder of apps), custom names, first-seen times,
  and launch records. Shortcut files are read-only to us.
- **App identity** is the resolved target: the .lnk target path plus arguments, or the AUMID for
  packaged apps. Identity is used to deduplicate, pin, rename, and track new apps.
- Rejected: reading Windows' own pinned layout (an undocumented binary format). Pins start empty.

## Steps
Each step is one implementer session. Steps 2–7 are Core/interop and independent of the UI design.

1. **Scaffold** — `OttoStart.sln`; `src/OttoStart` (WPF, `net10.0-windows`);
   `src/OttoStart.Core` (class library); `tests/OttoStart.Core.Tests` (xUnit). Fill in the Build,
   Run, Test, and Conventions sections of CLAUDE.md.
   Verify: `dotnet build` and `dotnet test` pass; the empty app runs.
2. **Shortcut inventory** — scan both Start Menu Programs folders recursively. Flatten to a single
   folder level (deeper items go to their top-level folder). Merge same-named top-level folders.
   Deduplicate by identity. Drop empty folders. Skip shortcuts that can't be resolved, without crashing.
   Verify: unit tests against temp-dir fixtures (nested, merged, duplicate, empty, broken .lnk).
3. **Packaged (Store) apps** — enumerate shell:AppsFolder for packaged apps (AUMIDs). Merge them
   into the inventory as uncategorized apps, deduplicated against .lnk entries.
   Verify: on this machine Settings, Calculator, and Terminal appear exactly once.
4. **Icons** — extract icons for .lnk and packaged apps (IShellItemImageFactory) at 24/28/32/34 px
   × DPI scale. Cache them in memory, load them in the background, and show a placeholder until each
   is ready. Verify: all apps get icons; the cold load finishes off the UI thread.
5. **Config store + rules** — JSON config with atomic writes (temp file + replace). It holds the
   pins model, custom names (set and reset), first-seen baseline, and launch records. Newly-installed
   rule: an app counts as new if its first-seen time is within 4 days and it hasn't been launched or
   pinned. **Everything present at the first run is the baseline and is not new.**
   Verify: unit tests with an injected clock.
6. **Search** — case-insensitive substring match on the original name or the custom name,
   deduplicated by identity. Each result carries its folder name.
   Verify: unit tests, including a renamed app found by both names.
7. **Resident host** — single-instance mutex plus a show/toggle signal. HKCU Run key registration.
   FileSystemWatcher with debounced re-scan. Launching: ShellExecute for .lnk, AUMID activation
   for packaged apps, and a launch record for each.
   Verify: a second start exits quickly and the first instance logs the signal; adding or removing a
   .lnk updates the inventory within about 1 s.
8. **Panel shell** — borderless window with 14px radius, border, and shadow per the design tokens.
   Positioned 8px above the taskbar, centered on the taskbar's monitor, per-monitor DPI aware.
   Show/hide, the riseIn animation, and hide on Esc or loss of focus.
   Verify: opens and closes from the pin; correct position at 100%/150% scale and with auto-hide taskbar.
9. **Pinned grid** — 6-column grid, "Show all"/"Show less" (12 tiles collapsed), folder tiles with
   the 2×2 preview, the inline expanded-folder panel, and Close ✕. Data comes from config (pins are
   edited by hand in config.json until round 2 delivers the right-click menu).
   Verify: matches the design's spec values; a hand-edited config renders correctly.
10. **All list + search view + keyboard** — collapsible folders with counts, Expand/Collapse all,
    uncategorized apps after the folders, and the search results view with the "{n} apps" label.
    Keyboard per the design: Esc, Up/Down, Left/Right, Enter. Accessibility tree roles.
    Verify: keyboard-only use works end to end; the search swap restores the expand state.

## Acceptance criteria
- [ ] Clicking the pinned taskbar icon shows the panel in under 100 ms when the app is already
      running. Clicking again, or pressing Esc, hides it.
- [ ] Only one Otto Start process stays running; extra starts exit within 1 s.
- [ ] The app starts at login and the first click after login is fast.
- [ ] The All list shows the apps from both Start Menu folders and the packaged apps, one folder
      level deep, with same-named folders merged, no empty folders, and no duplicates.
- [ ] Search matches only app names (original or custom), is case-insensitive, and returns nothing else.
- [ ] Clicking or pressing Enter launches the app, including packaged apps.
- [ ] No shortcut file is ever created, modified, moved, or deleted.
- [ ] Installing or removing an app updates the menu without a restart.
- [ ] Core logic (inventory, search, config, newly-installed rule) has passing unit tests.
- [ ] The visuals match the 2026-09-20 spec values (colors, sizes, radii, spacing).

## Open questions
- **How do you quit the app?** The design has no tray icon. Options: a tray icon with "Exit", or
  an entry in the round-2 power menu. Needed by step 7.
- **Multi-monitor:** open on the monitor with the taskbar that was clicked (default), or always on
  the primary monitor?
- **Toggle race:** clicking the pin while the panel is open first deactivates the panel (which hides
  it), then sends the signal (which reopens it). Step 7/8 must treat a signal that arrives within
  ~300 ms of a deactivate-hide as "close". Noted as a risk, not a question.
