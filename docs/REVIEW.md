# Review — Step 13 (Keyboard + accessibility, app), re-review of the fixes — 2026-10-13

This re-review checks the working tree after the implementer's fixes for the first step 13 review. That review found
5 issues:
1. focus was lost after Close folder;
2. UI Automation Invoke on power items was not covered by the DECISIONS rule;
3. Tab focused menu items that looked armed;
4. hover was invisible in high contrast;
5. STATUS still said step 12 was not committed.

Out of scope: the 13b "Hide uninstaller shortcuts" DECISIONS amendment and the `.gitignore` line.

`dotnet build`: 0 warnings, 0 errors. `dotnet test` ran 4 times in a row: Core 326/326 and app 709/709 every time.
The Core project alone ran 8 more times, all passing.
Method: code reading and unit tests. I sent no synthesized input and did not start OttoStart. I did not touch
state.json, the Start Menu folders, the Run key or any system setting.

## Fix verification

1. **Close folder from the keyboard. Fixed.**
   - `PanelWindow.OnPinnedClick` handles `ButtonBase.ClickEvent` on PinnedView. WPF raises Click before the button's
     command runs, so the folder is still known.
   - It acts only for the `CloseFolder` button while that button has keyboard focus. A mouse click never focuses it,
     and a UI Automation Invoke without focus doesn't either, so both are untouched.
   - At Input priority, after the panel collapses, it focuses `PanelNavigator.AfterFolderClosed`: the folder's tile,
     else the first pinned tile, else search. The next Tab then continues from the Pinned zone.
   - It is guarded by `IsVisible`, so it does nothing if the panel closed meanwhile.
   - Two tests cover it in `PanelNavigatorTests`.
2. **UI Automation Invoke on a power item. Settled.** DECISIONS now has rule (c): an explicit UI Automation Invoke,
   which is a deliberate assistive-technology action. The code is unchanged and now matches the recorded rule.
3. **Tab inside popup menus. Fixed.**
   - `Key.Tab` (with or without Shift) maps to `MenuKey.Tab`. `MenuInput` swallows it when the popup itself or a menu
     item has focus.
   - In the rename form the focused element is a TextBox or button, so Tab is `NotHandled` and keeps cycling there.
   - A new DECISIONS entry, "Tab inside popup menus", records this. Three new MenuInput tests cover the power menu, the
     app menu (the arrow-reached item stays armed) and the rename form.
4. **High-contrast hover. Fixed.**
   - `Hover`, `HoverInPanel` and the new `HoverStrong` map to Highlight. `InkHover`, `HoverInk` and `PowerOpenInk` map
     to HighlightText.
   - Text inside items now uses `Panel.ItemText.Ink` instead of `Foreground`. The inherited `IsHighlighted` property,
     set by the hover, keyboard-focus and folder-open triggers, switches that text to `HoverTextBrush`: HighlightText
     in high contrast, null (keep the ink) in the design colours.
   - I checked that no text inside a hoverable item still sets a plain `Foreground`. The New tag, the counts, the
     caret and the menu glyphs all use ItemText. The All folder glyph keeps WindowText on purpose: it sits on its own
     Window-coloured square.
   - Live theme swaps still work: the `Ink` DynamicResource changes, which re-runs the update.
   - New tests cover hover text, the open folder tile and every hover trigger. A new DECISIONS entry, "High-contrast
     hover", records it.
5. **STATUS. Fixed.** Step 12 is now shown as committed (017ef06).

## Power safety, re-checked with the Tab change
The Tab change only removes a way to reach an item. Tab is now swallowed in the power menu, and before the change a
Tab-focused item was not armed anyway. Every path from the first review still holds:
- Enter, held Enter or Space on ⏻ opens the menu with nothing armed.
- A second Space goes to search.
- Enter on an item that was not reached with the arrow keys is swallowed.
- Hover never moves focus.
- Narrator SetFocus doesn't arm an item.
- Only an arrow-reached item plus Enter, a press and release on the item, or (by rule (c)) an explicit UI Automation
  Invoke runs a command.

## Test serialization
- **The serialization is sound.** `ThemeLoading` is an xUnit `[CollectionDefinition]`. The 3 test classes that call
  `Application.LoadComponent` on the theme XAML all carry `[Collection(ThemeLoading.Name)]`: `ThemeDictionaryTests`,
  `HighContrastTests` (also through `ThemeResources.LoadDesignColors`) and `ScalingTests`. Those classes therefore run
  one at a time.
- **No other test class loads theme XAML or creates views.** The other matches for "new …View" are view models.
- **The rest of the suite still runs in parallel.** Only those 3 classes are serialized, and the app tests still
  take about 2 s.

## Findings

1. **tests/OttoStart.Tests/Host/InventoryScannerTests.cs:71-87 (`RequestsDuringAScan_AreMergedIntoOneFollowUp`)** — The
   test assumes the worker has started the first scan within `Task.Delay(50)`. It is a timing race (pre-existing;
   not step 13 code). I could not reproduce the failure in 12 runs, but the code shows how it fails:
   - The first scan runs from `Task.Run(Work)`. `Work` takes `_pending` only when a thread-pool thread picks it up.
   - If that takes longer than 50 ms, for example while the STA rendering tests load the pool, the 11 follow-up
     requests are OR-ed into the first scan's `_pending` (InventoryScanner.cs:50).
   - The result is a single scan: `_results.Count == 1` and `_shortcutScans == 1`, so `Assert.Equal(2, …)` fails.
     This matches the reported one-off failure.
   - Fix: signal a `ManualResetEventSlim started` from the shortcuts callback before `gate.Wait()`, and wait on it
     instead of the first `Task.Delay(50)`. The second delay is not needed, because `IdleAsync` returns the worker
     task, which runs the follow-up in the same loop.

No other findings.

## Verdict
**approve.** All step 13 findings are fixed or recorded, and power safety holds. The InventoryScannerTests race is
pre-existing test flakiness, not a step 13 defect. It is worth the small fix above, but it doesn't block the commit.
