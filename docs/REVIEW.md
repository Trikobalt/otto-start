# Deep review: released 1.0.1 (v1.0.1 / fc5fe91), 2026-11-26

_Safety, security and stability review of what users download. Two independent read-only reviews (Codex at xhigh effort, Claude
Opus), every finding below checked in the code by the orchestrator; severities are the orchestrator's (both reviewers' own ratings
differed: Codex rated higher, Opus lower). Previous review moved to HISTORY.md._

**Verdict: safe to keep distributing.** No finding deletes or corrupts user data outside Otto Start's own program folder, no
command injection, no network/update code, no third-party packages in the shipping projects, HKCU only, no elevation. Fix the
"Should fix" items in a 1.0.2.

Orchestrator checks: build 0 warnings; tests 430 Core + 957 app pass (one timing test, StartMenuWatcherTests
AddOrRemoveShortcut_UpdatesInventoryWithinAboutOneSecond, failed once at 1.89 s under heavy machine load, passed 3/3 alone: flaky
tolerance); `dotnet list package --vulnerable --include-transitive` clean; the public downloads on devlab hash to the local release
artifacts (eff0f5ee... self-contained, ff8e0fdc... runtime) and their scripts equal the v1.0.1 sources; no .pdb/keys/secrets in the
zips; OttoStart.exe, OttoStartLauncher.exe and the .ps1 files are not Authenticode-signed.

## Should fix (1.0.2)
1. **Upgrade from a folder with `[` or `]` in its path wipes the install.** `install/package/Install.ps1:90-95`: old files are deleted,
   then `Copy-Item -Path (Join-Path $appSrc '*')` treats the brackets as a wildcard and silently copies nothing (reproduced:
   no error, 0 files). The next step fails, leaving an empty install folder that the Run value, shortcut and Apps entry point at.
   Fix: `Copy-Item -LiteralPath` on the folder contents (e.g. `Get-ChildItem -LiteralPath $appSrc | Copy-Item -Destination ... -Recurse`),
   and copy to a sibling staging folder then swap, so a failed upgrade keeps the old install (also covers disk-full / antivirus).
   Same delete-then-copy in `install/install.ps1:395-399`. (Codex: high; Opus: low, without the bracket case.)
2. **No guard against running elevated.** `src/OttoStart/Program.cs:22-48` (the install scripts refuse elevation, the app does not).
   Started via "Run as administrator", every app launched from the menu inherits the admin token; later normal starts cannot open
   the elevated instance's named objects (`SingleInstance.TryAcquire`, no catch) and crash, so the pin does nothing. Fix: exit with
   a message when elevated; wrap TryAcquire. (Both reviewers.)
3. **A start-up failure leaves a zombie process.** `src/OttoStart/App.xaml.cs:49` `async void OnStartup` + the dispatcher handler at
   :253 marks every exception handled. An exception during start-up (tray icon, host window, panel warm-up) is logged and swallowed:
   the process keeps the single-instance mutex, maybe with no tray icon; repeats at every sign-in. Fix: try/catch the start-up body,
   log, `Shutdown(1)`. (Opus.)
4. **Install.cmd / Uninstall.cmd call `powershell` by name after `cd` into the package folder**: cmd.exe searches the current folder
   first, so a `powershell.exe` placed next to the scripts would run instead. Needs a tampered package, so low risk, but the fix is
   one word: `%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe`. (Codex.)
5. **Unsigned binaries; installer strips Mark of the Web.** `Install.ps1:45` runs `Unblock-File` on everything under the package
   folder; the global keyboard/mouse hooks + SendInput of the takeover feature look like a keylogger to antivirus heuristics.
   Recommend Authenticode signing (Azure Trusted Signing, or SignPath's free tier for open source); publish SHA256SUMS on the
   download page. (Both.)

## Low
- Upgrade re-creates the Run value even if the user turned start-at-sign-in off, and removes the Task Manager "disabled" mark
  (`Install.ps1:118`, `StartupRegistration.cs:45`); uninstall leaves `StartupApproved\Run\OttoStart`. (Codex; Opus noted the leftover.)
- Install overwrites an existing `Otto Start.lnk` that points elsewhere, and uninstall then deletes it (`common.ps1:235,263`). (Codex.)
- Runtime check can pass without a usable x64 Desktop Runtime: any `10.*` folder incl. previews; ARM64 / x86-only `dotnet` on PATH
  (`Install.ps1:23-35`). Install then reports success but the app fails to start. (Both.)
- Self-contained zip bundles .NET 10.0.15: needs a rebuild for each .NET security patch (runtime variant rolls forward). (Opus.)
- With takeover on, a hung UI thread keeps eating the Win key / Start click (`StartButtonHooks.cs:191-196, 233-237`); fix idea: UI
  heartbeat, pass through when stale. Takeover can also take a click on the Start-button area meant for an overlay window. (Both.)
- One stalled shell launch (offline share) blocks further launches through the shared LaunchGate until it returns (`SystemActions.cs:152`). (Codex.)
- A settings.json locked at start-up loads defaults; the next change saves defaults over the valid file (`SettingsStore.cs:32-44`). (Codex.)
- A Start Menu subfolder that stays access-denied for 24 h+ loses its pins/renames (by design "always inaccessible = complete",
  `StartMenuScanner.cs:78-83`; Codex rated high, but it needs a folder ACL change that lasts a day).
- "Start at sign-in" ticked in a copy run from the extracted zip leaves a dangling Run value after the zip folder is deleted
  (`StartupRegistration.cs:331`). (Opus.)
- Upgrade/uninstall delete everything in the program folder (`%LOCALAPPDATA%\Programs\OttoStart`, marker-guarded): files a user
  puts there themselves are lost. Normal installer behaviour; Codex rated it critical. Worth one line in README.txt.
- Uninstall that cannot delete locked files has already removed the Apps entry and shortcut (`Uninstall.ps1:56`). (Codex.)
- `--icon-dump` overwrites files of the same name in its output folder; `.url` IconIndex parsed culture-sensitively (`ShortcutReader.cs:102`).

## Checked and OK (both reviewers)
Shortcuts only read (STGM_READ, no Resolve, no property writes); state/settings saved atomically, corrupt/newer files moved aside;
recursive deletes only in marker/empty folders, `-LiteralPath`, re-checked before the wipe; processes asked to exit (WM_ENDSESSION),
never killed; registry values/shortcut removed only if they point into the install folder; no command lines built from file
contents; packaged apps via AUMID; hooks fail open, never log keystrokes, unhooked on dispose; power actions without force flags;
single-instance objects per user+session; background threads catch; logs roll at 1 MB; culture-invariant formats.
