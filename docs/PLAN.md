# Plan

_Last updated: 2026-10-12 by orchestrator (rewritten for the round-2 design)_

## Goal
Otto Start v1: a resident WPF app that Otto pins to the taskbar. Clicking the pin opens the menu at
once. v1 implements the full round-2 design: search, power menu, Pinned (with folders and dragging),
Newly installed, All, the right-click menu, and rename. Everything uses the real installed apps and
their real icons.

**UI spec:** `design/handoff/2026-10-12-start-menu-round2/design_handoff_otto_start_menu/README.md`,
as modified by `design/notes/2026-10-12-round2-overrides.md` (the overrides file wins).
**Deferred:** Start-button/Win-key takeover (DECISIONS 2026-10-12).

## Approach
- **Resident process, pre-built window.** Started at login (HKCU Run key). The panel window is
  created and laid out once, then shown and hidden. The app inventory and icons stay in memory and
  a FileSystemWatcher keeps them current. The menu never reads the disk while opening.
- **Single instance.** Clicking the taskbar pin starts a second process. It signals the running
  instance (named EventWaitHandle) and exits at once. The running instance toggles the panel.
- **Core vs. app.** `OttoStart.Core` has no UI. It holds the inventory model and scanning, the
  state model and all of its rules (pin/unpin, drop, folder cleanup, rename, newly installed),
  search, and an injectable clock and file paths. `OttoStart` (WPF, MVVM) holds windows,
  view models, icons, launching, and power commands. Unit tests cover Core thoroughly; the
  handoff prototype's `<script>` (`isNew`, `applyDrop`, `normalize`, `saveRename`) is the
  reference for the rules.
- **Our own state, never the shortcuts.** `%LOCALAPPDATA%\OttoStart\state.json`, using the
  handoff's `data-model.schema.json` (minus `allFoldersOpen`). Writes are atomic (temp file +
  rename). Shortcut files are read-only to us.
- **App identity (`appId`):** the AUMID for packaged apps. For desktop apps, the normalized target
  path plus arguments; for shortcuts with no resolvable target, the .lnk path relative to its
  Start Menu root. Used to deduplicate, pin, rename, and track launches.
- Rejected: reading Windows' own pinned layout (an undocumented binary format). Pins start empty.

## Steps
Each step is one implementer session, followed by an independent review.

1. **Scaffold** — DONE 2026-10-12.
2. **Shortcut inventory (Core)** — scan both Start Menu Programs folders recursively. Resolve each
   .lnk (target, arguments, icon location). appId per Approach. Flatten to one folder level,
   merge same-named top-level folders, deduplicate by appId, drop empty folders. Install date =
   the .lnk creation time. Skip unresolvable or corrupt shortcuts without crashing.
   Verify: unit tests on temp-dir fixtures (nested, merged, duplicate, empty, broken .lnk).
3. **Packaged apps (Core)** — enumerate shell:AppsFolder for packaged apps (AUMID, display name,
   install date from `Package.InstalledDate`, install folder). Merge them into the inventory as
   folderless apps, deduplicated against .lnk entries that point at the same AUMID.
   Verify: Settings, Calculator, and Terminal appear exactly once on this machine (integration test).
4. **State + rules (Core)** — state.json load/save (atomic, tolerant of a missing or corrupt
   file), the pinned model and its operations: pin (append), unpin (anywhere, including inside
   folders), drop (before/after/merge onto app → "Folder" / merge onto folder), and folder cleanup
   (1 app → the app, 0 → removed, no nested folders). Rename rules (trim, 1–64 characters, equal to
   the original clears it, empty folder name keeps the old one). Launched set. Removal of
   uninstalled appIds with cleanup, gated on scan completeness and the 24-hour grace period
   (DECISIONS). Also fix the Start Menu scanner so that only a truly absent root counts as
   complete and empty (see REVIEW of step 3). firstSeen map and the newly-installed rule (DECISIONS
   "first-seen date") with date text, using local calendar days and an injected clock.
   Verify: unit tests that cover every rule in the handoff's Dragging, Rename, and Newly
   installed sections.
5. **Search (Core)** — trimmed, case-insensitive "contains" match on the display name or the
   original name. Each app appears once, with its folder name (or "Apps"). The count label text.
   Verify: unit tests.
6. **Icons (app)** — `IShellItemImageFactory` at 24/28/32/34 px × DPI scale, with frozen
   BitmapSources. Load in the background, cache in memory, and show a placeholder until each icon
   is ready. Verify: every app gets an icon; nothing blocks the UI thread.
