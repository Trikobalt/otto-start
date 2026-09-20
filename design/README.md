# Design

Handoff material from Claude Design lives here. The orchestrator and implementers treat
this folder as the source of truth for layout and UI; `docs/PLAN.md` references it.

```
handoff/<YYYY-MM-DD>-<topic>/   one folder per handoff drop, as exported (HTML/CSS, JSON,
                                 screenshots, component specs, anything). Do not edit in place.
assets/                          icons, fonts, images meant to ship with the app
notes/                           your own notes / decisions about the design, in markdown
```

Conventions
- Never modify a handoff drop. If the design changes, add a new dated folder.
- The newest dated folder wins unless `notes/` says otherwise.
- Implementers copy what they need from `handoff/` into `src/`; they do not link to it.
