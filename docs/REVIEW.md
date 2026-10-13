# Review — Step 10: Newly installed + All + search view (app)

_2026-10-13, reviewer. Scope: the uncommitted working tree on top of `1c44ea6`: the new view models
(`AllAppsViewModel`, `AllFolderViewModel`, `ListAppViewModel`, `NewlyInstalledViewModel`, `NewAppViewModel`,
`SearchViewModel`, `SearchResultViewModel`, `LaunchGate`), the `PanelViewModel` changes, the three new views,
`SpacedTextBlock`, the `PanelWindow`/`PanelController`/`App` wiring, the theme additions, the tests, and STATUS.md.
The `.claude/agents/*.md` edits are orchestrator changes and were not reviewed. Checked against: the handoff README
("Section header", "Newly installed", "All list", "Search results", "Launching"), the prototype markup, the overrides
file, and DECISIONS (first-seen, `dismissedNew`, grace period)._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326 passed, app 361 passed.

**Real-app check:** Release build to a scratch folder outside the repo. state.json was backed up and is byte-identical
afterwards (SHA-256 `325531bf...`). The panel was opened and closed only through second-process toggle signals.
No synthesized input was sent. The process was stopped afterwards, with no Run entry added and no OttoStart
process left. Log results (248 apps, 39 folders, 100 % monitor):
- First open after start: first frame **67.6 ms** after the signal, presented by 78.6 ms.
- Warm opens: **9.8 ms and 11.1 ms**.

These match STATUS (first open 63–80 ms, warm 14–19 ms).

## Findings

1. **`src/OttoStart/ViewModels/PanelViewModel.cs:148` (and `StartState.DaysAgo`, via `TimeProvider.System`) — a
   change of the Windows time zone is never picked up while the app runs (correctness).**
   - Cause: `TimeProvider.System.LocalTimeZone` is `TimeZoneInfo.Local`. .NET caches that value until
     `TimeZoneInfo.ClearCachedData()` is called. Nothing in the app calls it, and nothing handles
     `SystemEvents.TimeChanged` / `WM_TIMECHANGE` (grep finds neither).
   - Effect: the resident process keeps counting "local calendar days" in the old zone until it is restarted, and
     `PrepareToOpen` never sees the date change that the new zone brings.
   - Scenario: Otto's laptop moves from UTC+2 to UTC−4 (automatic time zone, or set by hand). An app was first seen
     on 2026-10-10 at 10:00 New York time. At 20:30 New York time on 2026-10-13, the app still computes in UTC+2,
     where it is already 02:30 on 10-14. So it counts 4 days and drops the app from Newly installed and its "New" tag.
     The correct result is "Installed 3 days ago".
   - DST is fine: the zone's own rules handle it, and the date comparison is correct across a DST switch.
   - Fix: on `SystemEvents.TimeChanged` (or `WM_TIMECHANGE` in the host window), call
     `TimeZoneInfo.ClearCachedData()`, then re-evaluate (for example, clear `_evaluatedDay` so the next
     `PrepareToOpen` calls `Update`, or call `Update` directly).
   - Test: a `TestClock` whose `LocalTimeZone` can be swapped. A zone change that moves the local date makes
     `PrepareToOpen` re-evaluate. The VM side already reads `clock.LocalTimeZone` on every call, so the test would
     cover the hook.

2. **`src/OttoStart/Theme/Controls.xaml:315` (`ListRowStyle`, inherited by `ChildRowStyle` and `NewCellStyle`) —
   clicking an All-list folder row takes keyboard focus away from the search field, so typing afterwards does nothing
   (correctness/UX).**
   - Cause: the row Buttons are focusable, and `ButtonBase` focuses itself on mouse-down. The header text buttons were
     made non-focusable in step 8 (`Controls.xaml` lines 22–23 / 35–36), but these rows were not.
   - Scenario: open the menu, click the "Accessories" folder row to look inside, then type "note". The keystrokes go
     to the focused row Button: letters are ignored and Enter toggles the folder again. No search starts, although
     the handoff makes the search field the menu's keyboard entry point. Esc still works (window-level PreviewKeyDown).
   - App rows close the menu on launch, so they matter only when a launch fails. Pinned folder tiles have had the same
     behaviour since step 9.
   - Fix for now: `Focusable=False` on these row styles (and on `PinnedTileStyle`), or `FocusSearch()` after a
     toggle. Step 13 owns the full focus model and can make them focusable again with arrow-key handling.

3. **Missing tests (`tests/OttoStart.Tests/ViewModels/BodyViewModelsTests.cs`).**
   - **`LaunchGate` failure path.** Nothing checks that the gate reopens after the launch delegate throws
     synchronously or returns a faulted task. The code is correct today: the `finally` reopens the gate, and
     `App.LaunchFromPanelAsync` catches everything. But this is the property the class exists for.
   - **Collapsed folder after a re-scan.** Nothing checks that a folder expanded once and then collapsed still gets
     the new apps on a re-scan. `All_ExpandStateSurvivesUpdates` only covers a folder that is still open.
   - **Time-zone change.** Covered by finding 1.

