# Review — Step 5: Search (Core)

_2026-10-12, reviewer_

Scope: uncommitted working tree: `src/OttoStart.Core/Search/AppSearch.cs`, `SearchResult.cs`,
`tests/OttoStart.Core.Tests/Search/AppSearchTests.cs`, `docs/STATUS.md`.
Checked against PLAN step 5, the handoff README "Search results", the prototype's `renderVals()`
filter, DECISIONS (search covers app names only, display or original), and the round-2 overrides.

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: 321 passed, 0 failed, 0 skipped.

## Findings

1. **src/OttoStart.Core/Search/AppSearch.cs:53** (correctness, culture): matching uses
   `CultureInfo.CurrentCulture.CompareInfo`, so on a Turkish or Azerbaijani culture a lower-case
   `i` doesn't match an upper-case `I`. Under `tr-TR` (verified with a scratch program against the
   built Core dll), `"int"` finds nothing in `"Internet Explorer"`, and `"i"` finds `"Visio"` but not
   `"Instagram"` or `"Internet Explorer"`. Under `en-US` all of these match.
   The prototype's `toLowerCase().includes()` does not depend on the locale, and the spec says
   "case-insensitive", so English app names have to match on every culture. In WPF,
   `CurrentCulture` follows the user's regional format, not the Windows display language, so an
   English Windows with Turkish regional settings is affected too.
   Fix: use `CultureInfo.InvariantCulture.CompareInfo` for `IndexOf` and for the ignorable-query
   check. I verified that the invariant compare, with the thread culture set to `tr-TR`, still
   meets every current test expectation: "int" finds "Internet Explorer", "über" finds
   "Übersetzer", "ЖУР" finds "Журнал", "CAFÉ" finds "Café" but "cafe" does not, "abc" doesn't
   find "ＡＢＣ" but "ａｂｃ" does, and a zero-width space compares equal to "". The A→Z sort can
   stay culture-aware, which matches `StartState`'s All-list sort.

2. **tests/OttoStart.Core.Tests/Search/AppSearchTests.cs** (missing test): there is no test for the
   Turkish-I case, so finding 1 passes the whole suite. Add a test that searches `"int"` (and
   `"INST"`) under `culture: "tr-TR"` and expects `"Internet Explorer"` / `"Instagram"`.

3. **src/OttoStart.Core/Search/AppSearch.cs:11-13** and **STATUS "Step 5 — decisions"**
   (doc accuracy, minor): "case only" overstates it. ICU's `IgnoreCase` also treats ligatures and
   ignorable characters as equal. `"fi"` finds `"ﬁle tool"` (U+FB01), and `"notepad"` finds
   `"Note­pad"` (soft hyphen), but the prototype matches neither. This is harmless and arguably
   better. Reword the comment to "case-insensitive; accents and width significant" so it doesn't
   promise more than it does. No code change needed. Finding 1's fix keeps this behavior.

## Checked and OK
- **Spec match.** The query is trimmed with `string.Trim()`; inner spaces are kept. Blank means
  no search (`IsSearch` false). The search is a "contains" match on the display name or, for a
  renamed app, the original name. Folder names and appIds are not searched. Each app appears once,
  because `AppInventory` is unique by appId. The second line is the folder name, or "Apps" for
  folderless and packaged apps. The count text is "No apps found" / "1 app" / "N apps".
- **Missing apps.** Only `inventory.Apps` is iterated, so a pinned or renamed appId that is absent
  from the inventory can't be found by either name. A test covers this.
- **Ordering.** The spec doesn't set an order; the prototype uses inventory order. Prefix matches
  on either name come first, then the rest. Each group is sorted by display name, then folder line,
  then appId, which is a strict total order (the appId tie-break uses `AppIds.Comparer`, the same
  comparer the inventory dedupes with, so the order never depends on input order). The
  prefix-on-original logic (lines 67–73) is correct: when the display name only contains the query
  but the original name starts with it, the app moves into the prefix group.
- **Ignorable-only query** (e.g. U+200B, which `Trim` keeps): it counts as a search and matches
  nothing. It is handled before the loop.
- **Culture in tests: restored, and safe under xUnit's parallel runs.** The `Search` helper sets
  `CultureInfo.CurrentCulture` and restores it in `finally`. In .NET that setter only affects the
  current thread's async flow; it does not change the process default
  (`DefaultThreadCurrentCulture` is not touched). xUnit 2 runs test classes in parallel on separate
  threads, so a culture set in one test can't leak into another. Tests that don't name a culture
  are pinned to `en-US`, so the suite doesn't depend on the OS language. `NormalizeQuery`,
  `IsSearch`, and `CountText` don't depend on culture.
- **Conventions.** File-scoped namespaces match folders, one public type per file, and Core has no
  WPF/WinForms reference.

## Verdict
**approve with fixes**: fix finding 1 and add the test in finding 2. Finding 3 is a comment
wording change.

---
_2026-10-12, orchestrator: findings 1–3 fixed and verified (invariant-culture matching, tr-TR tests, comment wording); 326/326 tests pass._
