# QA — Otto Start v1 (PLAN step 15)

_2026-10-14, QA role. Build: working tree at commit f3e9602 (step 14). Machine: Otto's desktop, two 2560×1440 monitors
at 100 %, taskbar at the bottom (48 px), Windows 11 Pro 10.0.26300._

## Verdict: **ship**

No implementation bug was found. One criterion fails, but the cause is the spec, not the code: the handoff's two dimmest
text tokens are below the 4.5:1 contrast the same handoff requires, and the app uses the tokens exactly. Otto (or the
designer) has to decide on it (see Bugs 1). It doesn't block shipping. The BLOCKED checks need a person, a login, or a
settings change, and are listed under "For Otto".

Counts (one per table row below, 50 rows; P1 is only a pointer to the H-table): **PASS 45 · FAIL 1 · BLOCKED 4**.

## How it was tested
- `dotnet build -c Release` (0 warnings, 0 errors). `dotnet test`: **Core 378 passed, app 717 passed**, 0 failed.
- Temp install: `install\install.ps1 -InstallDir %TEMP%\OttoStartQA -NoStartup -NoExplorer` (AOT launcher built). The menu
  was toggled with `%TEMP%\OttoStartQA\OttoStartLauncher.exe`, as the taskbar pin would do it.
- A scratch driver (session scratchpad only) ran in the tool's own PowerShell process. It made the panel the foreground
  window with `AttachThreadInput` + `SetForegroundWindow` (no input). Before **every** key, click, drag and wheel step it
  checked that the foreground window **and** the window under the pointer belonged to the OttoStart PID; otherwise it
  sent nothing. Element positions and states came from UI Automation. Evidence: `log.txt`, `state.json`, screenshots
  (deleted afterwards), and screen pixel samples.
- Before testing: `state.json` backed up (SHA-256 `4AC9B690…15E8`), and the Start Menu folders snapshotted read-only
  (302 entries: path, creation/write time, size, MD5).
- After testing: uninstalled with `install\uninstall.ps1 -InstallDir %TEMP%\OttoStartQA`. No OttoStart/launcher process,
  no HKCU Run `OttoStart` value, temp install removed, `%LOCALAPPDATA%\Programs\OttoStart` never created. `state.json`
  restored byte-identical, and the `state.json.bad-*` file from the corrupt-file test deleted. Every app I launched was
  closed again (Paint, Snipping Tool, Calculator, two Explorer windows). Power items were never clicked, no UAC prompt was
  triggered, and no system setting was changed.

## PLAN acceptance criteria

