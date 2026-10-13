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
- Build: <!-- FILL -->
- Run: <!-- FILL -->
- Test: <!-- FILL -->

## Layout
```
CLAUDE.md        this file
design/          Claude Design handoffs (source of truth for UI) — see design/README.md
docs/            PLAN.md, STATUS.md, DECISIONS.md, REVIEW.md, QA.md — team handoff files
src/             application code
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
<!-- FILL: once the stack is chosen -->
