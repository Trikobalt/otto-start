# Review — Step 6: Icons (app), re-review after fixes

_2026-10-13, reviewer_

Scope: the uncommitted working tree after the implementer's fixes to the first step 6 review:
`src/OttoStart/Icons/` (IconCache, IconExtractor, PackagedLogo, AppIcon), `src/OttoStart/OttoStart.csproj`
(InternalsVisibleTo), the new `tests/OttoStart.Tests/` project (57 tests), `OttoStart.sln`, `CLAUDE.md`
(layout and test conventions), `docs/STATUS.md`. Checked against the previous review's findings 1-7,
PLAN step 6 and the handoff README "Assets".

`dotnet build`: 0 warnings, 0 errors. `dotnet test`, run 3 times: OttoStart.Tests 57/57 and
OttoStart.Core.Tests 326/326 passed every time, so the timing-based IconCache tests did not flake.

## Previous findings: status

1. **Exceptions escaping TryExtract / no fallback**: fixed. `TryLoadDark` is now inside `TryExtract`'s
   `try`, and both catch every exception. `IconCache.Load` uses the generic icon whenever the result
   is null, including after an exception. Re-ran the 24000×24000-PNG reproduction: `TryExtract`
   returns null and nothing is thrown, so the cache shows the generic icon.
2. **Logo path escaping the install folder**: fixed. `ContainedPath` rejects rooted, drive-relative,
   UNC and `..`-escaping paths before any file-system call. `IsLocalFolder` also rejects UNC and
   `\\?\` install folders. Re-ran the reproductions: `..\outside\evil.png`, the absolute path and the
   `\\127.0.0.1\c$\...` value all give `FindDarkLogo` = null, and a well-formed package still resolves.
   Theory tests cover 13 path cases.
3. **No size limit on the logo file**: fixed. Files over 1 MB are refused. Width and height are read
   from the header with `BitmapCacheOption.None` and refused over 1024 px before any decode. Re-ran
   the reproduction: the 560 KB PNG declaring 12000×12000 is rejected with a peak working set of
   44 MB (was 1.7 GB). The 2.2 MB 24000×24000 file is rejected by the file-size limit.
4. **Dispose draining the queue**: fixed. A `CancellationTokenSource` stops `GetConsumingEnumerable`,
   finished loads are not posted after cancellation, and the joins share a single 0.5 s deadline.
   `Dispose` can safely be called twice. A test checks that 2000 queued loads are abandoned and that
   `Dispose` returns in under 1 s.
5. **Refresh not merged**: fixed. `RequestVersion` is now `Interlocked`/`Volatile`. Workers skip an
   item that is already stale when dequeued, and the UI-thread check stays. A test checks that 5
   refreshes apply exactly one load.
6. **Missing tests**: fixed. The new `tests/OttoStart.Tests` (UseWPF, InternalsVisibleTo) covers
   FormatOf, IsFramed (positive and negative cases), PackagedLogo selection, qualifiers, language
   folders, containment, limits and corrupt files, plus IconCache threading, Refresh and Dispose.
   CLAUDE.md layout and conventions are updated to match.
7. **Mini preview cell size**: fixed. `DipSizes` = 11/24/28/32/34. The dump now writes 11 px (and
   17 px at 150 %).

`--icon-dump` at scale 1 and 1.5: 248 apps, 0 generic fallbacks, 0 missing at every size. The
failure checks get the generic icon. The 11 px and 51 px contact sheets look right. A normal start
(no switch) shows the window, and closing it exits with code 0. No OttoStart process was left
running, and the scratch output has been deleted.

## New findings
None.

Observation, not a defect: `CandidateFolders` follows language subfolders without checking for
reparse points. A symlinked subfolder inside an install folder could still point elsewhere. That
needs write access to the install folder, which is beyond what finding 2 addressed (a crafted
manifest value), and the shell has the same exposure. No action needed for v1.

## Verdict
**approve**