| # | Criterion | Result | Steps / observed |
|---|---|---|---|
| P1 | Every handoff criterion (as overridden) | see H-table | — |
| P2 | Panel shows in < 100 ms when running; click again or Esc hides | **PASS** (launcher path) | Ran the launcher 8× while the app was running. Launcher creation → signal 34–47 ms, signal → first frame 12.6–15.4 ms, so **52–59 ms** from launcher start to the first frame (Explorer's own process creation after a real taskbar click is not included). Every second run closed the panel ("Panel closed (toggle)"), and Esc closed it ("Panel closed (Esc)"). The real taskbar click is under For Otto. |
| P3 | One process; extra starts exit within 1 s; tray Exit quits | **PASS** | `OttoStart.exe` started 3× while running: each exited 0 after 117–123 ms ("Already running: signalled … exiting"). Tray Exit: sent the tray icon's own callback message (WM_USER+1024, WM_RBUTTONUP) to Otto Start's hidden NotifyIcon window, which opened Otto Start's tray menu ("Exit"); UIA Invoke on Exit → the process exited after 144 ms ("Exit requested from the tray", "Stopped"). Not a physical click on the notification area (that is Explorer's window). See Observation 1. |
| P4 | Starts at login; first click after login is fast | **BLOCKED** | `OttoStart.exe --register-startup` wrote HKCU Run `OttoStart` = `"%TEMP%\OttoStartQA\OttoStart.exe"`; uninstall removed it. First open right after a fresh start (3 rounds): 87–92 ms launcher-to-frame. A real login is under For Otto. |
| P5 | All list = real Start Menu folders, one level, merged, no empty folders, no duplicates; packaged apps included | **PASS** | I scanned both roots independently with `WScript.Shell` (read-only): 214 files, 201 apps once web links and the DECISIONS uninstaller rule are applied. The UI (Expand all, UIA tree) shows 38 folders + 92 folderless = **240 entries, 0 duplicate names**, the same as the log's "240 apps". Nested items are flattened (Windows Kits 14, Windows Tools 22). Same-named folders are merged (WinRAR: 8 files in two roots → 4 apps). Folders with only web links or uninstallers are hidden (Java Development Kit, Logi Download Assistant). Folders show localized names (Accessories → "Windows Accessories"). Settings, Calculator and Terminal appear exactly once, along with 48 packaged apps. |
| P6 | Search matches only app names | **PASS** | `exe`, `.lnk`, `program files`, `microsoft.windowscalculator` (part of an AUMID) and `Accessibility` (a folder name) → "No apps found". `steam` → only "Steam" (not "Captain of Industry", which lives in the Steam folder). |
| P7 | No shortcut file created, modified, moved or deleted | **PASS** | The read-only snapshot before and after the whole session (pins, renames, drags, launches, two Open file locations, restarts) is identical: 302 entries, 0 differences in path, times, size or MD5. |
| P8 | Installing/removing an app updates the menu without restart | **BLOCKED** | Otto Start reads only the real Start Menu folders and the package catalog (no temp-root option), and the rules forbid writing there. Evidence available: the watcher is subscribed ("Watching 2 Start Menu root(s)", "PackageCatalog events: subscribed"), a package change re-scanned live twice ("Re-scan (Packaged): packages changed"), and the temp-root watcher tests pass. Expected delay on this machine ≈ 200 ms debounce + 1.23 s scan ≈ 1.4–1.5 s (STATUS step 7); fine for "without a restart". |
| P9 | Core rules have passing unit tests | **PASS** (unit tests) | `dotnet test`: Core 378/378, app 717/717. |

## Handoff acceptance criteria (README, as modified by the overrides)

