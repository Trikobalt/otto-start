# Review — Step 12 (Drag and drop, app), re-review after fixes

_2026-10-13, reviewer. Scope: the uncommitted working tree on top of 6ecebe0, i.e. step 12 plus the fixes for the three
findings of the first review (same date)._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326 passed, app 592 passed (19 new since the first review).
I checked by reading the code. I also re-ran my finding 1 reproduction as a unit test in a scratch copy of the repo,
since deleted. I did not drive the real UI. state.json, the Start Menu folders, the Run key and power items were not
touched. No OttoStart process or Run entry is left behind.

## Earlier findings

1. **Fixed: a drop could move an app that had vanished mid-drag** (`PinnedViewModel.IsShown`, `IndicatorFor`,
   `ApplyDragVisuals`).
   - **The fix:** `IndicatorFor` now returns `None` unless the dragged item is still shown, i.e. its grid tile is in
     `Tiles`, or (for an app from a folder) its folder tile is shown and still holds that app. `Drop` derives its
     position from `IndicatorFor`, so it now returns `NotApplied` without calling the model. `ApplyDragVisuals` also
     drops a showing target when the source goes away.
   - **Reproduction re-run:** the old scenario (pinned [a, b, c], drag a, a re-scan removes a, drop on the middle of c)
     now shows `None`, returns `NotApplied` and makes no model call. Nothing is saved and no folder opens.
   - **Extra check:** if a comes back in a second re-scan mid-drag, the merge is offered again and applies.
   - **New tests:** a vanished grid app, a vanished folder app, and a target that is no longer shown.
2. **Fixed: the grid took drops in the part scrolled out of view** (`Panel/DropHitArea`, `PinnedView.InVisibleGrid`).
   - **The fix:** the hit test now uses the grid's rect clipped to the body's viewport, converted to grid coordinates.
     `TileAt` returns no tile outside it, and `TileAt` is used by DragOver, Drop and `RefreshDropTarget`. DragLeave
     clears the target outside it.
   - **Behaviour otherwise unchanged:** `RefreshDropTarget` now goes through `DragOver(null)`, which clears the target
     exactly as the old explicit `ClearDropTarget` did. Without a ScrollViewer ancestor, the check falls back to the
     whole grid.
   - **New tests:** `DropHitArea` covers fully visible, clipped at the top, below the viewport, and scrolled out.
3. **Fixed: the drag lifecycle rules had no tests** (`Panel/DragActivation`, `DragActivationTests`).
   - **Same rules as before:** Deactivated during a drag is deferred, and anything else goes through
     `PopupActivation.ShouldDefer` as before. A drag start closes an open popup. Menus are allowed only when the panel
     is open and no drag is running.
   - **What happens at drag end:**
     - A deferred deactivation is re-checked at Input priority.
     - The check uses `PopupActivation.Classify` with the new `PopupController.Handle`.
     - The menu now closes unless the foreground is the panel or its popup. The only difference from before is that a
       popup in the foreground keeps the menu open. That cannot happen in practice, because the popup is closed at drag
       start and none can open during the drag.
     - A zero foreground still closes the menu, as before.
   - **Timing unchanged:** `PanelWindow.IsDragging` (Esc gating, auto-scroll) and the controller's
     `DragActivation.IsDragging` are both set and cleared by the same `DragStarting`/`DragEnded` pair (cleared in
     `RunDrag`'s `finally`).

## New findings
None.

## Verdict
**approve**
