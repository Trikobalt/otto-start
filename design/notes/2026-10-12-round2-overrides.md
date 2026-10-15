# Round-2 handoff — overrides

_2026-10-12, orchestrator. Applies to `handoff/2026-10-12-start-menu-round2/`, which supersedes the
2026-09-20 handoff. Where this file and the handoff README disagree, this file wins. Each override
is backed by an entry in `docs/DECISIONS.md`._

| # | Handoff says | We do instead | Why |
|---|---|---|---|
| 1 | WPF on .NET 8 | .NET 10 | DECISIONS: stack |
| 2 | **All** list = 5 fixed categories (Utilities & Tools, Productivity, …); source "open product decision" | **All** folders = the real top-level Start Menu folders (both locations merged, nested items flattened, empty folders hidden). Packaged apps with no folder go with the folderless apps. | DECISIONS: app inventory (Otto's answer) |
| 3 | Productivity folder open by default | All folders start **collapsed**; expand state is session-only (not saved) | No "Productivity" folder exists in real Start Menu folders |
| 4 | Enumerate everything from `shell:AppsFolder` | Desktop apps from the two Start Menu folders (needed for folder structure); packaged apps from `shell:AppsFolder` | Folder structure only exists on disk |
| 5 | Desktop `appId` = normalized target path | Normalized target path **+ arguments**; for shortcuts with no resolvable target (e.g. MSI-advertised), the normalized .lnk path relative to its Start Menu root | Different shortcuts to the same exe (profiles, modes) must stay distinct |
| 6 | Position from `SystemParameters.WorkArea` (primary monitor only) | Work area of the monitor whose taskbar was clicked (cursor's monitor), anchored to that taskbar's edge | DECISIONS: multi-monitor |
| 7 | State file `%LOCALAPPDATA%\Otto\StartMenu\state.json` | `%LOCALAPPDATA%\OttoStart\state.json`, same schema (`data-model.schema.json`) minus `allFoldersOpen` | Matches the product identifier |
| 8 | Accent: default `#8FB4FF`, Windows accent optional | Fixed `#8FB4FF` (no settings UI in v1); high-contrast rules still apply | No settings window in v1 |
| 9 | Trigger mechanism left to developer | Taskbar-pinned resident app; single instance; tray icon with Exit | DECISIONS: launch method, tray |
| 10 | Newly installed uses install date | Uses a stored **first-seen** date (min of install date and time first observed), so updates don't make apps "new" again. An app pinned once stays out of the section even if unpinned later. | DECISIONS: first-seen date; step 4 decisions |
| 12 | Show all always shown; icons have radius 9/7/3 | Show all hidden at ≤ 12 entries; real icons not clipped (placeholders are) | DECISIONS: Pinned details |
| 11 | Uninstalled apps removed from saved state on the next scan | Removed only after 24 h missing from complete scans; hidden meanwhile | DECISIONS: grace period |
| 13 | Panel grows with its content up to work-area height − 16 | **Fixed height**: half the monitor's height (capped at work-area height − 16), the same while browsing and searching; the body scrolls | DECISIONS 2026-10-14: fixed panel height (Otto) |
| 14 | Drag uses the system drag cursors | The dragged icon follows the cursor; no "not allowed" cursor inside Pinned; a drop on empty Pinned space appends; a drop outside Pinned cancels | DECISIONS 2026-10-14: drag feel (Otto) |
| 15 | Folder menu: Rename folder, Unpin | Adds **Ungroup** (apps back to the top level at the folder's place) | DECISIONS 2026-10-14: Ungroup (Otto) |

Everything else in the handoff README is followed as written, including its "Recommended defaults".