| # | Criterion | Result | Steps / observed |
|---|---|---|---|
| H1 | Panel centred, 8 px above taskbar, `min(680, 94%)` wide, only the body scrolls | **PASS** | Window rect on the primary monitor (940,8)–(1620,1384) = 680 wide, centred at 1280, bottom = work-area bottom 1392 − 8. Second monitor (cursor there): (3500,8)–(4180,1384), centred at 3840. Mouse wheel over the body: the search field stayed at (956,22) while rows moved. Search view shrinks to fit with the bottom still at 1384 (DECISIONS step 10). |
| H2 | Colors, sizes, radii match the Tokens | **PASS** | Screen pixels matched the expected blends exactly: Surface `#151B26`, search fill `#0DFFFFFF`→`#212731`, search border `#24FFFFFF`→`#363B45`, panel edge `#17FFFFFF`→`#2A303A`, Rule `#262B35`, folder icon `#1AFFFFFF`, power button open `#2C/2D323C`, merge fill accent 20 % → `#2E3A51`, drop line `#8FB4FF`. Measured sizes: search 600×40, power 40×40, tiles 104×83 at a 106 pitch (2 px gap), rows 44 + 1 gap, menu 224 wide, rename 272, power menu 180; folder-panel tiles are 98 wide (6 per row). Fonts and radii by screenshot plus `ThemeDictionaryTests`. Real icons not clipped (DECISIONS "Pinned details"). |
| H3 | No account row, no recommended files | **PASS** | Screenshot and UIA tree: search + power, Pinned, Newly installed, All. Nothing else. |
| H4 | Placeholder "Search apps"; search focused on open | **PASS** | Every open logged "search focused True". UIA focus was Edit "Search apps" after open. |
| H5 | Display OR original name, case-insensitive, each app once | **PASS** | `CALC` → Calculator, LibreOffice Calc. `NOTEPAD` and `  notepad  ` → 1 app. After renaming Paint to "My Paint", both `paint` and `my p` → "My Paint" (once). |
| H6 | Label "1 app" / "N apps" / "No apps found" | **PASS** | Seen "1 app", "2 apps", "141 apps" (query `s`), "No apps found". Shown in uppercase mono (screenshot). |
| H7 | Clearing the query restores folders and scroll position | **PASS** | Opened Accessibility + Git, scrolled 6 wheel notches (Git row at y 522), searched `CALC`, then Esc (which clears first): Git row back at y 522, Zoom row at 2080, both folders still Expanded, Anaconda still Collapsed. |
| H8 | 6 columns; collapsed shows 12; Show all/Show less toggles | **PASS** | 14 pins: 12 tiles in two rows of 6, "Show all" → 14 + "Show less" → 12. With 10 pins the button is hidden (DECISIONS). Show all resets on close (DECISIONS). |
| H9 | Folder tile shows a 2×2 preview of its first four apps | **PASS** | 5-app folder: zoomed screenshot shows Settings, Calculator, Terminal, Notepad (not the 5th). 2-app folder shows 2 cells. |
| H10 | Folder opens below; one at a time; click again or Close ✕ closes | **PASS** | UIA ExpandCollapse: click A → A Expanded, B Collapsed. Click A again → Collapsed (folder list gone). Open A + "Close folder" → Collapsed. |
| H11 | Left/right 28 % insertion line; drop reorders | **PASS** | Real SendInput drags. Calculator at 12 % of Settings: accent line in the gap x 1276, y 133–173 on a tile spanning 122–205 (≈10 below the top, 30 above the bottom); drop → "Before", order saved. Camera at 88 % of Clock → "After". |
| H12 | Middle 44 % on an app: merge highlight; creates "Folder" [target, dragged] and opens it | **PASS** | Paint onto the centre of Notepad: accent outline + 20 % fill, Paint faded (screenshot). Drop → `{"type":"folder","name":"Folder","items":[Notepad, Paint]}`, opened, "Folder created — right-click it to rename" shown. |
| H13 | Middle 44 % on a folder adds the app | **PASS** | Terminal onto the folder → [Notepad, Paint, Terminal]. Later Notepad and Clock were added too (5 apps). |
| H14 | Folders can't merge; an app can't merge back into its own folder | **PASS** | Folder dragged to the centre of Calculator: line in the gap, no outline, placed before/after (50 % split). Notepad dragged from the open folder panel onto its own folder tile's centre: line on the right, no merge; drop placed Notepad after the folder. |
| H15 | Drag out of the open folder moves it; 1-app folder → app; empty folder disappears | **PASS** (empty case: unit tests only) | Paint dragged out of [Paint, Terminal] to before Firefox: the folder turned into Terminal in its spot and the folder panel closed. An empty folder can't be produced by dragging (a folder always has ≥ 2); covered by Core tests. The seeded-state test below also turned a folder with 1 surviving app back into that app. |
| H16 | Header shows the drag hint while dragging | **PASS** | "Drop on an app to make a folder" (dragging an app) and "Drop to reorder" (dragging a folder), both in accent at the header's right (screenshot, UIA). |
| H17 | State saved after every drop | **PASS** | One "Drop: … applied True" log line per drop, with state.json updated each time. Drops on the "Newly installed" header and Esc mid-drag: state hash unchanged, panel stayed open. |
| H18 | Newly installed: < 4 days, never launched, not pinned (also inside folders) | **PASS** | Claude and Snipping Tool (first seen 2026-10-12 local) listed, "installed 2 days ago". Apps pinned in folders never appeared. Boundaries (day 3 vs 4, local calendar days) by Core unit tests. |
| H19 | 3 columns, newest first, New dot, correct date text | **PASS** | Cells 210 wide in a 636 grid (3 per row), Claude (18:48) before Snipping Tool (13:17), accent dot with a ring at the icon's corner (screenshot). Date text "Installed 2 days ago" is correct; "today"/"yesterday" by unit tests. |
| H20 | Launching or pinning removes it right away | **PASS** | Right-click Claude cell → Pin to Start: the cell was gone at once, and the All row changed from "Claude, new" to "Claude". Clicked the Snipping Tool cell: it launched (logged), the panel closed, and on the next open the app was no longer listed. |
| H21 | Section, header and line disappear when empty | **PASS** | After both: no "Newly installed" text or list in UIA. The screenshot shows one rule between Pinned and All. |
| H22 | Matching apps in the All list show "New" | **PASS** | All rows "Claude, new" and "Snipping Tool, new" (UIA name + accent tag), gone after pin/launch. Also shown inside folders (DECISIONS step 10). |
| H23 | Clicking a row toggles; (override) all folders start collapsed | **PASS** | All 38 folders Collapsed after every app start. Clicking the Accessibility row → Expanded, Git → Expanded. Expand state survives searches and reopen within the session (DECISIONS). |
| H24 | Expand all / Collapse all label and action | **PASS** | "Expand all" → all 38 Expanded, label "Collapse all". "Collapse all" → all Collapsed. With one folder open the label reads "Collapse all". |
| H25 | Child rows indented, left line under the caret column | **PASS** | Screenshot: line at body x ≈ 39, within the caret column 28–40. Children sorted A→Z. |
| H26 | Folderless apps A→Z by display name | **PASS** | The 92 folderless names equal their culture sort. Renamed "My Paint" sits between "Microsoft To Do" and "News", and "Paint" is gone. |
| H27 | Right-click works on every app surface; Pin/Unpin correct; Rename; Open file location | **PASS** | Menu opened on: pinned tile, open-folder child, Newly installed cell, All folderless row, All child row (Magnifier), search result. Items: Pin to Start / Unpin from Start, Rename, separator, Run as administrator, Open file location. Calculator showed "Unpin" in All while it was inside a folder; Unpin from the folder child removed it from the folder and All then showed "Pin". Open file location on Firefox → new Explorer window on `…\Start Menu\Programs` with `Firefox.lnk` selected. On Calculator (packaged) → `C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_…` opened. Both windows closed again. |
| H28 | "Run as administrator elevates" | **BLOCKED** | Would raise a UAC prompt. Enabled for desktop apps (Firefox), disabled for packaged and `.url` apps (Terminal, Notepad, Captain of Industry); see Bugs 2. |
| H29 | Folder menu: Rename folder, Unpin (removes folder and contents) | **PASS** | Menu = Rename folder, Unpin from Start. Unpin on "Folder" [Photos, Camera] removed the folder and both apps from `pinned`. |
| H30 | Menu stays on screen; Esc or click outside closes | **PASS** (right edge: unit tests only) | Right-click at y 1341 (menu would pass the bottom): the menu opened above the cursor, 1194–1341, inside the screen. The right edge can't be reached on these monitors (the panel is centred); covered by `PopupPlacementTests`. Esc closed it (panel stayed). A click on an empty part of the panel closed it (panel stayed). Activating another window (my helper form) closed menu and panel. |
| H31 | Rename opens with the name selected; Enter saves; Esc cancels | **PASS** | Rename folder: edit focused, selection "Folder", Enter with "Tools" → saved. Esc with "Nope" → unchanged. Cancel button → unchanged. Placed at the menu's position. |
| H32 | Apps: original name shown; Reset only when renamed and restores | **PASS** | Not renamed: "Original name: Paint", no Reset. Renamed: Reset shown (screenshot), clicking it → `renames` = {}, tile "Paint". |
| H33 | Empty or original name clears the rename; empty folder name keeps the old one | **PASS** | App: "Paint" → {} and empty → {}. `  paint ` → saved as "paint" (case differs, so not "the same"). Folder: empty + Save and "   " + Enter kept "Tools"; `  Work Tools  ` saved trimmed. 70 typed characters capped at 64 (DECISIONS). |
| H34 | New name shows everywhere and survives a restart | **PASS** | "My Paint" in Pinned (UIA Name "My Paint", HelpText "Paint"), All (sorted under M) and search. After tray Exit and restart: still "My Paint", folder "Work Tools", pin order, and launched set intact. |
| H35 | Power menu opens below the button, right-aligned; button toggles | **PASS** | Button (1564,22,40,40); menu (1424,68)–(1604,206): 6 px below, right edges equal, 180 wide, items Sign out / Sleep / Restart / Shut down (screenshot). A second click on ⏻ closed it, Esc closed it. No item was ever clicked or armed. |
| H36 | Sign out / Sleep / Restart / Shut down run the correct system call | **PASS** (code review only) | `WindowsPowerActions`: `ExitWindowsEx(EWX_LOGOFF=0)`; `SetSuspendState(false,false,false)`; `InitiateShutdownW(…, 0 s, SHUTDOWN_RESTART=0x4 / SHUTDOWN_POWEROFF=0x8, planned reason)` after enabling SeShutdownPrivilege. `PopupViewModel` maps each label to its action; `SystemActions` dispatches 1:1. Never run (rules). |
| H37 | Pinned order, folders, renames, launched survive a restart | **PASS** | See H34. Also `launched` kept Paint, Snipping Tool, Calculator. |
| H38 | Uninstalled apps are cleaned out of saved state (override: after 24 h missing) | **PASS** | App stopped, `state.json` seeded with `qa.gone.app1` (pinned, renamed "Ghost", launched, missing for 2 days), folder [`qa.gone.app2` (missing 2 days), Calculator], and `qa.recent.app3` (pinned, missing 1 h). Start → "Purged state of 2 uninstalled app(s): qa.gone.app1, qa.gone.app2". The rename, launched and firstSeen entries are gone, the folder became Calculator in place, and `qa.recent.app3` is kept but hidden in the UI. |
| H39a | Accessibility: UI Automation roles and names | **PASS** | List "Pinned"/ListItem, folder tiles "Work Tools, folder, 4 apps" with ExpandCollapse, folder panel List named after the folder, Tree "All apps"/TreeItem "Accessibility, 5 apps" with ExpandCollapse, Newly installed "Claude, new, installed 2 days ago", Button "Power", Button "Close folder", renamed app Name = display and HelpText = original. Live region: the label's name follows the count; LiveSetting itself can't be read by the managed UIA client (covered by `AutomationPeerTests`). |
| H39b | Accessibility: keyboard, focus, not drag-only | **PASS** | Down from search → first pinned tile, Right/Down/Up across grid and tree, Right on a collapsed tree folder expands it. Shift+F10 and the Menu key opened the item's menu with focus in it. Esc → focus back on the tile. Typing on a tile went to search. Esc order: popup, then clears the query, then closes. Tab inside the menu is swallowed (DECISIONS). Search → Down → Enter launched Calculator. The 2 px accent outline follows the element's radius (screenshots of a tile and a tree row). Pin/Unpin/Rename all work from the menu. |
| H39c | Accessibility: contrast — "all text meets 4.5:1 against #151B26" | **FAIL** (spec conflict) | Computed WCAG ratios of the token colors over Surface: Ink50 4.59, Ink60 5.99, accent 8.33, but **Ink45 `#73E9ECF2` = 3.96:1** (search results label) and **Ink42 `#6BE9ECF2` = 3.61:1** (search result folder line). The app uses the tokens exactly as H2 requires. See Bugs 1. |
| H39d | Accessibility: high contrast, Narrator, reduced motion, 150/200 % DPI and largest text | **BLOCKED** | Each needs a system setting change or a screen reader (rules). Unit tests exist (`HighContrastTests`, `ScalingTests`, `AutomationPeerTests`, reduced-motion path). Every open here logged "animation True" (setting on). See For Otto. |

