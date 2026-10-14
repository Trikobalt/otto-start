# Review — Step 14 (Launcher + install) — 2026-10-14

Scope: uncommitted working tree (`install/*`, `src/OttoStartLauncher/*`, `src/OttoStart/Host/InstanceNames.cs`,
`SingleInstance`/`HostWindow` edits, `tests/OttoStart.Tests/OttoStartLauncher/LauncherTests.cs`, CLAUDE.md, sln, csproj).

Verified by the reviewer:
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 378, app 717, all pass.
- Under **Windows PowerShell 5.1** (`powershell.exe`, 5.1.26100): `install.ps1 -InstallDir %TEMP%\OttoStartReviewInstall
  -NoStartup -NoExplorer` built the AOT launcher, installed and started the app; the launcher returned exit 0 twice (log:
  "Toggle requested" → panel opened, then "Panel closed (toggle)"); `uninstall.ps1 -InstallDir` the same folder: the log shows
  "Session ending: exiting" → "Stopped" (so `Model.Save` ran through `ResidentHost.Dispose`), then "Startup unregistered",
  folder removed, no OttoStart process and no `OttoStart` Run value left. (Nothing was installed or registered beforehand, so no
  real registration was affected.)
- Graceful stop: `HostWindow.Hook` → `SessionEnded(true)` → `ResidentHost.Exit` → `Dispose` (saves) → `ExitRequested` →
  `App` disposes the panel and calls `Shutdown(0)`. Correct, and it doesn't need a WM_QUERYENDSESSION first.
- Launcher vs `SingleInstance` second-process path: same names (linked file, tested), same create-or-open event, so a click
  while the app starts is queued (tested), and ASFW only to the published pid. While the app is exiting (host disposed, mutex
  not yet released) a click is lost; that window is milliseconds and harmless. No defect found in the launcher.

## Findings (most severe first)

1. **install/uninstall.ps1:41 + src/OttoStart/Host/StartupRegistration.cs:48 — uninstalling *any* install folder deletes the
   real start-at-login registration.** `--unregister-startup` "removes the Run value, whatever it points at"; only the script's
   fallback (line 46-50) checks that the value points into `$InstallDir`, and it runs after the unconditional one. Scenario:
   Otto's real install at `%LOCALAPPDATA%\Programs\OttoStart` is registered; an agent follows CLAUDE.md ("use `-InstallDir
   <temp dir>` and run the matching uninstall afterwards") → `uninstall.ps1 -InstallDir %TEMP%\X` → the Run value
   `"…\Programs\OttoStart\OttoStart.exe"` is deleted → Otto Start no longer starts at login. (My run's log shows "Startup
   unregistered" from the temp uninstall.) Combined with install.ps1:229 `Stop-OttoStart` with no `-UnderPath`, a temp test
   install also stops Otto's real running instance and the temp uninstall never restarts it. Fix: in uninstall, only
   unregister when the Run value points into `$InstallDir` (drop the unconditional `--unregister-startup`, or make
   `Unregister` delete only when `IsRegistered`); CLAUDE.md's "it removes the Run value" then needs rewording.

2. **install/common.ps1:120-130 (used at install.ps1:190/240 and uninstall.ps1:28/56) — the wipe guard accepts any folder
   that contains a file named `OttoStart.exe` or `OttoStartLauncher.exe`.** Reproduced: a temp folder holding
   `precious.txt` and an empty `OttoStartLauncher.exe` → `Test-OttoStartInstallDir` returns `True`. Scenario: Otto once ran the
   documented `dotnet publish src/OttoStart -c Release -o C:\Tools` (CLAUDE.md "Publish"), or copied the launcher into
   `Downloads`; `install.ps1 -InstallDir C:\Tools` then deletes every other file and subfolder in `C:\Tools`
   (`Get-ChildItem | Remove-Item -Recurse -Force`), and `uninstall.ps1 -InstallDir C:\Tools` deletes the whole folder. Fix:
   have install write a marker/manifest (e.g. `.ottostart-install` listing the files it copied) and treat only an empty
   folder or a folder with that marker as safe; on upgrade remove only files from the old manifest (or require the marker
   before the wipe). The check is also done ~minutes before the wipe (before the build), so re-check right before line 240.

3. **install/install.ps1:175, uninstall.ps1:26 — a relative `-InstallDir` resolves against the process's current directory,
   not the PowerShell location.** Verified in 5.1 and 7: after `Set-Location C:\Windows`, `[IO.Path]::GetFullPath('foo')`
   returned `<process start dir>\foo`. Scenario: in an open PowerShell window started in `C:\Users\Otto`, Otto `cd`s to the
   project and runs `.\install\install.ps1 -InstallDir apps\OttoStart` (README says "Run these from the project root in
   PowerShell") → installs into `C:\Users\Otto\apps\OttoStart` instead; with uninstall, a relative path may hit (and, per
   finding 2, delete) a different folder than the one named. Fix: resolve with
   `$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($InstallDir)`.

4. **install/install.ps1:276 + common.ps1:73-76 — running install from an elevated PowerShell starts Otto Start elevated,
   and later scripts can't see or stop it.** `Start-Process` from an elevated shell starts the app at high integrity. Then
   (a) its mutex/event carry a High label, so the medium-integrity taskbar launcher's `EventWaitHandle` open for modify is
   denied → exit 4, clicks do nothing; (b) a later non-elevated install: `$_.Path` of an elevated process is unreadable, so
   `Get-OttoStartProcess` drops it, `Stop-OttoStart` returns `$true`, and the wipe deletes every unlocked file in the install
   folder, retries for 60 s on the locked exe/DLLs and throws, leaving a half-deleted install (and even if found, UIPI blocks
   the WM_ENDSESSION). Fix: refuse to run elevated (check `WindowsPrincipal.IsInRole(Administrator)` with a clear message), or
   at least start the app unelevated (e.g. via `explorer.exe "<app>"`).

## Not findings (checked)
- PowerShell 5.1 compatibility: the Add-Type C# compiles under the 5.1 (C# 5) compiler, and the whole install/uninstall cycle
  ran under `powershell.exe` 5.1.
- uninstall's fallback Run-value check (`Trim('"').StartsWith(dir + '\')`) is correct for the value format `"<path>"`.
- Tests: `LauncherTests` cover the launcher's paths well; the scripts have no automated tests (acceptable for this step, but
  findings 1-3 are each a one-line Pester-free check worth a manual re-run after fixing).

## Verdict
**approve with fixes** — the launcher and the graceful stop are correct; fix findings 1-3 (registration loss and two
folder-deletion risks) before Otto runs the installer for real; 4 is a smaller, guard-only fix.

---
_2026-10-14, orchestrator: all four findings fixed in the scripts (see STATUS "Step 14 — review fixes"); verified by re-running the
guard, relative-path and two-copy install/uninstall checks under Windows PowerShell 5.1._
