# Handoff: Otto Start Menu (v2) — WPF

## Overview
"Otto menu" is a replacement for the Windows Start menu. It is a single floating panel above the taskbar with:

1. A **search field** (apps only) and a **power button**.
2. A **Pinned** grid with 6 columns. Users can **reorder** tiles by dragging, and can **drop one tile on another to make a folder**. Clicking a folder opens it as a grid inside the menu.
3. A **Newly installed** grid with 3 columns. It only shows apps from the last 4 days that haven't been launched or pinned yet, and it is **hidden when empty**.
4. An **All** list: collapsible category folders with their apps indented underneath, then the apps that don't belong to a folder.
5. A **right-click menu** on every app (Pin/Unpin, Rename, Run as administrator, Open file location) and on pinned folders (Rename folder, Unpin).
6. **Rename** for apps and folders, including a way to **reset** an app to its original name.

The menu deliberately has **no** account row, recommended files or widgets.

## About the design files
`prototype/Start Menu v2.dc.html` is a **design reference built in HTML**. It is a working prototype, **not code to port**. Open it in Chrome or Edge and use it: right-click tiles, drag tiles in Pinned, click the folders, type in search, click ⏻.
Build the menu again in **WPF (C#, .NET 8)** with normal WPF patterns: XAML, MVVM, ItemsControls, styles and templates. The prototype's markup holds the exact visual values, and its `<script>` block holds the state logic, which is a good reference for the drag and folder rules.

`screenshots/` were captured from the prototype by an HTML renderer. **Ignore the white scrollbars and the horizontal scrollbar** in them; the renderer adds those. The real scrollbar spec is in the Tokens section.

## Fidelity
**High fidelity.** Colors, type sizes, spacing, corner radii and behavior are final. The one exception is app icons: the prototype uses colored squares with a letter as stand-ins. Use the real app icons (see Assets).

---

## Screens and states

| # | Screenshot | State |
|---|---|---|
| 1 | `01-default.png` | Menu just opened. Pinned shows 12 tiles; Newly installed and All are below |
| 2 | `02-pinned-folder-open.png` | The Office folder tile was clicked; its grid opens below the Pinned grid |
| 3 | `03-context-menu-app.png` | Right-click on a pinned app |
| 4 | `04-context-menu-folder.png` | Right-click on a pinned folder |
| 5 | `05-rename-with-reset.png` | Rename popup for an app that has already been renamed ("Mail" → "Inbox"), so Reset is shown |
| 6 | `06-power-menu.png` | Power menu open |
| 7 | `07-drag-reorder.png` | Dragging Photos near the left edge of Calendar: an accent-colored insertion line appears |
| 8 | `08-drag-merge-into-folder.png` | Dragging Photos onto the center of Calendar: an accent outline means "make a folder" |
| 9 | `09-search-results.png` | Search for "s" |
| 10 | `10-all-expanded.png` | "Expand all" clicked; the All list scrolled down |

### Shell and window (WPF)
- Build the menu as a borderless, topmost `Window`: `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `ShowInTaskbar=False`, `Topmost=True`, `ResizeMode=NoResize`.
- The visible panel is a `Border` inside the window. Its shadow is a `DropShadowEffect` (BlurRadius 90, ShadowDepth 30, Direction 270, Opacity 0.6, Color #000).
- **Position:** centered horizontally on the monitor's work area. The panel's bottom edge sits **8px above the taskbar** (`SystemParameters.WorkArea.Bottom − 8`).
- **Size:** width = `min(680, 94% of work-area width)`. Max height = work-area height − 16. The panel grows with its content up to that height; after that the body scrolls.
- **Opening animation (200ms):** opacity 0→1, TranslateY 16→0, Scale 0.99→1. Easing cubic-bezier(0.2, 0.7, 0.3, 1); `CubicEase EaseOut` is an acceptable approximation.
- **Closing:** the menu closes when the window loses focus (`Deactivated`), when the user presses Esc with no popup open, and after an app is launched.
- The prototype's taskbar and wallpaper are **only context**; don't build them. How the menu is triggered (Win key hook, taskbar button) is the developer's decision.

### Panel layout
```
┌ Border  bg #151B26 · 1px #17FFFFFF · radius 14 ───────────────┐
│ Header row (fixed)  padding 16,14,16,14 · gap 8               │
│ [ Search field ················· (*) ] [⏻ 40×40]              │
├ ScrollViewer (fills the rest)  padding 18,0,18,18 ─────────────┤
│ Pinned header                                                  │
│ Pinned grid (6 cols)                                           │
│ [Open-folder panel]                                            │
│ ─ rule ─  Newly installed header + 3-col grid  (if any)        │
│ ─ rule ─  All header                                           │
│ Category folder rows + indented children                       │
│ Unfoldered app rows                                            │
└────────────────────────────────────────────────────────────────┘
```
Only the body scrolls. While a search query is entered, everything from Pinned down is **replaced** by search results.

### Header row
**Search field** — height 40, corner radius 20 (fully rounded), background `#0DFFFFFF`, 1px border `#24FFFFFF`, padding 14,0, gap 10.
- Search icon at the left, 14px, `#80E9ECF2`.
- `TextBox`: no border, transparent background, 14px, foreground `#E9ECF2`, caret `#E9ECF2`.
- Placeholder text **"Search apps"** in `#80E9ECF2` (search only covers apps).
- The field gets keyboard focus as soon as the menu opens.

**Power button** — 40×40 circle, 1px border `#24FFFFFF`, background `#0DFFFFFF`. On hover or while its menu is open the background is `#1AFFFFFF`. Glyph ⏻ at 15px, `#CCE9ECF2`, `#E9ECF2` on hover. `AutomationProperties.Name="Power"`, tooltip "Power".

### Section header (used by Pinned, Newly installed, All)
- A row with the label on the left and an optional text button on the right. Minimum height 44 for Pinned; the others use padding 2,16,2,10.
- Label: 14px, SemiBold (600), letter-spacing −0.01em (WPF: none / leave default), `#E9ECF2`.
- Text button: 13px, `#A6E9ECF2`, padding 9,5, radius 7, transparent background. On hover the background is `#14FFFFFF` and the text turns `#E9ECF2`.
- Newly installed and All each start with a **1px top line** `#12FFFFFF` (Pinned has no line).

### Pinned grid
- `ItemsControl` with `UniformGrid Columns="6"`; 2px gap between tiles (margin 1 on each tile).
- **Collapsed** it shows the first **12** entries; the header button reads **"Show all"**. Expanded it shows every entry and the button reads **"Show less"**.
- **While a drag is in progress** the header button is replaced by accent-colored 12.5px text: "Drop on an app to make a folder" when dragging an app, "Drop to reorder" when dragging a folder.

**App tile** — a vertical stack, centered, 8px gap, padding 4,12,4,14, radius 8. The background is transparent and `#14FFFFFF` on hover.
- Icon 34×34, radius 9.
- Label below it: 11.5px, line height 1.3, centered, `#DBE9ECF2`, one line, cut off with "…" (`TextTrimming=CharacterEllipsis`).

**Folder tile** — the same box as an app tile, but the icon is a 34×34 frame showing the first four apps: radius 9, background `#1AFFFFFF`, 1px border `#24FFFFFF`, padding 4. Inside is a 2×2 grid with 2px gaps; each cell is a tiny 3px-radius version of a child app icon (or its color). While the folder is open its tile keeps the `#14FFFFFF` background.

**Open-folder panel** (screenshot 02)
- Sits right under the grid with margin 0,−12,0,20 (it overlaps the grid's bottom padding).
- Padding 16,14,16,16, background `#0DFFFFFF`, 1px border `#1AFFFFFF`, radius 12.
- Header row: folder name (13px SemiBold) on the left; **"Close ✕"** button on the right (13px, `#B8E9ECF2`, padding 8,4, radius 7, hover `#1AFFFFFF`). 10px space below it.
- Content: a 6-column grid with 2px gaps. Tiles have 32×32 icons, padding 4,10,4,12, and hover `#17FFFFFF`.
- **Only one folder is open at a time.** Clicking the open folder's tile again closes it, and so does "Close ✕".

### Newly installed (3-column grid)
- **Rule:** an app is listed if **all three** are true: it was installed **less than 4 days ago** (installed days < 4), it has **never been launched from Otto**, and it is **not pinned anywhere** (the top-level grid or inside a pinned folder).
- Sorted newest first. **The whole section, including its header and top line, is hidden when the list is empty.**
- `UniformGrid Columns="3"` with 2px gaps; the bottom of the section has 16px padding.
- Cell: a horizontal row (icon, then text), gap 10, padding 12,10, radius 8, hover `#14FFFFFF`.
  - Icon 32×32, radius 9.
  - **"New" dot** at the icon's top-right corner, overhanging by 3px: an 8×8 circle in the **accent color** with a 2px ring in `#151B26` (the panel color) so it looks cut out of the icon. The designer chose to keep this dot even though the section title already says "new".
  - Text: name 13px `#EBE9ECF2` with "…" truncation, and below it (2px gap) the date line 11px `#99E9ECF2`, also truncated.
  - Date text: `"Installed today"` (0 days), `"Installed yesterday"` (1), `"Installed N days ago"` (2–3).
- Count days in **local calendar days** (today's date − install date), not 24-hour periods.

### All list
- Header button: **"Collapse all"** if any folder is open, otherwise **"Expand all"**. Clicking it applies to every folder.
- First, the 5 category folders; then the apps not in any folder, sorted A→Z by **display name** (the renamed name if there is one).
- **Category folders open by default:** Productivity only.

**Folder row** — horizontal, gap 10, padding 10,8, radius 8, hover `#14FFFFFF`. **The whole row toggles the folder.**
- Caret in a 12px-wide column, 9px: ▶ when closed, ▼ when open, color `#C7E9ECF2`. A rotating chevron icon is fine.
- Folder icon: 28×28, radius 7, background `#1AFFFFFF`, 1px border `#1AFFFFFF`, folder glyph 12px `#BFE9ECF2`.
- Name: 13.5px `#EBE9ECF2`, takes the remaining width.
- Count on the right: monospace (Cascadia Mono) 11px, `#ADE9ECF2`.

**Child rows (indented)** — the children's container has margin 21,2,0,6 (left, top, right, bottom), a 1px left line `#1AFFFFFF` and a 16px left padding. That puts the line under the caret column.
- Child row: padding 10,7, gap 10, radius 8, hover `#14FFFFFF`. Icon 24×24, radius 7. Label 13px `#D1E9ECF2`.

**Apps without a folder** — same sizes as a folder row, but with an empty 12px space where the caret would be, so the icons line up. Icon 28×28, radius 7. Label 13.5px `#EBE9ECF2`.
- If the app meets the Newly installed rule, a **"New"** tag appears on the right: 11px SemiBold, accent color.

### Search results (screenshot 09)
- Shown whenever the query is non-empty after trimming spaces; clearing the query brings back the normal view exactly as it was (same folders open, same scroll position).
- Label: monospace 11px, UPPERCASE, wide letter spacing (~1.5px), `#73E9ECF2`. Text is `"1 app"`, `"N apps"`, or `"No apps found"`.
- **Matching:** case-insensitive "contains" on **either** the display name **or** the original name, across every app in the All list. Each app appears only once.
- Row: icon 28×28; name 13.5px `#EBE9ECF2`; below it the folder the app is in (or "Apps") at 11px `#6BE9ECF2`.

### Right-click menu (screenshots 03, 04)
- Opens at the cursor. If it would go off the right or bottom edge it is moved inside, with an 8px margin.
- A WPF `ContextMenu` with a custom template, or a `Popup`. Width 224, padding 4, background `#1C2330`, 1px border `#1FFFFFFF`, radius 10, shadow (blur 40, depth 16, opacity 0.5).
- Item: height 32, padding 10,0, gap 10, radius 6, 13px `#EBE9ECF2`. Icon column 16px wide in `#B3E9ECF2`. Hover: background `#14FFFFFF`, text `#FFFFFF`.
- Separator: 1px `#14FFFFFF`, margin 6,4.

**On an app** (any app tile, folder child, Newly installed cell, All row or search result):
1. **Pin to Start** / **Unpin from Start** (the label depends on whether the app is pinned anywhere)
2. **Rename**
3. — separator —
4. **Run as administrator** (`ProcessStartInfo { UseShellExecute = true, Verb = "runas" }`)
5. **Open file location** (`explorer.exe /select,"<path>"`; for packaged apps, open the install folder)

**On a pinned folder:**
1. **Rename folder**
2. **Unpin from Start** (removes the folder and everything in it)

- **Pin** adds the app to the **end** of the pinned grid.
- **Unpin** removes the app from wherever it is pinned, including inside pinned folders, and then cleans up folders (see the drag rules).
- Esc closes the menu, and so does clicking outside it.

### Rename popup (screenshot 05)
- Takes the place of the right-click menu at the same position, kept on screen the same way. Width 272, same surface style as the menu, inner padding 10, gap 10 between parts.
- Title: "Rename app" or "Rename folder", 13px SemiBold.
- `TextBox`: height 34, padding 10,0, radius 7, background `#0FFFFFFF`, 1px border in the **accent color**, 13.5px. It opens with focus and the current name selected.
- **Apps only:** a row underneath with "Original name: {name}" (11.5px `#99E9ECF2`, truncated) on the left. A **Reset** text button (12px, accent color) appears on the right **only if the app has been renamed**. Reset removes the custom name immediately and closes the popup.
- Buttons, right-aligned, 6px apart:
  - **Cancel**: height 30, padding 12,0, radius 7, 1px border `#24FFFFFF`, transparent, 12.5px.
  - **Save**: height 30, padding 14,0, radius 7, accent background, text `#0B0D12`, 12.5px SemiBold.
- **Enter saves; Esc cancels.**
- **Saving an app:** the text is trimmed first. If it is **empty or the same as the original name**, the custom name is removed (same as Reset). Otherwise it is saved as the new name.
- **Saving a folder:** the text is trimmed. If it is empty, the old name is kept.
- The new name is used everywhere the app appears: Pinned, folders, Newly installed, the All list (sorted by the new name) and search results.

### Power menu (screenshot 06)
- Uses the same surface as the right-click menu but is 180 wide. It opens **6px below the power button**, right-aligned with it. Clicking ⏻ again closes it.
- Items: **Sign out** (⇥), **Sleep** (☾), **Restart** (↻), **Shut down** (⏻).
- Commands to run:
  - Sign out: `ExitWindowsEx(EWX_LOGOFF)`
  - Sleep: `SetSuspendState(false, false, false)`
  - Restart: `shutdown /r /t 0`
  - Shut down: `shutdown /s /t 0`
  - Use `InitiateShutdown` instead of the `shutdown` commands if you prefer.

### Dragging in Pinned (screenshots 07, 08)
Use WPF `DragDrop.DoDragDrop`, starting after the mouse moves 4px with the button held (`SystemParameters.MinimumHorizontalDragDistance`). An adorner with a ghost tile is optional.

**What can be dragged:** any tile in the pinned grid (app or folder), and any app inside the **open-folder panel**.

**Drop targets:** the pinned grid tiles. Which action happens depends on where the cursor is horizontally on the target tile:
| Cursor position on target | Action | Visual |
|---|---|---|
| left 28% | insert **before** | 2px accent line in the 2px gap to the tile's left (from 10px below the tile top to 30px above its bottom), radius 2 |
| right 28% | insert **after** | the same line on the right |
| middle 44% | **merge** | tile background = accent at 20% opacity, plus a 1.5px accent outline inside the tile edge |

- A dragged **folder** can never merge; it only uses before/after (split at 50%).
- An app dragged out of a folder can't merge back into **its own** folder tile.
- The tile being dragged fades to 35% opacity. Hovering over the dragged tile itself shows nothing.

**What happens on drop:**
1. Take the dragged item out of where it was. If it came from a folder, remove it from that folder's list.
2. **Before/after:** insert it at that position in the grid.
3. **Merge onto an app:** replace the target with a **new folder named "Folder"** holding [target, dragged], in that order. **Open the new folder automatically** and show a toast: "Folder created — right-click it to rename".
4. **Merge onto a folder:** add the app to the end of that folder (unless it's already in it).
5. **Clean up (always):** a folder left with **1 app** turns back into that app, in the same spot. A folder left with **0** apps is removed. Folders can't contain folders.
6. Save the new state.

Dropping anywhere else cancels the drag and changes nothing. Dragging **out** of the grid (onto the desktop or taskbar) is out of scope.

### Launching
- Clicking any app launches it and closes the menu. The app is recorded as **launched**, which removes it from Newly installed.
- Packaged apps launch via `IApplicationActivationManager.ActivateApplication`, or `explorer.exe shell:AppsFolder\<AUMID>`. Desktop apps launch by shell-executing the shortcut.

### Toasts (prototype only)
In the prototype, the dark rounded message at the top of the screen stands in for the system actually doing something (launching, power actions). **Don't build it.** Keep only the "Folder created — right-click it to rename" hint, shown as a small message inside the panel or as a one-time tip.

---

## State and data
The full schema is in **`data-model.schema.json`**. Summary:

**Saved user state** — written to `%LOCALAPPDATA%\Otto\StartMenu\state.json` after every change, written to a temp file and then renamed so it can't be half-written:
- `pinned`: an ordered list where each entry is either an app (`appId`) or a folder (`name` + ordered `items`, which must have at least 2 apps).
- `renames`: custom names keyed by `appId`. Only stored when different from the original name.
- `launched`: the `appId`s launched from Otto.
- `allFoldersOpen` (optional): which category folders are open.

**Temporary state** (not saved): search text, whether "Show all" is on, which pinned folder is open, the open right-click/power/rename popup and the rename text, drag source and current drop target.

**App list (built at runtime, never saved):**
- Enumerate `shell:AppsFolder` (`FOLDERID_AppsFolder` via `IShellItem` / `SHGetKnownFolderItem`).
- Each app has: `appId` (AUMID, or the normalized target path), original name, icon, file location, install date.
- Install date: for packaged apps use `Package.InstalledDate`. For desktop apps use the creation time of the Start Menu shortcut in `%ProgramData%\Microsoft\Windows\Start Menu\Programs` or `%AppData%\…\Start Menu\Programs`.
- **All categories** (Utilities & Tools, Productivity, Creativity, Entertainment, Social): the prototype uses a fixed mapping. The production source is still an open product decision (Start Menu folder names, Store category, or a hand-made map); build it so the source can be swapped.

**Recommended defaults** (the designer didn't specify these; the developer can override):
- If an app is uninstalled, remove it from saved state on the next app scan and clean up folders.
- Rename length: 1–64 characters, after trimming spaces.
- Two apps with the same display name are allowed; search shows both, and the folder line under each result tells them apart.
- No hard limit on pinned items or folder size. The grids wrap.
- If nothing is pinned, show the Pinned header and the single line "Right-click an app and choose Pin to Start" (13px, `#99E9ECF2`, padding 2,8).

---

## Design tokens
**Colors.** WPF ARGB is `#AARRGGBB`. Text colors are `#E9ECF2` at different opacities.

| Token | Value | Use |
|---|---|---|
| Surface | `#151B26` | panel |
| SurfaceRaised | `#1C2330` | right-click, power and rename popups |
| Ink | `#E9ECF2` | main text, input text, header labels |
| Ink92 | `#EBE9ECF2` | list row names |
| Ink86 | `#DBE9ECF2` | tile labels |
| Ink82 | `#D1E9ECF2` | child rows |
| Ink78 | `#C7E9ECF2` | caret |
| Ink72 | `#B8E9ECF2` | Close ✕ |
| Ink68 | `#ADE9ECF2` | folder counts |
| Ink65 | `#A6E9ECF2` | header text buttons |
| Ink60 | `#99E9ECF2` | date text, "Original name" |
| Ink50 | `#80E9ECF2` | search icon, placeholder |
| Ink45 | `#73E9ECF2` | search results label |
| Ink42 | `#6BE9ECF2` | search result folder line |
| OnIcon | `#0B0D12` | text on accent buttons and icon placeholders |
| Hover | `#14FFFFFF` (8%) | rows, tiles, menu items |
| HoverInPanel | `#17FFFFFF` (9%) | tiles inside the open-folder panel |
| Fill5 | `#0DFFFFFF` | search field, power button, open-folder panel |
| Fill6 | `#0FFFFFFF` | rename text box |
| Fill10 | `#1AFFFFFF` | folder icons, power hover |
| BorderPanel | `#17FFFFFF` (9%) | panel edge |
| BorderPopup | `#1FFFFFFF` (12%) | popup edges |
| BorderStrong | `#24FFFFFF` (14%) | search field, power button, folder tile, Cancel |
| Rule | `#12FFFFFF` (7%) | section dividers |
| IndentRule | `#1AFFFFFF` | child-list line |
| Separator | `#14FFFFFF` | menu separators |
| **Accent** | `#8FB4FF` (default) | New dot/tag, drag line, merge outline, Save, Reset, rename border, drag hint |

The prototype also lets you try other accents: `#9FE0C2`, `#FFB38F`, `#C6A7FF`. Production could use the Windows accent color (`SystemParameters.WindowGlassColor` / UISettings).

**Type:** Segoe UI Variable, falling back to Segoe UI. Monospace: Cascadia Mono, falling back to Consolas. Only the folder counts and the search results label use monospace.

| Role | Size / weight |
|---|---|
| Section header | 14 / SemiBold |
| Search input | 14 / Regular |
| List row name | 13.5 |
| Text buttons, child rows, menu items, rename title (SemiBold), Newly installed name, Close | 13 |
| Drag hint, Cancel / Save | 12.5 |
| Tile label, "Original name" | 11.5 |
| Date line, counts, New tag (SemiBold), results label, search result folder | 11 |
| Caret | 9 |

**Corner radius:** panel 14 · open-folder panel 12 · popups 10 · 34 and 32px icons 9 · tiles and rows 8 · 28 and 24px icons 7 · text buttons and rename box 7 · menu items 6 · mini preview cells 3 · search field and power button fully round.

**Spacing:** grid gaps 2 · gap between rows 1 · standard row padding 10,8 · body padding 18 (0 top) · header row padding 16,14.

**Animation:** only the menu opening (200ms). Hover changes are instant; a fade of 100ms or less is fine.

**Scrollbar:** 8px wide. Thumb `#29FFFFFF`, radius 4. Transparent track, no arrow buttons. Re-template the `ScrollBar` to match.

## Accessibility
- **Contrast:** all text meets 4.5:1 against `#151B26`. The two dimmest lines (Ink45 for the results label, Ink42 for the search result folder line) are the minimum. Don't make text any dimmer. The accent `#8FB4FF` on `#151B26` is about 8:1.
- **UI Automation:**
  - Pinned grid and folder panel: `List` / `ListItem`.
  - Pinned folder tiles: `ExpandCollapsePattern`, with the name "{name}, folder, {n} apps".
  - All list: a `TreeView` with tree items, so expanded/collapsed state is announced. Each category folder announces "{name}, {n} apps".
  - Newly installed cells announce "{name}, new, installed {when}".
  - Search results: announce the count with a live region (`AutomationProperties.LiveSetting="Polite"`) on the results label.
- **Names:** the power button "Power". Icon-only glyphs get `AutomationProperties.Name`. Renamed apps expose the **display name** as their Name and the original name in `HelpText`.
- **Focus:** search gets focus when the menu opens. Popups trap focus and return it to the item that opened them when they close. Every clickable element shows a visible focus outline: 2px accent, 2px gap, using the element's own corner radius. Never remove the focus outline.
- **Not relying on drag only:** dragging must not be the only way to do things. At minimum, Pin, Unpin and Rename work from the right-click menu, which opens with the Menu key or Shift+F10. Keyboard reordering and foldering are left to the developer (see below).
- **High contrast:** when `SystemParameters.HighContrast` is on, use `SystemColors` instead of the custom brushes. The New dot, drag line and merge outline must use `SystemColors.HighlightBrush`.
- **Reduced motion:** if `SystemParameters.ClientAreaAnimation` is false, skip the opening animation.
- **Scaling:** use device-independent units throughout. Test at 100/150/200% DPI and at the largest Windows text size; labels must truncate with "…" and never clip.

## Keyboard
**Left to the developer**; nothing is prototyped. At minimum: Esc closes (popup first, then the menu); typing goes into search; arrow keys move through the grids and the list; Enter launches; Left/Right closes/opens a folder in the All tree; Menu key / Shift+F10 opens the right-click menu.

## Acceptance criteria
**Layout**
- [ ] Panel is centered, 8px above the taskbar, `min(680, 94%)` wide, and only the body scrolls.
- [ ] All colors, sizes and radii match the Tokens section.
- [ ] No account row, no recommended files.

**Search**
- [ ] Placeholder reads "Search apps"; search has focus when the menu opens.
- [ ] Matches display name OR original name, case-insensitive, each app once.
- [ ] Label reads "1 app" / "N apps" / "No apps found".
- [ ] Clearing the query brings back the browse view with folders and scroll position unchanged.

**Pinned**
- [ ] 6 columns; collapsed shows 12; Show all/Show less toggles.
- [ ] Folder tile shows a 2×2 preview of its first four apps.
- [ ] Clicking a folder opens its grid below; only one is open at a time; clicking it again or Close ✕ closes it.

**Dragging**
- [ ] Left/right 28% shows an insertion line; dropping reorders.
- [ ] Middle 44% on an app shows the merge highlight; dropping creates "Folder" with [target, dragged] and opens it.
- [ ] Middle 44% on a folder adds the app to it.
- [ ] Folders can't merge; an app can't merge back into its own folder.
- [ ] Dragging an app out of the open folder into the grid moves it; a folder left with 1 app turns back into that app; a folder left empty disappears.
- [ ] The header shows the drag hint while dragging.
- [ ] State is saved after every drop.

**Newly installed**
- [ ] Shows an app only if installed < 4 days ago, never launched and not pinned (including inside folders).
- [ ] 3 columns, newest first, the New dot on each icon, the correct date text.
- [ ] Launching or pinning an app removes it right away.
- [ ] The section, header and line disappear entirely when the list is empty.
- [ ] Matching apps in the All list show the "New" tag.

**All**
- [ ] Clicking a row toggles it; Productivity starts open.
- [ ] Expand all/Collapse all label and action are correct.
- [ ] Child rows are indented with the left line under the caret column.
- [ ] Apps without a folder are sorted A→Z by display name.

**Right-click menu**
- [ ] Works on every app surface; shows Pin or Unpin correctly; Rename; Run as administrator elevates; Open file location opens Explorer with the file selected.
- [ ] On a folder: Rename folder and Unpin (removes the folder and its contents).
- [ ] The menu stays on screen; Esc or clicking outside closes it.

**Rename**
- [ ] Opens with the name selected; Enter saves; Esc cancels.
- [ ] For apps: shows the original name; Reset appears only when renamed and restores the original name.
- [ ] Saving an empty name or the original name clears the rename; an empty folder name keeps the old one.
- [ ] The new name shows up everywhere and is kept after a restart.

**Power**
- [ ] Opens below the button, right-aligned; the button toggles it.
- [ ] Sign out, Sleep, Restart and Shut down each run the correct system call.

**Saving**
- [ ] Pinned order, folders, renames and launched apps survive a restart.
- [ ] Uninstalled apps are cleaned out of saved state.

**Accessibility**
- [ ] Everything in the Accessibility section, including high contrast, visible focus and the Narrator announcements.

## Assets
- **App icons:** load with `IShellItemImageFactory.GetImage`, then freeze the `BitmapSource`. Sizes: 34 (pinned), 32 (folder panel, Newly installed), 28 (rows), 24 (child rows), plus the mini preview cells. The prototype's colored letter squares are only stand-ins.
- **UI icons:** use **Segoe Fluent Icons** (or Segoe MDL2 Assets) instead of the prototype's text glyphs:
  - search ⌕ → E721
  - power ⏻ → E7E8
  - folder ▤ → E8B7
  - caret ▶/▼ → E76C/E70D
  - close ✕ → E711
  - pin ⊕ → E718
  - unpin ⊖ → E77A
  - rename ✎ → E8AC
  - run as admin → E7EF
  - file location → E838
  - sign out → F3B1
  - sleep → E708
  - restart → E777
  - shut down → E7E8
- No images, fonts or other files are needed beyond the Windows system fonts.

## Files
- `README.md`: this document.
- `data-model.schema.json`: JSON Schema for the saved user state, with an example.
- `screenshots/01–10`: one image per state listed above.
- `prototype/Start Menu v2.dc.html` + `prototype/support.js`: the interactive reference. Open the HTML in Chrome or Edge (keep the two files together). The `<script>` block contains the reference logic: `isNew`, `applyDrop`, `normalize`, `saveRename`, search filtering.