## PLAN "Risks → For QA" and STATUS "For the next role" items
- **Deactivate → signal gap vs the 300 ms toggle guard:** simulated with my own helper window (activate it, which hides
  the panel, then run the launcher). Gaps of 0, 50 and 150 ms → "Toggle signal ignored (panel was just hidden by
  deactivation)", panel stayed closed. 600 ms → reopened (expected). **The real pin-click gap is BLOCKED** (For Otto 1).
- **Shadow after moving between monitors of different DPI:** BLOCKED (both monitors are 100 %).
- **One-frame content jump when the panel grows while open:** sampled the screen 10 times right after the panel
  shrank (typing) and grew (Backspace): the search field was always at the panel top (y 23 / 1181), with no
  intermediate frame. Sampling is ~30 ms per frame, so a single 16 ms frame could be missed. No jump seen.
- **Windows refusing activation:** every launcher run from my shell opened "activated False" (known: my shell has no
  foreground rights). The next toggle always closed the panel. With real pin clicks this should not happen (For Otto 1).
- **Re-scan latency ~1.4–1.5 s (STATUS step 7):** acceptable for "updates without a restart". Not measured live (P8).
- **High contrast, 150/200 % DPI with focus outlines near the body edges, Narrator on the search count and the "Folder
  created" hint (STATUS step 13):** BLOCKED; For Otto 5–7.