7. **Resident host + system actions (app)** — single-instance mutex and show/toggle signal, HKCU
   Run key, tray icon with Exit, a debounced FileSystemWatcher re-scan, packaged-app re-scan (see
   DECISIONS first-seen), and a small log file (`%LOCALAPPDATA%\OttoStart\log.txt`, incl. state load status). Launch (ShellExecute
   the .lnk; packaged apps via `IApplicationActivationManager`), Run as administrator, Open file
   location, and the power commands (sign out, sleep, restart, shut down). Launching records the
   app as launched.
   Verify: Exit ends the process; a second start exits within 1 s; adding or removing a .lnk updates
   the inventory within about 1 s. Power commands are covered by code review only; never run them
   during testing.
8. **Panel shell + theme (app)** — a theme resource dictionary with every token from the handoff,
   the Segoe Fluent Icons glyph map, and the scrollbar template. Borderless topmost window, panel
   Border with its shadow, and the header row (search field with placeholder, power button).
   Positioned on the clicked taskbar's monitor. Opening animation, and close on Deactivated, Esc,
   or launch. Handle the toggle race (see Risks).
   Verify: opens and closes from the pin; correct at 100/150/200% DPI and with an auto-hide taskbar.
9. **Pinned (app)** — 6-column grid, Show all/Show less, folder tiles with the 2×2 preview, the
   open-folder panel, the empty-state line, and clicking to launch.
   Verify: matches the spec values; renders a hand-written state.json correctly.
10. **Newly installed + All + search view (app)** — the 3-column Newly installed grid (New dot, date
    text, hidden when empty), the All tree (folders collapsed by default, counts, Expand/Collapse
    all, folderless apps A→Z by display name, New tag), and the search results view. Clearing the
    search restores the expand state and scroll position.
11. **Popups (app)** — the right-click menu (app and folder variants, kept on screen), the rename
    popup (Reset, Enter/Esc), and the power menu. Wire them to the Core rules and save after every
    change.
12. **Drag and drop (app)** — DoDragDrop in Pinned and in the open-folder panel. 28/44/28 hit zones,
    insertion line, merge highlight, 35% source fade, header drag hint. A new folder opens
    automatically and shows the in-panel "Folder created — right-click it to rename" hint.
13. **Keyboard + accessibility (app)** — focus model and arrow keys across the grids and the tree,
    Enter, Menu key / Shift+F10, Esc order (popup first, then the menu). Focus outlines, UI
    Automation names and patterns, the live region, high contrast, and reduced motion.
13b. **Hide uninstallers (Core)** — filter per DECISIONS 2026-10-13 "Hide uninstaller shortcuts"
    in the Start Menu scan; unit tests.
14. **Launcher + install** — `src/OttoStartLauncher` (Native AOT; DECISIONS 2026-10-13), then `dotnet publish` (Release, self-contained not required) into
    `%LOCALAPPDATA%\Programs\OttoStart`, with a small install/uninstall script that copies the
    files, registers the HKCU Run entry, and tells Otto how to pin the launcher to the taskbar. Uninstall
    removes the Run entry and the files but leaves state.json.
15. **QA pass** — a QA role checks every acceptance criterion below and in the handoff. Fix rounds
    follow as needed.

## Acceptance criteria
- [ ] Every acceptance criterion in the handoff README, as modified by the overrides file.
- [ ] Clicking the pinned taskbar icon shows the panel in under 100 ms when the app is already
      running. Clicking it again, or pressing Esc, hides it.
- [ ] Only one Otto Start process stays running; extra starts exit within 1 s. The tray icon's Exit
      quits the app.
- [ ] The app starts at login, and the first click after login is fast.
- [ ] The All list shows the real Start Menu folders, one level deep, merged, with no empty folders
      and no duplicates. Packaged apps are included.
- [ ] Search matches only app names (display or original).
- [ ] No shortcut file is ever created, modified, moved, or deleted.
- [ ] Installing or removing an app updates the menu without a restart.
- [ ] Core rules have passing unit tests.

## Open questions
None.

## Risks
- **Toggle race:** clicking the pin while the panel is open first deactivates the panel (which hides
  it), then sends the signal (which would reopen it). Treat a signal that arrives within about
  300 ms of a deactivate-hide as "stay closed".
- **Stray second OttoStart.exe** seen during step 1 launches (likely an antivirus scan). Keep it in
  mind for the single-instance tests.
- **State reload (step 7):** when `StateStore.Load` returns Unreadable, reload later *off the UI
  thread* (Load can block for about 1 s while retrying). The caller must adopt the state the reload
  returns, because a successful Load re-enables saving. Keeping the empty placeholder would let it
  overwrite the user's real state.
- **`AppInventory.NotScanned`** is the "no scan yet" placeholder. Never pass a complete empty
  inventory before the first real scan.
- **For QA (from step 8 review):** with real taskbar-pin clicks, measure the deactivate→signal gap
  against the 300 ms toggle guard (a close-click must not reopen the panel). Check the shadow size
  after moving between monitors with different DPI. Watch for a one-frame content jump when the panel
  grows while open. If Windows refuses activation, only another pin click closes the panel (known).
