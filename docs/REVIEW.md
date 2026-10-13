# Review — Step 9: Pinned (app), re-review after fixes

_2026-10-13, reviewer. Scope: the uncommitted working tree after the fix round for the first step 9 review
(same date). That review found three things: CollectionSync was not minimal, two handoff divergences were not in
DECISIONS, and the launch-close rule and DPI filter had no tests. Re-checked: `ViewModels/CollectionSync.cs`,
`Panel/PanelToggle.cs`, `Panel/PanelController.cs`, `App.xaml.cs`, the new tests, `docs/DECISIONS.md` and
`design/notes/2026-10-12-round2-overrides.md`._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326 passed, app 340 passed (was 319).

## Earlier findings
1. **CollectionSync not minimal — fixed.**
   - What changed:
     - Removals now go first, from the end.
     - In the placement pass, when the wanted item sits at i+1 and the current target[i] is wanted later, target[i]
       moves out of the way. The rest no longer shifts.
   - Why it is correct: the invariant target[0..i) == desired[0..i) holds in every branch. The new branch only
     moves target[i] to a later index (≥ i+1, because index i+1 exists), so the wanted item lands at i. Duplicates
     still come out right: the dictionary keeps an item's first desired index, and the trailing trim removes extra
     copies.
   - Random check, re-run against the file as it is now, 1 000 000 random before/after pairs (a third with
     duplicates, the rest a mix of random, pure-removal, pure-insertion and single-move cases):
     - 0 wrong final orders.
     - 0 wrong `changed` return values.
     - Pure removals: 141 350 cases, all events Removes, exactly one per removed item.
     - Pure insertions: 185 733 cases, all events Adds, exactly one per new item.
     - One item moved anywhere: 109 030 cases, always exactly one event.
2. **Divergences missing from DECISIONS — fixed.**
   - DECISIONS 2026-10-13 "Pinned details that differ from the handoff" now records the Show all button hidden at
     ≤ 12 entries, real icons not clipped, and the temporary state reset on close.
   - The overrides file gained row 12.
3. **No tests for the launch-close rule and the DPI filter — fixed.**
   - `PanelToggle.ShouldCloseAfterLaunch(launched, opensAtLaunch, opensNow)` and `PanelToggle.IsDpiChange(old, new)`
     are pure, used by `App.LaunchFromPanelAsync` and the `DpiChanged` handler, and covered by theories in
     `PanelToggleTests`: four launch combinations, and unchanged, near-equal and changed DPI.
   - Behaviour is the same as before.

## New findings
None. The fix round touched only the code above. Everything listed under "Checked, no finding" in the first
review is unaffected:
- spec values
- the AppIconView trigger
- reuse and leaks
- the launch flow
- empty-state timing
- RoundedClipGrid
- the DpiChanged filter

## Verdict
**approve**
