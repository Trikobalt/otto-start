# History

Archive of old STATUS notes. Not read by default.

## STATUS.md as of 2026-10-18 (v1 done, layout round 3 approved)

## Status

_Last updated: 2026-10-14 by implementer (hands-on fixes 2-4)_

### Resume here (2026-10-18)
**Otto approved layout round 3** ("that's perfect"; installed copy = 7a32a05): 8 columns at 106 DIP pitch (max width
884), opens on the left, 75 % height, Show all after 32 pins (4 rows, growing row by row). All hands-on testing is done
(1–10 PASS; 11 Narrator not fixed by choice). Nothing pending.

_Earlier notes:_
**Where we are:** v1 (steps 1–15) is done and committed. Otto installed it for real (`%LOCALAPPDATA%\Programs\OttoStart`,
pinned launcher, start at login on) and is walking through the hands-on checklist one test at a time, reporting issues per
test. Installed copy = commit 43159aa (upgrade with `install\install.ps1 -NoExplorer` after each fix round; it keeps state).

**Hands-on checklist** (as given to Otto; his results so far):
1. Open/close with the pin on each monitor — PASS after fix 1 (stale-frame flash).
2. Click away, then the pin — PASS (works as intended).
3. Normal use: search + launch, pin, make/rename folders, rename + Reset, drag out of a folder — round 1 fixes built
   (fixed half-height panel, drag follower / no no-drop cursor / drop-on-empty appends, Ungroup). **Otto re-tested and
   says "there are some dragging issues" — not described yet. Start the next session by asking Otto what they are.**
   Round 2 (2026-10-17): Rename PASS, Reset PASS; in-folder reorder logged as round 2 issue 1.
   The earlier "dragging issues" are covered by round 2 issue 1 (Otto confirmed 2026-10-17).
4. Restart: tray Exit, click the pin, pins/renames still there — PASS 2026-10-17 (pins, folders, renames kept); the
   first click only starts it, logged as round 2 issue 2.
5. Sign out and in: tray icon there, first click fast — PASS 2026-10-17.
6. Install/uninstall an app: All list updates within ~2 s — PASS 2026-10-17 (uninstall removed it; quick reinstall of a
   pinned app restored its pin and skipped Newly installed, as designed by the 24 h grace period; a never-seen app
   appeared in Newly installed).
7. Run as administrator on a desktop app (UAC, elevated window) — PASS 2026-10-17 (UAC shown from the Otto Start
   right-click menu; app launched).
8. High contrast — PASS 2026-10-18.
9. 150 % scaling — PASS 2026-10-18.
10. Animation effects off — PASS 2026-10-18 (hard to see by eye; the log shows "animation False" on the opens with the
    setting off and "animation True" with it on, so the slide/fade is skipped as designed).
11. Narrator — FAIL, not fixing (2026-10-18): Narrator reads "Search apps" and the typed letters, but not the "N apps"
    result count. Otto doesn't use Narrator and chose not to pursue it; see DECISIONS 2026-10-18.

**Round 2 (started 2026-10-17): batch mode.** Otto tests a lot first; the orchestrator only logs issues here and in
DECISIONS.md, and makes all code changes in one round when Otto says testing is done (exception: anything that blocks
further testing gets fixed right away). Installed copy: c348c1a (2026-10-17).

**Round 2 issues logged (not yet fixed):**
1. Apps inside an open pinned folder can't be reordered by dragging (the top level can). Wanted: drop on a sibling
   in the same folder moves it to that position. See DECISIONS 2026-10-17.
2. Pin click when Otto Start isn't running (e.g. after tray Exit) starts it in the tray but doesn't open the menu; a
   second click is needed. Wanted: the starting click opens the menu once ready. See DECISIONS 2026-10-17.
3. All list: folders and folderless apps in one A→Z list (not folders first). See DECISIONS 2026-10-17.
4. All list: a folder with only one app shows that app at the top level instead. See DECISIONS 2026-10-17.

**2026-10-17: Otto said testing is done** (required tests 1–7 PASS; optional 8–11 skipped). Fix round for issues 1–4
started: implementer → reviewer → commit → upgrade install.
**Done 2026-10-17:** review approve (findings 1–3 fixed), committed c348c1a, installed copy upgraded (state.json kept,
hash-checked). **Next:** Otto checks by hand: in-folder drag + insertion line on folder tiles; pin click with Otto Start
not running opens the menu (if not, log line "another window took the foreground"); merged A→Z All list.
**Verified by Otto 2026-10-17:** all three work. Hands-on round 2 complete; v1 accepted.

**Round 2 fixes (2026-10-17) — reviewed (approve), review fixes 1–3 done, ready to commit.** Review fixes (REVIEW.md;
4 left as is): (1) `StartState.ReorderInFolder` takes the inventory (`AppModel` passes it) and skips drops that leave the
visible order unchanged; (2) start-up open skipped if the foreground window changed since start (`Program` records it);
(3) both skip rules live in `StartupOpen.Decide` → `StartupOpenAction` (new file), OpenAtStart's guard is
`PanelToggle.ShouldOpenAtStart`; tests in `StartupOpenTests`, `PanelToggleTests`, `DropTests`. Build 0 warnings; tests
Core 402, app 793, all pass. Live re-check (same protocol, state.json restored identical): launcher start still opens the
menu on the clicked monitor with foreground. A real taskbar click (foreground = taskbar at start) is for Otto to confirm;
a skip logs both window handles.
Original implementation note: Implementer calls: DECISIONS 2026-10-17
"Round 2 fixes: implementer calls".
1. In-folder reorder: `StartState.ReorderInFolder` (Core; before/after a sibling, never merges, unchanged order = not
   applied) → `AppModel.ReorderInFolder` → `PinnedViewModel.FolderDragOver`/`FolderDrop` (50 % split; own tile = nothing).
   `PinnedView.xaml(.cs)`: folder-panel tiles use `DropTargetFrameStyle` (insertion line); a drop on a sibling reorders
   instead of doing nothing. Tests: `DropTests` (ReorderInFolder_*), `PinnedDragTests` (folder reorder), `AppModelTests`.
2. Launcher start opens the menu: new linked `Host/OpenMenuSwitch.cs` (`--open-menu x,y`); `Launcher.Run` passes it with
   the click's cursor position (`Launcher.CursorPosition`, per-monitor DPI aware) and `StartProcess` grants foreground to
   the child. App: `Program` parses it, `App.OpenWhenReady` + `Panel/StartupOpen.cs` (warmed up + content ready, or 5 s),
   `PanelController.OpenAtStart` (monitor at the point, `ScreenQuery.AtPoint`; skipped if a click already opened it).
   Other starts are unchanged (no switch → tray). Tests: `LauncherTests` (arguments, round trip, parse), `StartupOpenTests`.
3. + 4. All list: `AllAppsViewModel.Items` is one A→Z list (folders by name, apps by display name, folder first on a tie);
   folders with fewer than 2 distinct apps are not folders, their app is a top-level row. `AllAppsView.xaml` binds one
   ItemsControl with `Panel/AllRowTemplateSelector.cs`, so UIA order = visual order; `NavLayout.From` walks `Items`
   (keyboard order). Search unchanged. Tests: `BodyViewModelsTests` (new All_* tests; older tests given 2-app folders),
   `AccessibilityViewModelTests` (layout/nav order), `AutomationPeerTests` (mixed tree).
- Results: `dotnet build` 0 warnings/0 errors; `dotnet test` all pass: Core 400, app 785.
- Live check (dev build in a scratch folder, installed copy stopped with `Stop-OttoStart`, state.json backed up and
  restored byte-identical, installed copy restarted): the launcher started the app, which opened the menu ~1.7 s later on
  the clicked monitor with foreground; the UIA "All apps" tree read back as one A→Z list with no one-app folders. Issue 1
  was not live-tested (needs mouse drags); reviewer/Otto should try it.

