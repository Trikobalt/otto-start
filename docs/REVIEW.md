# Review — Step 4: State + rules (Core), re-review after fixes

_2026-10-12, reviewer. Scope: the uncommitted working tree after the implementer's fixes for the
first step 4 review (7 findings, plus the step 7 note about `AppInventory.Empty`). I re-read
`StateStore`, the `StartState` validation changes, the `StartMenuScanner` and `AppInventory` diffs,
and the new tests. I also read the "Step 4 — review fixes" notes in STATUS.md._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: 286 passed, 0 failed, 0 skipped (was 258).

## First-review findings: status
1. **Unverifiable or blank root counted as complete — fixed.** `DefaultRoots()` uses
   `SpecialFolderOption.DoNotVerify`. Blank roots are no longer filtered out, and `ScanRoot`
   reports them as incomplete. Invalid paths (`ArgumentException`) are also incomplete. Tested by
   `BlankRoot_IsIncomplete_NotSkipped`.
2. **Save could delete the only copy — fixed.** `File.Move(temp, path, overwrite: true)` renames in
   one step. The temp file is deleted only while state.json exists. `Load` recovers from a temp file
   that parses. Tested: recovery, a garbage temp file, a stale temp file, and
   `FailedSave_WithNoStateFile_KeepsTheTempFile`.
3. **`Load` could throw — fixed.** `InvalidOperationException` and `ArgumentException` are now
   treated as `Corrupt`. Tested: lone surrogates and invalid UTF-8.
4. **Unpaired-surrogate appIds — fixed.** Every entry point rejects them, so nothing about such an
   app is saved, and no lossy round-trip can orphan its state.
5. **Window between root probe and listing — fixed.** `RootExists` runs again after the listing.
   Tested: deny ACE and deletion during the listing.
6. **Locked file at start-up — fixed, with a deviation (see below).** `Load` makes 5 attempts,
   250 ms apart. A later successful `Load` turns saving back on.
7. **Missing tests — added.** A mixed random walk (3 seeds × 3000 steps, all invariants, including
   pinned ⊆ dismissedNew), a clock moving backwards, non-ASCII round-trips, and the cases above.
- **Step 7 note:** `AppInventory.Empty` is now `NotScanned`, which is incomplete. `isComplete` no
  longer has a default. Tested by `NotScanned_NeverStartsTheGracePeriod`.

## The deviation on #6 (Save does not re-try Load): accepted
The implementer is right. After an `Unreadable` load, the in-memory state is an empty placeholder.
Suppose `Save` re-read the file and then wrote. Writing the placeholder would overwrite the user's
real state. Writing the file's contents would silently discard the session's changes, and `Save`
cannot know which the caller wants. Only the caller can adopt the reloaded state. So the job of
calling `Load` again and adopting its result belongs to the host (step 7), as STATUS describes.
The two notes below are about how step 7 must do that.

## Remaining findings
1. **Performance (low, applies to step 7):** `src/OttoStart.Core/State/StateStore.cs:62-65`.
   `Load` blocks with `Thread.Sleep` for up to about 1 s while the file stays locked. STATUS tells
   step 7 to call `Load` again "on the next menu open". If that runs on the UI thread while the lock
   persists, every menu open freezes for about 1 s, which breaks the < 100 ms acceptance criterion.
   **Fix (in step 7, or here):** run that re-load off the UI thread and hand the result to the UI
   thread, or add a single-attempt re-load for that path. Record this in the step 7 notes.

## Notes (not defects)
- **Adopt the state after a successful re-load.** `Load()` turns saving back on (`CanSave` = true)
  whether or not the caller adopts the state it returns. If step 7 calls `Load()` but keeps the
  empty placeholder, the next `Save` overwrites the user's real state. The XML doc says this, but
  step 7 must replace its `StartState` with the result every time.
- **Apps with an invalid appId can't be pinned or launched-marked.** `Pin` and `MarkLaunched`
  return false for them. Such an app (an unpaired surrogate in its path) can't be pinned, and while
  its install date is recent it stays in Newly installed. This is very rare and acceptable; the UI
  may want to hide "Pin to Start" when `Pin` would fail.

## Verdict
**approve.** All seven findings are fixed and tested. The deviation on #6 is the safer design. The
one remaining item is a step 7 concern; record it in STATUS for step 7, and it doesn't block the
commit.
