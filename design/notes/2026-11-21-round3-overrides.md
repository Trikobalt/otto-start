# Round-3 handoff — overrides

_2026-11-21, orchestrator. Applies to `handoff/2026-11-21-start-menu-round3/`. Where this file and that README disagree,
this file wins. The round-2 overrides (`2026-10-12-round2-overrides.md`) and later DECISIONS still apply where round 3
doesn't change them._

| # | Handoff says | We do instead | Why |
|---|---|---|---|
| 1 | settings at `%LOCALAPPDATA%\Otto\StartMenu\settings.json` | `%LOCALAPPDATA%\OttoStart\settings.json` (same schema, same atomic write, tolerant load like StateStore) | Next to state.json and log.txt |
| 2 | Start-at-sign-in default Off; Run value `"<exe>" --background` | The toggle reflects/writes the **existing** Run-value mechanism (`--register-startup` / `--unregister-startup` code, DECISIONS 2026-10-13). Install still registers it unless `-NoStartup`. The settings.json field is only a mirror. | Keep the working mechanism; Otto has it on |
| 3 | Panel anchored bottom (`workArea.Bottom − 8`), left/centred | Keep the existing per-edge anchoring for left/right/top taskbars (PanelPlacement); apply the new width/height/position rules on that basis. Height % is of the **work area** (was the whole monitor). | Existing multi-taskbar support |
| 4 | Lone Win while the menu is open: not specified | Toggles (closes it), like the real Start menu. Ctrl+Esc and Start-button click toggle too. Must go through the existing toggle-race guard. | Windows behaviour |
| 5 | Hooks "post work to the dispatcher" | Install the LL hooks on a **dedicated thread with its own message loop**, so a busy UI thread never delays system-wide input. | Safety |
| 6 | Pinning an app that lands behind "Show all" shows nothing | After **Pin to Start**, if the new pin is hidden, expand Pinned (Show less state) so it is visible. | Otto approved 2026-11-21 |
| 7 | "Show all" only when pins are hidden | Already true in the app; keep. | — |