**Working agreement with Otto for this phase (round 1):** one test at a time; Otto describes issues, the orchestrator asks only
what's unclear, records Otto's answers in DECISIONS.md, then implementer → reviewer → fix → commit → upgrade the install.
Agents testing live must stop the installed copy gracefully (`Stop-OttoStart` from install/common.ps1), back up and
restore `%LOCALAPPDATA%\OttoStart\state.json` (Otto's real pins), and restart the installed copy at the end.

### Layout round 3 (2026-10-18)
Implemented DECISIONS 2026-10-18 "Layout round 3: 8 columns, left-aligned, 75 % height"; not committed, not installed.
- **Placement** (`Panel/PanelPlacement.cs`): `MaxWidth` 680 → 804 (8 × 96 + 36; still min with 94 % of the clear area);
  height = `monitor.Height * 3 / 4` (whole px, rounded down), still capped at clear height − 2 × gap; left = clear.Left +
  gap for bottom/top/no taskbar (right taskbar unchanged, left taskbar was already clear.Left + gap). Doc comment updated.
- **Grids:** `Panel/PinnedView.xaml` `UniformGrid Columns="8"` (resource renamed SixColumns → EightColumns), used by both
  the pinned grid and the open folder's grid; `Panel/NavLayout.cs` Pinned and Folder sections 8 columns; comments in
  `NavZone.cs`, `PanelNavigator.cs`. Newly installed stays 3.
- **Default widths** 680 → 804: `PanelWindow.xaml`, `ShadowWindow.xaml`, `ViewModels/PanelViewModel.cs` (+ doc comments).
- **Scrollbar finding:** the body ScrollViewer's 8 px bar sat in an Auto column, so it took layout width: tiles would be
  (804 − 36 − 8) / 8 = 95 whenever the body scrolls (nearly always: All is in the same scroller). `Theme/Controls.xaml`
  `BodyScrollViewerStyle`: the ScrollContentPresenter now spans both columns, so the bar overlays the body's 18 px right
  padding (nothing is under it) and the pitch is exactly 96 with or without the bar. Side effect: the body content is
  now symmetric (18/18) instead of 18 left / 26 right while scrolling; also applies to the search results scroller.
- **Animation / popups:** the slide is vertical and the scale origin is the panel centre, so the left position needs
  nothing; the shadow window is already cut at the clear area (left edge now cut at 0, as with a left taskbar). Popups
  are kept inside the monitor by `PopupPlacement` (existing `Menu_NearTheLeftAndTopEdges_StaysInside`).
- **Tests:** `PanelPlacementTests` updated (804, left = gap, 75 %) plus `LeftAligned_ToTheClearArea_NotTheMonitor` and
  new height rows (rounding, 75 % capped where half would have fitted); `PanelNavigatorTests` 8-column cases (8 → 3 and
  3 → 8 scaling, row moves); `AccessibilityViewModelTests` expects 8 Pinned columns; `ThemeDictionaryTests`
  `BodyScroller_EightColumnGrid_96DipPitch_*` (verified it fails without the overlay: 95); `ScalingTests` real widths
  (tile label 86, Newly installed line 190). (Final counts below.)
- **Show all threshold 12 → 16 → 32** (DECISIONS 2026-10-18 points 5 and 6): `PinnedViewModel.CollapsedCount` = 32, up to
  four rows of 8. Threshold tests shifted to counts just over/under 32: `PinnedViewModelTests` (`Collapsed_ShowsTheFirst32_*`,
  `AtMost32_*`, `*NoLongerExceed32`), `PinnedDragTests` (`*CollapsedShowsTheFirst32`, hidden-tile and drop-on-no-tile
  cases), `AccessibilityViewModelTests` (layout with 34 pins shows 32).
- **No reserved rows:** the grid's `UniformGrid` has only `Columns="8"` (Rows unset), so it is ceil(count / 8) rows tall.
  To test the real template, the items panel moved from `PinnedView.xaml`'s resources to `Theme/Controls.xaml` as
  `PinnedGridPanel` (used by both the pinned grid and the open folder's grid). `ThemeDictionaryTests`
  `PinnedGridPanel_TakesOnlyTheRowsItsTilesFill` (1 → 1 row, 8 → 1, 9 → 2, 10 → 2, 32 → 4).
- **Review finding 1:** `BodyScroller_EightColumnGrid_96DipPitch_*` also asserts the grid's right edge + 4 (focus ring)
  ≤ the scrollbar's left edge (786 + 4 ≤ 796 while scrolling). Now uses the real `PinnedGridPanel` too.
- **~10 % wider (DECISIONS 2026-10-18 point 7, change made by the orchestrator):** max width 884 (8 × 106 + 36); default
  widths, comments and test expectations updated (`PanelPlacementTests`, `ThemeDictionaryTests` pitch 106 / grid 848,
  `ScalingTests` label 96, caption 216).
- **Descender finding (implementer):** the caption at 216 failed `ScalingTests` ("ink in the bottom row: clipped"). Probed
  by rendering each case with 8 DIPs of room above/below the line box: at 100/150/200 % no ink of tile labels, row names
  or captions lies outside the box; descenders end within a pixel of the box bottom (e.g. row name at 100 %: box bottom
  27.96 px, last ink row 27). So no real clipping and no style change; the old check rendered exactly the box height and
  tripped on the antialiased row the box edge runs through, and its string had "gjpqy" at the end, always trimmed off.
  `ScalingTests.LongText_IsCutWithAnEllipsis_AndNotClipped` now renders with room around the box (helper `Render`),
  fails only on ink in a pixel row wholly outside the box, and `LongName` starts with "ÉÅgjpqy"; it asserts the visible ink
  reaches as low as "gjpqy" and as high as "ÉÅ" rendered alone. Checked it catches real overflow: with a row name squeezed
  to LineHeight 12 (BlockLineHeight) it fails "ink ... above the line box: clipped" at all three scales.
- Results after these changes: build 0 warnings; `dotnet test` all pass, Core 402, app 816.
- **For the reviewer / Otto:** (1) Look at it live: tile labels are 86 DIPs wide now (were 98), so more names end in
  "…". (2) The scrollbar overlay change above.

### Current state
Step 1 (Scaffold) done and committed. Round-2 design received and adopted; PLAN.md rewritten for
full v1 (14 steps). The orchestrator runs the cycle autonomously (DECISIONS 2026-10-12).
Step 2 (Shortcut inventory) committed. Step 3 (Packaged apps) implemented and reviewed (approve
with fixes); REVIEW.md findings 1–3 fixed (4 was an orchestrator CLAUDE.md edit). Step 4 (State +
rules) implemented, including the scanner fix carried over from the step 3 re-review; reviewed
(approve with fixes) and all REVIEW.md findings fixed. Step 5 (Search) implemented and reviewed
(approve with fixes); REVIEW.md findings 1–3 fixed. Step 6 (Icons) implemented and reviewed (approve with fixes); REVIEW.md findings 1–7 fixed.
Step 7 (Resident host + system actions) implemented and reviewed (approve with fixes); REVIEW.md findings 1–5
addressed, committed. Step 8 (Panel shell + theme) committed. Step 9 (Pinned) implemented and reviewed (approve
with fixes); REVIEW.md findings 1 and 3 fixed (2 was an orchestrator DECISIONS/overrides edit), committed. Step 10
(Newly installed + All + search view) implemented and reviewed (approve with fixes); REVIEW.md findings 1-4 fixed,
committed. Step 11 (Popups) implemented and reviewed (approve with fixes); REVIEW.md findings 1-4 fixed (5 was a DECISIONS entry plus
a STATUS wording fix), committed. Step 12 (Drag and drop) implemented and reviewed (approve with fixes); REVIEW.md findings 1-3 fixed; committed (017ef06).
Step 13 (Keyboard + accessibility) implemented and reviewed (approve with fixes); REVIEW.md findings 1, 3, 4, 5 fixed (2 was a
DECISIONS entry); committed (5dd9838). Step 13b (Hide uninstallers) committed (a704bb2).
Step 14 (Launcher + install) implemented (the implementer session was cut off by a PC restart before it wrote STATUS;
the orchestrator verified the work on 2026-10-14 and wrote this up); reviewed (approve with fixes), REVIEW.md
findings 1-4 fixed, committed (f3e9602).
Step 15 (QA) done 2026-10-14: verdict **ship** (docs/QA.md: 45 PASS, 1 FAIL, 4 BLOCKED). The FAIL (Ink45/Ink42 contrast) is
fixed per DECISIONS 2026-10-14; Run as administrator for packaged apps is recorded as a known limitation. The BLOCKED
checks need Otto (QA.md "For Otto"). **v1 is complete pending Otto's hands-on checks.**
Otto's hands-on round started 2026-10-14 (installed for real); fixes are listed under "Hands-on fixes". Fixes 2-4 (fixed
panel height, drag feel, Ungroup) implemented 2026-10-14, not committed, ready for review; the installed copy is still the old build.

### Plan progress
| Step | State | Notes |
|------|-------|-------|
| 1 | done (2026-10-12) | Scaffold |
| 2 | done (2026-10-12) | Shortcut inventory in `src/OttoStart.Core/Inventory/` |
| 3 | review fixes done (2026-10-12), ready to commit | Packaged apps + merge + scan completeness; 101 tests pass (5 integration) |
| 4 | review fixes done (2026-10-12), ready to commit | State + rules in `src/OttoStart.Core/State/`; scanner root fix; `dismissedNew`; 286 tests pass (5 integration) |
| 5 | review fixes done (2026-10-12), ready to commit | Search in `src/OttoStart.Core/Search/`; 326 tests pass (5 integration) |
| 6 | review fixes done (2026-10-13), ready to commit | Icons in `src/OttoStart/Icons/`; new `tests/OttoStart.Tests`; 326 + 57 tests pass |
| 7 | review fixes done (2026-10-13), ready to commit | Host in `src/OttoStart/Host/`, actions in `src/OttoStart/Actions/`; 326 + 171 tests pass |
| 8 | implemented (2026-10-13), ready for review | Panel shell + theme in `src/OttoStart/{Panel,Theme,ViewModels}/`; 326 + 283 tests pass |
| 9 | review fixes done (2026-10-13), ready to commit | Pinned in `src/OttoStart/{ViewModels,Panel}/` (+ two step 8 fixes); 326 + 340 tests pass |
| 10 | review fixes done (2026-10-13), ready to commit | Newly installed, All, search view in `src/OttoStart/{ViewModels,Panel}/`; 326 + 372 tests pass |
| 11 | review fixes done (2026-10-13), ready to commit | Right-click menu, rename, power menu in `src/OttoStart/{Panel,ViewModels,Actions}/`; 326 + 499 tests pass |
| 12 | done (2026-10-13), committed (017ef06) | Drag and drop in `src/OttoStart/{ViewModels,Panel}/` + `AppModel.Drop`; 326 + 592 tests pass |
| 13 | done (2026-10-13), committed (5dd9838) | Focus model, outlines, UI Automation, high contrast in `src/OttoStart/{Panel,Theme,ViewModels}/`; 326 + 709 tests pass |
| 13b | done (2026-10-13) | Hide uninstallers; commit a704bb2 |
| 14 | done (2026-10-14), committed (f3e9602) | `src/OttoStartLauncher/`, `install/`, `Host/InstanceNames.cs`; 378 + 717 tests pass |
| 15 | done (2026-10-14) | QA: ship; contrast fix + 2 DECISIONS; For Otto checklist in docs/QA.md |

### Step 2 — what was built
- `Inventory/AppEntry` (record): `AppId`, `Name` (original name), `FolderName` (null = folderless),
  `InstallDate`, `ShortcutPath`, `TargetPath`, `Arguments`, `Url`, `IconPath`, `IconIndex`.
  Packaged apps (step 3) use the same record with the shortcut fields left null; step 3 may add
  fields it needs (e.g. install folder).
- `Inventory/AppInventory`: built from any sequence of `AppEntry`. Dedupes by appId (first entry
  wins), merges folders case-insensitively (first spelling names the folder and is written back
  into each entry's `FolderName`), exposes `Apps`, `Folders`, `FolderlessApps`, all sorted by name
  (current culture, ignore case). Folders exist only if they hold an app, so empty folders,
  folders of junk/corrupt files, and folders whose only app was a duplicate all disappear.
  Step 3 merges via `AppInventoryBuilder.Merge` (see below).
- `Inventory/AppIds`: `ForTarget` (expand env vars, `Path.GetFullPath`, trim quotes and trailing
  separators, **lower-case**, then `" " + trimmed args` if any), `ForShortcutPath` (lower-cased path
  relative to the root, e.g. `office\word.lnk`), `ForUrl`, and `AppIds.Comparer`
  (`OrdinalIgnoreCase`). Later steps must use `AppIds.Comparer` for every appId set/dictionary
  (state.json keys, launched set) — the args part keeps its case.
- `Inventory/StartMenuScanner`: `new StartMenuScanner()` scans `CommonPrograms` then `Programs`;
  `new StartMenuScanner(roots)` scans any folders (tests use temp dirs). Earlier roots win on
  duplicate appIds. Missing roots are ignored. Read-only.
- `Inventory/ShortcutReader` (internal): `.lnk` via `IShellLinkW` + `IPersistFile.Load(STGM_READ)`
  + `IShellLinkDataList`; `.url` via a tiny INI parse; display names via `IShellItem`.
- `Interop/`: `IShellLinkW`, `IShellLinkDataList`, `IShellItem`, `ShellLink` coclass, `ShellNative`.
- Core csproj: `InternalsVisibleTo OttoStart.Core.Tests` (the test helper creates .lnk fixtures with
  the same interop types). `ScaffoldTests.cs` deleted.

### Step 2 — decisions (implementer)
- **COM interop: built-in `[ComImport]`, not source-generated ComWrappers.** Built-in COM is fully
  supported on Windows in .NET 10, needs no `CoCreateInstance`/`StrategyBasedComWrappers` plumbing,
  and we neither trim nor AOT-compile. Revisit only if the app is ever published trimmed/AOT.
  `SHCreateItemFromParsingName` uses `DllImport` because `LibraryImport` cannot marshal built-in
  COM interfaces. CLSID_ShellLink is ThreadingModel=Both, so the scan works on MTA/thread-pool threads.
- **Never call `IShellLink::Resolve`** (it can rewrite the .lnk). Only `Load` with `STGM_READ`.
  A test snapshots every fixture file (path, last-write time, SHA-256) before and after a scan.
- **MSI-advertised shortcuts** are detected by `SLDF_HAS_DARWINID` and get no target (their
  `GetPath` returns the installer's icon file, not the app), so their appId is the relative .lnk
  path. `GetPath` is not called on them (avoids any MSI resolution). Shell-item shortcuts with no
  file-system path (e.g. File Explorer, Run, Control Panel, WSL on this machine) also use the
  relative path. A link with no path, no ID list, and no Darwin ID (e.g. a zero-byte .lnk, which
  `Load` accepts as an empty link) is skipped as unlaunchable.
- **Targets that no longer exist are kept** (no existence check): checking would be slow for network
  targets and Windows' own menu shows them too.
- **Names come from the shell display name** (`IShellItem::GetDisplayName(SIGDN_NORMALDISPLAY)`),
  not the raw file name, so desktop.ini `LocalizedFileNames`/`LocalizedResourceName` apply — on this
  English machine `dfrgui.lnk` shows as "Defragment and Optimize Drives" and the "Administrative
  Tools" / "System Tools" folders show as "Windows Tools" / "Windows System", matching Windows.
  Folder merging uses the display name. If the shell cannot name the path (missing, inaccessible,
  or a name it parses differently, e.g. a folder with a trailing space), the name falls back to the
  file name without extension / the folder name as written on disk.
- **File types** (DECISIONS 2026-10-12, "Which Start Menu files count as apps"): `.lnk` included.
  `.url` included only for app-protocol schemes; `StartMenuScanner.IsAppUrl` excludes `http`,
  `https`, `file`, `ftp`, `mailto`, `news` (case-insensitive), plus URLs with no valid scheme and
  drive-letter paths such as `C:\manual.pdf`. A `.url` app has `Url` set and `AppId` = the URL.
  Everything else is ignored: desktop.ini, .txt, .chm, .pdf, bare .exe, `.appref-ms`.
- **One bad file never aborts a scan.** `ScanRoot` wraps each file in a catch for `IOException`,
  `UnauthorizedAccessException`, `COMException`, and `ArgumentException`. (Superseded in step 3: a
  root that disappears during listing now makes the scan *incomplete* — see "Scan completeness".) A file deleted between being read and being dated is
  skipped (`File.GetCreationTimeUtc` returns 1601-01-01 for a missing file rather than throwing).
- **Enumeration** uses `AttributesToSkip = None`: folders customized by desktop.ini carry the System
  attribute and the default options would skip them. Hidden .lnk files are therefore included.
  Inaccessible folders are skipped; recursion depth is capped at 32.
- **Install date** = .lnk/.url creation time (UTC `DateTimeOffset`). `TargetPath`/`IconPath` are
  returned with env vars expanded; the appId alone is lower-cased.

### Step 3 — what was built
- **API approach: COM for shell:AppsFolder, C#/WinRT for package data.** All three projects now
  target `net10.0-windows10.0.19041.0` (DECISIONS 2026-10-12, "All projects target
  net10.0-windows10.0.19041.0"). AppsFolder is the one source that lists apps the way Start does (it
  already hides AppListEntry="none" apps and has no framework packages), and plain COM
  (`SHGetKnownFolderItem(FOLDERID_AppsFolder)` + `BHID_EnumItems` → `IEnumShellItems`) reads it with
  no extra dependency, matching step 2's interop style. `Package.InstalledDate` has no Win32/COM
  equivalent, so packages come from
  `PackageManager.FindPackagesForUserWithPackageTypes("", PackageTypes.Main)` (current user, no
  elevation). Both work on MTA/thread-pool threads.
- `Inventory/IPackagedAppSource`: raw data only — `GetAppsFolderItems()` → `AppsFolderItem(ParsingName,
  DisplayName)`, `GetPackages()` → `PackageInfo(FamilyName, InstalledDate, InstallFolder)`.
  `WindowsPackagedAppSource` is the real one (never throws; on failure returns what it read).
  Tests use `FakePackagedAppSource`.
- `Inventory/PackagedAppScanner`: the join, unit-tested with fakes. An AppsFolder item is a packaged
  app only if its parsing name is `Family!App` **and** `Family` is an installed main package
  (case-insensitive). Desktop entries (paths, `{KNOWNFOLDERID}\x.exe`, desktop AUMIDs such as
  `Chrome` or `Microsoft.Windows.Explorer`, URLs) are dropped. One entry per AUMID; if a family has
  two registered versions, the newer `InstalledDate` wins. Name = AppsFolder display name (localized,
  as Start shows it); a blank name falls back to the app part of the AUMID.
- `AppEntry` gained `IsPackaged`, `AppUserModelId` (packaged: = AppId; shortcuts: the .lnk's
  `System.AppUserModel.ID`, if any) and `InstallFolder` (packaged only, `Package.InstalledPath`).
  Packaged entries: `AppId` = AUMID, `FolderName` null, shortcut fields null.
- `ShortcutReader.ReadLink` also reads `PKEY_AppUserModel_ID` through the loaded link's
  `IPropertyStore` (GetValue only; a test checks the .lnk bytes are unchanged). New interop:
  `IEnumShellItems`, `IPropertyStore`, `PropertyKey`, `PropVariant`, `SHGetKnownFolderItem`,
  `PropVariantClear`. The fixture's `CreateLink` can write an AUMID into temp-dir links.
- `Inventory/AppInventoryBuilder`: `Merge(shortcutApps, packagedApps)` and `ScanAll()` (both Start
  Menu folders + packaged apps on this machine). Step 7 should call `ScanAll()` off the UI thread.
- Tests: `PackagedAppScannerTests` and `AppInventoryBuilderTests` (fakes), plus
  `PackagedAppsIntegrationTests` (`[Trait("Category", "Integration")]`, real machine, read-only):
  Settings, Calculator, and Terminal (if installed) each appear exactly once, by AUMID and by name;
  every packaged entry is unique and belongs to a package (revised in the review fixes below). They
  run by default; skip them with `dotnet test --filter "Category!=Integration"`.

### Step 3 — decisions (implementer)
- **Dedupe: when a .lnk's AUMID equals a packaged app's AUMID, the packaged entry is kept and the
  .lnk dropped, but the packaged entry takes the .lnk's Start Menu folder** (the first such .lnk that
  is in a folder). Why: the plan makes the AUMID the appId of packaged apps (pins and renames stay
  stable if the .lnk later disappears), the package has the real install date and install folder,
  and the plan launches packaged apps through `IApplicationActivationManager`. Keeping the folder
  preserves the on-disk folder layout (overrides #2). A .lnk with a desktop AUMID (Chrome, Office,
  Firefox, ...) is never merged: only AUMIDs in the packaged list match. On this machine no .lnk
  carries a packaged AUMID (every AUMID-bearing link has a desktop AUMID), so the rule is
  exercised only by unit tests today.
- `PackageTypes.Main`, plus an explicit skip of `IsFramework` / `IsResourcePackage` / `IsBundle`.
  Apps with AppListEntry="none" have no AppsFolder item, so nothing extra is needed for them.
- `InstallFolder` uses `Package.InstalledPath` (string), not `InstalledLocation` (a StorageFolder).

### Step 3 — review fixes (2026-10-12)
- **Scan completeness (finding 1), both scans.** `AppInventory.IsComplete` (new ctor parameter,
  default true) and a new `ScanResult<T>(Items, IsComplete)` record. **Contract for step 4/7:** when
  `IsComplete` is false the items are only what was read, so an appId missing from the result may
  still be installed: skip uninstall cleanup (pins, renames, launched, firstSeen) for it.
  - Packaged: `IPackagedAppSource` methods now return `ScanResult<T>`. `WindowsPackagedAppSource`
    marks a result incomplete if the package query throws, a single package can't be read
    (mid-update), AppsFolder can't be opened, `IEnumShellItems.Next` returns a failure HRESULT, or
    one AppsFolder item can't be named. `PackagedAppScanner.Scan()` returns `ScanResult<AppEntry>`,
    incomplete if either input was; the partial apps are still returned (useful on first run).
  - Start Menu: `StartMenuScanner.Scan()` sets `IsComplete` false when listing a root throws
    `IOException`/`UnauthorizedAccessException` (root vanished or became unreadable mid-listing), and
    keeps the files listed so far. A root that doesn't exist is complete and empty. An unreadable
    shortcut file, and a subfolder that is always inaccessible (`IgnoreInaccessible`, consistent on
    every scan), still count as complete. An internal ctor takes a fake file lister for tests.
  - `AppInventoryBuilder.Scan(StartMenuScanner, PackagedAppScanner)` (used by `ScanAll()`) is complete
    only if both scans are; `Merge(..., isComplete)` carries the flag.
  - Tests: incomplete package query (partial and empty), broken AppsFolder enumeration, empty-but-
    complete source, root failing mid-listing (3 exception types, partial kept), missing root and a
    corrupt .lnk stay complete, and the four completeness combinations through `AppInventoryBuilder.Scan`.
- **Integration tests (finding 2):** Settings is found by AUMID and its name compared to the found
  entry's own name (no English assumption); Calculator and Terminal are checked only if their package
  is installed. New `Scan_IsComplete` test on the real machine.
- **Runtime skip (finding 3): `Xunit.SkippableFact` 1.5.85** (`[SkippableFact]` + `Skip.IfNot`),
  chosen over upgrading to xunit v3 to keep the change to one package reference and two attributes.
  A missing optional app is now reported as Skipped (verified by temporarily pointing the Terminal
  check at a non-existent family: "Passed 4, Skipped 1"). Note: CLAUDE.md conventions name
  `[Fact]`/`[Theory]`; `[SkippableFact]` is used only for these optional-app integration checks.

### Step 3 — timing (this machine, Release build, warm)
- Packaged apps: ~0.5 s — AppsFolder enumeration 0.34–0.43 s (253 items), package query 0.13 s
  (127 main packages; 48 packaged apps kept). First call in a process (JIT + WinRT activation):
  ~0.72 s.
- `ScanAll()` (Start Menu + packaged, sequential): 1.35–1.49 s → 248 apps (200 shortcut + 48
  packaged), 39 folders. Reading the .lnk AUMID did not measurably slow the Start Menu scan (~1.0 s).
  The two scans are independent and could run in parallel in step 7 if start-up time matters.

### Step 4 — what was built
All in `src/OttoStart.Core/State/` (namespace `OttoStart.Core.State`); tests in
`tests/OttoStart.Core.Tests/State/`.
- **`StartState`**: the saved state and every rule. Read-only views `Pinned`, `Renames`, `Launched`,
  `FirstSeen`, `MissingSince`, all keyed with `AppIds.Comparer`. **Threading:** not thread-safe.
  The UI thread owns it and makes every call (scan off-thread, then `Reconcile` on the UI thread).
  Every mutator returns whether something changed; save after every change.
  - Pinned model: immutable records `PinnedApp(Key, AppId)` / `PinnedFolder(Key, Name, Items)`
    (`PinnedEntry` base). Keys are GUIDs saved in state.json.
  - `Pin` (append; no-op if pinned anywhere), `Unpin` (top level and inside folders, then cleanup),
    `UnpinFolder` (the folder and its apps), `IsPinned`, `FindEntry`.
  - Drag: `PositionFor(relativeX, canMerge)` (28/44/28 zones; 50% split when merge isn't allowed),
    `CanMerge(DragSource, targetKey)` (folders never; not into the app's own folder; not onto itself),
    `Drop(DragSource, targetKey, DropPosition)` → `DropResult(Applied, CreatedFolderKey)`. The UI opens
    `CreatedFolderKey` and shows the "Folder created" hint. `DragSource.FromGrid(key)` /
    `FromFolder(folderKey, appId)`. An app dragged out of a folder gets a new key.
  - Cleanup after every change (and on load): folder with 1 app → that app (new key) in the same
    spot, 0 → removed, apps only in folders, an appId pinned at most once (first wins), unique keys.
  - Rename: `RenameApp(appId, originalName, text)`, `ResetRename`, `RenameFolder(key, text)` →
    `RenameResult` (Changed / Unchanged / TooLong / NotFound). `DisplayName(app)` /
    `DisplayName(appId, originalName)` is the shared helper for the UI and search (step 5).
    `HasRename` drives the Reset button.
  - `MarkLaunched` / `IsLaunched`. `DismissedNew`: appIds ever pinned (see decisions).
  - `Reconcile(AppInventory, TimeProvider)` → `ReconcileResult(Changed, Purged)`; see decisions below.
  - `VisiblePinned(inventory)`: the grid with apps not in the current inventory hidden.
  - Newly installed: `NewlyInstalled(inventory, clock)` → `NewlyInstalledApp(App, FirstSeen, DaysAgo,
    DateText)`, newest first; `IsNew(app, clock)` (also for the All list's "New" tag);
    `DaysAgo(firstSeen, clock)` (local calendar days in `clock.LocalTimeZone`, never negative);
    `InstalledText(days)`.
- **Clock:** `System.TimeProvider` (`GetUtcNow()` + `LocalTimeZone`); tests use `FakeClock`. The app
  passes `TimeProvider.System`.
- **`StateStore(path, clock)`**: `DefaultPath` = `%LOCALAPPDATA%\OttoStart\state.json`. `Load()` never
  throws → `StateLoadResult(State, Status, BackupPath)`; `Save(state)` → bool, never throws for I/O.
  `StateJson` (internal) reads and writes the format.
- `AppInventory` gained `Contains(appId)` and `Find(appId)` (dictionary lookup, `AppIds.Comparer`).
- **Scanner fix (step 3 re-review, finding 1):** `StartMenuScanner.RootExists` probes the root with a
  non-recursive listing that does *not* ignore access errors. Only "not found" with an existing parent
  folder is complete and empty; access denied, an offline share, a missing drive or parent, or a file
  in the root's place all throw, so the scan is incomplete. The old code had a second hole: the
  recursive listing uses `IgnoreInaccessible`, which silently returns nothing for an unreadable
  *root*. New tests: missing parent, a root that is a file, a root with a deny ACE (all three fail on
  the old logic, verified), and `RootExists` directly.

### Step 4 — decisions (implementer)
- **state.json format:** the schema minus `allFoldersOpen`, plus `dismissedNew` (appId array) and
  `firstSeen` and `missingSince` (appId → ISO 8601 timestamp, written in UTC). `version` stays 1 (the additions are additive).
  Output is indented; dictionary keys and `launched` are sorted for stable diffs.
- **Tolerant loading:** within a version-1 file, bad single entries are dropped or repaired (unknown
  `type`, non-string or blank appIds, nested folders in `items`, a missing or invalid `key` → new GUID,
  blank or overlong renames, unparseable dates, a blank folder name → "Folder", >64 → cut), then the
  usual cleanup runs. A UTF-8 BOM, comments and trailing commas are accepted. Unknown top-level
  properties (e.g. an old `allFoldersOpen`) are ignored and dropped on the next save.
- **Corrupt file** (not JSON, not an object, no integer `version` ≥ 1, or a top-level property of the
  wrong type) and **newer version** (`version` > 1): the file is *moved* to
  `state.json.bad-<yyyyMMdd-HHmmss UTC>` (`-2`, `-3`, ... if taken) and the state starts empty;
  status `Corrupt` / `NewerVersion`. If the file can't be read (locked or denied) or can't be moved
  aside: status `Unreadable`, and **saving is disabled until a later Load reads the file** (review fix 6) (`CanSave` false) so the file
  is never overwritten unseen. Nothing is shown to the user; step 7 logs the load status to
  `%LOCALAPPDATA%\OttoStart\log.txt` (DECISIONS "Step 4 product details").
- **Atomic save:** superseded by the review fixes below (single `File.Move(..., overwrite: true)`).
- **Missing = not in the current inventory.** UI queries (`VisiblePinned`, `NewlyInstalled`) hide any
  appId that is not in the latest scan, complete or not; `missingSince` only drives the purge. A pinned
  folder whose apps are partly hidden keeps its key and shows the rest, **even when only one app is
  visible** (the saved folder still has 2+ apps, so it isn't collapsed; confirmed in DECISIONS "Step 4
  product details"). A fully hidden folder is hidden.
- **Reconcile:** firstSeen = min(install date, now), set from complete *and* incomplete scans (what a
  scan found is really there); an app found by any scan loses its `missingSince`. Complete scans only:
  every other known appId (keys of firstSeen, renames, launched, missingSince, and pinned apps) gets
  `missingSince = now` if unset; when `now − missingSince ≥ 24 h` the app is purged (pins + folder
  cleanup, rename, launched, firstSeen, missingSince). A purge needs a complete scan at that moment;
  an incomplete scan never starts, advances, or performs one. The grace period also covers the step 3
  review's finding 2 (a .lnk briefly unreadable during an update).
- **Rename:** the "same as original" check is exact (ordinal), like the prototype's `===`; changing
  only the case is a real rename. Length is counted in Unicode code points (as JSON Schema's
  `maxLength`). Over 64 → `TooLong` and nothing changes (the UI should set the TextBox `MaxLength` to
  64). Renaming a folder to its current name is `Unchanged`.
- **Newly installed: pinning dismisses an app for good** (DECISIONS 2026-10-12 "Step 4 product
  details", replacing my first version, which re-evaluated pins live). `Pin` adds the appId to
  `dismissedNew`; `IsNew`/`NewlyInstalled` exclude it, so unpinning (directly, or by unpinning its
  folder) doesn't bring it back. `Pin` is the only way an app enters the grid; drops and merges only
  move apps that are already pinned, so they need no extra handling. On load, every pinned appId is
  added to `dismissedNew` too (older or hand-written files). It is purged with the rest of the app's
  state and counts as "known" for `missingSince`. Ties on first-seen time sort by display name. Before an app's
  first `Reconcile`, its first-seen falls back to min(install date, now).
- `Drop` is `NotApplied` (nothing changes) for an unknown source or target, dropping onto itself, a
  forbidden merge, or a folder source whose app isn't in that folder. A drop that leaves the order
  unchanged (e.g. before the next tile) still reports `Applied`.
- When a folder collapses to its one app, the app gets a **new** key (as the prototype's
  `normalize`); the UI should close an open folder whose key no longer exists.

### Step 4 — review fixes (2026-10-12)
All seven REVIEW.md findings, plus the step 7 note:
1. **Default roots:** `DefaultRoots()` uses `SpecialFolderOption.DoNotVerify`, so an unverifiable
   folder (e.g. redirected to an offline share) reaches `RootExists` instead of coming back as "".
   Blank roots are no longer filtered out: a blank root makes the scan incomplete. Tests: blank and
   whitespace roots.
2. **Save never deletes the only copy:** the temp file is renamed over state.json in one step,
   `File.Move(temp, path, overwrite: true)` (`MoveFileEx` + `REPLACE_EXISTING`); `File.Replace` and
   the exists/move branch are gone. On failure the temp file is deleted only while state.json exists.
   `Load` recovers from `state.json.tmp` when state.json is missing and the temp file parses (new
   status `RecoveredFromTemp`; the temp file is moved into place). A temp file that doesn't parse, or
   a stale one next to an existing state.json, is ignored. Tests: recovery, garbage temp, stale temp,
   and a failed save with no state.json (a folder in the way) keeping the temp file.
3. **Load never throws:** `InvalidOperationException` (e.g. an escaped lone surrogate in a string or
   property name) and `ArgumentException` (decoder failures) are treated like `JsonException`:
   `Corrupt`, file moved aside. Tests: four lone-surrogate cases in the corrupt theory, invalid UTF-8.
4. **Unpaired surrogates:** `StartState` rejects appIds that are not valid UTF-16 at every entry point
   (`Pin` → false, `RenameApp` → new `RenameResult.Invalid`, `MarkLaunched` → false, `Reconcile`
   skips them — no firstSeen/missingSince — and the constructor drops them). App and folder names
   with an unpaired surrogate are `Invalid` too. Such an app can still be shown and launched; nothing
   about it is saved. (Test note: xUnit `[InlineData]` strings pass through UTF-8 metadata, which
   replaces a lone surrogate with U+FFFD, so those test strings are built in code.)
5. **Probe/listing window:** after listing a root, `ScanRoot` calls `RootExists` again; if the root is
   gone or unreadable now, the scan is incomplete. Tests: deny ACE applied during listing; root
   deleted during listing.
6. **Locked state.json:** `Load` tries 5 times, 250 ms apart (about 1 s). If it is still
   `Unreadable`, saving stays disabled, but **only until a later `Load` reads the file**, which
   re-enables saving. `Save` itself never re-reads or overwrites: the session's state was built on an
   empty placeholder, so writing it would replace the user's real state. **Step 7:** when `Load`
   returns `Unreadable`, log it and call `Load` again later (e.g. on the next menu open, or after a
   `Save` returns false while `CanSave` is false), then adopt the returned state. Tests: a lock
   released during the retries loads; a later `Load` after the lock is gone re-enables saving and
   keeps the file's contents. `RetryDelay` is internal (tests shorten it).
7. **Tests added:** the above, plus a mixed random walk (pin, unpin, unpin folder, drops, and
   complete/incomplete reconciles with installs/uninstalls over time, 3 seeds × 3000 steps; checks
   every invariant incl. pinned ⊆ dismissedNew), a clock that moves backwards after `missingSince`
   (only delays the purge), and non-ASCII appIds round-tripping through save/load.
- **`AppInventory.Empty` → `AppInventory.NotScanned`, which is incomplete**, so a "no scan yet"
  placeholder can never start the grace period (test added). The constructor's `isComplete`
  parameter no longer has a default: a complete inventory, empty or not, is built explicitly with
  `isComplete: true`. All callers and tests updated.

### Step 5 — what was built
In `src/OttoStart.Core/Search/` (namespace `OttoStart.Core.Search`); tests in
`tests/OttoStart.Core.Tests/Search/AppSearchTests.cs` (40 cases, incl. tr-TR and ligature/soft-hyphen
  cases from the review).
- **`AppSearch`** (static): `Search(query, AppInventory, StartState)` → `IReadOnlyList<SearchResult>`;
  `NormalizeQuery(query)` (`string.Trim()`, null when blank) and `IsSearch(query)` (the UI switches to
  the search view when true); `CountText(count)` → "No apps found" / "1 app" / "N apps" (the UI
  upper-cases it); `NoFolderName` = "Apps".
- **`SearchResult(App, DisplayName, FolderName)`**: display name via `StartState.DisplayName`; folder
  line = `AppEntry.FolderName` or "Apps" (folderless and packaged apps).
- Searches `inventory.Apps` only — every app the All list shows, packaged apps included. Apps hidden
  as missing (state for an appId not in the current inventory: pins, renames) are never found, by
  either name. The inventory is already unique by appId (`AppIds.Comparer`), so each app appears once,
  also when it matches on both names. Folder names and appIds are not searched.
- Threading: UI thread, like every `StartState` query.

### Step 5 — decisions (implementer)
- **Matching:** `CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, query, CompareOptions.IgnoreCase)`
  on the display name, and on the original name when the app is renamed (review fix 1: the
  current culture broke English names under tr-TR, where "int" did not find "Internet Explorer").
  It is case-insensitive; **accents and full-/half-width forms stay significant** ("cafe" does not
  find "Café"; "CAFÉ" does). Being a linguistic (ICU) comparison, it also treats ligatures as their
  letters ("fi" finds "\uFB01le") and skips ignorable characters such as a soft hyphen ("notepad" finds
  "Note\u00ADpad"); the prototype's `toLowerCase().includes()` does neither — harmless. Why not
  ignore accents: the spec says "case-insensitive", and this is the simplest rule to predict.
  Easy to change later (`AppSearch.MatchOptions`). The A→Z sort stays current-culture, like the
  All list.
- **A query of only collation-ignorable characters** (e.g. a lone zero-width space, which `Trim` keeps)
  is a search (`IsSearch` true) but matches nothing — culture-aware `IndexOf` would otherwise match
  every name.
- **Order (spec leaves it open):** apps whose display name **or original name** starts with the query
  first, then the other matches; within each group A→Z by display name (current culture, ignore case),
  then by folder line, then by appId — fully deterministic, independent of inventory order.
  "Starts with" = `IndexOf` returns 0.
- Measurement (this machine, Release, warm, real `ScanAll()` inventory of 248 apps, 10 renamed,
  20 000 runs each): ASCII queries 17–51 µs per search ("s": 149 results, 51 µs, ~15 KB allocated;
  "co": 33 results, 24 µs; no match: 22 µs, 64 B). A non-ASCII query ("é") takes the slower ICU path:
  ~210 µs. All well under 1 ms. Allocation is the result list/records only. Scratch benchmark not in
  the repo.

### Step 6 — what was built
In `src/OttoStart/Icons/` (namespace `OttoStart.Icons`) and `src/OttoStart/Interop/` (app-side COM/GDI
interop: `IShellItemImageFactory`, `NativeMethods`; Core's interop is internal and stays there).
- **`IconCache`** (public, UI thread): `Get(AppEntry, int pixelSize)` / `Get(app, dipSize, dpiScale)`
  returns at once the cached **`AppIcon`** for appId + pixel size (`AppIds.Comparer`), queueing the load
  the first time. `PixelSize(dip, scale)` = ceil(dip × scale). `DipSizes` = 11/24/28/32/34 (11 = mini preview cells). `Refresh(app)`
  reloads every cached size of an app (keeps the old image until the new one is ready; only the newest
  load is applied), `Remove(appId)` drops it. `Dispose` cancels pending work (review fix 4).
  Workers: `DefaultWorkerCount` = half the logical processors, clamped to 1..4 (4 here), dedicated
  background **STA** threads draining a `BlockingCollection`. Results are applied with
  `Dispatcher.BeginInvoke(DispatcherPriority.Background)` on the dispatcher passed to the constructor,
  so input and rendering win over icon updates and the UI thread only sets the property. COM objects
  are released on the worker (`FinalReleaseComObject`), never left to the finalizer.
- **`AppIcon`** (INotifyPropertyChanged): `Image` (null while loading: the UI shows the placeholder,
  a rounded square in Fill10 `#1AFFFFFF`; the placeholder itself is XAML for steps 8–10), `IsLoaded`,
  `IsFallback`, `AppId`, `PixelSize`. Bind an `Image` element with explicit DIP Width/Height and
  `RenderOptions.BitmapScalingMode="HighQuality"`: the bitmap can be slightly larger or smaller than the
  request (see below).
- **DPI (for step 8):** the API takes a pixel size, so a per-monitor DPI change is just a `Get` with the
  new size (new `AppIcon` objects; rebind). Old sizes stay cached (a few KB each).
- **`IconExtractor`** (internal): `SHCreateItemFromParsingName(path, IID_IShellItemImageFactory)` on the
  `.lnk`/`.url` file itself, or on `shell:AppsFolder\<AUMID>` for packaged apps, then `GetImage`. The
  HBITMAP is copied with `GetDIBits` (32bpp, negative height = top-down) and always `DeleteObject`ed.
  Failure (missing or zero-byte .lnk, unknown AUMID, any COM error) gives the shell's generic application
  icon (`SHGetStockIconInfo(SIID_APPLICATION)` + `SHDefExtractIconW` at the pixel size), cached per
  size. Never throws. The dump's failure check confirms all three cases get the generic icon.
- **`PackagedLogo`** (internal): see "Light-theme logos" below.
- **`IconDump`** + `App.OnStartup`: hidden `OttoStart.exe --icon-dump <dir> [--scale <s>] [--workers <n>]`
  scans the inventory, loads every icon at the four sizes × scale through `IconCache`, writes each as a
  PNG (`<dir>/<px>/NNN-name.png`), contact sheets on `#151B26` magnified 3× nearest-neighbour
  (`sheet-<px>-pN.png`), the generic icon, a failure check, and `timing.txt`, then exits. Writes only to
  `<dir>`. `App.xaml` lost `StartupUri`; `OnStartup` shows `MainWindow` itself when there is no switch.

### Step 6 — decisions and findings (implementer)
- **Flags: `SIIGBF_RESIZETOFIT | SIIGBF_ICONONLY` for both kinds.** ICONONLY so a shortcut never
  yields a thumbnail of its target. The shell item's image has **no shortcut-arrow overlay** (checked).
  `SIIGBF_ICONBACKGROUND` for packaged apps was tried and rejected: it puts every logo on a Windows 10
  style accent-blue plate. Without it, unplated logos are transparent; apps that only ship a plated
  logo (HP Smart's blue square, Lenovo Vantage's red "L") keep their own plate, as Start shows them.
  `SIIGBF_SCALEUP` makes no difference to the framing problem below.
- **Alpha: the shell is not consistent.** Most icons come back with **straight** alpha (colour bytes
  above alpha, up to 254 over), so reading them as premultiplied would give light halos; a few (e.g.
  "Captain of Industry": 1091 partial-alpha pixels, not one colour byte above alpha) are
  **premultiplied**. `IconExtractor.FormatOf` checks every pixel: any colour byte > alpha → `Bgra32`,
  otherwise `Pbgra32` (for opaque, black or dark icons the two read the same or nearly so); an all-zero
  alpha channel → `Bgr32` (opaque). Verified with zoomed composites on `#151B26` and on white: no black
  boxes, no dark or light fringes.
- **Per-size extraction, not one big bitmap scaled down.** Compared the 24/28/32/34 px icons with the
  68 px icon scaled down by WPF (HighQuality): per-size is visibly crisper for legacy icons that have
  hand-made 24/32 px frames, and the big bitmap hit the framing problem below for 26 apps. Cost is low
  (~6 ms/icon warm, all in the background).
- **Framing problem (high DPI).** When the request is larger than the icon's largest frame (legacy .ico
  with 48 px max: PuTTY, Pageant, Magnifier.lnk, TI tools, several "Uninstall" links; 26 apps here),
  the shell returns the small icon centred inside a thin grey frame (light edge up to ~96 px, darker with
  a white inner ring above). It only happens from 150 % scaling up (34 × 1.5 = 51 px).
  `IconExtractor.IsFramed` recognises the frame (a uniform faint grey 1px edge, checked per side; a dark
  edge only counts with the white inner ring, so a real icon's dark drop-shadow edge, such as TI
  Connect's at 48 px, is not mistaken for it) and re-requests 48, 32, 16 until unframed. The `AppIcon`
  then holds a 48 px bitmap for a 51–119 px slot and WPF scales it up, as Start does. Checked at scales
  1, 1.25, 1.5, 2, 2.5, 3, 3.5: the same 26 apps at every size from 51 to 119 px, none at 100–125 %;
  the raw images of the detected apps I inspected were all really framed (no false positives). Above
  ~200 px another frame style appears (not needed: 34 DIP × 3.5 = 119 px).
- **Light-theme logos (packaged apps).** This machine runs Windows in light mode
  (`SystemUsesLightTheme` = 1). The shell then returns the `altform-lightunplated` logo, drawn for a
  light background; ChatGPT's is black and nearly invisible on `#151B26`. About 40 installed packages
  ship such a variant. `PackagedLogo` reads the app's `Square44x44Logo` from `AppxManifest.xml` (cached
  per install folder + app id) and, **only if a `*altform-lightunplated*` sibling exists**, loads the
  dark-theme `<base>.targetsize-N_altform-unplated.<ext>` (smallest N ≥ the request, else the largest)
  from the logo's folder or a language subfolder (current UI language first), at 96 DPI, Pbgra32,
  frozen. Anything else (no light variant, other naming such as `scale-200` only, any read error) falls
  back to the shell. Result: ChatGPT and Endel are white on the panel; colourful logos (Calculator,
  Photos, Paint) are unchanged. It does not depend on the Windows theme (the panel is always dark), so a
  theme change needs no refresh. MRT (`Windows.ApplicationModel.Resources.Core.ResourceManager`) would
  resolve qualifiers properly but throws in an unpackaged process, so files are matched by name.
- **Tests:** see "Step 6 — review fixes" (new `tests/OttoStart.Tests` project).

### Step 6 — review fixes (2026-10-13)
All seven REVIEW.md findings:
1. **Never throws, never stuck on the placeholder.** `PackagedLogo.TryLoadDark` is called inside
   `TryExtract`'s `try`; both, and `TryGenericIcon`, now catch every exception (a decoder can throw
   `OverflowException` etc.), so a bad logo falls through to the shell image, then the generic icon.
   The worker no longer applies `null`: whenever extraction yields nothing, *or* throws, it uses the
   generic icon (`IsFallback` true).
2. **Logo path containment.** `PackagedLogo.ContainedPath` rejects rooted logo values (absolute, UNC,
   `\x`, `C:x`) and anything that resolves outside `GetFullPath(installFolder) + "\"` (e.g. `..\`).
   `IsLocalFolder` rejects a non-fully-qualified, UNC, `//` or `\\?\` install folder before any
   file-system call (manifest read included), so a crafted manifest can't reach SMB.
3. **Limits.** Logo files over 1 MB (`MaxFileBytes`) are skipped; the frame header is read with
   `BitmapCacheOption.None` and anything wider or taller than 1024 px (`MaxPixels`) is skipped before
   any pixels are decoded. Both fall back to the shell image.
4. **Dispose** cancels a `CancellationTokenSource`: workers stop taking items
   (`GetConsumingEnumerable(token)`), queued loads are abandoned, no result is posted after Dispose, and
   the joins share a 0.5 s budget. Idempotent. (Test: 2000 queued, Dispose < 1 s, < 100 loaded.)
5. **Refresh coalesced.** `AppIcon` keeps the request version in an `Interlocked`/`Volatile` field; the
   worker skips a dequeued item whose version is already stale, so a burst of N refreshes costs one
   extraction per size. The UI-side check stays as a second guard.
6. **Tests: new `tests/OttoStart.Tests`** (xUnit, `UseWPF`, references the app; the app has
   `InternalsVisibleTo OttoStart.Tests`). Chosen over moving code to Core: it's one csproj, no code
   moves, and it can also test `IconCache` with a real dispatcher. 57 tests: `FormatOf` (straight,
   premultiplied, no alpha), `IsFramed` (light edge, light edge touching the icon, dark edge + white
   ring, TI-style dark shadow, plain icon, coloured or uneven edge, tiny image), `TryExtract` failure
   cases and the generic icon, `PackagedLogo` (size choice, no light variant, other qualifiers,
   qualifier order/case, language subfolder, `/` separators, unknown app, `..` escapes, absolute logo,
   a `ContainedPath` theory incl. UNC/`\\?\`/drive-relative, UNC install folder, >1 MB file, >1024 px
   image, corrupt PNG, broken manifest), and `IconCache` (fallback on a broken app, change
   notifications on the UI thread, Refresh ×5 → one applied load, Dispose, `PixelSize`). Fixtures use
   temp dirs under `%TEMP%\OttoStartTests`. CLAUDE.md layout and test conventions updated.
   Observation: a zero-byte .lnk gets the shell's blank-file icon on an MTA thread but fails on the
   STA workers (→ generic icon); the test accepts either.
7. **Mini preview cells:** `DipSizes` = 11/24/28/32/34 (11 = (34 − 2 border − 8 padding − 2 gap) / 2).
   The dump covers it: at 11 px all 248 icons load (shell-scaled from the 16 px frame, recognisable);
   17 px at 150 %. ~0.4–0.5 s extra background work with 4 workers.
Re-verified: `dotnet build` 0 warnings; `dotnet test` 326 + 57 pass; `--icon-dump` at 100 % and 150 %:
0 fallbacks, the same 26 unframed apps at 51 px, failure checks get the generic icon.

### Step 6 — what the icons look like (this machine, 248 apps: 200 shortcuts + 48 packaged)
Every app got its own icon at every size; 0 generic fallbacks, 0 missing. Desktop apps (Office, Adobe CC,
Chrome, Firefox, Brave, VS/VS Code, Git, PuTTY, WinRAR, Control Panel, Event Viewer, ...) match Explorer,
with no arrows. Packaged apps (1Password, Apple Music/TV, Calculator, Claude, Copilot, Settings,
Terminal, Weather, Paint, Photos, ...) are correct and transparent, with no plates except apps whose
logo is a plate. Doc-style links ("Documentation", "Sample UWP Apps", "Tools for UWP Apps") show the
generic white page icon, which is their real icon (Explorer agrees).

### Step 6 — timing (this machine, 20 logical processors, Release, `--icon-dump`)
"Cold" = the first icon calls in the process (the Windows icon cache is warm; the first run after a
reboot would be slower).

| | 1 worker | 2 workers | 4 workers (default) |
|---|---|---|---|
| 248 icons @ 34 px, cold | 2.07–2.11 s (8.3–8.5 ms/icon) | 1.24–1.27 s | 0.75–0.78 s |
| 248 icons @ 32/28/24 px, warm | 1.14–1.22 s (4.6–4.9 ms/icon) | 0.66 s | 0.36–0.37 s |

- All four sizes at 100 % with 4 workers: ~1.9 s of background work after the ~1.6 s inventory scan.
  At 200 %: 68 px cold 1.06 s, then 0.37–0.46 s per size.
- Per-icon cost summed across workers rises a little with parallelism (5.7 vs 4.6 ms warm), but wall
  time scales almost linearly up to 4 workers. Packaged logos loaded from file are cheaper than the shell.
- Memory: 4 sizes × 248 icons ≈ 1 MB of pixels at 100 %, ≈ 4 MB at 200 %.

### Step 7 — what was built
No window yet: the app runs in the tray. `MainWindow.xaml` is kept but never shown (step 8 can turn
it into the panel or delete it).
- **`Program.Main`** (custom entry point, `<StartupObject>OttoStart.Program</StartupObject>`): handles
  `--register-startup` / `--unregister-startup` (write/remove the Run value, exit 0 or 1) and
  `--icon-dump` first, then the single-instance check *before* WPF starts, so a second launch costs
  only runtime start-up. **Step 8:** `App.xaml` is empty, so WPF generates no `InitializeComponent`;
  once it gets resources (theme), call `app.InitializeComponent()` in `Program.RunApp` (comment there).
- **`App`**: `ShutdownMode = OnExplicitShutdown`; creates `ResidentHost`; `ExitRequested` → `Shutdown(0)`;
  `ToggleRequested` is a placeholder for step 8. `DispatcherUnhandledException` is logged and handled
  (a bug in a handler must not end the resident app); `AppDomain.UnhandledException` is logged.
  `OnExit` disposes the host. (Session end: see "Step 7 — review fixes".)
- `Host/` (namespace `OttoStart.Host`):
  - **`SingleInstance`**: named mutex `Local\OttoStart.<user SID>.Instance` + auto-reset event
    `...Show`. The event is created by whichever process comes first, so a signal sent while the first
    instance is still starting is seen once it listens. An abandoned mutex (crash) is taken over. A
    background thread waits on the event and raises `Signaled` via `Dispatcher.BeginInvoke`.
  - **`ToggleGuard`** (PLAN Risks): `NoteDeactivateHide()` and `ShouldToggle()` → false within 300 ms
    after such a hide; the mark is used up either way. **Step 8 must call
    `host.ToggleGuard.NoteDeactivateHide()`** when the panel hides because of Deactivated only (not on
    Esc, launch, or toggle hides).
  - **`ResidentHost`**: owns everything; `Start()`, `Exit()`, `Dispose()` (idempotent: watchers,
    debouncers, scanner, save, `IconCache.Dispose`, tray). Exposes `Model`, `Icons`, `Actions`,
    `ToggleGuard`, `Log`, and events `ToggleRequested` (UI thread, after the guard) and `ExitRequested`.
    Optional `statePath` for tests.
  - **`AppModel`** (UI thread): `Inventory` (starts as `AppInventory.NotScanned`), `State`,
    `StateReady`, `NeedsReload`, `Changed` event, `AdoptLoad`, `AdoptInventory` (→ `InventoryDiff`),
    `RecordLaunched`, `ReloadAsync`, `Save`. See decisions.
  - **`InventoryScanner`**: serial background scans. `Request(ScanKind.Shortcuts|Packaged|All)`;
    requests during a scan merge into one follow-up; the part not re-scanned is reused; the merge uses
    `AppInventoryBuilder.Merge` with `IsComplete` = both parts' latest completeness. The first scan runs
    both parts in parallel. `ScanReport` carries counts, completeness and timings for the log.
  - **`InventoryDiff`**: added / removed / changed apps (changed = any field except `Name`/`FolderName`),
    for the icon cache.
  - **`StartMenuWatcher`**: one `FileSystemWatcher` per existing root (`StartMenuScanner.DefaultRoots()`),
    subdirectories, FileName | DirectoryName | LastWrite, 64 KB buffer. `IsRelevant` (pure, tested):
    .lnk/.url for any event; Created/Renamed of a folder; Deleted and renamed-away paths unless they
    have a known non-app extension (they could have been folders); a folder's `Changed` is ignored.
    `Error` (incl. buffer overflow) → log + change (full Start Menu re-scan); other errors also restart
    the watcher.
  - **`PackageWatcher`**: `PackageCatalog.OpenForCurrentUser()` **opens fine unpackaged** on this
    machine ("PackageCatalog events: subscribed"); Installing / Uninstalling / Updating (on
    `IsComplete`) and StatusChanged trigger a packaged re-scan. Not verified with a real install (we
    don't install packages on Otto's machine), so the host *also* re-scans packaged apps when the menu
    is toggled, at most once per 60 s (debounced 1 s so it doesn't compete with opening).
  - **`Debouncer`**: quiet time + max delay, injectable `TimeProvider`. Start Menu: 200 ms quiet, 1 s
    cap. Packages: 1 s quiet, 5 s cap.
  - **`TrayIcon`**: WinForms `NotifyIcon`, tooltip "Otto Start", menu "Exit" (DECISIONS 2026-10-13
    "Tray icon"). Icon = the exe's associated icon (the default apphost icon until we have our own).
  - **`StartupRegistration`** + `IRunKey` / `RegistryRunKey`: value `OttoStart` = `"<full exe path>"`
    under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. `Unregister` deletes the value whatever
    it points at; a missing value is fine.
  - **`Logger`**: `%LOCALAPPDATA%\OttoStart\log.txt` (path injectable), lines
    `yyyy-MM-dd HH:mm:ss.fff zzz [pid] LEVEL message`, rolls to `log.1.txt` at 1 MB, never throws.
    Opened per write with append-only rights (`FileSystemRights.AppendData`) so two processes can't
    overwrite each other's lines (a plain `FileMode.Append` stream lost 9 of 200 lines in the
    concurrency test).
- `Actions/` (namespace `OttoStart.Actions`):
  - **`SystemActions`** (UI thread): `LaunchAsync`, `RunAsAdministratorAsync`, `OpenFileLocationAsync`
    (all `Task<bool>`, never throw; failures logged), `Power(PowerAction)`, and static
    `CanRunAsAdministrator(app)` / `CanOpenFileLocation(app)` for enabling the right-click items. Shell
    calls run on a short-lived background STA thread so a UAC prompt or a slow target never blocks the
    UI. A *successful* launch or run-as calls `AppModel.RecordLaunched` (which saves).
  - **`IShellLauncher`** / `ShellLauncher`: `Open(path, verb)` = `Process.Start` with
    `UseShellExecute = true` on the .lnk/.url (no working directory, so the link's "Start in" applies);
    `Activate(aumid)` = `IApplicationActivationManager.ActivateApplication` (new interop in
    `Interop/IApplicationActivationManager.cs`); `Explorer(args)` = `%WINDIR%\explorer.exe args`.
  - **`IPowerActions`** / `WindowsPowerActions` + `PowerAction` enum: sign out =
    `ExitWindowsEx(EWX_LOGOFF)`; sleep = `SetSuspendState(false, false, false)`; restart / shut down =
    `InitiateShutdownW(null, null, 0, SHUTDOWN_RESTART or SHUTDOWN_POWEROFF, planned/other)`. Sleep,
    restart and shut down enable `SeShutdownPrivilege` first (`AdjustTokenPrivileges`, checking
    `ERROR_NOT_ALL_ASSIGNED`). `SystemActions.Power` saves state first, then calls it; failures are
    logged and return false. **Never run**: verified by code reading only; tests use `FakePower`.

### Step 7 — decisions (implementer)
- **Start-up order:** `StateStore.Load` and the first scan (both parts in parallel) start at once on the
  thread pool. Each result is adopted on the UI thread as it arrives; `Reconcile` runs once both are in
  (never against `NotScanned`) and saves if it changed anything. Every app's icon is then warmed at all
  `IconCache.DipSizes` at the **system DPI** (`GetDpiForSystem`); the panel's monitor may differ, and
  step 8 simply asks for that size (loaded on demand). On later scans: removed apps → `Icons.Remove`,
  changed → `Icons.Refresh`, added → warmed.
- **State placeholder (PLAN Risks):** until a load succeeds the state is a placeholder and **is never
  saved** (`StateReady` false), regardless of `StateStore.CanSave` (that turns true inside the background
  Load before the UI thread adopts the result, so relying on it would race). After an **Unreadable**
  load, `NeedsReload` is true and `ReloadAsync` (thread-pool `Load`, adopted on the UI thread) runs after
  every scan and on every toggle until it succeeds; the adopted state replaces the placeholder, is
  reconciled with the current inventory and saved. Launches recorded meanwhile show at once (marked on
  the placeholder) and are re-applied to the adopted state.
- **Launch recording:** only on success. A cancelled UAC prompt or a missing target is logged and not
  recorded. Packaged: if `ActivateApplication` fails, the explorer `shell:AppsFolder\<AUMID>` fallback
  runs but is **not recorded** (review fix 2).
- **Run as administrator (for the UI step):** enabled for .lnk shortcuts only (`CanRunAsAdministrator`).
  **Disabled for packaged apps** (most can't elevate; the few that can, e.g. Terminal, would need a
  manifest check; revisit if Otto asks) and **for .url apps** (protocol links have no `runas` verb).
- **Open file location (for the UI step):** shortcuts → `explorer.exe /select,"<.lnk/.url path>"`.
  Packaged apps → `explorer.exe "<InstallFolder>"`, enabled when `InstallFolder` is known
  (`CanOpenFileLocation`). Checked as a standard user (Medium integrity, not elevated): listing
  `C:\Program Files\WindowsApps` itself is denied, but a package folder
  (`...\WindowsApps\Microsoft.WindowsCalculator_11.2607.0.0_x64__8wekyb3d8bbwe`) lists fine (21 entries),
  and Explorer opened on it directly showed its contents (22 items, no permission prompt); the test
  window was closed again. We never open the WindowsApps root itself.
- **Power:** `InitiateShutdown` without `SHUTDOWN_HYBRID`, i.e. a full shutdown like the handoff's
  `shutdown /s /t 0` (Windows' own Start uses Fast Startup when it is enabled; ours does not). No
  "Update and shut down" variant. Sign out does not force apps closed (`EWX_LOGOFF` only).
- **Exit path:** tray Exit → `ResidentHost.Exit()` → `Dispose()` (save; dispose icons, watchers,
  tray) → `ExitRequested` → `Application.Shutdown(0)`; `Program` then releases the mutex.
- **Missing Start Menu root:** not watched (logged). If it is created later it is only picked up by
  the next scan (a change in the other root, or a restart). Both roots exist on any normal profile.
- **Known limit:** a .lnk rewritten in place with identical fields (same target, icon path, creation
  time) is re-scanned but its icon is not refreshed (the diff sees no change).

### Step 7 — verification (2026-10-13)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326 passed; app 149 passed (57 icon tests +
  92 new: ToggleGuard; Debouncer with a manual clock; Logger incl. rolling and two concurrent writers;
  StartupRegistration with `FakeRunKey`; SystemActions with `FakeShell`/`FakePower` incl. launch →
  record → save and the default STA runner; AppModel incl. Unreadable → reload → adopt on a locked temp
  state file; InventoryScanner coalescing / reuse / completeness; InventoryDiff; SingleInstance (signal,
  signal before listening, release, abandoned mutex); StartMenuWatcher on temp dirs; and one
  `[Trait("Category", "Integration")]` test, `ResidentHostTests.StartToggleExit`, that runs the real host
  on this machine with temp state and log: scan, toggle, guarded toggle, Exit).
- **Watcher → inventory on a temp root** (real watcher + debouncer + scanner,
  `AddOrRemoveShortcut_UpdatesInventoryWithinAboutOneSecond`): add a .lnk 390 ms, add a .url 243 ms,
  remove the .lnk 220 ms. The real Start Menu was never written.
- **Real run** (Debug exe): first scan adopted ~1.3–1.5 s after start ("Scan (All): 248 apps, 39
  folders, complete True; shortcuts 200 (1203 ms), packaged 48 (736 ms), total 1215 ms"). Second
  launches exited in **92–101 ms** (wall time incl. PowerShell's process start), exit code 0, and the
  first instance logged "Toggle requested" for each. Exit via the tray menu could not be automated
  (Windows 11 keeps new tray icons in the overflow, outside the UI Automation tree), so the real process
  was **killed**; the Exit path is covered by the integration test. `--register-startup` wrote
  `OttoStart = "<...>\bin\Debug\...\OttoStart.exe"` and `--unregister-startup` removed it (verified gone
  with `reg query`). `--icon-dump` still works (248 apps, 0 fallbacks).
- Left on the machine: `%LOCALAPPDATA%\OttoStart\state.json` (created by the real run: firstSeen for
  248 apps, nothing else) and `%LOCALAPPDATA%\OttoStart\log.txt`. No OttoStart process, no Run entry.
- **The stray second OttoStart.exe (PLAN Risks), mostly explained:** during each real run a second
  `OttoStart.exe` existed for a few seconds with **our process as its parent**, an empty command line,
  a working set like ours, and `Stop-Process` → "Access is denied". That matches a process
  reflection/snapshot clone made by a protected service (antivirus or WER), not something our code
  starts. It also appeared for the one-shot `--register-startup` and `--icon-dump` runs. A clone runs
  none of our code, so it can't take the mutex; single-instance behaviour is unaffected.

### Step 7 — review fixes (2026-10-13)
All five REVIEW.md findings:
1. **Environment refresh.** Launched apps inherit our environment, which was frozen at login. New
   `Host/HostWindow` (an invisible top-level `HwndSource`, so it receives broadcasts) raises
   `EnvironmentChanged` on WM_SETTINGCHANGE with lParam "Environment"; `EnvironmentRefresher` then reads
   the registry (`RegistryEnvironmentSource`: HKLM `...\Session Manager\Environment`,
   `HKCU\Volatile Environment` + its subkey for this session, `HKCU\Environment`; REG_SZ / REG_EXPAND_SZ,
   read unexpanded) and applies the changes with `Environment.SetEnvironmentVariable`. The merge is a pure
   function, `EnvironmentMerge.Compute(current, registry, previousRegistryNames)`:
   - It starts from the current process environment, so per-session/per-process variables (SystemRoot,
     COMPUTERNAME, ...) stay and can be used in expansions.
   - It then applies machine, volatile and user variables in that order (REG_SZ before REG_EXPAND_SZ in
     each), expanding `%NAME%` against what is built so far (unknown names stay as written, no recursive
     expansion).
   - User variables replace machine ones except `Path`, which becomes machine Path + ";" + user Path.
   - **Removal is conservative:** a variable is removed only if the registry defined it at the previous
     read (a snapshot of the registry's names is taken at start-up) and no longer does. Variables the
     registry never defined are never touched.
   - If any key can't be read (or the machine key is missing), nothing changes: a partial read would
     look like deletions.
   The log lists changed and removed names (never values). No refresh at start-up, as asked. Real check:
   adding and deleting a test user variable (`[Environment]::SetEnvironmentVariable(..., 'User')`, which
   broadcasts) logged "set ... OTTOSTART_ENVTEST2" and then "removed OTTOSTART_ENVTEST2". The test
   variables were deleted again and HKCU\Environment is as before. Note that the first refresh of a
   process started from a developer shell also resets Path/PATHEXT/PSModulePath to the registry's
   values, which is what Explorer would give it.
2. **Explorer fallback is not recorded.** If `ActivateApplication` fails, `explorer.exe
   shell:AppsFolder\<AUMID>` still runs and `LaunchAsync` returns true (the menu closes), but the app is
   not recorded as launched. The log line says "via explorer (fallback, unverified)".
3. **Logger** writes the full `exception.ToString()` (type, message, HRESULT, stack, inner exceptions)
   for every `Error(..., exception)`.
4. **Session end: Otto Start now survives a cancelled sign-out or restart.**
   - **Why WPF needs help:** WPF's `Application` handles WM_QUERYENDSESSION in its own hidden window (an
     internal `HwndWrapper`, not an `HwndSource`, so it has no public hook). It raises `SessionEnding` and,
     unless that is cancelled, calls `Shutdown()` immediately. Cancelling would block the user's session
     end, which we never do.
   - **`WpfSessionEndGuard`:** at start-up (from `OnStartup`, after `Application.Run` has created WPF's
     windows) it subclasses the UI thread's existing top-level `HwndWrapper[...]` windows except our
     host window. Three were found in the real run: WPF's application window, `MediaContextNotificationWindow`,
     and one more. The guard answers WM_QUERYENDSESSION with TRUE itself and passes every other message
     to the original window procedure. `Dispose` restores the original procedures where ours is still
     current; the delegates stay referenced.
   - **The host's own window:** on WM_QUERYENDSESSION it saves the state and answers TRUE (never
     objects, never delays). On WM_ENDSESSION(TRUE) it exits (`Dispose` → `ExitRequested` →
     `Shutdown(0)`). On WM_ENDSESSION(FALSE) it logs "Session end cancelled: still running".
   - **App:** the `SessionEnding` handler is removed. With the guard, WPF never raises the event. If the
     guard ever missed WPF's window, WPF's own `Shutdown()` still reaches `OnExit`, which disposes the
     host, so the handler was redundant either way.
   - **Real check:** WM_QUERYENDSESSION sent to all 10 top-level windows of the process: every one
     answered 1 (TRUE), and the process stayed alive ("Session may end: state saved"). WM_ENDSESSION(FALSE)
     → still alive, logged. WM_ENDSESSION(TRUE) to the host window → exit code 0 after 68 ms, log
     "Session ending: exiting" → "Stopped". No real sign-out was performed.
   - **Risk:** this relies on WPF's hidden windows being `HwndWrapper[...]` top-level windows that exist
     when `OnStartup` runs (true for .NET 10 WPF). If a future WPF changes that, the guard finds nothing
     and the old behaviour returns: exit on WM_QUERYENDSESSION, state saved. That costs a cold start
     after a cancelled sign-out, nothing worse. The log line "Session-end guard on N WPF window(s)"
     shows it working (N = 3 here).
5. **Real-machine re-scan latency (for QA, step 15):** the temp-root figures above (220–390 ms) are not
   what Otto gets. On this machine's real Start Menu, any shortcut change re-scans both Start Menu roots
   (`ScanKind.Shortcuts`), which took 1203–1251 ms in the logged runs. End to end that is **about
   1.4–1.5 s** (200 ms debounce quiet + ~1.2 s scan + adopt). PLAN says "about 1 s"; QA should judge
   whether that is acceptable. If not, the fix is an incremental re-scan of only the changed top-level
   folder.
- Tests: app 171 (22 new: `EnvironmentMergeTests` incl. Path merge, expansion order, REG_SZ literal,
  volatile, user-over-machine, conservative removal, name case, an `Expand` theory;
  `EnvironmentRefresherTests` with a fake source and fake process environment, plus a read-only real
  registry read; `HostWindowTests` for the messages and the guard on a stand-in `HwndSource`). The
  fallback, logger and scanner-log tests were updated.

### Hands-on fixes (Otto's checks, from 2026-10-14)
1. **Open flashed the old menu (test 1).** Frame capture (scratch tool, BitBlt ~60 fps) showed the first frame of each open
   was the menu as last closed at full opacity, then nothing, then the fade-in. Cause: both panel windows are layered
   (AllowsTransparency), and Windows re-shows a layered window's last bitmap on ShowWindow before WPF draws again; Hide ran
   at once, so that bitmap was the open menu. Fix: `PanelController.HideAfterClearFrame` sets the panel and shadow to opacity
   0 and hides both windows after the third Rendering callback (250 ms timer fallback); `Show` cancels a pending hide.
   Verified by capture: no bright first frame, the fade starts from the background. Tests 378 + 717 pass. Installed copy
   upgraded with install.ps1.

2. **Fixed panel height (DECISIONS 2026-10-14, overrides #13).** `PanelPlacement.Compute` now gives a fixed `HeightPx` =
   min(monitor height / 2 (integer, rounds down), clear-area height − 2 × gap), never negative; the clear area is the work
   area kept clear of the taskbar as before, so the cap is "work area − 16" (also with an auto-hide taskbar). `PanelGeometry`
   lost `MaxHeightPx`/`MaxPanelHeight` and the height arguments: `PanelRect`, `PanelWindowRect` (+ slide strip) and
   `ShadowWindowRect` are properties; `PanelHeight` (DIPs) = `HeightPx / Scale`. `PanelViewModel.MaxPanelHeight` became
   `PanelHeight`, bound to `PanelRoot.Height` (was `MaxHeight`). `PanelController.Place` no longer measures the content on an
   infinite Canvas; the `PanelRoot.SizeChanged → Reanchor(height)` handler is gone; `Reanchor()` places both windows from the
   geometry (still with the slide strip while the opening animation runs, still re-placed on a DPI change). The body row is `*`,
   so the two scrollers fill the rest and short content leaves empty space at the bottom.
   - Decisions: half of the *physical* monitor height, so the panel is the same share of the screen at every scale (only the
     DIP value changes); odd heights round down; no minimum height (a tiny work area gives a tiny panel, as the cap requires).
   - Tests: `PanelPlacementTests` updated (720 px on this machine's 1440 monitors; top/left taskbars; shadow cut at the
     monitor top when the panel nearly fills the clear area) + new: half-monitor theory (1440, 2160, odd 1441, 768 laptop,
     short work area capped, degenerate 0), same 540 px at 100/125/150/200 %, 1366×768 at 200 % with a tall taskbar capped
     in pixels (336 px = 168 DIPs), taskbar thickness moves only the anchor.
   - Live (secondary 2560×1440 at 100 %, bottom taskbar): panel window (3500,664)-(4180,1384) = 720 px tall right after the
     open, after the slide, while searching "calc" (2 results, empty space below), with no results, and after Esc cleared the
     search; with a folder open too. Bottom edge 8 above the taskbar. Not checked live: other DPI scales, a top/side taskbar.
3. **Drag feel in Pinned (DECISIONS 2026-10-14, overrides #14).**
   - **Follower** (`Panel/DragFollower.cs`, pure math in `Panel/FollowerPlacement.cs`): a plain Win32 layered popup
     (`WS_EX_LAYERED|TRANSPARENT|NOACTIVATE|TOOLWINDOW|TOPMOST`, class with `DefWindowProcW`, no managed wndproc) drawn with
     `UpdateLayeredWindow` from a premultiplied 32-bit DIB. It shows the dragged tile's icon (the first child of the tile
     Button's content: the app icon, or the folder's 2×2 frame) at its own size, rendered by `RenderIcon` for the scale of the
     monitor under the cursor and rendered again when that scale changes (physical pixels, so no WPF window and no
     WM_DPICHANGED handling). The grabbed point (DIPs from the icon's top-left at drag start) stays under the cursor. Moved
     from `GiveFeedback` and `QueryContinueDrag` (both raised on the drag source wherever the cursor is) with `GetCursorPos`;
     alpha 0.8 over Pinned, 0.3 elsewhere (`GiveFeedback`'s `Effects == None`). Created in `PinnedView.RunDrag` before
     `DoDragDrop`, disposed in its `finally`. The source tile keeps its 35 % fade (the fade is on an ancestor, so the copy is
     not faded).
   - **Cursor:** `GiveFeedback` sets `UseDefaultCursors = false` and `SetCursor(IDC_ARROW)` throughout the drag.
   - **Whole section is the target:** `PinnedView` itself has `AllowDrop` + a transparent background and handles
     DragEnter/Over/Leave/Drop (was the grid only). Inside the section's visible part (`DropHitArea` on the section, so a part
     scrolled under the header doesn't count) the effect is always Move; tile zones still come from the grid cells
     (`TileAt`), so the 28/44/28 zones, insertion line, merge highlight, hint, auto-scroll and Esc are unchanged.
   - **Drop on no tile → end of the top level:** new Core rule `StartState.DropAtEnd(source)` (grid entry → moved to the end,
     key kept; app from a folder → new entry at the end, then the usual folder cleanup; already last / unknown → not applied),
     `AppModel.DropAtEnd` (through `ChangeState`, logs "Drop: … at the end"), and `PinnedViewModel.Drop(null, x)` → the new
     `dropAtEnd` delegate (constructor parameter, wired in `App`). A drop on the dragged tile itself still changes nothing.
   - Decisions: "Pinned section" = the whole `PinnedView` incl. its own header row ("Pinned" / drag hint) and the open folder's
     panel; the panel's search/header row, Newly installed and All are outside (cancel, follower dimmed). After a drop on empty
     space while the grid is collapsed with more than 12 entries, Show all turns on so the moved item stays in sight. The
     follower shows only the icon, not the label (the label is light text on transparent, unreadable on light windows). A
     cursor still over the dragged tile shows no indicator but accepts (the drop there does nothing). A source hidden by a
     re-scan mid-drag is not dropped at the end either. This replaces step 12's "No ghost adorner" decision.
   - Tests: Core `DropTests` (+7: app/folder to the end, last entry, out of a 3-app / 2-app / last folder, unknown sources),
     `InvariantTests` walk now mixes in `DropAtEnd` and `UngroupFolder`; app `PinnedDragTests` (+7: append, last tile, folder,
     out of the open folder over its panel, 2-app folder collapses and closes, collapsed grid expands, vanished source),
     `AppModelTests` (+2: saved and Changed raised; last entry / placeholder), `FollowerPlacementTests` (grab offset at 100–200 %
     and negative coordinates, pixel size rounding, alpha), `DragFollowerTests` (the bitmap is exactly the icon's box at 100 /
     150 / 200 %, not its offset in the tile; transparency kept).
   - Found while verifying: a `VisualBrush` of the live icon rendered into a `RenderTargetBitmap` comes out fully transparent,
     so `RenderIcon` renders the element itself into a bitmap covering offset + size and crops it (`CroppedBitmap`).
   - Live (Debug build, test pins written into state.json, real input via `SendInput` with the foreground and the window under
     each press checked first; the panel never lost the foreground): Calculator released in empty grid space → moved to the end
     ("at the end; applied True"); the follower 34×34 px tracked the cursor at the grab offset at every waypoint; cursor = the
     arrow at every waypoint (inside the grid, over All, over another app's window); released over the All list → nothing
     changed (state hash equal); dragged outside the panel window over another app → follower drawn there, dimmed, then Esc →
     drag cancelled, panel still open, follower window destroyed, state unchanged; Terminal dragged out of the open Tools folder
     and released on the folder panel's empty space → at the end, Tools kept [Photos, Snipping Tool] and stayed open; released
     on the Pinned header row → appended; an app dragged out of a 2-app folder and released in the folder panel's bottom
     padding → the folder became the other app in its place, the app went to the end, the panel closed; insertion line before
     ImHex and merge highlight onto Calculator unchanged (merge created and opened "Folder"). Not live: 125–200 % or mixed-DPI
     monitors (both are 100 %), the collapsed-grid expand (needs > 12 pins; unit-tested).
4. **Ungroup a pinned folder (DECISIONS 2026-10-14, overrides #15).** `StartState.UngroupFolder(key)` next to `UnpinFolder`:
   the folder's apps replace it, in order, at its index, each with a new key; the folder (and so its name) is gone; app
   renames and hidden (missing) apps are kept like any pinned app; false for an app key / unknown key. Menu: `PopupViewModel`
   folder menu = Rename folder, **Ungroup**, Unpin from Start; `CloseThenChange(s => s.UngroupFolder(key))` (saved through
   `AppModel.ChangeState`), disabled until the state is loaded like its neighbours. Glyph `UngroupGlyph` = Segoe Fluent
   `ECA5` ("Tiles"; checked present in SegoeIcons.ttf). Keyboard and UI Automation come from the shared menu item template
   (arrow keys, Enter, Button + Invoke).
   - Tests: Core `UngroupTests` (position, order at first/last/middle, folder and its name removed, app rename kept, unique
     new keys, hidden apps kept, unknown keys, saved and reloaded without the name), `PopupViewModelTests` (menu order and
     glyphs, Ungroup applies once and closes, disabled before load), `AppModelTests` (through ChangeState, saved, renamed folder's
     name gone from state.json), `ThemeDictionaryTests` (glyph).
   - Live: right-click "Folder" → menu Rename folder / Ungroup / Unpin from Start with the glyph; Down, Down → focus on
     "Ungroup" (UIA Button with Invoke), Enter → PuTTY and Visual Studio in the folder's place, saved, focus back in the search
     field. Mouse click on Ungroup for "Tools" → Photos, Snipping Tool in its place; "Tools" gone from state.json.
   - Tests total: Core 393 (was 378), app 757 (was 717); `dotnet build` 0 warnings.
   - Left on the machine: state.json restored byte-identical (SHA-256 `3E28C760…1D81`, checked before the restart and after
     the installed copy's first scan), the installed copy restarted from `%LOCALAPPDATA%\Programs\OttoStart` (one real
     process; the 0-thread snapshot entry from Known issues appeared again), screenshots deleted, nothing installed, no Run
     key or settings touched. The log has the test runs.

5. **Review fixes (2026-10-14, orchestrator):** letting go over the dragged app's own folder (itself or a sibling) changes
   nothing; a drag whose menu was closed mid-drag is cancelled in QueryContinueDrag. Tests 393 + 758 pass. Installed copy
   upgraded with install.ps1; Otto to re-run test 3.

### Step 14 — what was built
- **`src/OttoStartLauncher`** (Native AOT WinExe, `net10.0-windows`, no WPF): `Launcher.Run(prefix, dir, start)`. If the
  instance mutex exists: read the owner's pid from the `.Pid` memory block, `AllowSetForegroundWindow(pid)` (never ASFW_ANY),
  set the toggle event → exit 0. Otherwise start `OttoStart.exe` from the launcher's folder → 1; missing app 2; start failed 3;
  anything else 4. Never throws.
- **`src/OttoStart/Host/InstanceNames.cs`**: the object names (mutex, toggle event, pid block), moved out of `SingleInstance`
  and compiled into the launcher as a linked file. Names unchanged since step 7.
- **`install/`**: `install.ps1` (checks the SDK and Desktop Runtime, publishes the app framework-dependent and the launcher AOT
  into a temp staging folder, falls back to a ReadyToRun launcher if AOT fails, asks a running Otto Start to exit gracefully via
  WM_ENDSESSION to its host window — never kills, replaces the install folder's contents with retries, `--register-startup`
  unless `-NoStartup`, starts the app, opens Explorer with the launcher selected and prints pin instructions); `uninstall.ps1`
  (graceful stop, `--unregister-startup` plus a Run-value fallback only if it points into the install folder, deletes the
  folder, keeps `%LOCALAPPDATA%\OttoStart`); `common.ps1`; `README.md`. Refuses a non-empty folder that holds no Otto Start.
- `HostWindow` doc comment notes the scripts depend on its title and WM_ENDSESSION behaviour. CLAUDE.md: publish, install
  and pin-target commands, layout lines, and the rule that tests/agents only install into temp folders.
- Tests: 8 new `LauncherTests` (names identical in app and launcher; signal while running starts nothing; signal before the
  owner listens isn't lost; not running → starts the app from its folder; after the owner exited; missing/failed/throwing
  start; `StartProcess` on a non-program; no owner → no pid). The launcher is referenced with `extern alias launcher`.

### Step 14 — verification (2026-10-14, orchestrator; primary 2560×1440 at 100 %)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: 378 + 717 passed.
- `install.ps1 -InstallDir %TEMP%\OttoStartInstallCheck -NoStartup -NoExplorer`: AOT launcher built (1.67 MB), app started.
- Launcher from my shell, 8 runs while running: exit 0 every time, toggles alternated open/close correctly. Launcher
  process lifetime (start → exit) 37–45 ms (the old .NET second process took 60–170 ms just to signal). Panel first frame
  after the signal: 68 ms on the first open, 14 ms after that. The panel opened `activated True, foreground True`.
- `uninstall.ps1` with the same folder: process exited gracefully, folder removed, no `OttoStart` Run value.
- The cut-off implementer session's log (2026-10-13 21:38) shows the start-at-login path too: `--unregister-startup` ran during
  its uninstall. Nothing was ever installed into the real `%LOCALAPPDATA%\Programs\OttoStart`.
- Not done here: a real taskbar-pin click (Otto pins it; QA step 15) and the first click after a real login.

### Step 14 — review fixes (2026-10-14, orchestrator)
1. **Start at login is only removed for this folder.** `uninstall.ps1` no longer runs `--unregister-startup` (which deletes the
   Run value whatever it points at); it removes the value only if it points into `-InstallDir`, else says it left it. `install.ps1`
   stops only an Otto Start running from its own folder; if another copy is running it warns and doesn't start the new one.
2. **Install marker.** install writes `.ottostart-install` into its folder (before the wipe, which keeps it). Only a missing,
   empty, or marked folder is ever emptied (install) or removed (uninstall); the check is repeated right before the wipe.
3. **Relative `-InstallDir`** is resolved against the PowerShell location (`Resolve-OttoStartDir`).
4. **Elevated shells are refused** (`Assert-NotElevated`, both scripts).
Verified (Windows PowerShell 5.1): a folder with `precious.txt` + an empty `OttoStartLauncher.exe` is refused by both scripts and
left intact; `rel\x` after `Set-Location $env:TEMP` → `%TEMP%\rel\x`; install A (with start at login) then install B
(`-NoStartup`): A kept running, B not started (warning); uninstall B left A's Run value and process alone; uninstall A removed
both. Not verified: the elevated refusal itself (would need a UAC prompt); it passes in a normal shell. Tests: 378 + 717 pass.

### Step 13 — review fixes (2026-10-13)
1. **Close on the open folder from the keyboard keeps focus.** `PanelWindow` listens for Click on the Pinned section; when the
   source is the folder's Close button *with keyboard focus* (a click never focuses it), it waits for the folder panel to go
   (Input priority) and focuses `PanelNavigator.AfterFolderClosed(layout, folder)`: the folder's tile in the pinned grid (else
   the first pinned tile, else the search field), with its outline. Tab then continues from the pinned grid (next: Newly
   installed / Expand all). Pure part tested (`AfterFolderClosed_*`: tile position, Tab and Shift+Tab from it, fallbacks).
2. (Orchestrator: DECISIONS power rule (c), UIA Invoke allowed; no code change.)
3. **Tab does nothing in popup menus** (DECISIONS "Tab inside popup menus"): new `MenuKey.Tab` (Tab and Shift+Tab);
   `MenuInput.KeyDown` swallows it when the popup itself or a menu item has focus, so it can't focus an item that looks armed;
   in the rename form (a TextBox/button focused) it is `NotHandled` and moves between the controls as before. Tests: power menu
   (swallowed with nothing focused and on an item, nothing armed, Enter after it runs nothing), app menu (the arrow-armed item
   stays the armed one), rename form.
4. **High-contrast hover** (DECISIONS "High-contrast hover"): in high contrast `Hover`, `HoverInPanel` and a new `HoverStrong`
   (= Fill10 in the design; the power button's hover/open fill and Close's hover) map to Highlight; `InkHover` (menu items),
   new `HoverInk` (= Ink: text buttons, Close, power glyph on hover) and new `PowerOpenInk` (= Ink80: power glyph while its menu is
   open) map to HighlightText. Item text that has its own ink (tile labels, row names, counts, carets, date lines, folder lines,
   the New tag, menu glyphs, Cancel, Reset) now sets the attached `Panel/ItemText.Ink` instead of Foreground; item styles set
   the inherited `ItemText.IsHighlighted` on hover (tiles, rows, cells, menu items incl. keyboard focus, Cancel, Reset) and
   on a folder tile while its folder is open. A highlighted text uses the colour set's `HoverTextBrush`: HighlightText in high
   contrast, `x:Null` in Colors.xaml, so in the design colours nothing changes. Folder icon tiles (Fill10) stay window-coloured
   with WindowText glyphs. Tests: the HC map (Hover/HoverInPanel/HoverStrong → Highlight, HoverText/HoverInk/InkHover/
   PowerOpenInk → HighlightText), `ItemText` in design (keeps its ink when hovered) and HC (WindowText → HighlightText →
   back), the open folder tile highlighted with the Highlight background, and the hover triggers of five item styles.
5. STATUS: step 12 is committed (017ef06).
- **Test flakiness found and fixed:** with three test classes now loading the theme XAML, `Application.LoadComponent` on several
  STA threads at once made an unrelated theme/scaling test fail now and then (a NullReferenceException inside loading, once a
  wrong focus-ring assertion). `ThemeDictionaryTests`, `HighContrastTests` and `ScalingTests` are now one xUnit collection
  (`Theme/ThemeLoading.cs`), so they run one at a time: 5 full runs in a row green. (One `InventoryScannerTests` timing failure
  was also seen once under that load; not seen again.)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 709 (12 new). Unit tests only; no real-UI re-run, no
  OttoStart process started, state.json untouched.

### Step 13 — focus model (summary; DECISIONS 2026-10-13 "Keyboard focus model")
- **Search has focus on open; typing always goes to it.** Printable text (and Backspace) while focus is elsewhere moves focus
  to the search field and edits it there. Space on a focused button is that button's press, not text.
- **Arrows** move through the item zones only, in visual order: pinned grid (6 columns) → open folder (6) → Newly installed (3)
  → All tree; or the search results while searching. Grids: Up/Down by row, Left/Right by one item inside the zone; Down on the
  last full row goes to the last item; past a zone's edge the next/previous zone is entered in the nearest column (6→3 columns
  scaled; from a list, the first column; Up enters the last row). Up from the top → search field. Down from the search field
  (or ⏻) → the first item (the first result while searching). Left/Right/Home/End in the search field stay caret keys.
- **All tree:** Up/Down through the visible rows; Right on a collapsed folder expands it, on an expanded one moves to its first
  child; Left on an expanded folder collapses it, on a child moves to its folder. **Home/End:** first/last item of the zone.
- **Tab / Shift+Tab** cycle: search → ⏻ → Show all (if shown) → pinned grid → Close (open folder) → folder grid → Newly
  installed → Expand all → All tree → search. A zone is entered at its first item. Arrows never land on the header buttons.
- **Enter/Space** press the focused button (launch; folder tile opens/closes, focus stays on it; All folder row toggles; ⏻ opens
  the power menu). Enter in the search field still launches the first result.
- **Menu key / Shift+F10:** the focused item's right-click menu, at the item, first item focused. In the search field the key
  is left to the field (its own Cut/Copy/Paste menu): the step 11 "first search result" stopgap is gone.
- **Esc:** popup → else clear a non-empty search (focus to the search field) → else close the panel. During a drag Esc only
  cancels the drag (unchanged).
- **Mouse vs keyboard focus:** `PanelWindow.OnPreviewGotKeyboardFocus` cancels any focus move to a `ButtonBase` while a mouse
  button is down, and every mouse press in the panel (outside the search field) puts focus back in the search field. So a
  click never takes typing away from the search field (the step 10 behaviour) and never leaves an outline; keyboard and UI
  Automation `SetFocus` (Narrator) can focus everything.
- **Popups:** opened from the keyboard (Menu key, Shift+F10, Enter/Space on ⏻) → focus returns to the opener when they close;
  opened by the mouse → focus stays in the search field.
- **Power button:** focusable (Tab). Enter or Space opens the power menu, which still never opens with an item armed
  (`MenuInput.ShouldArmFirstItem` false for the power menu whatever the caller says): focus is on the popup itself, so a held
  or repeated Enter is swallowed, a second Space is text (closes the menu, goes to search), and only an arrow-reached item plus
  Enter runs a command.

### Step 13 — what was built
- **Pure focus model** (`src/OttoStart/Panel/`): `PanelNavigator.Move(NavLayout, NavPosition, NavKey)` → `NavOutcome`
  (Focus / Expand / Collapse / None) and `TabOrder`; `NavLayout` (zones in visual order, `From(PanelViewModel)` builds it from the
  view models on every key, `PositionOf`, `ItemAt`); `NavSection`, `NavZone`, `NavKey`, `NavPosition`, `TreeRow`,
  `NavActionKind`; `EscapeOrder.Decide(popupOpen, searchText)` → `EscapeAction`.
- **PanelWindow:** applies the navigator (builds the layout, finds the focused position by element/DataContext, focuses the
  target's NavButton and brings it into view with 6 DIP extra so the outline isn't cut), text/Backspace routing
  (`ShouldRouteToSearch`, internal, tested), the mouse-focus rule, Menu key on the focused item only, `PowerClicked(bool
  fromKeyboard)`. Section views expose their item roots and header buttons (`PinnedView.GridRoot/FolderRoot/CloseFolderButton`,
  `NewlyInstalledView.ItemsRoot`, `AllAppsView.ItemsRoot/ToggleAllButton`, `SearchResultsView.ItemsRoot`).
- **PanelController:** Esc through `EscapeOrder`. **PopupController:** `TogglePower(button, fromKeyboard)`; the opener is
  remembered for focus return only when opened from the keyboard.
- **UI Automation:**
  - `NavButton` (a Button with `Role` ListItem/TreeItem/Button, `ExpandState` bool?, `NestedItemsHost`) and
    `NavButtonAutomationPeer` (control type from the role, Invoke, ExpandCollapse when expandable — Expand/Collapse run the toggle
    command only when the state differs — and raise ExpandCollapseState changes; no content children; an All folder row's child
    rows are its children). Every app surface, folder tile, All folder row and ⏻ is a NavButton.
  - `ItemsGroup` (Decorator, `Role` List/Tree, attached `IsNestedHost`) + `ItemsGroupAutomationPeer` (children = the visible
    NavButtons inside, not descending into nested hosts). Lists: "Pinned", the open folder (its name), "Newly installed",
    "Search results"; Tree: "All apps".
  - Names: app items `AutomationName` (display name; Newly installed "{name}, new, installed {when}"; All rows "{name}, new" while
    the New tag shows), `AutomationHelpText` = the original name when renamed; folder tile "{name}, folder, {n} apps"; All folder
    "{name}, {n} apps" (`AutomationText`). Power "Power", the folder panel's "Close folder".
  - Live regions (`LiveRegion.Announce`, raises LiveRegionChanged only when a client listens): the search count label
    (`SpacedTextBlock` now has a Text peer; `AutomationProperties.Name` = `SearchViewModel.AnnouncedLabel` "2 apps", Polite;
    announced on change and when the results view appears) and the "Folder created" hint (Polite; announced when shown).
- **Focus outline:** `FocusOutlineColor/Brush` (#8FB4FF); `FocusRingMargin` −4, `FocusRingThickness` 2, radii 12/11/10/24
  (rows+tiles / text buttons / menu items+Reset / search+⏻) in Metrics.xaml. A `FocusRing` Border in the templates of every
  panel button style (tiles, rows, cells, text buttons, Close, ⏻), shown on `IsKeyboardFocused`; `FocusVisualStyle` null there.
  Search field: shown while focused **and** `FocusRing.IsShown` (set by navigation to it, cleared by typing, a click, or open).
  Popups: `MenuItemFocusVisual` / `TextButtonFocusVisual` FocusVisualStyles (keyboard-only by WPF) on menu items, Reset,
  Cancel, Save; menu items keep their highlight too.
- **High contrast:** `ThemeResources.ApplyContrastMode` implemented: the colour set (marked by `ThemeColorSet` =
  Design/HighContrast) is replaced by `CreateHighContrastColors()` (same keys from `SystemColors`: text WindowText on Window,
  Ink42 GrayText, fills/hover Window, lines WindowText, Accent and FocusOutline Highlight, OnIcon HighlightText; see
  `HighContrastMap`) or restored from Colors.xaml. App calls it at start-up, on `SystemParameters.StaticPropertyChanged`
  (HighContrast) and on `SystemEvents.UserPreferenceChanged` (Color/Accessibility: a switch between high-contrast themes).
  New dot, drag line, merge outline and focus outline all use AccentBrush/FocusOutlineBrush → Highlight.
- **Reduced motion:** verified: the only animation is the opening (skipped when `ClientAreaAnimation` is false, checked per open);
  every hover is an instant trigger; no storyboards anywhere.

### Step 13 — decisions (implementer)
- See DECISIONS 2026-10-13 "Keyboard focus model" for the model. Smaller calls:
- **Outline in the templates for panel elements** (not FocusVisualStyle): the adorner layer would draw over the header when a
  focused row is scrolled to the body's edge; inside the template it is clipped with the body. This is safe because only the
  keyboard can focus panel elements (mouse rule above).
- **Menu items keep their keyboard highlight and also get the outline** ("every clickable element", "never remove").
  **The rename box gets no outline**: its accent border already marks it, and it is the only field in its popup.
- *(Superseded by review fix 4 / DECISIONS "High-contrast hover": hover is now Highlight + HighlightText.)* **In high contrast hover tints become the window colour** (no tint), since the design's translucent white tints have no
  system equivalent that keeps text readable; keyboard focus still shows (Highlight outline). Disabled menu items and the search
  result folder line (both Ink42) use GrayText.
- **Text size:** WPF does not apply Windows' "Text size" accessibility setting (only DPI scaling), and every font size here is a
  fixed DIP size, so the largest text size changes nothing in this app. DPI scaling is uniform in WPF (layout in DIPs), so
  truncation is the same at every scale; verified in-process (below). System settings were not touched.
- **Folder tile Enter keeps focus on the tile**; Down from it enters the folder grid (column-clamped).

### Step 13 — verification (2026-10-13, Debug, real inventory 248 apps / 39 folders; both monitors 100 %)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 697 (105 new): `PanelNavigatorTests` (grid index math incl.
  partial last rows, zone crossing with column scaling 6↔3 and from lists, header buttons skipped by arrows, search/⏻ entry,
  results list, tree Left/Right/Up/Down incl. expanded-empty folder, Home/End, Tab order + cycling + Shift+Tab, empty zones,
  stale positions, `EscapeOrder` incl. the three-press sequence, `ShouldRouteToSearch`), `AccessibilityViewModelTests`
  (automation names/help text and their change notifications, `NavLayout.From` with real view models: zone order, open folder,
  expanded tree rows, searching, Show all hidden while dragging), `AutomationPeerTests` (List/ListItem, Tree/TreeItem nesting,
  hidden items left out, ExpandCollapse runs the toggle only when needed, Text peer + Polite live setting), `HighContrastTests`
  (every key present and frozen, SystemColors mapping, swap and back, DynamicResource follows, no colour set → no-op),
  `ScalingTests` (long labels at 100/150/200 % DPI rendered with RenderTargetBitmap: one line, cut with the ellipsis at the
  right end, no ink in the top or bottom pixel row; DIP layout identical under scale), `ThemeDictionaryTests` (the old
  "not focusable" theory replaced: every panel button style is focusable with the template outline of the right radius; search
  field MultiTrigger; popup FocusVisualStyles; FocusOutline token), `MenuInputTests` (5 new, ⏻ focusable: Enter opens with
  nothing armed and held Enter does nothing; a second Space goes to search; only arrow + Enter; Esc and reopen forgets the
  arrow item; typing closes into search).
- **Real app** (state.json backed up first; restored afterwards, SHA-256 `325531bf...` identical). The scratch driver
  (scratchpad only) ran **in the tool's own PowerShell process**: it gave the panel the foreground with `AttachThreadInput` +
  `SetForegroundWindow` (no input), checked `GetForegroundWindow()` belonged to the OttoStart PID before **every** key, checked
  the window under the point before every click, and read focus and names with UI Automation.
  - Arrows (Otto's state: nothing pinned): search → Down → "Claude, new, installed yesterday" [ListItem] → Right/Left between
    the two Newly installed cells → Down → "Accessibility, 5 apps" [TreeItem] → Right expands (ExpandCollapse Expanded) → Right
    "Live captions" → Down "Magnifier" → Left back to the folder → Left collapses → End "XBOX" → Home → Up into Newly installed →
    Up to the search field (outline shown). Screenshots: 2 px accent outline 2 px outside the Newly installed cell, the child row,
    the search field and ⏻, following their radii.
  - Tab: search → Power → Claude → Expand all → Accessibility → search; Shift+Tab back.
  - Typing "calc" with a tree row focused went into the search field; Down → "Calculator"; Menu key and Shift+F10 opened its menu
    (foreground "Otto Start menu", "Pin to Start" focused); Esc closed it and focus returned to the Calculator row; Backspace on
    the row edited the search ("cal"); Esc cleared the search (panel stayed); Esc closed the panel.
  - Enter launched: "calculator", Down, Enter → Calculator started, panel closed, logged; Calculator closed again.
  - Power menu by keyboard: Tab → Power; Enter → power menu (Sign out, Sleep, Restart, Shut down), **focus on the popup window,
    no item focused**; Esc → closed, focus back on Power. Same with Space. **Only Esc was pressed inside the power menu; no
    Enter/Space, no click, no power item ever run.**
  - Mouse: clicking the Accessibility row expanded/collapsed it with focus staying in the search field (no outline); after
    arrowing to a cell, a click on a row moved focus back to the search field; typing then went to the search. Right-click on
    Snipping Tool opened its menu; Esc returned focus to the search field (not the cell).
  - With a temporary test state (Paint renamed "My Paint", Notepad, folder "Tools" [Calculator, Terminal]): the UIA tree shows
    List "Pinned" > ListItem "My Paint" (HelpText "Paint"), "Notepad", "Tools, folder, 2 apps" (Expanded after Enter), Button
    "Close folder", List "Tools" > "Calculator", "Terminal"; arrows into and out of the folder grid and Tab to Close worked.
  - UIA tree in browse view: Edit "Search apps", Button "Power" (no unnamed glyph child), List "Newly installed", Button "Expand
    all", Tree "All apps" > TreeItem "Accessibility, 5 apps" (Expanded) > its five child TreeItems, then the collapsed folders. In
    search view: Text "1 app" (the live-region label's sentence-case name) and List "Search results" > ListItem "Paint".
- **Not exercised live:** high contrast (unit tests only; the setting was not turned on), DPI other than 100 % (in-process
  rendering only), an actual screen reader hearing the live regions (the managed UIA client can't read LiveSetting; covered by
  the peer test), and the "Folder created" announcement (needs a drag).
- Left on the machine: no OttoStart process, no Run entry, state.json byte-identical, no system setting changed; the log has the
  test runs. Screenshots and the driver are in the session scratchpad only. **Lesson for later real-app runs:** starting a new
  console process (e.g. `powershell.exe`) takes the foreground and closes the panel (Deactivated, as designed); run the
  driver in-process.

### Step 12 — what was built
- **View models** (`src/OttoStart/ViewModels/`, UI-free):
  - `PinnedViewModel` drag API: `BeginDrag(tile)` (grid app/folder tile or open-folder app; refused before the state is loaded,
    for a tile not shown, or while a drag runs), `DragOver(tile, relativeX)` → `DropIndicator`, `ClearDropTarget()`,
    `Drop(tile, relativeX)` → `DropResult`, `EndDrag()`; `IsDragging`, `Dragging`, `DragHint`; `HintFolder` +
    `DismissFolderHint()`. The constructor takes a drop delegate (`AppModel.Drop` in the app). Hit zones come from Core
    (`StartState.PositionFor` / `CanMerge`); nothing shows over the dragged tile itself, over no tile, or over a tile that isn't
    shown (collapsed: only the first 12). A merge that created a folder opens it (`OpenFolder`) and sets `HintFolder`.
    `ResetTransientState` (menu close) also ends a drag. A re-scan mid-drag keeps the source marked and drops a target that went away.
  - `TileDragState` (`Indicator`, `IsSource`) on every grid tile (`IPinnedTileViewModel.Drag`) and on `FolderAppViewModel.Drag`;
    `DropIndicator` enum (None/Before/After/Merge); `PinnedDrag` (pure: hint texts, position ↔ indicator, the hint duration);
    `PinnedFolderViewModel.ShowsCreatedHint`.
- **`AppModel.Drop(source, targetKey, position)`**: `StartState.Drop` through `ChangeState` (saved, `Changed` raised, so the views
  are updated before it returns); refused on the placeholder state; logs one line per drop (keys only).
- **View** (`src/OttoStart/Panel/`):
  - `PinnedView.xaml`: each grid tile sits in a `DropTargetFrameStyle` ContentControl (the whole grid cell) that draws, from
    `Drag.Indicator`, the 2 px accent line in the gap left/right of the tile (`DropLineBeforeMargin`/`AfterMargin`: 10 below the
    tile top to 30 above its bottom, round ends) or the merge highlight (`AccentMergeBrush` fill + 1.5 px accent outline, radius 8,
    inside the tile edge), and fades the tile to 0.35 while `Drag.IsSource`. Open-folder tiles fade the same way (DataTemplate
    trigger). Header: the Show all button is hidden while dragging and the 12.5 px accent `DragHint` shows in its place. The open
    folder's header shows "Folder created — right-click it to rename" after the name while `ShowsCreatedHint`. The grid has
    `AllowDrop` and a transparent background (gaps are part of the target).
  - `PinnedView.xaml.cs`: `DragGesture` on PreviewMouseLeftButtonDown/Move/Up for Buttons named `Tile`, then
    `DragDrop.DoDragDrop(button, private format, Move)`; grid DragEnter/DragOver/DragLeave/Drop find the tile by position (its cell)
    and call the view model; `RefreshDropTarget()` (after an auto-scroll); `DragStarting` / `DragEnded` events; the 6 s hint timer.
  - `DragGesture` (pure): press → drag once either axis moved ≥ `SystemParameters.MinimumHorizontal/VerticalDragDistance` with
    the button held; a move with the button up forgets the press.
  - `AutoScroll` (pure): `Step(cursor, width, height)` for the body viewport.
  - `PanelWindow`: `PinnedSection` name, `IsDragging`, `DragStarted`/`DragEnded`, a 16 ms Input-priority `DispatcherTimer` that
    auto-scrolls `BodyScroller` while dragging; Esc during a drag does not raise `EscapePressed`; any press in the panel dismisses
    the folder hint.
  - `PanelController`: a drag start closes any open popup; no right-click menu / power menu opens during a drag; Deactivated during
    a drag is remembered and decided when the drag ends (closes the menu then if the foreground isn't the panel).
- **Theme**: `DropLineWidth`, `DropLineRadius`, `DropLineBeforeMargin`, `DropLineAfterMargin`, `MergeOutlineThickness`,
  `DragSourceOpacity`, `FolderHintMargin` (Metrics.xaml). Colours already existed (`AccentBrush`, `AccentMergeBrush`, `Ink60Brush`).
- **App**: `new PinnedViewModel(icons, launch, host.Model.Drop)`.

### Step 12 — decisions (implementer)
- **Drop visuals live in each tile's template (a per-cell frame), not an adorner layer or overlay canvas.** The tile view model
  carries the indicator, so the visuals are plain triggers, move with the tile, need no coordinate math or re-layout handling, and
  the mapping is unit-tested on the view model. The line is drawn half in each neighbouring cell's margin, i.e. exactly in the 2 px
  gap (verified to the pixel, below).
- **No ghost adorner.** The handoff makes it optional; the 35% source fade, the line/highlight and the system Move cursor are
  enough, and a ghost could not leave the panel window anyway.
- **Hit-testing by cell.** The relative X is measured across the tile's grid cell (tile + its 1 px margin), so the gaps between
  tiles belong to a tile and the indicator never flickers off while crossing a gap. The difference from the tile itself is 1 px of
  ~106.
- **Collapsed grid: no auto-expand while dragging** (the prototype doesn't either). Only the 12 shown tiles are targets; dropping
  "after" tile 12 still works, and Show all must be clicked before dragging to reach later positions (the button is replaced by
  the hint during the drag).
- **"Folder created" hint:** in the open folder's header, right after the folder name (11.5 px Ink60, the rename popup's "Original
  name" style), so the panel's height doesn't change when it goes. It goes after **6 s**, on the next mouse press anywhere in the
  panel, when the folder closes or another opens, when a new drag starts, or when the menu closes.
- **Drop on the dragged tile, on no tile, outside the grid, or Esc → nothing changes** (and nothing is saved). The cursor shows
  "no drop" there. Our drag data is a private clipboard format, so no other app accepts it, and the grid ignores foreign drags.
- **Edge auto-scroll:** while dragging, a 16 ms timer checks the cursor against the body viewport: within 40 DIP of the top or
  bottom edge (or up to 40 DIP outside it, e.g. over the header row), and within its width, the body scrolls 1–8 DIP per tick,
  faster toward the edge. After a scroll the drop target under the still cursor is re-evaluated. The timer runs inside
  DoDragDrop's modal loop (verified).
- **Lifecycle inside the modal loop:** Esc cancels the drag (WPF's default QueryContinueDrag) and is not passed on to close the
  menu; a popup open at drag start is closed (in practice a press with a popup open only closes the popup, so a drag can't even
  start then); a Deactivated during the drag is deferred to its end (hiding the panel inside the loop would pull the drag source
  away). The toggle guard isn't involved: a pin click needs the mouse, which the drag holds.
- **Click vs drag:** the drag takes the mouse capture from the pressed Button, so the Button never sees a completed click; a drag
  never launches or toggles. Verified live (no "Launch" in the log after 12 drags, incl. one released on its own tile).

### Step 12 — verification (2026-10-13, Debug, real inventory; panel on the secondary 2560×1440 monitor at 100 %)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 573 (74 new): `PinnedDragTests` (hit-zone → indicator theory
  incl. the 28/72% boundaries and the 50% split, position ↔ indicator, hint texts; header hint for app / folder / folder-app,
  source marking and clearing; refused BeginDrag cases; one target at a time; nothing over the dragged tile / no tile / a hidden
  tile; folders split at 50%; no merge back into the own folder; merge onto a folder; drops with a real `StartState`: reorder,
  merge creates "Folder" [target, dragged] + opens it + hint, hint dismissal (dismiss, close, other folder, next drag, menu
  close), merge onto a folder appends, drag out of a 3-app folder keeps it open, out of a 2-app folder turns it back into the app
  and closes it, merge out of one folder onto an app, folder reorder, drop on itself / nowhere / without a drag, refused drop,
  menu close ends the drag, re-scan mid-drag), `DragGestureTests` (threshold per axis, click, once-only start, button-up reset),
  `AutoScrollTests` (zones, speed ramp, outside, short viewport), `AppModelTests` (Drop saves and refreshes before returning,
  folder cleanup saved, refused on the placeholder / invalid drop raises nothing).
- **Real app** (state.json backed up, a 10-pin test state written directly, restored afterwards: SHA-256 `325531bf...` identical).
  A scratch driver (scratchpad only) gave the panel the foreground with `AttachThreadInput` + `SetForegroundWindow` (no input) and
  checked before every input batch that the foreground window **and** the window under every input point were OttoStart's.
  Tile positions came from UI Automation. Drags were real `SendInput` press / 16 moves / release.
  - Reorder (Calculator after Photos): mid-drag frame matches screenshot 07 — "Drop on an app to make a folder" in accent at the
    header's right, Calculator at 35%, the accent line in the gap after Photos: pixel-measured at screen x 3941–3942 (Photos' right
    edge 3941, Terminal's left 3943) from y 132 to 174 for a tile spanning 122–205, i.e. 10 below the top and 30 above the bottom.
    Dropped: order updated, saved, nothing launched.
  - Merge (Notepad onto Paint, middle): mid-drag frame matches 08 (accent 20% fill, accent outline, radius 8). Drop created
    "Folder" [Paint, Notepad] in Paint's place, opened it at once with "Folder created — right-click it to rename" in its header;
    the hint was gone ~6 s later without input.
  - Firefox onto the folder → appended. Notepad dragged out of the open folder to before Thunderbird → moved, folder stayed open
    with [Paint, Firefox], the dragged app faded in the folder panel during the drag.
  - Folder dragged (hint "Drop to reorder", folder faded, 50% split) → moved after Terminal. Paint dragged out of the 2-app folder
    → the folder turned back into Firefox in its spot and the folder panel closed.
  - Esc mid-drag (over a merge target) → drag cancelled, nothing changed (state hash equal), panel stayed open; releasing on the
    "Newly installed" header (not a tile) and on the dragged tile itself → nothing changed.
  - Plain clicks on a folder tile still toggle it (closed, reopened) after drags.
  - Auto-scroll: holding 26 px above the body's bottom edge scrolled the body ~210 px in 1.5 s; moving to the top edge scrolled it
    back to the top; the drop afterwards applied.
  - Esc with no drag closed the panel as before. Log: one "Drop:" line per drop, no Launch, no error.
- Not exercised live: Deactivated during a drag (would need another window to take the foreground mid-drag), a popup open at drag
  start (a press with a popup open only closes it), 125–200 % DPI (both monitors are 100 %).
- Left on the machine: no OttoStart process, no Run entry, state.json byte-identical; the log has the test runs. Screenshots and
  the driver are in the session scratchpad only. Never wrote to the Start Menu folders, never touched a power item.

### Step 12 — review fixes (2026-10-13)
1. **A dragged item that vanished mid-drag is not dropped.** `PinnedViewModel` checks that the source is still shown (its grid
   tile is in `Tiles`, or its app is still in that shown folder) for every indicator and drop; otherwise no indicator and
   `NotApplied` (nothing saved). A re-scan that hides the source also clears the indicator already shown. Target not shown →
   refused, as before. Tests: the reviewer's scenario ([a, b, c], drag a, re-scan drops a, release on the middle of c → no folder,
   nothing saved), the same for an app dragged out of a folder, and a target that vanished.
2. **Drops only on the visible part of the grid.** New pure `Panel/DropHitArea.Contains(gridSize, viewportInGrid, point)`: the
   grid rect intersected with the body's viewport (in grid coordinates). `PinnedView.TileAt` (DragOver, Drop, the auto-scroll
   refresh) and `OnDragLeave` use it, so a cursor over the header/search field above a row scrolled under it, or below the
   viewport, shows no indicator and drops nothing. Tests: `DropHitAreaTests` (fully visible, clipped at the top as in the
   reviewer's scenario, clipped at the bottom, scrolled out).
3. **Drag lifecycle is a pure type**, `Panel/DragActivation` (like `PopupActivation`): `OnDragStarted(popupOpen)` → close the popup;
   `OnDeactivated(popupOpen, checkPending)` → `DeferToDragEnd` / `DeferToPopups` / `Close`; `OnDragEnded()` → whether to check;
   `ShouldCloseAfterDrag(panelOpen, foreground)` (the foreground is classified with `PopupActivation.Classify`; panel or popup →
   stay); `AllowsMenus(panelOpen)`. `PanelController` only wires it (the check still runs at Input priority after the drag); new
   `PopupController.Handle`. Tests (`DragActivationTests`, with a real `PanelToggle` + `ToggleGuard`): deactivate mid-drag → no hide;
   drag end with a foreign / no foreground → hide, reported to the toggle guard; panel or popup foreground → stays; panel already
   hidden → nothing; no deactivation → no check; a stale flag from an earlier drag is forgotten; no drag → old behaviour; popup
   closed on drag start; menus blocked during a drag.
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 592 (19 new). Unit tests only (no real-UI re-run); no
  OttoStart process left, state.json untouched.

### Step 11 — what was built
- **View models** (`src/OttoStart/ViewModels/`, UI-free): `PopupViewModel` (one popup at a time: `Kind` None/AppMenu/
  FolderMenu/Rename/Power, `Content`, `Width` 224/180/272, `Opener`, `IsPowerOpen`, `Changed` → Opened/Replaced/Closed;
  `OpenForApp`, `OpenForFolder`, `TogglePower`, `HandleEscape`, `Close`), `PopupMenuViewModel` + `MenuItemViewModel`
  (glyph key, label, enabled, command) + `MenuSeparatorViewModel`, `RenameViewModel` (title, text, original name, Reset,
  error line, Save/Cancel/Reset), `IPopupActions`.
  - App menu (every surface: pinned tile, open-folder tile, Newly installed cell, All row and child row, search result):
    Pin to Start / Unpin from Start (by `StartState.IsPinned`, i.e. pinned anywhere), Rename, separator, Run as
    administrator, Open file location. Folder menu (pinned folder tiles): Rename folder, Unpin from Start (`UnpinFolder`).
    All-list folder rows have no menu.
  - Pin/Unpin/Reset: the popup closes first (focus goes back), then the Core rule runs through the model.
- **`Actions/PopupActions`** (the app's `IPopupActions`): state changes via the new **`AppModel.ChangeState(Func<StartState,bool>)`**
  (runs the rule; if it changed something: save + `Changed`, so every section refreshes; refused while the state is a
  placeholder). Run as administrator / Open file location go through `SystemActions` and close the panel on success, like a
  launch (`PanelToggle.ShouldCloseAfterLaunch`, so a reopen meanwhile is not closed). Power closes the panel, then calls
  `SystemActions.Power`. `IPanelCloser` (implemented by `PanelController`: `OpenCount`, `CloseAfterAction(reason)`).
- **View** (`src/OttoStart/Panel/`): `PopupWindow` (one window that is exactly the popup surface: SurfaceRaised, 1 px
  BorderPopup edge drawn on top, radius 10, padding 4; DataTemplates for menu items, separator, rename form) and a second
  `ShadowWindow` in popup mode (`UsePopupShadow`: blur 40, depth 16, opacity 0.5, radius 10), click-through, behind it.
  Owner chain panel → popup shadow → popup. `PopupController` shows, places (physical pixels, `SetWindowPos`, DPI re-check
  as the panel does), activates and hides them. `PopupPlacement` (pure): see decisions. `ResourceKeyConverter` (glyph key →
  Glyphs.xaml string).
- **PanelWindow**: right-click (MouseRightButtonUp) on any Button whose DataContext is an `AppItemViewModel` or
  `PinnedFolderViewModel` raises `ItemMenuRequested`; Menu key / Shift+F10 likewise for the keyboard-focused item, or (focus in
  the search field while searching) for the first result. A mouse press anywhere in the panel while a popup is open only
  closes the popup (the press and a right-button release are swallowed); the wheel doesn't scroll under an open popup. Power
  button click → `PowerClicked`.
- **PanelController**: Esc → `PopupController.HandleEscape()` first, then the panel; `Hide` closes the popup first; the
  panel's Deactivated is deferred to the popup controller while a popup is open (see decisions).
- **Theme**: `MenuItemStyle`, `RenameBoxStyle`, `PopupButtonBaseStyle`, `PopupCancelButtonStyle`, `PopupSaveButtonStyle`,
  `ResetButtonStyle`; popup metrics in Metrics.xaml; `MenuGlyphFontSize` 13; `Ink85` (#D9E9ECF2, the prototype's Cancel text
  colour, not in the token table). `PowerButtonStyle`: Fill10 while `Tag` = true (menu open), and **not focusable** (like the
  other clickable elements since step 10's review fix 2).

### Step 11 — decisions (implementer)
- **Popups are separate windows, activated.** The popup window takes activation so it owns the keyboard (rename box, arrow
  keys, Esc): focus is trapped in it until it closes. Activation leaving the panel raises the panel's Deactivated, so while a
  popup is open (or a check is pending) Deactivated is not acted on at once: `PopupController.OnDeactivated` re-checks
  `GetForegroundWindow()` at the next Input-priority dispatcher turn. Foreground = popup → nothing; = panel → close only the
  popup; anything else → close the whole menu via `PanelToggle.OnDeactivated()` (so the toggle-race guard still sees it: a
  pin click while a popup is open closes everything and the following signal is ignored). The popup's own Deactivated goes
  through the same check. Closing a popup deliberately re-activates the panel *before* hiding the popup and returns focus to
  the opener (if focusable, from step 13) or to the element focused before (the search field today).
- **Click outside**: inside the panel → closes only the popup (the press is consumed, nothing launches); outside the panel →
  the focus check closes popup and panel. Right-clicking another item while a menu is open only closes the menu (as the
  prototype does).
- **Placement** (`PopupPlacement.Compute`, pure): right-click menu top-left at the cursor; from the keyboard, at the item's
  bottom-left. Kept inside the anchor monitor's clear area (= work area; `PanelPlacement.ClearArea` so an auto-hide taskbar's
  space is also avoided) with an 8 DIP margin: moved left to fit; if it doesn't fit below it **flips above** the anchor (the
  prototype's rule), else pushed inside. Rename re-runs the same placement from the same anchor with its own size. Power menu:
  6 DIP below the button, right-aligned with it, same clamping. Popups may extend past the panel. The popup shadow window is
  cut to the clear area (never over the taskbar), like the panel's.
- **Disabled items** (Run as administrator for packaged and .url apps per step 7; Open file location without a known
  location; Pin/Unpin/Rename while the state is not loaded): label and icon in **Ink42** (the dimmest text token), no hover
  highlight, arrow cursor, `IsEnabled=false` (UIA reports disabled), clicking does nothing. No tooltip.
- **Rename feedback**: the box has `MaxLength` = 64 UTF-16 units (DECISIONS "Rename length cap"). That is not the same as Core's
  rule (64 code points after trimming): many emoji are capped earlier, and spaces count. TooLong can still happen, e.g. when an
  app's original name is over 64 characters and the edit leaves it over. If Save gets TooLong or Invalid (e.g. a pasted lone
  surrogate) the popup **stays open** and a line under the box (11.5 px, accent) says "Use 64 characters or fewer" / "This
  name can't be used"; editing clears it. Nothing is saved. NotFound (folder gone meanwhile) just closes.
- **Power menu: no confirmation**, like the Windows Start menu. An item closes the popup and the panel, then runs the
  command (state saved first by `SystemActions.Power`).
- **Run as administrator / Open file location close the panel only when they succeed** (a cancelled UAC prompt keeps it open).
  Pin/Unpin/Rename keep the panel open (like Windows).
- **Menus from the mouse open with no item highlighted; from the keyboard the first enabled item is focused.** Up/Down cycle
  the enabled items. *(Superseded by review fix 1 below: hovering no longer focuses, Enter only runs an arrow-reached item,
  Space runs nothing.)* Full keyboard model and focus outlines: step 13.
- **Menu key / Shift+F10 today**: items are not focusable until step 13, so with focus in the search field these open the
  menu of the first search result (the one Enter launches); with no search the search field keeps its own Cut/Copy/Paste menu.
- **Implementation gotcha (fixed)**: the popup window is hidden between popups, and a hidden window gets no layout pass, so the
  new content's measure invalidation never reached the surface and the second popup measured 8 px tall (only the padding).
  `PopupController.Place` now invalidates the whole popup tree before measuring.

### Step 11 — verification (2026-10-13, Debug, real inventory; panel on the secondary 2560×1440 monitor at 100 %)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 457 (85 new: `PopupViewModelTests` — menu labels,
  glyphs and enabled states on all six surfaces, pinned-in-folder → Unpin, disabled Run as admin for packaged/.url, disabled
  Open file location without install folder, disabled items do nothing, not-loaded state disables Pin/Rename, pin/unpin/
  unpin folder, rename save (trimmed)/empty/original/cancel/reset/too long (stays open, message, cleared by editing)/invalid/
  folder rename/empty folder name/folder gone, power toggle + each item, Esc order incl. rename → closes instead of back to
  the menu; `PopupActionsTests` — real `AppModel` + `SystemActions` with `FakeShell`/`FakePower`: pin saved and the app leaves
  Newly installed at once, rename/reset saved, nothing changes before load, run as admin closes the panel only on success,
  a reopen during Open file location isn't closed, each power item closes the panel *before* the fake power call, power
  failure logged not thrown; `PopupPlacementTests` — cursor, right/left/top edges, flip above, pushed inside, larger than
  area, negative-coordinate monitor, keyboard anchor, rename at the same anchor, power menu right-aligned 6 below / at the
  screen top / flipped, scale 1.5/2, shadow rect cut at the taskbar; `AppModel.ChangeState`; theme keys/styles and the power
  button not focusable).
- **Real app** (state.json backed up first and restored afterwards, SHA-256 `325531bf...` identical, `cmp` identical):
  - Foreground: started from a background shell the panel opens inactive (known). My scratch driver gave the panel the
    foreground **without synthesized input** (it briefly attached to the foreground thread's input state with
    `AttachThreadInput` and called `SetForegroundWindow` on the panel; Firefox was in the foreground, the user idle). Every
    input batch was sent only after the driver confirmed the foreground window was OttoStart's and the window under the click
    point was OttoStart's.
  - Right-click on the Newly installed "Claude" cell: menu at the cursor (224×145), Run as administrator dimmed (packaged),
    hover highlight, panel stayed open (no Deactivated close); Esc closed only the menu; Pin to Start (keyboard Down+Enter and
    later by mouse) pinned it and it left Newly installed at once; right-click on the pinned tile → "Unpin from Start" → gone,
    and it did not come back to Newly installed (dismissedNew).
  - Search "calc" + Shift+F10: menu for the first result, first item focused, flipped above the row (no room below) and
    extending past the panel's top edge; mouse "Pin to Start" pinned Calculator. Rename popup replaced the menu at the same
    anchor (272×165): title, accent box with the name selected, "Original name: Calculator", no Reset; typed "Calc test" + Enter
    → saved, the row showed the new name; reopened: Reset shown; Reset cleared the rename.
  - Esc order: menu open → Esc closes the menu, panel stays; Esc again → "Panel closed (Esc)".
  - (Sizes in this list are from before review fix 4: the app menu is now 224×147, the power menu 180×138.)
  - Power menu: 180×136, right edge = the button's right edge, top 6 below it, button in its open look; closed with Esc, with a
    second ⏻ click, and with a click elsewhere in the panel. A click on the Calculator tile while the power menu was open
    only closed the menu (Calculator not launched). **No power item was ever clicked.**
  - Focus going elsewhere (the driver's own window took the foreground) with a menu open → "Popup: focus went elsewhere;
    closing the menu" → "Panel closed (deactivated)".
  - Not exercised in the real app: the folder menu (folders can only be made by dragging, step 12; writing a test state with a
    folder was not possible this session) — covered by unit tests. Open file location and Run as administrator were not
    clicked (no Explorer window or UAC prompt opened).
- **Compared with the screenshots**: 03 (app menu): same width, item height, icon column, separator, radius and shadow;
  Fluent glyphs instead of the text glyphs. 04 (folder menu): not seen live (above). 05 (rename with Reset): layout, accent
  box, original-name row with Reset on the right, Cancel/Save match closely. 06 (power menu): position under the button,
  right-aligned, items and glyphs match.
- Left on the machine: no OttoStart process, no Run entry, state.json byte-identical; no Explorer window opened; temporary
  DEBUG logging removed. The log has the test runs. Screenshots and the driver are in the session scratchpad only.

### Step 11 — review fixes (2026-10-13)
1. **Power menu safety** (DECISIONS "Power menu activation rules (safety)"), for all popups via the new pure
   `Panel/MenuInput` that `PopupWindow` feeds every key and text event:
   - Hovering never moves keyboard focus (the hover-focus handler is gone; the hover look is the `IsMouseOver` trigger).
   - Enter runs a menu item only if keyboard focus reached it by the keyboard (Up/Down, or the first item of a menu opened
     from the keyboard). An item focused any other way (a mouse press released elsewhere) is not run; Enter with nothing
     focused does nothing.
   - Space never runs a menu item (key-down swallowed, key-up too).
   - Any printable text while the power menu is open closes it and is typed into the search field at the caret
     (`PopupWindow.TextRouted` → `PanelWindow.TypeIntoSearch`); later keys go to the search field.
   - A click runs an item only when press and release are both on it (`ClickMode=Release`, set explicitly in `MenuItemStyle`).
   - Rename popup: Enter in the box saves; Enter on a focused Cancel/Save/Reset presses it (unchanged).
   - Tests (`MenuInputTests`): the reviewer's scenario (hover Shut down and Restart, type "visual studio" → no power call,
     the menu closed, the search field got "visual studio"), hover never arms Enter, Enter only on the arrow-reached item,
     Space never runs an item even arrow-reached (and routes " "), control characters not routed, text in other popups not
     routed, reopening forgets the keyboard item, disabled item, rename keys untouched; theme test: `ClickMode.Release`.
2. **Deferred-Deactivated decision is a pure helper**, `Panel/PopupActivation`: `ShouldDefer(popupOpen, checkPending)` (panel's
   Deactivated), `Classify(foreground, popup, panel)` → Popup/Panel/Other/None, `Decide(owner, popupOpen)` → Nothing /
   ClosePopup / CloseMenu. `PanelController` and `PopupController` use it. `PopupActivationTests`: all classify/decide/defer
   cases, and with a real `PanelToggle` + `ToggleGuard`: popup takes activation and click inside the panel leave the guard
   untouched; foreground elsewhere or none closes the menu and the following signal stays closed; CloseMenu after the panel
   already closed doesn't mark the guard.
3. **Right-release swallow** is `Panel/RightReleaseSwallow`: armed only by a right-press that closed a popup, cleared by the
   next press of any kind (so a release off the panel can't strand it) and when the panel hides
   (`PanelWindow.ResetPointerState`, called from `PanelController.Hide`). `RightReleaseSwallowTests`.
4. **Popup sizing**: content now sits 5 px in (1 px border + 4 padding, the prototype's border-box): new `PopupContentMargin`
   = 5. Items are 214 wide; the app menu is 224×147 and the power menu 180×138, as in the prototype (checked in the real app).
5. STATUS wording on the rename cap corrected (DECISIONS "Rename length cap").
- Real-app re-check (same method and input rule as before; state.json restored afterwards, `cmp` identical, `325531bf...`):
  app menu 224×147; hovering "Rename" then Enter did nothing (menu stayed open, nothing renamed or pinned); power menu
  180×138; typing "abc" with the power menu open (pointer not on the menu) closed it and the search field showed "abc" ("NO
  APPS FOUND"), no doubled or lost letters. No power item was clicked, and Space/Enter were never pressed with the power
  menu open.
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 493 (36 new).
- **Re-review follow-ups (2026-10-13):** (1) the power menu never arms an item on open, whatever the opened-from-keyboard
  flag: `MenuInput.ShouldArmFirstItem` checks the popup kind, and `PopupWindow.FocusInitial` uses it. (2) Space in the power
  menu is routed to the search field like other text, on key-down (a handled key-down yields no TextInput), and closes the
  menu; it never activates an item, even an arrow-focused one. Tests in `MenuInputTests` (6 new). Unit tests only; no
  real-UI power interaction. `dotnet test`: Core 326, app 499.

### Step 10 — what was built
- **View models** (`src/OttoStart/ViewModels/`, UI-free, pattern of `PinnedViewModel`: `Update(...)`, reuse by key,
  `CollectionSync`):
  - `NewlyInstalledViewModel` (`PanelViewModel.NewlyInstalled`): `Items` (`NewAppViewModel`: 32 DIP icon, `DateText`)
    from `StartState.NewlyInstalled`, newest first; `HasItems` hides the whole section (header and rule included).
    Cells reused by appId.
  - `AllAppsViewModel` (`PanelViewModel.All`): `Folders` (`AllFolderViewModel`: Name, Count, IsExpanded,
    `ToggleCommand`, `Children`) and `Apps` (folderless, `ListAppViewModel`: 28 DIP, `IsNew`); `AnyExpanded`,
    `ToggleLabel` ("Collapse all" while any folder is open, else "Expand all"), `ToggleAllCommand`. Folder children
    (`ListAppViewModel`, 24 DIP) are created on a folder's **first expand** only, then kept in sync. Folders reused by
    name (case-insensitive), apps by appId.
  - `SearchViewModel` (`PanelViewModel.Search`): `Results` (`SearchResultViewModel`: 28 DIP, `FolderName`) from
    `AppSearch.Search`, `Label` = `AppSearch.CountText` upper-cased ("2 APPS"), `LaunchFirst()`. Rows reused by appId
    while typing.
  - `PanelViewModel` now takes all four sections + a `TimeProvider`: `Update(state, inventory, isReady)` updates every
    section (and re-runs the search while searching) and remembers its inputs; `SearchText` runs the search on each
    keystroke; `IsSearch`; `LaunchFirstResultCommand`; `PrepareToOpen()` (day rollover, below); `IconScale` goes to
    every section; `ResetTransientState` clears the search and Pinned's temporary state but **not** the All expand state.
  - `LaunchGate`: one launch at a time for the whole panel (App passes `gate.LaunchAsync` to every section).
- **Views** (`src/OttoStart/Panel/`): `NewlyInstalledView.xaml` (Rule + header, 3-column `UniformGrid`; cell = 32 px
  icon with the New dot (8 px accent ellipse on a 12 px Surface ellipse = the 2 px ring, margin 0,-5,-5,0 = 3 px
  overhang), name 13 Ink92 / date 11 Ink60, ellipsis), `AllAppsView.xaml` (Rule + header + Expand all button; folder
  rows: caret E76C/E70D 9 px Ink78 in a 12 px column, 28 px Fill10 tile with E8B7 12 px Ink75, name 13.5 Ink92, count
  Cascadia Mono 11 Ink68; children container margin 21,2,0,6 / 1 px IndentRule left line / 16 px padding with 24 px
  child rows (13 Ink82); folderless rows with the empty 12 px caret column, 28 px icons, "New" tag 11 SemiBold accent),
  `SearchResultsView.xaml` (label + rows: 28 px icon, name 13.5 Ink92, folder line 11 Ink42). `SpacedTextBlock`: a
  small FrameworkElement for the label's letter spacing (WPF TextBlock has none; 0.14 em = 1.54 px). Every app
  surface is a `Button` whose DataContext is an `AppItemViewModel` (App/AppId), the step 11 attach point.
- **PanelWindow body**: two `ScrollViewer`s in one cell: `BodyScroller` (Pinned, Newly installed, All; collapsed
  while `IsSearch`) and `SearchScroller` (results; visible while `IsSearch`). Enter in the search box =
  `LaunchFirstResultCommand` (KeyBinding). A new query scrolls the results to the top. `ScrollBodyToTop()` is called
  by `PanelController.Hide`; `PanelController.Show` calls `ViewModel.PrepareToOpen()` first.
- **Theme**: `ListRowStyle`, `ChildRowStyle`, `NewCellStyle`, `SectionLabelStyle`, `NewTagStyle` (Controls.xaml); the
  section/row/child/New-dot/search-label metrics (Metrics.xaml); `SearchLabelLetterSpacing` (Typography.xaml).
- **Pinned tweak**: the empty line ("Right-click an app...") got a 12 px bottom margin so the next section's rule sits
  20 px below it, as it does below the grid (it was cramped at 8 px; Otto's real state has nothing pinned).

### Step 10 — decisions (implementer)
- **Folders A→Z by name** (current culture, ignore case; the spec's fixed category order doesn't apply, overrides #2).
  Children and folderless apps A→Z by **display name**, ties by appId.
- **Expand state is session-only and kept across menu opens** (and across re-scans, searches, and a folder briefly
  disappearing), keyed by folder name case-insensitively. All folders start collapsed when the app starts. The browse
  view **scrolls back to the top on every close** (like Windows' Start; Show all and the open pinned folder reset too).
- **"New" tag also on child rows** inside folders, not only folderless rows (the prototype only had loose apps; with
  real Start Menu folders most new desktop apps live in a folder, and the acceptance criterion says "matching apps in
  the All list"). No tag on folder rows.
- **Day rollover:** the rule counts local calendar days, so it can change without any scan. `PrepareToOpen` compares
  today's local date (injected clock) with the date of the last `Update` and updates everything if it changed; else it
  costs one date comparison on the open path.
- **Enter in the search field launches the first result** (the handoff leaves keyboard to the developer; step 13 does
  the rest). No-op when not searching or with no results.
- **Search swap/restore:** separate scrollers, so the browse view (expand state and scroll offset) is untouched while
  searching; verified in the real app (identical frames before and after "s" + Backspace, apart from the caret).
- **The panel shrinks to the search results** (it is content-sized up to the max height, as in the prototype); with
  "No apps found" it is just the header + label. Re-anchored to the taskbar by the existing SizeChanged path.
- **Expand all button hidden** (not collapsed) while there are no folders (before the first scan).
- **Search runs regardless of `isReady`** (inventory only; the placeholder state has no renames); the browse sections
  wait for `isReady` as Pinned does.

### Step 10 — verification (2026-10-13, Release unless noted; real inventory 248 apps, 39 folders; secondary monitor 100 %)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 361 (21 new in `BodyViewModelsTests`: All sort
  (folders, folderless by display name, children), lazy children, collapsed default, Expand/Collapse-all label incl.
  PropertyChanged, expand state across re-scan / case change / disappearing folder, item reuse with Add-only events,
  rename re-sort in place, New tag rules on loose and child rows, not-ready; Newly installed order, date text, hidden
  when empty, launch and pin removing one cell (Remove-only events), click launches; **day rollover with an injected
  clock** (no work on the same day; after midnight an app ages out of both Newly installed and the New tag, and
  "today" becomes "yesterday"); search swap + label texts + clearing keeps the expand state, row reuse while typing,
  re-run on model change, Enter launches the first result only while searching, launch from every surface, reset keeps
  the expand state, icon scale to every section, `LaunchGate`. Theme key test extended.)
- **Real app** (state.json backed up first; restored afterwards, SHA-256 identical `325531bf...`):
  - Default view: Pinned (empty line), Newly installed (Claude, Snipping Tool: real recent apps), All with 39 folders
    collapsed, then the folderless apps. With a test state (Calculator renamed "Zeta Calculator" first seen today, VLC
    2 days, Terminal 3 days): 5 cells in 2 rows, newest first, correct date lines, New dots; "New" tags on the
    folderless rows (Snipping Tool, Terminal, ...).
  - Expand all: every folder open with indented children and the left line under the caret column; label "Collapse
    all"; reopening the menu keeps them open and starts at the top.
  - Search "s": "149 APPS", rows with folder lines; Backspace restores the browse view with the same folders open and
    the same scroll offset.
  - Typing "zeta" + Enter launched Calculator (logged, recorded in the test state); on the next open it was gone from
    Newly installed. Calculator was closed again.
- **Compared with the screenshots:** 01: section order, rules, header sizes, 3-column cells with dot and date line
  match; vertical offsets within 2-3 px (header text 27 px below the rule vs 24; icon row 45 below the header vs 43).
  10: the handoff's PNG shows the same top-of-panel frame as 01 (only "Collapse all" visible), so it was compared via
  the expanded list: caret, folder tile, counts, indent line and child rows as specified. 09: label 20 px from the
  panel edge as in the reference, mono upper case with spacing; rows are 51 px apart vs 45 in the reference because
  Segoe UI's line height (13.5/11 px text) is larger than the renderer's Helvetica/Arial fallback (same cause as the
  step 9 tile labels). Kept: the spec names Segoe UI Variable.
- **Measurements** (signal → first frame, from the log):
  - Warm opens: **14-19 ms** with everything collapsed, **14-17 ms with all 39 folders expanded** (~210 extra rows);
    step 8 was 11-18 ms. First open after start: 63-80 ms (step 8: 65-75).
  - **Expand all, first time in a process: ~113-125 ms** click → frame presented (VM ~14 ms incl. JIT and ~210 child
    VMs; WPF creating and laying out ~210 rows ~95 ms). Debug: ~500 ms. Every later Expand/Collapse all: **13-34 ms**.
    First expand of a single folder: ~43 ms, later ~15 ms. Children are already lazy (VMs on first expand, containers
    only once visible), so the remaining one-time cost is the row visuals themselves; accepted (once per process,
    Expand all is rare). Option if QA disagrees: pre-realize the rows at idle after the first scan.
  - Search: typing "s" (149 rows created) shows no visible lag; not separately timed.
- Left on the machine: no OttoStart process, no Run entry, state.json byte-identical; temporary screenshots deleted;
  the log has the test runs. **Incident:** once the panel had already closed (my own toggle) before a scripted click
  + typing, so the click landed on an empty spot of the browser's tab strip on the second monitor and "zeta" + Enter
  went to the browser page; nothing visible changed (same page, same address). Later input was sent only after
  confirming the panel was open. The protected-service clone of OttoStart.exe (step 7) holds the exe for ~13 s after
  the app is stopped, which blocks an immediate rebuild.

### Step 10 — review fixes (2026-10-13)
1. **Time-zone / clock changes.** `HostWindow` raises `TimeChanged` on WM_TIMECHANGE; `ResidentHost.OnTimeChanged` calls
   `TimeZoneInfo.ClearCachedData()` (so `TimeProvider.System.LocalTimeZone` is the new zone), logs the new zone, and
   raises `ResidentHost.TimeChanged`; App wires it to `PanelViewModel.InvalidateDate()`, which makes the next
   `PrepareToOpen` re-evaluate unconditionally (a zone change can move first-seen dates to another local day while
   today's date stays the same). Tests: `TimeZoneChange_ReevaluatesOnTheNextOpen_EvenWhenTodaysDateIsUnchanged`
   (UTC−7 → UTC swapped on an injected clock: not re-evaluated without the signal, "Installed 3 days ago" + New tag
   after it, then no further work) and WM_TIMECHANGE in `HostWindowTests`.
2. **Clicks keep keyboard focus in the search field:** `Focusable=False` on `TextButtonStyle` (Show all, Expand all,
   and `CloseButtonStyle`), `PinnedTileStyle` (and the folder / folder-panel tile styles) and `ListRowStyle` (and
   `ChildRowStyle`, `NewCellStyle`). Mouse clicks still run the commands. Test: a theory over all eight styles.
   Real-app check not possible: the panel opened without foreground rights (started from a background shell), so per
   the input rule no click was sent.
3. **Tests added:** `LaunchGate` reopens after a synchronously throwing and after a faulted launch (the exception
   reaches the caller; App's `LaunchFromPanelAsync` catches everything anyway); a folder expanded then collapsed still
   gets added and removed apps on a re-scan and shows them on the next expand; the time-zone change (1).
4. **Pinned's own `_launching` guard removed:** `PinnedViewModel.Launch` is now `_ = _launch(item.App)` like the other
   sections; the panel-wide `LaunchGate` is the only guard. The Pinned test for ignored clicks now goes through a gate.
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 372 (11 new). Left on the machine: no OttoStart
  process, no Run entry, state.json unchanged (`325531bf...`).

### Step 9 — what was built
- **View models** (`src/OttoStart/ViewModels/`, all UI-free except `AppIcon`; no dispatcher needed):
  - `PinnedViewModel` (the section, `PanelViewModel.Pinned`): `Update(state, inventory, isReady)` rebuilds from
    `StartState.VisiblePinned` (missing apps hidden per Core) with display names (`StartState.DisplayName`);
    `Entries` (all visible), `Tiles` (the first 12 or all), `HasMore` (> 12), `ShowAll`, `ToggleLabel`
    ("Show all" / "Show less"), `ToggleShowAllCommand`, `IsEmpty`, `OpenFolder` + `ToggleFolder` /
    `CloseFolderCommand`, `IconScale`, `ResetTransientState()`. Tile view models are reused by entry key, folder
    apps by appId (`AppIds.Comparer`); `CollectionSync.Sync` applies moves/inserts/removes (never Reset), so the
    ItemsControl keeps its containers on a re-scan, launch, rename or reorder.
  - Tiles: `IPinnedTileViewModel` (`Key` = `PinnedEntry.Key`, `Name`); `AppItemViewModel` (App, AppId, Name,
    Icon, IconSize, `ActivateCommand`) with `PinnedAppViewModel` (+Key, 34 DIP) and `FolderAppViewModel`
    (+FolderKey, 32 DIP; = `DragSource.FromFolder(FolderKey, AppId)`); `PinnedFolderViewModel` (Key, Name,
    `Items`, `Preview` = the first four apps' 11-DIP `AppIcon`s, `IsOpen`, `ActivateCommand` = open/close).
  - `IconProvider` delegate (the app passes `IconCache.Get`), `RelayCommand`, `CollectionSync`.
  - `PanelViewModel(PinnedViewModel)`: passes `IconScale` on; `ResetTransientState()` (search text, Show all,
    open folder) is what `PanelController.Hide` now calls.
- **View** (`src/OttoStart/Panel/`): `PinnedView.xaml` (UserControl in `PanelWindow`'s `Body`, DataContext
  `Pinned`): header (`Border` MinHeight 44, padding 2,6,2,12; "Pinned" 14 SemiBold; the text button), the empty
  line (13 px Ink60, padding 2,8), the 6-column `UniformGrid` ItemsControl (margin 0,0,0,20; tile margin 1 = 2 px
  gaps), and the open-folder panel (`ContentControl` bound to `OpenFolder`, collapsed when null; margin
  0,−12,0,20, padding 16,14,16,16, Fill5 + Fill10 edge, radius 12; name 13 SemiBold + "Close" with the E711 glyph;
  6-column grid of 32 px tiles). Implicit DataTemplates per tile view model; tiles are `Button`s
  (`PinnedTileStyle` / `PinnedFolderTileStyle` (Hover while `IsOpen`) / `FolderPanelTileStyle` (HoverInPanel)),
  hand cursor, hover instant, `AutomationProperties.Name` = the label. Opening a folder scrolls its panel into
  view (`BringIntoView` after layout). `AppIconView` (Control; Fill10 placeholder with the given radius until
  the image loads; image not clipped, high-quality scaling). `RoundedClipGrid` (see decisions).
- **Theme**: `TextButtonStyle`, `CloseButtonStyle`, the three tile styles, `TileLabelStyle` (11.5 px, line height
  14.95, Ink86, ellipsis), the `AppIconView` template in `Controls.xaml`; Pinned metrics in `Metrics.xaml`;
  `TileLabelLineHeight`, `CloseGlyphFontSize` in `Typography.xaml`.
- **Wiring** (`App.xaml.cs`): `PinnedViewModel` with `host.Icons.Get` and `LaunchFromPanelAsync`;
  `AppModel.Changed` → `Update(model.State, model.Inventory, model.StateReady && Inventory != NotScanned)`.
  Launch: `SystemActions.LaunchAsync` (records launched + saves), then `PanelController.CloseAfterLaunch()` if it
  succeeded and the panel wasn't reopened meanwhile (`PanelController.OpenCount`). Further clicks are ignored
  while a launch is running.
- **Step 8 fixes found while verifying** (`PanelController`, `PanelWindow`): see decisions (clip, DpiChanged).

### Step 9 — decisions (implementer)
- **Show all button only when there are more than 12 entries**; at ≤ 12 it is **hidden** (Visibility.Hidden, so
  the header keeps its height), not disabled: a disabled button that can never do anything is noise. Hidden
  entries (missing apps) don't count. When the count drops to ≤ 12, `ShowAll` switches off.
- **Temporary state resets when the menu closes** (with the search text, as in step 8): next open is collapsed
  with no folder open. Show less also closes an open folder whose tile is no longer shown (the prototype keeps it
  open under a grid that no longer shows its tile).
- **Empty line** only when the state is loaded and the first scan is in (`isReady`); before that the section
  shows just its header, so a starting app or an unreadable state never flashes "Right-click an app…". All
  pinned apps missing (grace period) → the empty line shows.
- **Real icons are not clipped** to radius 9/3: the radius applies to the placeholder (and the folder frame);
  real icons bring their own shape (clipping would cut square logos). Folder preview cells are the apps' 11-DIP
  icons (IconCache.DipSizes already had 11).
- **Close glyph**: E711 at 12 px, 6 px after "Close" (10 px looked noticeably smaller and thinner than the
  prototype's ✕).
- **Launch closes the menu after `LaunchAsync` returns true** (STATUS step 8 note), not on click. In practice
  the launched app takes the foreground first and the panel closes via Deactivated (log: "closed (deactivated)"
  then "Launch …"), so CloseAfterLaunch is usually a no-op; on a failed launch the menu stays open.
- **Tiles are focusable Buttons** (Enter/Space launch; automation Name set). Clicking a folder tile moves
  keyboard focus off the search field; typing-goes-to-search is step 13's job.
- **No view (XAML) tests**: `PinnedView` resolves StaticResources at construction, which needs the merged theme in
  `Application.Resources`, and a WPF `Application` can exist only once per test process. Covered by view-model
  tests, the theme-key test, and the screenshots below.

### Step 9 — verification (2026-10-13, primary 2560×1440 at 100 %, taskbar bottom 48 px)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 319 (36 new: `PinnedViewModelTests`
  — show-all slicing, ≤ 12 / > 12, hidden entries, preview of the first four, single open folder, Show less
  closing an off-screen folder, open folder closing on unpin / all-missing and staying on content change, empty
  state incl. not-ready and all-missing, missing apps returning in place, item reuse with only Add/Move events,
  rename in place, re-scan with a changed entry, icon sizes 34/32/11 and re-request at 1.5×, PanelViewModel reset
  and scale, launching from grid and folder, clicks ignored during a launch, property notifications;
  `CollectionSyncTests`; new theme keys in `ThemeDictionaryTests`).
- **Real app with hand-written states** (the real `state.json` backed up first and restored afterwards; SHA-256
  and `cmp` identical): 19 entries with real appIds (Chrome, folder "Office" with Word/Excel/PowerPoint/Outlook/
  OneNote, Thunderbird, Clock, Store, Photos, Settings, Copilot, Xbox, Calculator renamed "Calc (renamed)", Media
  Player, VLC, Terminal, folder "Developer tools" (VS Code, Git Bash, PyCharm), Notepad, Paint, Snipping Tool,
  Firefox, Everything); an empty-pinned state; and a 98-entry state.
  - **Collapsed vs screenshot 01:** 12 tiles in 2 rows, "Show all" at the right. Measured from the panel top:
    search centre 35 (ref 35), "Pinned" 88 (88), first icon row 142 (141), labels 175 (173), second row 227
    (226). Columns 107 px apart vs the prototype's 106 (its renderer's scrollbar takes ~15 px of width). Rename
    shown ("Calc (renamed)"), long names cut with "…", the Office tile's 2×2 preview shows the four real icons,
    "Developer tools" shows 3 cells.
  - **Folder open vs screenshot 02:** tile keeps the hover fill; panel under the grid with the −12 overlap, name
    at the left, "Close ✕" right, 32 px tiles; header 28 / icons 77 / labels 109 from the panel's top vs the
    prototype's 27 / 75 / 105 (the prototype's font has a smaller line height). Hover: folder-panel tile
    HoverInPanel, Close Fill10, Show all Hover — all instant.
  - Show all → 4 rows (19 tiles), "Show less"; Show less → 12. Office then Developer tools: only one open;
    clicking the open tile again closes it; Close closes it. Closing (toggle) and reopening → collapsed, no folder.
  - Empty state: "Pinned" header + "Right-click an app and choose Pin to Start".
  - 98 entries + Show all: the panel grows to the max height (top 8 px below the screen top, bottom 8 above the
    taskbar), only the body scrolls (8 px bar), corners stay clipped; opening a folder whose panel is below the
    visible area scrolls it into view.
  - Clicking "Calc (renamed)" launched Calculator (closed again afterwards), logged `Launch "Calculator"`, the
    panel closed, and the test state got the appId in `launched`.
- **Resizing while open ("one-frame jump", PLAN Risks):** captured the screen every ~17 ms after Show all / Show
  less clicks (with a folder open) and diffed each frame against the before/after images. Found and fixed two
  step 8 problems that only show once the panel resizes while open:
  1. The content clip was set in `PanelContent.SizeChanged`, which ran after the window had already grown: for
     2–3 frames (~50 ms) the bottom of the new content was cut off at the old height. Now `RoundedClipGrid`
     returns the rounded clip as its layout clip, computed in the same arrange pass.
  2. WPF raised `DpiChanged` with an **unchanged** DPI 5–10 times per resize, and each one re-placed the panel
     (`Place` + `SetWindowPos`), which produced a stale frame (old content at the new position). Events with
     old = new DPI are now ignored.
  After both fixes: 0 glitch frames in 8 resizes (4 grow, 4 shrink). A layered window that moves can in principle
  still show one stale frame if the render takes longer than a frame; not observed. (Moving the window before
  the frame — a `CompositionTarget.Rendering` deferral — was tried and made no difference, so it was removed.)
- Left on the machine: no OttoStart process, no Run entry, `state.json` byte-identical to the backup; the log
  has the test runs. Temporary screenshots deleted. The short-lived inaccessible child `OttoStart.exe`
  (step 7 note) appeared again after each start and went away on its own.


### Step 9 — review fixes (2026-10-13)
1. **CollectionSync is now minimal for the common cases.** It first removes the items that are no longer wanted
   (from the end), then places the rest; when the item at a position is the one out of place (the rest follows it
   shifted by one) it moves that item instead of every later one. Pure removals are only Removes (unpin tile 1 of
   12 = one Remove, zero Moves), additions only Adds, and moving one item anywhere (front, end, middle) is one
   Move. `CollectionSyncTests` assert the exact event lists for these cases, plus a seeded 20 000-pair random
   check (final order always right; pure removals = exactly one Remove per removed item).
2. (Orchestrator: DECISIONS "Pinned details that differ from the handoff" + overrides row.)
3. **Launch-close rule and DPI filter are pure and tested:** `PanelToggle.ShouldCloseAfterLaunch(launched,
   opensAtLaunch, opensNow)` (used by `App.LaunchFromPanelAsync`) and `PanelToggle.IsDpiChange(old, new)` (used by
   `PanelController`'s DpiChanged handler), with theories in `PanelToggleTests`.
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 340 (21 new).
### Step 8 — what was built
- **Theme** (`src/OttoStart/Theme/`, merged in `App.xaml`; `Program.RunApp` now calls `app.InitializeComponent()`):
  - `Colors.xaml`: every colour token of the handoff table as `<Token>Color` + frozen `<Token>Brush`
    (`po:Freeze`), plus colours the component specs use outside the table (`Ink80` power glyph, `Ink75` folder
    glyph, `Ink70` menu icons, `InkHover` #FFFFFF, `AccentMerge` accent at 20 %, `ScrollThumb` #29FFFFFF) and the
    two frozen `DropShadowEffect`s (`PanelShadowEffect` 90/30/270/0.6, `PopupShadowEffect` 40/16/0.5). Accent
    fixed `#8FB4FF`.
  - `Typography.xaml`: `UiFont` = "Segoe UI Variable Text, Segoe UI", `MonoFont` = "Cascadia Mono, Consolas",
    `IconFont` = "Segoe Fluent Icons, Segoe MDL2 Assets" (WPF falls back per character along the list, so
    Windows 10 gets MDL2 with the same code points); every type size by role (`SectionHeaderFontSize` …
    `CaretFontSize`) plus glyph sizes.
  - `Metrics.xaml`: all corner radii (`PanelRadius` … `ScrollThumbRadius`, `RoundRadius` 20 for the 40-high
    controls), spacing (`HeaderRowPadding`, `BodyPadding`, `RowPadding`, `GridCellMargin`, gaps), sizes,
    `PanelOpenDuration`.
  - `Glyphs.xaml`: the 15 UI glyphs (`SearchGlyph` E721 … `ShutDownGlyph` E7E8).
  - `Controls.xaml`: implicit `ScrollBar` (8 wide, thumb `ScrollThumbBrush` radius 4, transparent track,
    no arrow buttons, the track still pages on click; horizontal variant too), `BodyScrollViewerStyle`
    (vertical only, bar at the panel's right edge), `SearchBoxStyle`, `PowerButtonStyle`. **It merges
    Typography/Metrics/Glyphs itself**: StaticResources in its styles are resolved against this dictionary
    when a style is first used, so App.xaml merges only `Colors.xaml` + `Controls.xaml` (a test caught the
    standalone dictionary resolving `ScrollBarSize` to UnsetValue before this).
  - `ThemeResources.ApplyContrastMode(resources, highContrast)`: the swap point for step 13, a stub with a
    TODO. All brushes are used via `DynamicResource`, so step 13 only replaces the Colors.xaml entry.
  - `CubicBezierEase`: an exact CSS `cubic-bezier()` `IEasingFunction`; `PanelOpen` = (0.2, 0.7, 0.3, 1).
- **Windows** (`src/OttoStart/Panel/`; `MainWindow.xaml` deleted):
  - `PanelWindow`: borderless, `AllowsTransparency`, transparent, topmost, not in the taskbar (plus
    WS_EX_TOOLWINDOW), `ResizeMode=NoResize`. A `Canvas` root holds `PanelRoot` (Width/MaxHeight bound to the
    view model, measured without a height limit so it grows with its content). Layers: Surface fill
    (radius 14), content (clipped to the rounded shape in code), then the 1 px `BorderPanel` edge on top so the
    translucent edge blends over the panel colour, as CSS does, rather than over the desktop. Header row
    (padding 16,14; 8 gap): `SearchBox` (placeholder "Search apps", bound two-way to `SearchText`, focused on
    open) and `PowerButton` (40×40, hover only, tooltip/Name "Power"; no menu). Body: `BodyScroller` >
    `StackPanel x:Name="Body"` (margin 18,0,18,18), **empty: steps 9–10 plug in here**. Esc → `EscapePressed`;
    Alt+F4 is cancelled and hides like Esc (the window is never closed while the app runs).
  - `ShadowWindow`: the shadow in a separate layered window behind the panel, WS_EX_TRANSPARENT |
    NOACTIVATE | TOOLWINDOW, owner of the panel window (so the panel always stays above it). See decisions.
- **Placement** (pure, tested): `PanelPlacement.Compute(monitor, workArea, taskbar?, scale)` →
  `PanelGeometry` (all physical pixels of that monitor + DIP width/max height): width = min(680 DIP, 94 % of
  the clear area), max height = clear height − 2 × 8 DIP, centred, bottom 8 DIP above the taskbar.
  `PanelRect(h)`, `PanelWindowRect(h)` (+16 DIP slide strip), `ShadowWindowRect(h)` (+90 sides, 60 above, 120
  below, cut to the clear area). `EdgeOf` / `ClearArea` (see decisions). `PixelRect`, `TaskbarEdge`,
  `MonitorSnapshot`.
- `ScreenQuery` (Win32): monitor under the cursor (`GetCursorPos` → `MonitorFromPoint`), `GetMonitorInfo` work
  area, `GetDpiForMonitor` (effective DPI), the monitor's taskbar: the primary from
  `SHAppBarMessage(ABM_GETTASKBARPOS)`, secondaries from `Shell_SecondaryTrayWnd` window rects, matched by
  `MonitorFromRect`.
- `PanelToggle` (pure, tested): open/closed state and the close rules; `PanelCommand` result.
- `PanelController` (UI thread): creates both windows at start-up (`EnsureHandle`), `WarmUp()` renders the
  panel once invisibly (opacity 0, not activated) and hides it; `Toggle()` (wired to
  `ResidentHost.ToggleRequested`), `CloseAfterLaunch()` (for steps 9–10), Deactivated / Esc / Alt+F4 handling,
  the opening animation, placement and re-anchoring, latency logging. `Dispose()` lets the windows close (exit).
- `ViewModels/ObservableObject`, `ViewModels/PanelViewModel`: `SearchText`, `IsSearch` (via
  `AppSearch.IsSearch`), `PanelWidth`, `MaxPanelHeight`, **`IconScale`** (the panel monitor's DPI scale: steps
  9–10 request icons with `IconCache.Get(app, dip, ViewModel.IconScale)`; it changes per monitor).
- `app.manifest`: PerMonitorV2 (fallback PerMonitor). `WFO0003` is suppressed in the csproj: the WinForms
  analyzer wants `Application.SetHighDpiMode`, which only WinForms reads; WPF needs the manifest.
- **Foreground hand-off** (`SingleInstance`): the owner publishes its PID in a named memory block
  (`Local\OttoStart.<SID>.Pid`); a second instance reads it and calls `AllowSetForegroundWindow(pid)`
  (`ASFW_ANY` if the owner hasn't published yet) before setting the event. `LastSignalTimestamp` (taken on the
  listener thread) → `ResidentHost.LastSignalTimestamp` for the latency log. The second instance logs how long
  after its own process start it signalled.

### Step 8 — decisions (implementer)
- **Shadow in its own click-through window.** A shadow drawn inside the panel window needs ~90–120 px of
  margin, and those shadow pixels (alpha > 0) would take clicks: on the desktop around the panel, and on the
  taskbar right under it, i.e. on the pin itself, which would break "click the pin again to close". The
  `ShadowWindow` is WS_EX_TRANSPARENT, so the panel window is exactly the panel and everything else passes
  through (checked with `WindowFromPoint`: shadow points and the transparent rounded corners hit the window
  underneath). Both windows get the same opening animation, started in the same call. The shadow window is
  cut to the clear area, so the shadow never draws over the taskbar (only the 8 px gap shows it).
- **Slide strip only while animating.** The 16 DIP opening slide would be cut off by a window that is exactly
  the panel, so during the 200 ms the panel window also covers the strip the panel slides in from; when the
  animation completes the window shrinks back to the panel. (Measured: the transparent strip did take
  `WindowFromPoint` hits, so it must not stay.)
- **Positioning in physical pixels with SetWindowPos**, not WPF `Left/Top` (which mis-convert across monitors
  with different DPIs). Moving to a monitor with another DPI makes WPF apply Windows' suggested size, so
  `SetBounds` re-applies the rect until it sticks; after `Show` the controller checks
  `VisualTreeHelper.GetDpi` against the monitor's scale and re-places if needed; `DpiChanged` while open
  re-places on the same monitor. Pixel rounding: gap/slide/shadow = round(DIP × scale); DIP sizes are derived
  from the pixel sizes so the content fills the window exactly.
- **Taskbar edges** (inferred from the taskbar rect's shape and centre, `EdgeOf`): bottom (and no taskbar
  found) → centred, bottom 8 above it; **top** → centred, top 8 below it, panel grows downward, slide comes
  from above (−16); **left/right** → 8 from the taskbar horizontally, bottom 8 above the screen bottom, max
  height clear − 16. Windows 11 only supports bottom; the others are best-effort.
- **Clear area** = work area, additionally cut by the taskbar's full thickness on its edge (capped at half the
  monitor). For a normal taskbar this changes nothing; with **auto-hide** (work area = monitor) it keeps the
  panel where it would be with the taskbar shown, also when the taskbar is slid away.
- **Search text is cleared when the panel closes**, so every open starts on the browse view (like Windows'
  Start). The spec doesn't say; easy to drop.
- **No focus rectangle on the search field** (`FocusVisualStyle=null` on it only): it always has focus while
  open and shows it with its caret; WPF's dotted rectangle looked wrong around the rounded field. Other
  controls keep the default focus visual until step 13.
- **Warm-up show** at start-up: the panel is shown once at opacity 0, not activated, and hidden after its first
  render (~30 ms, logged "Panel created and warmed up"). It never takes focus.
- **No dev switch** was needed: verification used the real path (start the exe, a second launch toggles).

### Step 8 — verification (2026-10-13, this machine: two 2560×1440 monitors at 100 %, taskbar bottom 48 px)
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326, app 283 (112 new: `PanelPlacementTests`
  (100/125/150/200 %, narrow 94 % case, secondary and negative-coordinate monitors, auto-hide shown and slid
  away, no taskbar, top/left/right taskbars, `EdgeOf`, clamping, slide strip, shadow cut at taskbar and
  monitor edges), `PanelToggleTests` (incl. the toggle race with a real `ToggleGuard` + manual clock),
  `CubicBezierEaseTests` (vs an independent bisection), `ThemeDictionaryTests` (every colour token frozen with
  its exact ARGB, shadow, fonts, type sizes, radii, spacing, glyph map, scrollbar template, styles), and the
  `SingleInstance` PID hand-off + signal timestamp).
- **Open latency** (logged per open; signal = the listener thread waking): warm opens **11–18 ms from signal
  to the first frame** (open call 10–15 ms: place ~2, show ~10, activate/focus < 1), frame presented by
  19–44 ms. First open after start: ~65–75 ms (show ~30 ms, first keyboard focus of the TextBox ~20 ms,
  i.e. text-services start-up, which the non-activated warm-up can't do). **The second process dominates
  the click-to-panel time:** it signals 61–167 ms after its own creation (Debug; Release 82–151 ms, typically
  ~90 ms) — .NET start-up. End to end that is roughly 100–120 ms plus Explorer's process creation, so the
  PLAN's "< 100 ms" is not met by the panel alone being fast. Follow-up for step 14/QA: ReadyToRun (or a tiny
  native launcher) for the signal path.
- **Foreground:** a second instance started from a process that has foreground rights (a test window made
  foreground by a real (injected) click, standing in for Explorer after a taskbar click) → `activated True,
  foreground True, search focused True` in every run after the first (3 fresh starts × 3 opens + 10 more).
  Started from a background process (my shell) with no rights → `activated False` (as expected; the hand-off
  can only pass rights it has). One first-open-after-a-fresh-build also came up inactive although launched from
  the foreground helper; not reproduced in 3 later fresh starts. Inactive opens are now logged as a warning;
  the next pin click (a toggle) closes such a panel. Real taskbar-pin clicks still to be confirmed by QA.
- **Close paths** (real app, injected input): click on the desktop → "Panel closed (deactivated)"; Esc →
  "(Esc)"; second launch while open and active → "(toggle)"; **the race**: click elsewhere and launch at once
  → "closed (deactivated)" then "Toggle signal ignored" (stays closed). Mouse wheel scrolls the body.
- **Placement:** primary monitor panel (940,1298)–(1620,1384) for the empty body (86 DIP tall = header 68 +
  body padding 18), bottom 8 px above the taskbar; on the second monitor centred at x = 3840 with the same
  bottom. With temporary filler rows (removed again) the panel grew to max height 8…1384 and the 8 px
  scrollbar appeared; corners stay clipped. **Auto-hide**: switched on with `ABM_SETSTATE` for the test and
  restored to the original state (0) afterwards; work area = monitor, `ABM_GETTASKBARPOS` still reports the
  shown rect, panel bottom stayed at 1384 (room for the taskbar). **DPI 125/150/200 % is covered by unit tests
  only**: both monitors here are 100 % and changing scaling would alter Otto's settings; QA should check on a
  scaled monitor (incl. moving between monitors of different DPI).
- **Screenshot vs `screenshots/01-default.png`** (header/chrome): panel 680 wide, radius 14, 1 px light edge,
  `#151B26`; search field 40 high, fully round, `#0DFFFFFF` fill with the strong edge, magnifier glyph and
  "Search apps" in Ink50; 40×40 round power button with the Fluent power glyph (hover fill brighter, glyph
  brighter). Matches. Differences: the text starts ~5 px further right than the prototype because the real
  E721 glyph is wider than the prototype's text glyph; the shadow on a white background is a soft, wide dark
  halo, strongest below, cut 8 px under the panel at the taskbar. Temporary screenshots deleted.
- Left on the machine: no OttoStart process, no Run entry, taskbar auto-hide back to its original setting; the
  log has the test runs.

### For the next role
- **Reviewer (hands-on fixes 2–4, 2026-10-14, uncommitted):** files: `src/OttoStart/Panel/{PanelPlacement,PanelGeometry,
  PanelController,PanelWindow.xaml}`, `ViewModels/PanelViewModel` (fixed height); `Panel/{DragFollower,FollowerPlacement}.cs`
  (new), `Panel/PinnedView.xaml(.cs)`, `ViewModels/PinnedViewModel` (drop on no tile), `Host/AppModel.DropAtEnd`, `App.xaml.cs`,
  `Interop/NativeMethods` (follower interop block); `Core/State/StartState.{DropAtEnd,UngroupFolder}`, `ViewModels/PopupViewModel`,
  `Theme/Glyphs.xaml`; tests in `tests/OttoStart.Core.Tests/State/{UngroupTests,DropTests,InvariantTests}`,
  `tests/OttoStart.Tests/{Panel/{PanelPlacementTests,FollowerPlacementTests,DragFollowerTests},ViewModels/{PinnedDragTests,
  PopupViewModelTests},Host/AppModelTests,Theme/ThemeDictionaryTests}`. Delicate parts: (1) `DragFollower`'s native resources
  (window class registered once per process, DIB selected into a memory DC, everything released in `Dispose`, which runs in
  `RunDrag`'s `finally`) and `UpdateLayeredWindow` with a NULL size/source for plain moves; (2) the cursor override in
  `PinnedView.OnGiveFeedback` and the follower's dim state, which relies on `GiveFeedback.Effects` (None wherever no target
  accepts our private format); (3) `PinnedView`'s drop handlers now on the whole section (AllowDrop is inherited) with the
  visible-part check on the section and the tile lookup still on the grid; (4) `PinnedViewModel.Drop(null, …)` now applies a
  drop (append) instead of doing nothing; (5) the panel no longer re-anchors on content size changes, so anything that
  relied on `PanelRoot.SizeChanged` moving the windows is gone.
- **Reviewer (step 14):** new code in `src/OttoStartLauncher/`, `src/OttoStart/Host/InstanceNames.cs` (+ its use in
  `SingleInstance`), `install/*.ps1`, `tests/OttoStart.Tests/OttoStartLauncher/LauncherTests.cs`. The delicate parts: the
  install folder wipe (`Get-ChildItem | Remove-Item` inside the retry loop) and its safety check `Test-OttoStartInstallDir`, and
  the graceful-stop path. Never install into the real `%LOCALAPPDATA%\Programs\OttoStart`.
- **Reviewer (step 13):** new code in `src/OttoStart/Panel/{PanelNavigator,NavLayout,NavSection,NavZone,NavKey,NavPosition,NavOutcome,
  NavActionKind,TreeRow,EscapeOrder,EscapeAction,NavButton,NavButtonAutomationPeer,ItemsGroup,ItemsGroupAutomationPeer,ItemRole,
  GroupRole,LiveRegion,FocusRing}.cs`, the keyboard/mouse handling in `PanelWindow.xaml.cs`, Esc in `PanelController`, focus return
  in `PopupController`, `ThemeResources` (high contrast) + its wiring in `App`, the focus-ring templates in `Controls.xaml`, the
  NavButton/ItemsGroup markup in the four section views, and `AutomationName`/`AutomationHelpText` in the item view models. The
  delicate parts: the mouse-focus rule (`OnPreviewGotKeyboardFocus` + `OnPreviewMouseDown`) and the power button now being
  focusable (DECISIONS "Power menu activation rules (safety)" — see "Step 13 — focus model").
- **QA (step 15), from step 13:** check high contrast on a test machine or VM (not Otto's), 150/200 % DPI with keyboard focus
  outlines near the body's edges, and Narrator announcing the search count and the "Folder created" hint.
- **Reviewer (step 12, re-review):** fixes in `PinnedViewModel.IsShown`, `Panel/DropHitArea.cs`, `Panel/DragActivation.cs` and
  their wiring in `PinnedView.xaml.cs` / `PanelController`; see "Step 12 — review fixes".
- **Reviewer (step 12):** new code in `src/OttoStart/ViewModels/{PinnedViewModel (drag API),PinnedDrag,TileDragState,DropIndicator}.cs`,
  `src/OttoStart/Panel/{PinnedView.xaml(.cs),DragGesture,AutoScroll}.cs`, the drag wiring in `PanelWindow`/`PanelController`,
  `AppModel.Drop`, and the Metrics keys. The delicate part is the modal DoDragDrop loop (Esc, Deactivated deferral, auto-scroll timer).
- **Step 13:** dragging is mouse-only (keyboard reordering is out of scope per the handoff). The drop line and merge outline use
  `AccentBrush` and must switch to `SystemColors.HighlightBrush` in high contrast. The tile Buttons are now wrapped in a
  `ContentControl` (`DropTargetFrameStyle`, `Focusable=False`) — the Button is still the element with the AutomationProperties
  and the menu target. The "Folder created" hint is a plain TextBlock; consider a polite live region for it.
- **Reviewer (step 11):** new code in `src/OttoStart/Panel/{PopupController,PopupPlacement,PopupWindow*,ResourceKeyConverter}.cs`,
  `src/OttoStart/ViewModels/{PopupViewModel,RenameViewModel,MenuItemViewModel,...}.cs`, `src/OttoStart/Actions/{PopupActions,IPanelCloser}.cs`,
  `AppModel.ChangeState`, and the popup wiring in `PanelController`/`PanelWindow`. The deferred activation check is the
  delicate part (PopupController class comment).
- **Step 12 (drag):** a drop is a state change: use `AppModel.ChangeState(s => s.Drop(...).Applied)` (it saves and refreshes).
  While a popup is open, panel mouse presses only close the popup (`PanelWindow.OnPreviewMouseDown`); dragging starts with no
  popup open.
- **Step 13:** the popup already traps focus and returns it to the opener if the opener is focusable; once item Buttons become
  focusable, Menu key / Shift+F10 on a focused item opens its menu at the item (`PanelWindow.KeyboardMenuTarget`). The power
  button was made non-focusable for now. The rename popup's Cancel/Save/Reset still use WPF's default focus visual.
- (Done in step 11.) **Step 11 (right-click on the step 10 surfaces):** every app row/cell is a `Button` with an `AppItemViewModel`
  DataContext (`NewAppViewModel` in NewlyInstalledView, `ListAppViewModel` in AllAppsView's `ChildRowTemplate` /
  `AppRowTemplate`, `SearchResultViewModel` in SearchResultsView). Folder rows in All get no menu (only pinned
  folders have one). After a Core change, `AppModel.Changed` → `PanelViewModel.Update` refreshes all sections in place.
- **Steps 11–12 (right-click, drag) on Pinned:** the tile Buttons in `PinnedView.xaml`'s DataTemplates are the
  attach points (ContextMenuOpening / MouseRightButtonUp; PreviewMouseLeftButtonDown + MouseMove →
  DoDragDrop). Targets: `PinnedAppViewModel.Key`/`AppId`, `PinnedFolderViewModel.Key`, and
  `FolderAppViewModel.FolderKey`+`AppId` (= `DragSource.FromFolder`). After a Core change call
  `AppModel.Save()` and raise a refresh (AppModel needs a small "state changed" entry point that saves and raises
  `Changed`; `PinnedViewModel.Update` then reuses everything by key). A drop that creates a folder should open it:
  `PinnedViewModel.ToggleFolder(folder)` after the update (by `DropResult.CreatedFolderKey`). The drag hint
  replaces the header's text button. The 35 % fade/merge highlight need per-tile state on the tile view models.
- **Step 11 (popups):** Esc currently goes straight to `PanelWindow.EscapePressed`; popups must take Esc first.
  The power button's "menu open" look (= hover) is still to add. Popups will need to keep the panel active
  (or the panel's Deactivated will close everything).
- **Step 13 (focus model):** every clickable row, tile and header text button is `Focusable=False` for now (step 10
  review fix 2, so a click leaves focus in the search field). Step 13 must make them focusable again together with
  arrow-key navigation and the focus outlines, and keep typing routed to the search field.
- **Step 13:** high contrast goes into `ThemeResources.ApplyContrastMode` (TODO there); focus outlines
  (the search field's focus visual is off, see decisions).
- Review fixes (2026-10-12): (1) `ShortcutReader.GetDisplayName(path, fallback)` now also catches
  `IOException`/`UnauthorizedAccessException`, and `ScanRoot` guards each file (see "One bad file"
  above); new tests cover a trailing-space folder and a missing path. (2) The .url scheme rule from
  DECISIONS is implemented and pinned by an `IsAppUrl` theory plus scanner tests (file:, mailto:,
  ftp:, news:, drive paths excluded; steam://, com.epicgames.launcher://, ms-settings: included).
  (3) The env-var test restores `OTTOSTART_TEST_TARGETS` in `finally`. `StartMenuFixture.Dispose`
  now uses `\\?\` paths so it can delete trailing-space folders.
- Reviewer: the code is under `src/OttoStart.Core/{Interop,Inventory}` and
  `tests/OttoStart.Core.Tests/Inventory`. Test fixtures are created by `StartMenuFixture`
  (temp dir under `%TEMP%\OttoStartTests\<guid>`, deleted on dispose).
- A read-only scan of the real Start Menu on this machine (scratch console app, not in the repo):
  200 apps, 39 folders, 44 folderless, ~1.1 s including JIT and COM start-up. Step 7 should
  scan off the UI thread.
- `Package.InstalledDate` is the date of the latest install *or update*; resolved by DECISIONS
  "Newly installed: first-seen date" (built in step 4). Step 4 must also honor
  `AppInventory.IsComplete` before removing state for missing appIds.
- Step 7: packaged apps have `IsPackaged = true` and `AppUserModelId`; launch via
  `IApplicationActivationManager.ActivateApplication(AppUserModelId)`. "Open file location" uses
  `InstallFolder`, usually under the ACL-protected `C:\Program Files\WindowsApps` (system apps are
  under `C:\Windows\SystemApps` / `C:\Windows\ImmersiveControlPanel`); check that Explorer opens it
  for a non-admin. "Run as administrator" is not meaningful for most packaged apps.
- Reviewer: step 3 code is `src/OttoStart.Core/Inventory/{IPackagedAppSource, WindowsPackagedAppSource,
  PackagedAppScanner, AppInventoryBuilder, AppsFolderItem, PackageInfo}.cs`, the AUMID read in
  `ShortcutReader`, and the new `Interop/` files; tests in `tests/OttoStart.Core.Tests/Inventory`.
  CLAUDE.md's layout lines were updated for the new TFM.
- Observations for the orchestrator (not acted on; outside step 2's scope): the real menu contains
  many "Uninstall X", "Readme", "Manual", and "Website" shortcuts. All are kept (I did not verify
  whether Windows 11 filters any of them; nothing in the plan asks for filtering). Note that "Windows Tools" exists both as a folderless shortcut and as the
  localized "Administrative Tools" folder; both are shown, as on disk.
- UI spec: `design/handoff/2026-10-12-start-menu-round2/design_handoff_otto_start_menu/README.md`
  plus `design/notes/2026-10-12-round2-overrides.md` (the overrides file wins). The 2026-09-20 handoff
  is superseded.
- Code layout: put code under `src/OttoStart.Core/<Folder>/` with matching namespaces, and mirror
  the folders in the test project.
- All projects target `net10.0-windows10.0.19041.0` (DECISIONS 2026-10-12, step 3 entry). No WPF
  or WinForms in Core.
- SDK: `global.json` = 10.0.300 + latestFeature, which resolves to 10.0.401 today.
- A short-lived second `OttoStart.exe` was seen during step 1 launches (likely an antivirus scan).
  Remember it for the step 7 single-instance tests.

### Known issues
- Run as administrator is disabled for all packaged apps, incl. Windows Terminal (DECISIONS 2026-10-14).
- A short-lived snapshot "OttoStart.exe" (0 threads, no image path) appears ~2 s after start; not ours (antivirus); QA step 15.
- Step 8: click-to-panel is ~100–120 ms end to end, dominated by the second process's .NET start-up (~80–100 ms
  to the signal); the panel itself shows its first frame 11–18 ms after the signal. See step 8 verification.
- Step 8: activation can fail if the second instance has no foreground rights (seen once on a first open);
  the panel then shows but is inactive until the next pin click closes it. Logged as a warning.
- Step 6: legacy icons whose largest frame is 48 px look soft at 150 % scaling and above (scaled up by
  WPF, as in Start). Packaged apps that name their light-theme logos without `targetsize` (e.g. Xbox:
  `scale-200_altform-lightunplated`) still get the shell's light-theme logo in light mode; none seen
  here looked wrong on the dark panel.

## Review moved from REVIEW.md 2026-11-26

# Review: round 3 (R1 e8bdcc2, R2 06f0164, R3 b4342df), 2026-11-21

Build clean (0 warnings). `dotnet test --filter "Category!=Integration"`: 430 Core + 931 App tests pass. Not run live (hooks are
system-wide on Otto's desktop; nothing synthesized).

**Verdict: approve with fixes.** No blocker in the filters, the swallow logic or hook lifetime. One major risk (dummy-key
ordering) and one major robustness gap (activation fallback). Both are unverified live per STATUS, so fix then hand-test.

## Findings

1. **major** Takeover/StartKeyFilter.cs:313 (`OnWinDown` returns `InjectDummy`), StartButtonHooks.cs:169. The dummy key is
   injected from inside the hook while the Win *down* is still being processed. A SendInput made inside an LL hook is
   handled before the event being hooked finishes (the order AutoHotkey relies on for its mask key). The shell then sees
   dummy down, dummy up, Win down, Win up: the dummy is not between Win down and Win up, so Windows' Start menu can still
   open at the Win up, on top of Otto Start. Fix: inject at the lone Win *up* instead. In `OnWinUp`, when `lone`, return
   `new HookDecision(false, InjectDummy: true, Toggle: LoneWin)`; remove `InjectDummy` from `OnWinDown`. The hook already
   injects before returning `CallNextHookEx`, so the shell sees Win down, dummy, Win up. Update `StartKeyFilterTests`
   (the dummy moves from the down to the lone up; none on a shortcut up). Hand-test: tap Win, confirm the real Start never
   flashes; Win+E, Win+X, Win+D still work.
2. **major** PanelController.cs:~350 `ForceForeground`. On the question you asked: the tagged dummy at Win down would not
   help. SendInput goes to the foreground app's queue, and the foreground rule asks whether *this* process got the last
   input, so it grants Otto Start nothing. `AttachThreadInput` to the foreground thread is a legitimate, widely used
   route and should stay first. Gap: it fails when the foreground window is elevated (UIPI; `attached` false) and
   occasionally on 11. Then the panel shows without focus; Esc and deactivation can't close it (the log line says so).
   Fix: if still not foreground, send a tagged Alt tap with a tagged VK 0xE8 between (down Alt, down 0xE8, up 0xE8,
   up Alt; use `InjectedInput`, extend it with `SendAltTap`), then call `SetForegroundWindow` again. Alt alone would
   open the foreground app's menu bar, hence the key between. Only when no Win key is held. Log which step worked.
   Do not use SPI_SETFOREGROUNDLOCKTIMEOUT (global side effect).
3. **minor** StartButtonHooks.cs:81. If `_ready.Wait(5 s)` times out, `TryInstall` returns null but the thread may later
   install both hooks and run forever with no owner. Fix: on timeout set a `_cancelled` flag the thread checks after
   `SetWindowsHookEx` (unhook and return), and post WM_QUIT once `_threadId` is known.
4. **minor** StartKeyFilter.cs:361. A mouse press (or wheel) while Win is held does not mark a combination, so Win+click
   then release toggles Otto Start; Windows does not open Start there. Fix: in the mouse hook, call a new
   `StartKeyFilter.OnMouseDown()` that sets `_combination` when `IsWinHeld` (hook thread, same as the key filter), plus a test.
5. **minor** StartButtonHooks.cs:167,194. `Marshal.PtrToStructure` boxes on every key and every mouse move (up to 1 kHz) in
   a system-wide callback; GC pauses on a Highest-priority thread add input latency. Fix: read through an `unsafe` pointer
   (`*(MsLlHookStruct*)lParam`), or `Marshal.PtrToStructure(lParam, ref existing)`.
6. **minor** Theme/Controls.xaml:660-710. The toggle knob slides in 90 ms regardless of
   `SystemParameters.ClientAreaAnimation`. Fix: bind the duration (or skip the storyboard) when animations are off.
   Check high contrast on the knob and track in the same pass.
7. **minor** SettingsWindowController / StartupRegistration.cs:36. `IsEnabled` reads the Run value only. Task Manager's
   Startup "Disable" writes `StartupApproved\Run` and leaves the Run value, so the toggle shows On while Windows will not
   start the app (the doc comment claims otherwise). Fix: also read `HKCU\...\Explorer\StartupApproved\Run`
   (`OttoStart` binary, first byte odd = disabled) and show Off; writing On removes that value (or sets it to 0x02).
8. **minor** Takeover/StartKeyFilter.cs:337. After a missed Esc up (elevated window), a new Ctrl+Esc is read as a repeat
   of the swallowed Esc and swallowed without toggling once. Self-heals on the next press. Accept and document, or
   clear `_escSwallowed` when Ctrl was released since (track Ctrl up).

## Checked, no defect found
- Swallow pairing: Win and modifier events are never swallowed; Esc down/up and click down/up are paired by flags
  (`_escSwallowed`, `_swallowUp`) that outlive map changes and hook removal. Tagged input passes untouched. Ctrl+Shift+Esc,
  Win+Esc, Alt+Esc and right-click pass. Only left-down inside the cached Start rect is taken.
- Hook thread: callbacks do no UIA, locking or file I/O; logging goes to the thread pool; the toggle only
  `Dispatcher.BeginInvoke`s. The locator publishes an immutable map through `Volatile` (safe). Hooks are unhooked on the
  owning thread; `Dispose` is idempotent; the OS removes hooks if the process dies.
- Coordinates: the manifest is PerMonitorV2, so LL mouse points and UIA rects are both physical pixels.
- Toggle guard: Win up and Start click go through `RequestToggle`, so a deactivation-then-toggle race is ignored as designed.
- Settings store: tolerant parse, clamp, atomic temp-and-move, corrupt file gives defaults. `AppSettings` raises the
  takeover event only on change. Restore defaults keeps the sign-in toggle. One settings window (activate or restore).
- Row reduction and `StickyStack` are pure, correct at the edges (rows floor at 1, offset clamped). Tab order ends at the
  strip, so Shift+Tab from Search lands on Power.

## Tests
Pure helpers cover the key filter (repeat, missed up, shortcuts, Ctrl+Esc variants), the click filter, the map, the settings
store (corrupt, clamp) and row reduction. Missing: Win+mouse (finding 4), the dummy at the up (finding 1), hook lifecycle
(timeout, double Dispose); the last needs the `IStartButtonHooks` seam, which exists.
