# Handoff: Otto Start Menu

## Overview
A replacement Windows-style Start menu ("Otto menu"). A single floating panel anchored above the
taskbar containing three things and nothing else:

1. An app-only search field.
2. A **Pinned** grid of app tiles, which may contain **folders** that expand into an inline grid.
3. An **All** section rendered as a vertical list of collapsible folders, with each folder's apps
   indented beneath it, followed by uncategorized apps.

There is deliberately **no** account row, no power button, and no "recommended files" section.

## About the Design Files
The file in this bundle (`Start Menu.dc.html`) is a **design reference created in HTML** — a working
prototype that demonstrates the intended look and behavior. It is **not production code to copy**.
The task is to recreate this design in the target codebase's existing environment (WinUI/XAML, React,
Electron, etc.) using that codebase's established patterns, component library, and icon set. If no
environment exists yet, choose the framework appropriate for the platform and implement there.

Open the HTML file in a browser to interact with it: type in search, click folder rows in **All**,
click the **Office** folder tile in **Pinned**.

## Fidelity
**High fidelity.** Colors, type sizes, spacing, radii, and interaction behavior are final and are
specified exactly below. Recreate pixel-accurately, substituting the host platform's real app icons
for the prototype's colored letter/glyph placeholders (see Assets).

## Screens / Views

### 1. Desktop shell (context only — not part of the deliverable)
A striped placeholder wallpaper and a 48px taskbar exist in the prototype purely to frame the menu.
Do not implement them; the real OS shell provides them. Taskbar in the prototype: height 48px,
`rgba(13,17,25,0.94)`, 1px top border `rgba(255,255,255,0.07)`, centered row of a start button, a
"Search apps" pill, and five app icons; clock block right-aligned at 18px inset.

### 2. Start panel (the deliverable)
**Purpose:** launch an app — either from pinned tiles or by browsing/searching the full app list.

**Layout**
- Positioned absolute, horizontally centered (`left:50%; transform:translateX(-50%)`), `bottom: 56px`
  (i.e. 8px above the 48px taskbar).
- Width `min(680px, 94%)`. Max height `calc(100% - 72px)`.
- Background `#151b26`, 1px border `rgba(255,255,255,0.09)`, radius **14px**,
  shadow `0 30px 90px rgba(0,0,0,0.6)`.
- Flex column, `overflow: hidden`. Two regions:
  - **Search row** — `flex: none`, padding `14px 16px`.
  - **Body** — `flex: 1 1 auto; min-height: 0; overflow-y: auto`, padding `0 18px 18px`.
    This is the only scrolling region; the search row stays pinned.
- Entrance animation: `riseIn`, 200ms `cubic-bezier(0.2,0.7,0.3,1)`, from
  `opacity 0 / translateY(16px) scale(0.99)` to rest. **Note:** because centering uses a transform,
  the keyframes must carry `translateX(-50%)` in both frames.

**Components**

*Search field*
- Height 40px, full width of the row, padding `0 14px`, radius `999px`.
- Background `rgba(255,255,255,0.05)`, 1px border `rgba(255,255,255,0.14)`.
- Leading glyph `⌕`, 14px, `rgba(233,236,242,0.5)` — replace with the platform search icon.
- Input: transparent, no border/outline, 14px, color `#e9ecf2`.
- Placeholder: **"Search apps"** (search covers apps only — do not promise settings or documents).
- Gap between glyph and input: 10px.

*Section header (used by both "Pinned" and "All")*
- Row: `display:flex; align-items:center; justify-content:space-between`.
- Label: 14px, weight 600, letter-spacing `-0.01em`, color `#e9ecf2`.
- Trailing text button: 13px, `rgba(233,236,242,0.65)`, padding `5px 9px`, radius 7px;
  hover `background: rgba(255,255,255,0.08); color:#e9ecf2`.
- "Pinned" header padding `6px 2px 12px`. "All" header sits above a 1px top rule
  `rgba(255,255,255,0.07)` with `padding-top:16px`, `padding-bottom:10px`.

*Pinned grid*
- `grid-template-columns: repeat(6, minmax(0,1fr))`, `gap: 2px`, `padding-bottom: 20px`.
- **App tile:** flex column, centered, `gap: 8px`, padding `12px 4px 14px`, radius 8px, pointer
  cursor; hover `background: rgba(255,255,255,0.08)`.
  - Icon: 34×34, radius 9px, tile color as background, centered 14px/600 glyph in `#0b0d12`.
  - Label: 11.5px, line-height 1.3, centered, `rgba(233,236,242,0.86)`, single line with ellipsis.
- **Folder tile:** identical box, but the icon is a 2×2 mini-grid preview — 34×34,
  radius 9px, background `rgba(255,255,255,0.1)`, 1px border `rgba(255,255,255,0.14)`,
  `padding:4px`, `gap:2px`, each cell a 3px-radius swatch of the first four child app colors.
- Trailing button toggles **"Show all" / "Show less"** (12 tiles collapsed → all 19 expanded).

