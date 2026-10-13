# Status

_Last updated: 2026-10-12 by implementer (step 2, review fixes)_

## Current state
Step 1 (Scaffold) done and committed. Round-2 design received and adopted; PLAN.md rewritten for
full v1 (14 steps). The orchestrator runs the cycle autonomously (DECISIONS 2026-10-12).
Step 2 (Shortcut inventory) implemented and reviewed (approve with fixes); all three REVIEW.md findings fixed. Not committed.

## Plan progress
| Step | State | Notes |
|------|-------|-------|
| 1 | done (2026-10-12) | Scaffold |
| 2 | review fixes done (2026-10-12), ready to commit | Shortcut inventory in `src/OttoStart.Core/Inventory/`; 57 tests pass |
| 3–14 | not started | |

## Step 2 — what was built
- `Inventory/AppEntry` (record): `AppId`, `Name` (original name), `FolderName` (null = folderless),
  `InstallDate`, `ShortcutPath`, `TargetPath`, `Arguments`, `Url`, `IconPath`, `IconIndex`.
  Packaged apps (step 3) use the same record with the shortcut fields left null; step 3 may add
  fields it needs (e.g. install folder).
- `Inventory/AppInventory`: built from any sequence of `AppEntry`. Dedupes by appId (first entry
  wins), merges folders case-insensitively (first spelling names the folder and is written back
  into each entry's `FolderName`), exposes `Apps`, `Folders`, `FolderlessApps`, all sorted by name
  (current culture, ignore case). Folders exist only if they hold an app, so empty folders,
  folders of junk/corrupt files, and folders whose only app was a duplicate all disappear.
  Step 3 merges with `new AppInventory(shortcutInventory.Apps.Concat(packagedApps))`.
- `Inventory/AppIds`: `ForTarget` (expand env vars, `Path.GetFullPath`, trim quotes and trailing
  separators, **lower-case**, then `" " + trimmed args` if any), `ForShortcutPath` (lower-cased path
  relative to the root, e.g. `office\word.lnk`), `ForUrl`, and `AppIds.Comparer`
  (`OrdinalIgnoreCase`). Later steps must use `AppIds.Comparer` for every appId set/dictionary
  (state.json keys, launched set) — the args part keeps its case.
- `Inventory/StartMenuScanner`: `new StartMenuScanner()` scans `CommonPrograms` then `Programs`;
  `new StartMenuScanner(roots)` scans any folders (tests use temp dirs). Earlier roots win on
  duplicate appIds. Missing roots are ignored. Read-only.
- `Inventory/ShortcutReader` (internal): `.lnk` via `IShellLinkW` + `IPersistFile.Load(STGM_READ)`
  + `IShellLinkDataList`; `.url` via a tiny INI parse; display names via `IShellItem`.
- `Interop/`: `IShellLinkW`, `IShellLinkDataList`, `IShellItem`, `ShellLink` coclass, `ShellNative`.
- Core csproj: `InternalsVisibleTo OttoStart.Core.Tests` (the test helper creates .lnk fixtures with
  the same interop types). `ScaffoldTests.cs` deleted.

## Step 2 — decisions (implementer)
- **COM interop: built-in `[ComImport]`, not source-generated ComWrappers.** Built-in COM is fully
  supported on Windows in .NET 10, needs no `CoCreateInstance`/`StrategyBasedComWrappers` plumbing,
  and we neither trim nor AOT-compile. Revisit only if the app is ever published trimmed/AOT.
  `SHCreateItemFromParsingName` uses `DllImport` because `LibraryImport` cannot marshal built-in
  COM interfaces. CLSID_ShellLink is ThreadingModel=Both, so the scan works on MTA/thread-pool threads.
- **Never call `IShellLink::Resolve`** (it can rewrite the .lnk). Only `Load` with `STGM_READ`.
  A test snapshots every fixture file (path, last-write time, SHA-256) before and after a scan.
- **MSI-advertised shortcuts** are detected by `SLDF_HAS_DARWINID` and get no target (their
  `GetPath` returns the installer's icon file, not the app), so their appId is the relative .lnk
  path. `GetPath` is not called on them (avoids any MSI resolution). Shell-item shortcuts with no
  file-system path (e.g. File Explorer, Run, Control Panel, WSL on this machine) also use the
  relative path. A link with no path, no ID list, and no Darwin ID (e.g. a zero-byte .lnk, which
  `Load` accepts as an empty link) is skipped as unlaunchable.
- **Targets that no longer exist are kept** (no existence check): checking would be slow for network
  targets and Windows' own menu shows them too.
- **Names come from the shell display name** (`IShellItem::GetDisplayName(SIGDN_NORMALDISPLAY)`),
  not the raw file name, so desktop.ini `LocalizedFileNames`/`LocalizedResourceName` apply — on this
  English machine `dfrgui.lnk` shows as "Defragment and Optimize Drives" and the "Administrative
  Tools" / "System Tools" folders show as "Windows Tools" / "Windows System", matching Windows.
  Folder merging uses the display name. If the shell cannot name the path (missing, inaccessible,
  or a name it parses differently, e.g. a folder with a trailing space), the name falls back to the
  file name without extension / the folder name as written on disk.
- **File types** (DECISIONS 2026-10-12, "Which Start Menu files count as apps"): `.lnk` included.
  `.url` included only for app-protocol schemes; `StartMenuScanner.IsAppUrl` excludes `http`,
  `https`, `file`, `ftp`, `mailto`, `news` (case-insensitive), plus URLs with no valid scheme and
  drive-letter paths such as `C:\manual.pdf`. A `.url` app has `Url` set and `AppId` = the URL.
  Everything else is ignored: desktop.ini, .txt, .chm, .pdf, bare .exe, `.appref-ms`.
- **One bad file never aborts a scan.** `ScanRoot` wraps each file in a catch for `IOException`,
  `UnauthorizedAccessException`, `COMException`, and `ArgumentException`, and treats a root that
  disappears during enumeration as empty. A file deleted between being read and being dated is
  skipped (`File.GetCreationTimeUtc` returns 1601-01-01 for a missing file rather than throwing).
- **Enumeration** uses `AttributesToSkip = None`: folders customized by desktop.ini carry the System
  attribute and the default options would skip them. Hidden .lnk files are therefore included.
  Inaccessible folders are skipped; recursion depth is capped at 32.
- **Install date** = .lnk/.url creation time (UTC `DateTimeOffset`). `TargetPath`/`IconPath` are
  returned with env vars expanded; the appId alone is lower-cased.

## For the next role
- Review fixes (2026-10-12): (1) `ShortcutReader.GetDisplayName(path, fallback)` now also catches
  `IOException`/`UnauthorizedAccessException`, and `ScanRoot` guards each file (see "One bad file"
  above); new tests cover a trailing-space folder and a missing path. (2) The .url scheme rule from
  DECISIONS is implemented and pinned by an `IsAppUrl` theory plus scanner tests (file:, mailto:,
  ftp:, news:, drive paths excluded; steam://, com.epicgames.launcher://, ms-settings: included).
  (3) The env-var test restores `OTTOSTART_TEST_TARGETS` in `finally`. `StartMenuFixture.Dispose`
  now uses `\\?\` paths so it can delete trailing-space folders.
- Reviewer: the code is under `src/OttoStart.Core/{Interop,Inventory}` and
  `tests/OttoStart.Core.Tests/Inventory`. Test fixtures are created by `StartMenuFixture`
  (temp dir under `%TEMP%\OttoStartTests\<guid>`, deleted on dispose).
- A read-only scan of the real Start Menu on this machine (scratch console app, not in the repo):
  200 apps, 39 folders, 44 folderless, ~1.1 s including JIT and COM start-up. Step 7 should
  scan off the UI thread.
- Step 3: .lnk files can carry an AUMID (`System.AppUserModel.ID` via `IPropertyStore`); the
  dedupe against packaged apps needs that, and `ShortcutReader` does not read it yet.
- Observations for the orchestrator (not acted on; outside step 2's scope): the real menu contains
  many "Uninstall X", "Readme", "Manual", and "Website" shortcuts. All are kept (I did not verify
  whether Windows 11 filters any of them; nothing in the plan asks for filtering). Note that "Windows Tools" exists both as a folderless shortcut and as the
  localized "Administrative Tools" folder; both are shown, as on disk.
- UI spec: `design/handoff/2026-10-12-start-menu-round2/design_handoff_otto_start_menu/README.md`
  plus `design/notes/2026-10-12-round2-overrides.md` (the overrides file wins). The 2026-09-20 handoff
  is superseded.
- Code layout: put code under `src/OttoStart.Core/<Folder>/` with matching namespaces, and mirror
  the folders in the test project.
- Core targets `net10.0-windows` so it can use shell COM APIs (DECISIONS 2026-10-12). No WPF or
  WinForms in Core.
- SDK: `global.json` = 10.0.300 + latestFeature, which resolves to 10.0.401 today.
- A short-lived second `OttoStart.exe` was seen during step 1 launches (likely an antivirus scan).
  Remember it for the step 7 single-instance tests.

## Known issues
- None.
