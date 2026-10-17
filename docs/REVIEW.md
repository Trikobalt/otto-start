# Review: Round 2 fixes (in-folder reorder, launcher start opens the menu, one A→Z All list, one-app folders)

_2026-10-17, reviewer. Scope: uncommitted working tree (25 modified, 4 untracked files; bin/obj ignored). Spec: DECISIONS
2026-10-17 "Reorder apps inside a pinned folder", "A pin click that starts Otto Start also opens the menu", "All list:
folders and apps in one A→Z list", "All list: a folder with one app shows the app at the top level", and "Round 2 fixes:
implementer calls"._

- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 400 passed, app 785 passed, 0 failed.
- Native AOT: `dotnet publish src/OttoStartLauncher -c Release -r win-x64` into a scratch folder succeeded with no trim/AOT
  warnings (1.6 MB exe). The new P/Invokes (`SetThreadDpiAwarenessContext`, `GetCursorPos(out Point)` with a blittable
  sequential struct) need no runtime marshalling and are AOT-safe; a missing entry point on an old OS is caught in
  `CursorPosition` and falls back to the bare switch.
- The app was not run; nothing was sent to the desktop; the installed copy and the real state.json were not touched.

## What was checked and holds

- **Startup open races.** No double open: `StartupOpen` returns true once, and `PanelController.OpenAtStart` also refuses
  when `OpenCount > 0` or the panel is open. A click that opened (and maybe closed) the menu before the content was ready
  cancels it (`OpenCount > 0` checked first on every event). An early pin click while starting is queued on the dispatcher
  and handled after `OnStartup`, so it counts as that click. Readiness already reached before subscribing is caught by the
  immediate `Check`. The 5 s timer firing after tray Exit is harmless (`_disposed`). Handlers and timer are removed once
  the gate is done. A launcher start that loses the single-instance race signals a toggle, as the decision says.
- **Other starts stay quiet:** only `--open-menu` sets `OpenMenuOnStart`; the Run value and direct starts pass no switch.
- **ReorderInFolder:** before/after only, never merges, keeps the folder key/name, a 2-app folder stays a folder, the
  dragged app's stored id casing is kept, unknown folder/app/target and self-drops are refused, saved through
  `ChangeState` only when applied.
- **Folder panel hit area:** the frame's Grid has no background and its lines are not hit-test visible, so only the
  tile Button counts; gaps and padding still fall through to "move out". Drag-source opacity moved into
  `DropTargetFrameStyle` (same 35 %). Indicators are cleared on leave, on a grid target, on `EndDrag` and on a mid-drag
  re-scan.
- **All list:** `Merge` is a correct stable merge of two lists sorted by the same comparer, folder first on a tie;
  renamed apps sort by display name; a one-app folder (distinct appIds; uninstallers are already dropped by the scanner)
  becomes a top-level row and returns as a folder with a second app; duplicates of the same app across a one-app folder
  and the folderless list are deduplicated by `nextApps`. `NavLayout` walks `Items` with children after expanded folders
  (parent index kept), and the view binds the same `Items`, so keyboard, visual and UIA order agree. Nothing else read
  `Folders`/`Apps` for container lookup. Search is unchanged.
- Tests cover every decision point (ordering ties, digits, rename, one-app folder both directions, duplicate count, search
  folder name, reorder before/after/self/2-app/invalid, launcher arguments, parse, round trip, cursor read only on start).

## Findings

No correctness defect against the decisions found. Remaining items, most severe first:

1. **src/OttoStart.Core/State/StartState.cs:369** — low — the "unchanged order is not saved" check compares the stored
   list, which includes hidden apps (missing from the latest scan), so a drop that changes nothing visible can still be
   applied and saved. Example: stored [A, H, B] with H uninstalled, panel shows [A, B]; drag A onto B's left half (Before
   B) → stored [H, A, B], `Applied` true, state.json rewritten, the panel looks the same; if H comes back it is now first
   instead of between. Harmless otherwise. Fix (optional): treat the drop as not applied when the order of the visible
   items is unchanged (e.g. pass the visible ids or let the view model skip a Before-next-sibling / After-previous-sibling
   drop), or accept it and note it in DECISIONS.

2. **src/OttoStart/App.xaml.cs:140–148** — low — the start-up open fires even if the user switched to another window while
   Otto Start was starting. Scenario: click the pin (not running), then within ~1.7 s (up to 5 s on a slow start) click
   into another app. The launcher's foreground grant is consumed by that click, so the panel opens without activation
   (`PanelController.cs:292` "Panel shown without foreground activation"): visible over the other app, and Esc / click-away
   cannot close it, only another pin click. Fix (optional): at open time, skip the start-up open if the foreground window
   changed since start-up (remember `GetForegroundWindow()` in `OpenWhenReady` and compare), or close it again if
   activation was refused. Not required by the decision; Otto can decide.

3. **src/OttoStart/App.xaml.cs:140–148** — missing tests (low) — the cancel-on-click rule and the open/unsubscribe wiring
   live in `App.OpenWhenReady`, which no test reaches; `StartupOpenTests` only cover the pure gate, and
   `PanelController.OpenAtStart`'s guards (`OpenCount > 0`, already open) are untested. Fix: move the `OpenCount > 0`
   check into `StartupOpen` (e.g. `ShouldOpen(warmedUp, contentReady, timedOut, openedByClick)`) and add a test that a
   click before readiness cancels it.

4. **src/OttoStart/ViewModels/AllAppsViewModel.cs:119** — nit — an expanded folder that drops to one app keeps its name in
   `_expanded`, so if it gets a second app again later in the session it reappears expanded although "Collapse all" may
   have been shown meanwhile without it. Consistent with "expand state kept by name for the session"; no change needed
   unless Otto objects.

Not live-tested here: the in-folder drag (needs mouse drags) and the insertion-line position on the smaller folder-panel
tiles (the line margins were sized for grid cells). Otto should try both after the upgrade.

## Verdict

**approve** — findings 1–4 are optional polish; none blocks the commit.