## Edge cases beyond the criteria
- **Corrupt state.json** (`{ "version": 1, "pinned": [ broken`): app started, logged "State load: Corrupt; bad file
  moved to …state.json.bad-20261014-134551", showed the empty-pins line, and pinning then wrote a fresh file. The bad
  file was kept, not overwritten.
- **Missing apps under 24 h** stay in state and are hidden (H38).
- **Rename case-only change** (`paint` for "Paint") is stored as a rename. Reasonable.
- **64-character cap** on rename input holds.
- **Drop on a non-tile / Esc mid-drag / drop on itself**: nothing changes, nothing saved.
- **Second monitor**: the panel follows the cursor's monitor.
- **Search ordering**: prefix matches first, then A→Z (`AppSearch` remarks). `s` → Sample Desktop Apps, Sample UWP
  Apps, Services, …
- **Hidden uninstallers**: no "Uninstall …" entries anywhere. "Wise Program Uninstaller" (a real app) is still shown
  (DECISIONS). Folders holding only an uninstaller are hidden.
- **Open file location on a desktop app** selects the Start Menu `.lnk`, as Windows' Start does, not the target exe.

## Bugs / findings
1. **Contrast of the two dimmest text tokens is below 4.5:1 (spec conflict, not a code bug).**
   Steps: search for anything; look at the "N APPS" label and the folder line under each result.
   Expected (handoff Accessibility): all text ≥ 4.5:1 on `#151B26`.
   Actual: Ink45 = 3.96:1, Ink42 = 3.61:1; the handoff's own token table defines these values and its text calls them
   "the minimum". Fix option for Otto/designer: raise both to at least Ink50 (`#80E9ECF2`, 4.59:1). Non-blocking.
