# Otto Start

A replacement for the Windows 11 Start menu. No ads, no web results, no "recommended" feed: just your apps.

- **Pinned apps and folders.** Rename them, drag them to reorder, and drop one on another to make a folder.
- **All apps** grouped by their Start Menu folders.
- **Search** that looks only at your Start Menu shortcuts, by their own name or the name you gave them. It never searches files or the web.
- **Quick to open.** It runs in the background, and the menu window is created once and then shown or hidden.
- It can take over the Start button and the Windows key, with power options and Settings in a strip beside the list.

Downloads and screenshots: https://devlab.ottodurant.com/startmenu/index.html

## Build

You need Windows 10 or 11 and the .NET 10 SDK (pinned in `global.json`).

```
dotnet build
dotnet test --filter "Category!=Integration"
dotnet run --project src/OttoStart
```

To install from source, run `powershell -ExecutionPolicy Bypass -File install\install.ps1`. See `install/README.md`
for the install options and how release packages are made. The small taskbar launcher (`src/OttoStartLauncher`) is
built with Native AOT, so it needs Visual Studio's "Desktop development with C++" tools.

## Layout

| Folder | What is in it |
|---|---|
| `src/OttoStart` | The WPF app: panel window, theme, Win32 interop, icons, launching |
| `src/OttoStart.Core` | Logic with no UI: app inventory, search, settings |
| `src/OttoStartLauncher` | A tiny exe to pin to the taskbar that opens or closes the menu |
| `tests/` | xUnit tests for both projects |
| `install/` | Install, uninstall and packaging scripts |
| `design/` | The design handoffs the UI was built from |
| `docs/` | Plan, status, decisions and reviews |

## How it was made

Otto Start was built with Claude Code, which ran a small team of AI agents (planner, implementer, reviewer and QA),
with Otto testing each round by hand. Those agents passed their work to each other through the files in `docs/` and
`.claude/`, which are kept here as they were. How that works:
https://devlab.ottodurant.com/orchestrator/index.html
