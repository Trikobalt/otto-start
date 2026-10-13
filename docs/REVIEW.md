# Review — Step 2: Shortcut inventory (Core), re-review after fixes

_2026-10-12, reviewer. Scope: uncommitted working tree (`src/OttoStart.Core/{Interop,Inventory}`,
`tests/OttoStart.Core.Tests/Inventory`, Core csproj, deleted `ScaffoldTests.cs`, DECISIONS.md
addition)._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: 57/57 passed. After the run,
`%TEMP%\OttoStartTests` holds no leftover fixture directories, including the trailing-space
fixture.

## Previous findings: status
1. **Scan aborted by an unnamed or vanished path.** Fixed.
   - `ShortcutReader.GetDisplayName` now also catches `IOException` and `UnauthorizedAccessException`
     and returns a caller-supplied fallback (the file name, or the folder name as it is on disk).
   - `StartMenuScanner.ScanRoot` wraps each file's `ReadEntry` in a catch for IO, access, COM, and
     argument exceptions, and wraps root enumeration as well, so one bad file is skipped and the
     scan continues.
   - A missing file is detected with `FileInfo.Exists` before the creation time is read, so a
     1601-01-01 install date is no longer possible.
   - New test `FolderWithTrailingSpace_DoesNotAbortTheScan` builds the case I reproduced (a
     `"Vendor "` folder holding a steam `.url`) and checks that both apps come back.
   - `StartMenuFixture.Dispose` now deletes through a `\\?\` path, so the trailing-space folder is
     cleaned up (verified).
2. **`.url` rule not recorded and too broad.** Fixed. DECISIONS.md 2026-10-12, "Which Start Menu
   files count as apps", records the rule. `StartMenuScanner.IsAppUrl` excludes `http`, `https`,
   `file`, `ftp`, `mailto`, and `news`. It also rejects a drive-letter "scheme" (`C:\…`), a
   missing scheme, and malformed schemes. The scanner and a 12-case theory test it, and the
   junk-file test now includes `file:`, `mailto:`, `ftp:`, `news:`, and drive-path `.url` files.
3. **Leaked process environment variable in a test.** Fixed: the previous value is restored in
   `finally`.

## New findings
None. I re-checked the changed code paths. The extra catches cover only expected I/O, access, and
COM failures, and they do not hide programming errors such as `NullReferenceException` or
`InvalidOperationException`. Read-only behavior is unchanged: no new COM calls, and `Load` is still
`STGM_READ`. COM release is unchanged. Inventory dedupe and the folder rules are untouched.

## Still correct from the first pass
- The COM declarations (vtable order, IIDs, CLSIDs, flag values) are correct, and every COM object
  and buffer is released on all paths.
- Nothing in Core can write to a .lnk: no `Resolve`, no `Save`, no setters. The snapshot test still
  passes.
- The appId normalization and the case-insensitive `AppIds.Comparer` match overrides #5.
- Flattening, case-insensitive folder merging, empty-folder dropping, and first-root-wins dedupe
  match DECISIONS.
- Tests use only temp directories and never touch the real Start Menu folders.

## Verdict
**approve**