4. **`src/OttoStart/ViewModels/PinnedViewModel.cs:182` — Pinned still has its own `_launching` guard
   (`async void Launch`), on top of the new panel-wide `LaunchGate` (simplification).**
   - The two guards behave differently: Pinned's `async void` would rethrow to the dispatcher, while the other
     sections discard the gate's task.
   - Effect: Pinned clicks pass through two guards, and there are two places to keep correct.
   - Fix: drop Pinned's guard and use `_ = _launch(item.App)`, as the other three sections do.

## Notes (no action required from the implementer)
- **"New" tag on child rows.** This is an implementer decision that goes beyond the prototype, where only folderless
  apps carry the tag. It is consistent with the acceptance criterion "Matching apps in the All list show the New
  tag". It is recorded only in STATUS, so the orchestrator may want it in DECISIONS.
- **Synthesized-input incident.** STATUS reports that during this step's real-app check, a scripted click plus
  "zeta" + Enter went to Otto's browser after the panel had already closed. This is the case the new reviewer and
  implementer input rule exists to prevent. Flagged for the orchestrator.

## Checked and found correct
- **Spec values in the new XAML.** I compared every value against the README and the prototype markup and found no
  mismatch. Where the README and the prototype disagree on a colour, the README's token wins: the folder icon uses
  Fill10 (`#1AFFFFFF`), not the prototype's 0.1 white.
  - Section header: padding 2,16,2,10, 1 px Rule top line, 14 SemiBold Ink.
  - Newly installed cell:
    - padding 12,10, radius 8, gap 10;
    - 32 px icon with radius 9;
    - New dot: 8 px accent, 2 px Surface ring, −3/−3 offset (−5 margin on the 12 px ring);
    - name 13 Ink92, date line 11 Ink60 with a 2 px gap;
    - grid: 3 columns, 2 px gaps, 16 px bottom padding.
  - Folder row:
    - 12 px caret column, caret 9 px Ink78;
    - folder tile: 28 px, radius 7, Fill10 background and edge, 12 px Ink75 glyph;
    - name 13.5 Ink92;
    - count in Cascadia Mono 11 Ink68.
  - Children container: margin 21,2,0,6 (the 1 px row gap is folded in), 1 px IndentRule left line, 16 px padding.
    Child row: padding 10,7, 24 px icon with radius 7, 13 Ink82.
  - Folderless app rows: the empty 12 + 10 px caret space, so the icons line up.
  - New tag: 11 SemiBold accent.
  - Search results:
    - label: padding 2,6,2,12, Mono 11 Ink45, 0.14 em spacing, upper case;
    - rows: 28 px icon, 13.5 Ink92, then the folder line 11 Ink42 with a 1 px gap;
    - 1 px gap between rows everywhere.
- **Newly installed rule wiring.** `StartState.NewlyInstalled`/`IsNew` cover all four conditions: under 4 local
  calendar days since firstSeen, not launched, not in `dismissedNew`, not pinned. Order is newest first by firstSeen,
  with ties by display name. Apps hidden during the grace period never show, because only `inventory.Apps` is used.
  The All list's "New" tags use the same rule.
- **Live removal.** On a launch, `RecordLaunched` raises `Changed`, which runs `RefreshBody` and `PanelViewModel.Update`.
  The cell is removed with a single Remove. Pinning will take the same path in step 11.
- **Day rollover.** `PrepareToOpen` runs before `Place` in `Show`. It costs one date comparison, does a full `Update`
  on a new local day, and catches dates set backwards as well as midnight.
- **All list.**
  - Sort order: folders A→Z (current culture, ignoring case), then folderless apps and children by display name,
    with ties broken by appId.
  - Comparers: OrdinalIgnoreCase is used consistently with the inventory's folder merge.
  - Expand state: kept by name across re-scans, a change of case, a folder that disappears and comes back, searches,
    and closes.
- **Lazy children.** I found no stale state:
  - A folder that has never been expanded stores only the newest sorted list. On first expand it is built from that
    list at the current icon scale. `Update` runs before `IsExpanded` is set.
  - A folder that has been expanded is re-synced on every update, open or not.
  - A folder that disappears and comes back gets a new view model, which is realized again if its name is in the
    expand set.
- **Search swap and restore.**
  - The browse view is only collapsed (it has its own scroller), so its expand state and offset stay.
  - New queries scroll the results to the top.
  - An inventory or state change during a search re-runs it through `PanelViewModel.Update`.
  - The results are synchronised before `IsSearch` is raised, so no stale results flash.
- **LaunchGate.** It cannot get stuck closed after an exception: `finally` resets the gate, and
  `LaunchFromPanelAsync` catches everything. It stays closed for as long as the shell call runs (there is no
  timeout), for example during a UAC prompt for an elevated shortcut. That is the intended "one launch at a time".
- **Item reuse and leaks.**
  - View models are reused by appId or folder name, with minimal `CollectionSync`.
  - The views bind to `AppIcon` through WPF bindings (weak events). `RelayCommand` holds no handlers. So the search
    rows dropped on each keystroke are collectable.
- **`SpacedTextBlock`.** It re-renders on brush, text and size changes and keeps combining sequences together.

---
_2026-10-13, orchestrator: findings 1–4 fixed and verified (WM_TIMECHANGE + ClearCachedData, Focusable=False on row/tile/header-button styles pending step 13, added tests, single LaunchGate). Fix 2 verified by style test only (no synthesized input). 698/698 tests pass._
