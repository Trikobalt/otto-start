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

## Layout
```
CLAUDE.md        this file
design/          Claude Design handoffs (source of truth for UI) — see design/README.md
docs/            PLAN.md, STATUS.md, DECISIONS.md, REVIEW.md, QA.md — team handoff files
OttoStart.sln    solution (all projects below)
global.json      SDK pin
src/OttoStart/        WPF app (net10.0-windows10.0.19041.0, per-monitor DPI v2 via app.manifest): panel window, theme (Theme/*.xaml), Win32 interop, icons, launching
src/OttoStart.Core/   UI-free logic (net10.0-windows10.0.19041.0, no WPF/WinForms): inventory, search, config
tests/OttoStart.Core.Tests/  xUnit tests for Core
tests/OttoStart.Tests/       xUnit tests for the app (UseWPF; internals via InternalsVisibleTo): icons, host, actions, panel, theme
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
