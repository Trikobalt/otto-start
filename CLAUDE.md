# Otto Start — Windows Start Menu replacement

## Purpose
A replacement for the Windows Start menu. No ads, no web results, no "recommended" feed.
Search covers only the Start Menu shortcuts (by shortcut name or the user's custom name) and
nothing else. v1 scope: docs/DECISIONS.md (2026-10-12).

## Non-goals
- Not a general launcher (no file search, no web search, no calculator).
  No run line.
- No recent files / jump lists.
- Not a taskbar/shell replacement.

## Stack
C# / .NET 10 (LTS) / WPF. Resident background process; menu window is created once and
shown/hidden. See docs/DECISIONS.md (2026-10-12).

## Commands
All from the project root. `global.json` pins the .NET 10 SDK (10.0.300, rollForward latestFeature).
- Build: `dotnet build`
- Run: `dotnet run --project src/OttoStart` (resident, tray icon with Exit; a second start signals the first and exits).
  Switches: `--register-startup` / `--unregister-startup` (HKCU Run value; never run on a normal launch).
  Log: `%LOCALAPPDATA%\OttoStart\log.txt`.
- Test: `dotnet test` (all), or `dotnet test --filter "Category!=Integration"` (unit tests only)
- Publish (what the install script does): `dotnet publish src/OttoStart -c Release -o <dir>` (framework-dependent;
  needs the .NET 10 Desktop Runtime) and `dotnet publish src/OttoStartLauncher -c Release -r win-x64 -o <dir>` (Native
  AOT; needs the VS "Desktop development with C++" tools, and `%ProgramFiles(x86)%\Microsoft Visual Studio\Installer` on
  PATH so the AOT linker finds vswhere.exe).
- Install / upgrade: `powershell -ExecutionPolicy Bypass -File install\install.ps1` (`-InstallDir <dir>`, `-NoStartup`,
  `-NoExplorer`); uninstall: `install\uninstall.ps1` (keeps `%LOCALAPPDATA%\OttoStart`). See install/README.md.
  **Tests and agents never install into the real `%LOCALAPPDATA%\Programs\OttoStart`**: use `-InstallDir <temp dir>
  -NoStartup -NoExplorer` and run the matching uninstall afterwards. Uninstall removes the Run value only if it points
  into its folder; install stops only an Otto Start running from its folder. Both refuse an elevated shell, and only
  empty folders or folders with install's `.ottostart-install` marker are ever emptied or removed.
- Release packages: `pwsh install\package.ps1` -> `artifacts/` (gitignored): self-contained and runtime-dependent win-x64 zips +
  `SHA256SUMS.txt`; version from `Directory.Build.props`. See install/README.md "Release packages".
- Taskbar pin target: `OttoStartLauncher.exe` (toggles the running Otto Start, or starts it; exit codes in
  `src/OttoStartLauncher/Launcher.cs`).

## Layout
```
CLAUDE.md        this file
design/          Claude Design handoffs (source of truth for UI) — see design/README.md
docs/            PLAN.md, STATUS.md, DECISIONS.md, REVIEW.md, QA.md — team handoff files
OttoStart.sln    solution (all projects below)
global.json      SDK pin
src/OttoStart/        WPF app (net10.0-windows10.0.19041.0, per-monitor DPI v2 via app.manifest): panel window, theme (Theme/*.xaml), Win32 interop, icons, launching
src/OttoStart.Core/   UI-free logic (net10.0-windows10.0.19041.0, no WPF/WinForms): inventory, search, config
src/OttoStartLauncher/  taskbar pin target: tiny Native AOT exe (net10.0-windows, no WPF); links src/OttoStart/Host/InstanceNames.cs
install/         install.ps1, uninstall.ps1, common.ps1, package.ps1, package/ (scripts + README of the zips), README.md
tests/OttoStart.Core.Tests/  xUnit tests for Core
tests/OttoStart.Tests/       xUnit tests for the app (UseWPF; internals via InternalsVisibleTo): icons, host, actions, panel, theme;
                             and the launcher (referenced with extern alias `launcher`)
.claude/agents/  role instances for this project
.claude/skills/  skills for this project
```

## Key facts
- App sources:
  - `%ProgramData%\Microsoft\Windows\Start Menu\Programs` (all users)
  - `%AppData%\Microsoft\Windows\Start Menu\Programs` (current user)
  - Installed Store/packaged apps (shell:AppsFolder), which have no .lnk in those folders
- Folders are recursed, but the All list shows one folder level: deeper items appear in their
  top-level folder. Same-named folders from both locations merge.
- Never move, modify, or delete shortcut files. Renames, pins, etc. live in Otto Start's own config.

## Conventions
- Namespaces match folders: `src/OttoStart.Core/Search/Foo.cs` → `namespace OttoStart.Core.Search;`.
- File-scoped namespaces; one public type per file, file named after the type.
- Nullable reference types and implicit usings are enabled in every project.
- Core never references WPF or WinForms (`UseWPF`/`UseWindowsForms` stay off); the app depends
  on Core, never the reverse.
- Tests live in `tests/OttoStart.Core.Tests` (Core) and `tests/OttoStart.Tests` (app), mirror the
  tested project's folders, and use xUnit `[Fact]`/`[Theory]` (`[SkippableFact]` from Xunit.SkippableFact only for integration
  checks of optional apps).
  Tests that touch the file system use temp dirs, never the real Start Menu folders. Exception:
  tests marked `[Trait("Category", "Integration")]` may *read* the real machine (Start Menu,
  AppsFolder, packages). They never write to it, and they must not depend on the OS language or optional apps.

## Remotes
- `origin`: Forgejo on devlab (`ssh://git@git.ottodurant.com:2222/Otto/startmenu.git`).
- `github`: https://github.com/Trikobalt/otto-start (renamed from startmenu; public since 2026-12-01; commits use the GitHub noreply email, history rewritten that day: old hashes before 2026-12-01 no longer exist). Push to both: `git push origin master --tags && git push github master --tags`.
