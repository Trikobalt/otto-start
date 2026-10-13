# Review — Step 3: Packaged apps (Core), re-review after fixes

_2026-10-12, reviewer. Scope: uncommitted working tree after the fixes for the first step 3 review
(findings 1–3 fixed by the implementer; finding 4 fixed by an orchestrator edit to CLAUDE.md). The
first review's notes on COM/PROPVARIANT, the read-only .lnk, the AUMID filter and dedupe, and the
TFM change still apply. The code they cover is unchanged apart from the completeness plumbing._

## Verification run
- `dotnet build`: succeeded, 0 warnings, 0 errors.
- `dotnet test`: 101 passed, 0 failed. The 5 integration tests pass on this machine (Calculator and
  Terminal are installed, so neither optional check skipped).
- `dotnet test --filter "Category!=Integration"`: 96 passed. The 5 integration tests, including the
  two `[SkippableFact]`s, are excluded, so the class-level trait still filters them.

## Previous findings
1. **Failed scans look like uninstalls: fixed.** `ScanResult<T>(Items, IsComplete)` comes back from
   both `IPackagedAppSource` methods. `WindowsPackagedAppSource` marks the result incomplete when:
   - the package query throws, or one package is unreadable;
   - AppsFolder is unavailable;
   - `Next` returns a failure HRESULT (`hr is 0 or SFalse` is checked after the loop; precedence
     verified);
   - one item is unreadable.

   `PackagedAppScanner.Scan` ANDs the two flags, `AppInventoryBuilder.Scan`/`ScanAll` AND the result
   with the Start Menu scan, and `AppInventory.IsComplete` documents that callers must skip uninstall
   cleanup when the flag is false. `StartMenuScanner` now keeps what it listed and marks itself
   incomplete when a root fails partway through listing (an injectable `listFiles` lets the tests
   check DirectoryNotFound, UnauthorizedAccess and IO). Fake-source tests cover every combination
   (`PackagedAppScannerTests`, `AppInventoryBuilderTests.Scan_IsCompleteOnlyIfBothScansAre`).
2. **Language and edition assumptions in the integration tests: fixed.** Apps are found by AUMID or
   package family, and the duplicate-name check compares against the found entry's own name. Only
   Settings (a system package) is unconditional. Calculator is now optional like Terminal.
3. **The Terminal test reported Passed when Terminal was missing: fixed.** `[SkippableFact]` +
   `Skip.IfNot` (Xunit.SkippableFact 1.5.85) report it as Skipped. It first asserts that the
   package query was complete, so a failed query cannot pass as "not installed".
4. **The integration tests broke a CLAUDE.md convention: fixed.** CLAUDE.md now allows read-only
   `Category=Integration` tests, requires that they not depend on the OS language or optional apps,
   allows `[SkippableFact]` only for those tests, and documents the filter command.

## Remaining findings (low; none blocks this step)
1. **src/OttoStart.Core/Inventory/StartMenuScanner.cs:92** — `Directory.Exists` returns false on
   *any* error, not only for a missing folder, so an unreadable root counts as "missing → complete
   and empty". Scenario: the user's `%AppData%` is redirected to a network share that is offline
   (folder redirection, VPN dropped). `Exists` returns false, the per-user root yields nothing, and
   `IsComplete` stays true. Every per-user shortcut app then looks uninstalled, and the step 4
   cleanup would drop its pins, renames and first-seen dates. Fix: treat a root as complete-empty
   only when its parent exists and the root really does not. Or call
   `Directory.EnumerateFiles` without the `Exists` guard and map `DirectoryNotFoundException` to
   complete-empty, and every other exception to incomplete.
2. **src/OttoStart.Core/Inventory/ShortcutReader.cs:56 (with StartMenuScanner's per-file skip)** —
   a .lnk that can't be read *at the moment* is skipped but the scan still counts as complete.
   Scenario: an installer rewrites `App.lnk` during an update, and the step 7 FileSystemWatcher
   re-scan (which these writes trigger) reads it while it is locked or half-written. `Load` fails,
   the app is missing from a "complete" inventory, and the step 4 cleanup deletes its state; on the
   next scan it comes back as newly installed. Treating every unreadable file as incomplete would
   wrongly block cleanup forever whenever one .lnk is permanently corrupt, so this is better solved
   in step 4/7. Options: only remove an appId after it has been missing from two consecutive
   complete scans, or mark the scan incomplete only for sharing-violation/access-denied HRESULTs.
   Record the choice in the step 4 plan.

## Verdict
**approve.** Both remaining items are low and their consequences land in step 4/7. The orchestrator
should carry them into the step 4 brief (uninstall cleanup rules).
