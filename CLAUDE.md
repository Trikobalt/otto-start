# {{PROJECT_NAME}} — Windows Start Menu replacement

## Purpose
A replacement for the Windows Start menu. No ads, no web results, no "recommended" feed.
Search covers only the Start Menu shortcut folders and nothing else.

## Non-goals
- Not a general launcher (no file search, no web search, no calculator).
- Not a taskbar/shell replacement.

## Stack
<!-- FILL: decided after the Claude Design handoff — see docs/DECISIONS.md -->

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
- Shortcut folders searched:
  - `%ProgramData%\Microsoft\Windows\Start Menu\Programs` (all users)
  - `%AppData%\Microsoft\Windows\Start Menu\Programs` (current user)
  <!-- FILL: any additional folders, and whether subfolders are recursed -->

## Conventions
<!-- FILL: once the stack is chosen -->