2. **"Run as administrator" is disabled for every packaged app, including Windows Terminal** (minor; product question).
   Steps: search `terminal`, right-click → Run as administrator is greyed out.
   Expected (handoff): the item works on every app; Windows' own Start offers it for Terminal.
   Actual: disabled for packaged and `.url` apps. This is an implementer decision in STATUS step 11 ("Disabled items"),
   not in DECISIONS. Terminal is the one packaged app a developer often runs elevated, so worth a DECISIONS entry or a fix.

## Observations (not failures)
1. **Transient zero-thread "OttoStart.exe".** About 2 s after each start a second `OttoStart.exe` appears: its parent
   is the running Otto Start, it has **0 threads, 0 handles**, no image path, and ~500 MB working set. It is gone within
   a minute. That is the signature of a process snapshot/reflection clone taken by another program (likely Webroot or
   WER). Otto Start's code starts no such process (grep). It matches PLAN Risks "stray second OttoStart.exe". It runs no
   code and isn't a second instance, but Task Manager shows it briefly.
2. Every launcher run from a background shell gives "Panel shown without foreground activation". Known and expected;
   the taskbar hands over foreground rights (step 8/14).

## For Otto
1. Install for real (`install\install.ps1`), pin `OttoStartLauncher.exe` to the taskbar, click it: the menu should
   appear instantly. Click it again: it closes. With the menu open, click the desktop, then the pin: the menu should not
   flash back open.
2. Sign out and back in: the tray icon is there, and the first pin click opens the menu fast.
3. Install or uninstall any small app while Otto Start runs: it appears in / disappears from All within ~2 s, without a
   restart.
4. Right-click a desktop app (e.g. Command Prompt) → Run as administrator: UAC prompt, then an elevated window.
5. Turn on a high-contrast theme: the panel uses system colors, hover is visible, and the New dot, drop line and merge
   outline use the highlight color. Turn it off again.
6. Set a monitor to 150 % and 200 %: the panel sits 8 px above the taskbar, labels end with "…" and are never clipped,
   focus outlines next to the body's edges are whole, and the shadow looks right after moving the menu between
   monitors with different scaling.
7. Start Narrator: typing a search announces "N apps"; dragging an app onto another announces "Folder created"; tree
   folders announce expanded/collapsed.
8. Turn off "Animation effects": the menu opens without the slide/fade. Also try the largest text size.
9. Right-click the Otto Start tray icon → Exit (I used the icon's own window message, not a physical click).
10. Decide Bugs 1 (contrast of Ink45/Ink42) and Bugs 2 (Run as administrator for Terminal).
11. Optionally try Sleep or Sign out from the power menu once (QA verified these by code reading only).

---
_2026-10-14, orchestrator: Bug 1 (contrast) fixed — Ink45/Ink42 raised to `#7FE9ECF2` (4.54:1), DECISIONS 2026-10-14. Bug 2 (Run as
administrator for packaged apps) recorded as a known v1 limitation, DECISIONS 2026-10-14. For Otto item 10 is therefore settled._