*Expanded pinned folder panel*
- Rendered directly below the pinned grid when a folder tile is active.
- `margin: -12px 0 20px` (pulls up into the grid's bottom padding), padding `14px 16px 16px`.
- Background `rgba(255,255,255,0.05)`, 1px border `rgba(255,255,255,0.1)`, radius 12px.
- Header row: folder name 13px/600 `#e9ecf2`; right-side **"Close ✕"** button 13px
  `rgba(233,236,242,0.72)`, hover `background: rgba(255,255,255,0.1); color:#e9ecf2`.
  Bottom margin 10px.
- Contents: same 6-column grid, `gap: 2px`; tiles 32×32 icons, padding `10px 4px 12px`,
  hover `rgba(255,255,255,0.09)`.

*All — folder row*
- Rows stack in a flex column with `gap: 1px`.
- Row: `display:flex; align-items:center; gap:10px`, padding `8px 10px`, radius 8px, pointer cursor;
  hover `background: rgba(255,255,255,0.08)`. **The entire row is the toggle target**, not just the caret.
- Caret: fixed 12px-wide slot, 9px, centered, `rgba(233,236,242,0.78)`; `▶` collapsed, `▼` expanded.
- Folder icon: 28×28, radius 7px, `rgba(255,255,255,0.1)` with 1px border `rgba(255,255,255,0.1)`,
  centered glyph `▤` at 12px `rgba(233,236,242,0.75)`.
- Name: 13.5px `rgba(233,236,242,0.92)`, `flex:1; min-width:0`.
- Item count: monospace 11px, `rgba(233,236,242,0.68)`, right-aligned.

*All — folder children (indented)*
- Container: `margin: 2px 0 6px 21px`, `padding-left: 16px`, `border-left: 1px solid rgba(255,255,255,0.1)`,
  flex column `gap: 1px`. The 21px left margin aligns the rule under the caret column.
- Child row: padding `7px 10px`, radius 8px, gap 10px, hover `rgba(255,255,255,0.08)`.
  Icon 24×24 radius 7px (11px/600 glyph, `#0b0d12`); label 13px `rgba(233,236,242,0.82)`.

*All — uncategorized apps*
- Rendered after the folders, same row metrics as a folder row, but with an empty 12px spacer where
  the caret would be so icons align. Icon 28×28 radius 7px; label 13.5px `rgba(233,236,242,0.92)`.

*Search results view*
- Replaces the entire Pinned + All body while the query is non-empty.
- Label: monospace 11px, uppercase, letter-spacing `0.14em`, `rgba(233,236,242,0.45)`, padding
  `6px 2px 12px`. Text: `"{n} app"` / `"{n} apps"`, or `"No apps found"`.
- Result row: padding `8px 10px`, gap 10px, radius 8px, hover `rgba(255,255,255,0.08)`.
  Icon 28×28 radius 7px. Two-line stack: name 13.5px `rgba(233,236,242,0.92)`;
  below it the source folder name at 11px `rgba(233,236,242,0.42)`.

## Interactions & Behavior
- **Typing in search** — case-insensitive substring match on app name across all folder contents and
  uncategorized apps; duplicates de-duplicated by name (first match wins, carrying its folder name).
  Non-empty query swaps the body to results; clearing it restores the browse view with prior
  expand/collapse state intact.
- **Pinned "Show all" / "Show less"** — toggles between the first 12 tiles and all pinned entries.
- **Pinned folder tile click** — toggles that folder's inline grid panel. Clicking an already-open
  folder closes it. Only one pinned folder is open at a time. "Close ✕" also closes it.
- **All folder row click** — toggles that folder independently. Default state: "Productivity" open,
  all others collapsed.
- **"Expand all" / "Collapse all"** — the All header button. Label reads "Collapse all" whenever any
  folder is open, otherwise "Expand all"; clicking applies that action to every folder.
- **Hover** — every clickable row/tile gets `rgba(255,255,255,0.08)` (0.09 inside the expanded pinned
  panel). No transition is specified; a 100–120ms ease is acceptable.
- **Keyboard (not prototyped — implement for production):** Esc closes the menu; Up/Down moves
  through list rows; Left/Right collapses/expands a focused folder; Enter launches. Every folder row
  needs `role="treeitem"` + `aria-expanded`, or an equivalent platform accessibility affordance.
- **Responsive** — panel width is `min(680px, 94%)`; the body scrolls rather than the page. Grids are
  fixed at 6 columns in this design.

## State Management
| State | Type | Purpose |
|---|---|---|
| `query` | string | Search text; non-empty switches to the results view |
| `open` | map of folder name → bool | Expand/collapse state of each **All** folder. Initial: `{ "Productivity": true }` |
| `pinnedExpanded` | bool | Pinned grid showing all tiles vs. the first 12. Initial `false` |
| `pinFolder` | string \| null | Name of the currently open **pinned** folder. Initial `null` |

Derived (no stored state): filtered results, result count label, "Expand all"/"Collapse all" label,
"Show all"/"Show less" label, per-folder caret glyph.

Data requirements: an app inventory with `name` + icon, a pinned-order list whose entries may be
either an app or a folder of apps, and a category grouping for the All list. In production these come
from the shell's installed-apps provider and the user's pin/folder configuration; both must persist.

## Design Tokens

**Colors**
| Token | Value | Use |
|---|---|---|
| Panel surface | `#151b26` | Start panel background |
| Desktop backdrop | `#0f1520` | Prototype frame only |
| Taskbar | `rgba(13,17,25,0.94)` | Prototype only |
| Ink | `#e9ecf2` | Primary text, input text |
| Ink 92% | `rgba(233,236,242,0.92)` | List row names |
| Ink 86% | `rgba(233,236,242,0.86)` | Tile labels |
| Ink 82% | `rgba(233,236,242,0.82)` | Indented child names |
| Ink 78% | `rgba(233,236,242,0.78)` | Caret |
| Ink 68% | `rgba(233,236,242,0.68)` | Folder item count |
| Ink 65% | `rgba(233,236,242,0.65)` | Header text buttons |
| Ink 45% | `rgba(233,236,242,0.45)` | Search-results label |
| Ink on icon | `#0b0d12` | Glyph inside colored app icons |
| Hover fill | `rgba(255,255,255,0.08)` | Rows and tiles |
| Hover fill (panel) | `rgba(255,255,255,0.09)` | Expanded-folder tiles |
| Field fill | `rgba(255,255,255,0.05)` | Search input, folder panel |
| Subtle fill | `rgba(255,255,255,0.1)` | Folder icon backgrounds |
| Border | `rgba(255,255,255,0.09)` | Panel edge |
| Border strong | `rgba(255,255,255,0.14)` | Search field, folder tile |
| Rule | `rgba(255,255,255,0.07)` | Section divider |
| Indent rule | `rgba(255,255,255,0.1)` | Child-list left border |
| Accent | `#8fb4ff` | Start button; tweakable |

Contrast note: all live text meets 4.5:1 against `#151b26`. Do not lower the caret (0.78) or item
count (0.68) alphas — they were raised specifically to clear that bar at 11px.

**Icon placeholder palette** (prototype only — replace with real icons):
`#8fb4ff #a7c9ff #ffb38f #b8b0ff #ff9fb0 #cbd1dc #9fe0c2 #a8e09f #ffc78f #9fd8ff #c6a7ff #9fe0d8 #c8cdd8 #d0d6e2 #b6e09f #e0d08f #cfd4de #d9cfae #9fd0b8 #c2c7d2`

**Spacing** — 1, 2, 4, 6, 7, 8, 10, 12, 14, 16, 18, 20, 21px. Grid gap 2px; row gap 1px;
row padding `8px 10px`; body padding `0 18px 18px`; search row padding `14px 16px`.

**Typography** — single family: `'Helvetica Neue', Helvetica, 'Segoe UI', sans-serif`
(substitute the platform UI font, e.g. Segoe UI Variable). Monospace
`ui-monospace, SFMono-Regular, Menlo, monospace` for counts and the results label only.

| Role | Size / weight |
|---|---|
| Section header | 14px / 600, `-0.01em` |
| Search input | 14px / 400 |
| List row name | 13.5px / 400 |
| Text button, child row, folder panel title | 13px (panel title 600) |
| Tile label | 11.5px / 400, line-height 1.3 |
| Count, results label | 11px monospace |
| Caret | 9px |

**Radii** — panel 14px; folder panel 12px; icons (34/32/28) 9px, small icons (28/24) 7px;
rows and tiles 8px; text buttons 7px; mini preview swatches 3px; search field 999px.

**Shadow** — panel only: `0 30px 90px rgba(0,0,0,0.6)`.

**Motion** — `riseIn` 200ms `cubic-bezier(0.2,0.7,0.3,1)` on panel open.

**Scrollbar** — 8px wide; thumb `rgba(255,255,255,0.16)` radius 8px; transparent track.

## Assets
None. Every app icon in the prototype is a **colored rounded square with a text glyph**
(`B`, `M`, `C`, `♪`, `◆`, …) standing in for a real icon. In production, pull icons from the
platform's installed-app metadata at the 34px (pinned), 32px (expanded folder), 28px (list row), and
24px (indented child) sizes. The wallpaper is a CSS stripe placeholder — discard it.

The prototype also uses three text glyphs as UI icons that should become real icons:
`⌕` search, `▤` folder, `▶`/`▼` caret, `✕` close.

## Content
Pinned order: Browser, **Office** (folder: Sheets, Editor, Notes, Slides, Reader), Mail, Calendar,
Store, Photos, Settings, Assistant, Games, Messages, Music, Video, Files, Console, Editor, Sheets,
Notes, Camera, Maps.

All folders: Utilities & Tools (5), Productivity (5), Creativity (4), Entertainment (3), Social (3).
Uncategorized: Browser, Mail, Calendar, Maps, Store, Weather.

All of this is sample data — the real menu is driven by the user's installed apps and pin configuration.

## Files
- `Start Menu.dc.html` — the complete interactive design reference. Self-contained apart from a
  runtime script; markup and inline styles hold all the visual detail documented above, and the
  script block at the bottom holds the state logic and sample data.
- Tweakable props exposed on the prototype (not required in production): `accentColor`,
  `pinnedCount` (6/12/18), `showLooseApps`.
