# Review — step 13b: Hide uninstallers (Core)

Date: 2026-10-13
Scope: uncommitted working tree — `src/OttoStart.Core/Inventory/UninstallerFilter.cs` (new),
`src/OttoStart.Core/Inventory/StartMenuScanner.cs` (modified),
`tests/OttoStart.Core.Tests/Inventory/UninstallerFilterTests.cs` (new),
`tests/OttoStart.Tests/Host/InventoryScannerTests.cs` (race fix in `RequestsDuringAScan_AreMergedIntoOneFollowUp`).
Binding rule: DECISIONS 2026-10-13 "Hide uninstaller shortcuts, like Windows".

## Verification performed
- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 709 + 378 passed, 0 failed.
- Read-only real-machine scan (throwaway console program in the session scratchpad, outside the repo,
  calling the Core reader and `UninstallerFilter`, then `new StartMenuScanner().Scan()`): exactly 8
  shortcuts are hidden: AstroGrep, Foxit PDF Reader, ImHex, Logi Download Assistant\Uninstall, Node.js,
  TI Connect, Netwide Assembler 3.01\Uninstall (NASM), Zoom Workplace. All 8 match on the name rule, and
  most also match on the target rule (Uninstall.exe, or msiexec `/x {GUID}`, or `/uninstall`). Wise Program Uninstaller
  stays visible. The full scan returns 192 apps, `IsComplete = True`, and none of them matches the filter.

## Predicate vs. the rule
- Name rule: `names.Any(n => n.Trim().StartsWith("uninstall", OrdinalIgnoreCase))` is checked against the
  shell display name (desktop.ini localized) and the file name. The scanner passes both, so a localized
  name or a raw file name starting with "Uninstall" hides the shortcut. This works for .lnk, advertised .lnk and .url files. Correct.
- Target rule: the target is trimmed, unquoted and has env vars expanded, then reduced to its file name. It must
  start with `unins` and end in `.exe`. Correct for every exe case, including `UNINS001.EXE`, quoted, `%SystemRoot%`.
  A directory named `Uninstall\` does not count, and `AppUninstall.exe` / `WiseProgramUninstaller.exe` do not count.
- msiexec rule: the target file name equals `msiexec.exe` (System32 and SysWOW64 both work), and an argument token
  starting with `/` or `-` is `x…` or `uninstall`. This covers `/x {G}`, `/X{G}`, `-x`, `/qb /x a.msi`, `/uninstall`, `-Uninstall`.
  `/i`, `/fa`, `/update` and `/l*v` are not matched. msiexec has no other option that starts with `x`, so the prefix test is sound.
- Non-exe targets (Manual.pdf, readme.txt, help.chm) and website/store .url files stay visible (tested).

## Scan change
- The filter runs inside `ReadEntry` after the shortcut is read and returns `null`. That is the same path
  already used for non-app files, so the root's `complete` flag is unaffected. An inventory with hidden
  uninstallers is still complete, which is the intended effect: StartState treats any old pin, rename or
  first-seen entry for an uninstaller AppId as uninstalled and purges it after the grace period.
  This matches "hidden everywhere … and pinning".
- No file I/O was added. The code only reads the shortcut, the shell display name and `FileInfo`, as before.
  `Scan_DoesNotTouchUninstallerShortcutFiles` checks the bytes and the write time.
- `GetDisplayName` is now called once (hoisted) instead of in the initializer. There is no behavior change,
  and it is still inside the scan's per-file try/catch.

## Race fix in InventoryScannerTests
- Sound. `started` is set inside the shortcut delegate. At that point the worker has already cleared
  `_pending` and `_running` is true, so the 11 follow-up `Request` calls merge into `_pending` and do not start a
  new task. `IdleAsync` returns the single `_worker` task, and it only completes after the loop has run
  the follow-up scan, so removing the trailing `Task.Delay(50)` is safe. The follow-up scan sets `started` again, which does no harm.

## Findings

1. **src/OttoStart.Core/Inventory/UninstallerFilter.cs:49** (low, correctness): `HasMsiUninstallSwitch` splits on whitespace
   without honoring quotes, so a `-x`/`/x` inside a quoted property value counts as the removal switch.
   Example: msiexec with `/i app.msi OPTS="run -x fast"` → hidden as an uninstaller. Nothing like this is on this machine, and msiexec
   shortcuts with quoted property values are rare. Not blocking.

2. **src/OttoStart.Core/Inventory/UninstallerFilter.cs:29** (low, divergence from the DECISIONS text): the target rule requires `.exe`, but
   DECISIONS says "its target file name starts with `unins`" with no extension condition. A shortcut "Remove Foo" → `uninstall.cmd`
   or `uninstall.bat` stays visible. The test `OrdinaryTargets_AreNotUninstallers` deliberately keeps `uninstall.txt`/`unins000.dat` visible,
   and the orchestrator brief says "exe". Either amend the DECISIONS wording to "unins*.exe", or also accept .bat/.cmd. A one-line decision is needed.

3. **Info (rule-level, not a code defect):** the prefix rules hide the real product "Uninstall Tool" (CrystalIdea): its name starts with "Uninstall" and its exe is
   `UninstallTool.exe`. This is exactly what the decision specifies, and it is not installed here. It is listed only so the trade-off is known.

No missing tests: each rule (name and file name, trim, localized name, exe prefix, quoting, env-var expansion, every msiexec switch
form, removal switch only counting for msiexec, non-exe targets, .url, advertised links, empty folder hidden, files untouched) has a test.

## Verdict
**approve** (findings 1–2 are low and optional; finding 2 needs a one-line DECISIONS clarification either way).

---
_2026-10-13, orchestrator: finding 2 resolved by wording DECISIONS as `.exe` targets (a .bat/.cmd uninstaller is still caught by the name rule when named "Uninstall…"); finding 1 (unquoted msiexec tokenizing) accepted as a known limitation, not seen on this machine._
