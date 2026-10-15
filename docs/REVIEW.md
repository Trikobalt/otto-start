# Review: hands-on fixes 2–4 (fixed panel height, drag feel in Pinned, Ungroup)

_2026-10-14, reviewer. Scope: uncommitted working tree (24 modified, 5 untracked files; bin/obj ignored). Spec: DECISIONS
2026-10-14 "Fixed panel height", "Drag feel in Pinned", "Ungroup a pinned folder"; overrides #13–15._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 393 passed, app 757 passed, 0 failed. The app was not run; nothing
was sent to the desktop.

## Findings

1. **src/OttoStart/ViewModels/PinnedViewModel.cs:296** (with `PinnedView.xaml.cs:241`, `TileAt` only looks at grid cells):
   a drop of an **open-folder app on its own tile** (or on any other app in the same folder panel) counts as "no tile" and
   moves the app out of the folder to the end of the top level. Example: folder [A, B] is open. Press A, move 5 px (past the
   drag threshold), change your mind and let go on A. A leaves the folder, the folder turns into B, the panel closes, and
   this is saved. A grid tile let go on itself does nothing (`IndicatorFor` line 340 returns None when target == source,
   and `Drop` then does nothing). STATUS says "A drop on the dragged tile itself still changes nothing", but that holds only
   for grid sources. The spec's "a drop that hits no tile zone… from an open folder moves the app out" covers the folder
   panel's empty space. Letting go on the very tile you started from is an accidental drag, not a request to move it, so
   it should be a no-op. Smallest fix: in `OnDrop`/`Drop`, ignore the drop when the cursor is over the source's own
   folder-panel tile (hit-test the `FolderAppViewModel` under the cursor and compare with `_drag`). A test should cover
   it. Related, for Otto rather than a defect: dropping a folder app on a **sibling** in its own folder (an attempt to
   reorder inside the folder) also takes it out. With a 2-app folder that breaks the folder up. This is the literal spec,
   but it is easy to do by accident.

2. **src/OttoStart/Panel/PinnedView.xaml.cs:69 / :195**: if the menu is hidden during a drag, the follower stays on
   screen, undimmed, until the mouse button is released. Example: during a drag, `PanelController.Toggle` runs. That
   happens on a launcher signal, e.g. Win+<n> for the pinned launcher, which the OLE modal loop still pumps. Then
   `Hide → ResetTransientState → EndDrag` sets `IsDragging` to false. `OnGiveFeedback` now returns early: no cursor
   override and no dimming. But `QueryContinueDrag` keeps calling `_follower.Update(_overPinned)` with the last value
   (true). So the icon floats over the desktop at 80 % alpha ("letting go drops here") with the menu gone. Letting go
   then does nothing (`IsOurDrag` is false), and only then is the follower disposed. Nothing leaks, because `Dispose`
   still runs in `finally`, but the feedback is wrong. Fix: in the `QueryContinueDrag` handler, when `_viewModel` is not
   dragging, set `e.Action = DragAction.Cancel` (this ends the loop and disposes the follower), or at least dispose the
   follower. Low severity: it needs a keyboard toggle while the mouse button is held.

## Checked, no defect found
- **DragFollower native lifetime:** HWND, memory DC and DIB are all released in `Dispose`, which runs in `RunDrag`'s
  `finally` on every exit: drop, Esc (default `QueryContinueDrag` cancel, not overridden), release outside, and an
  exception from `DoDragDrop`. On a scale change the old DIB is selected out (the stock bitmap goes back) before
  `DeleteObject`. The failure paths (`Create` false, `CreateDIBSection` failing) dispose or skip cleanly. The window
  class is registered once per process. If the app exits mid-drag, the process teardown destroys the window. The
  transparent, layered, no-activate style keeps it out of `WindowFromPoint` and OLE target lookup.
- **DPI:** the process is per-monitor v2, so `GetCursorPos` is physical. The scale comes from the monitor under the
  cursor. The bitmap is rendered at 96 × scale and re-rendered when the scale changes. The grab offset is kept in DIPs
  and converted with that same scale.
- **Cursor:** the arrow is forced only inside `GiveFeedback` while `IsDragging` is true. Nothing persists after
  `DoDragDrop` returns: the next `WM_SETCURSOR` of whatever window is under the cursor restores its own cursor.
- **Whole-section target:** `AllowDrop` is inherited only inside `PinnedView`. A drop on the Pinned header/hint row or
  the folder panel's Close button bubbles to `OnDrop` and appends, as decided, without clicking anything. Drags from
  outside sources (files from Explorer etc.) fail `IsOurDrag` (private format) and get `Effects = None`. A part
  scrolled out of view is excluded by `InVisiblePart(this, …)`.
- **`Drop(null)`:** the only production caller is `PinnedView.OnDrop`. `RefreshDropTarget` and `DragLeave` call
  `DragOver`/`ClearDropTarget`, not `Drop`. A vanished source and an unloaded state still do nothing. Old tests were
  updated (PinnedDragTests 410–506).
- **Fixed height:** `monitor.Height / 2` is capped at clear height − 2 × gap. Taskbar on any edge only moves the anchor
  (`PanelRect` hangs down from a top anchor, otherwise stands on it). The slide strip and shadow are derived from the
  fixed `PanelRect`. A DPI change re-places through `Place`. No code is left that resizes on content (`SizeChanged`
  handler, infinite measure, `MaxPanelHeight`/`MaxHeightPx` and `ActualHeight` uses are all gone). The body row is `*`
  for both scrollers.
- **Ungroup:** the apps go in at the folder's index, in folder order, each with a new key. `CleanUp` keeps keys unique.
  The folder name is gone. App renames, `Launched`, first-seen and the pinned-once state are untouched (the apps stay
  pinned, so Newly installed is unaffected). It is saved through `ChangeState`. An open folder that is ungrouped closes
  through `Update`'s open-folder check. Menu order is Rename folder / Ungroup / Unpin, disabled with its neighbours
  until the state is loaded.

## Verdict
**approve with fixes**: fix finding 1, so that letting go on its own folder-panel tile is a no-op, and add a test for
it. Finding 2 is optional but cheap.

---
_2026-10-14, orchestrator: finding 1 fixed (`PinnedViewModel.IsInDraggedAppsFolder`, used by `PinnedView` DragOver/Drop; the sibling
case decided the same way, DECISIONS 2026-10-14 "Letting go inside the app's own open folder changes nothing"; test added).
Finding 2 fixed: `QueryContinueDrag` cancels the drag once the view model is no longer dragging. Tests 393 + 758 pass._
