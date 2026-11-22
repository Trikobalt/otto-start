# Handoff: Otto Start, round 3 — menu strip + settings (WPF)

_2026-11-21. For Claude Code. Builds on the existing Otto Start app and the round-2 handoff
(`handoff/2026-10-12-start-menu-round2/`)._

## How to use this package
1. **This README is the source of truth for everything it covers.** Where it conflicts with the
   round-2 README, this one wins (see "What changes from round 2").
2. For everything it doesn't cover (drag and drop in Pinned, pinned folders, right-click menu,
   rename popup, launching, saved state, icons), the round-2 README still applies unchanged.
3. `prototype/otto-start-round3.html` is a **design reference built in HTML, not code to port**.
   Open it in Chrome or Edge. The bar at the top is a prototype-only control (simulate 1440p vs
   1080p and the number of new apps). It covers only the round-3 changes.
4. `screenshots/` shows each state (list below). The striped background is just the desktop.
5. `settings.schema.json` is the new settings file. `state.json` from round 2 does not change.
6. `reference/brief-round3.md` is the brief these decisions came from, for context only.

Inspect the current code first and fit these changes into its existing structure (MVVM,
styles, resource dictionaries). Don't rewrite what already works.

---

## What changes from round 2

| Area | Round 2 | Round 3 |
|---|---|---|
| Position | Centered | **Left** by default (8 DIPs from the left of the work area); centered is a setting |
| Width | `min(680, 94%)` | **Pinned columns × 106 + 36** (8 columns = 884), capped to work area − 16 |
| Height | Grows with content | **Fixed: % of the work area** (default 75 %) |
| Pinned | 6 columns, 12 tiles before Show all | **Up to 8 columns × 5 rows** (default 8 × 4); rows reduced automatically on small screens |
| "Show all" | Always shown | **Shown only when some pins are hidden** |
| Newly installed | 3 columns | **1 row; each cell = 2 Pinned tiles wide** |
| Power button | In the header | **Moved to the new menu strip** |
| Search field | Shares header with Power | **Full header width** |
| All list | Categories, then loose apps | Already one A→Z list mixing folders and apps (current app) — no change |
| Ink45 / Ink42 tokens | Used for search label / folder line | **Removed; both become Ink50** |
| Settings | None | **New settings window** + tray menu item |

---

## 1. Panel geometry

All values are DIPs. "Work area" = the monitor's area minus the taskbar
(`SystemParameters.WorkArea` for the primary monitor; per-monitor work area via
`MonitorFromPoint` + `GetMonitorInfo` for others). Use the monitor the menu was invoked on (the
Start button's or taskbar's monitor; otherwise the one under the cursor).

- **Width** = `pinnedColumns × 106 + 36` (+ the 1px border on each side if your Border adds it
  outside), capped at `workArea.Width − 16`. Tiles never stretch: the Pinned grid uses fixed
  106-wide columns.
- **Height** = `round(workArea.Height × menuHeightPercent / 100)`, capped at
  `workArea.Height − 16`. Fixed: it does not grow or shrink with content.
- **Bottom** = `workArea.Bottom − 8`.
- **Left** = `workArea.Left + 8` when position is Left; centered in the work area when Centered.
- Everything else about the window (borderless, topmost, shadow, open animation, closing rules)
  is unchanged from round 2.

Examples at 100 % scaling, 8 columns, 75 %: 1440p (work area 1392 tall) → 884 × 1044;
1080p (work area 1032 tall) → 884 × 774.

## 2. Header
- The search field fills the whole header row (padding 16,14,16,14). The power button is gone
  from here. Field styling is unchanged from round 2.

## 3. Pinned
- `UniformGrid`/`WrapPanel` with **`pinnedColumns` fixed 106-wide columns**. Tile styling
  unchanged from round 2 (screenshot 01).
- **Rows shown before "Show all"** = `visibleRows`, computed by the rule in section 6 (at most
  `pinnedRowsMax`, at least 1).
- **"Show all" / "Show less"** appears only when `pinnedCount > visibleRows × pinnedColumns`
  (or while expanded). With everything visible there is no button.
- Expanded ("Show less" showing) lists every pin; that may push the All section and its buttons
  below the visible area. That's accepted: the user chose it, and collapsing brings them back.

## 4. Newly installed
- Visibility rule (installed < 4 days, never launched from Otto, not pinned) is unchanged.
  Hidden entirely (header, line and grid) when empty.
- **Exactly 1 row.** Column count `n = floor(pinnedColumns / 2)`. The cells share the row's full
  width evenly: `cellWidth = (pinnedColumns × 106) / n`. So a cell is exactly 2 Pinned tiles wide
  with an even column count (8 → 4 cells of 212), and grows to fill the row with an odd count
  (7 → 3 cells of ≈247; 5 → 2 cells of 265). A `UniformGrid Rows="1" Columns="{n}"` does this.
- **Overflow:** shows the `n` newest apps. Older new apps beyond that aren't shown here; they
  still carry the "New" tag in the All list.
- Cell styling (icon 32, New dot, name 13 / Ink92, date 11 / Ink60) unchanged (screenshot 01,
  09).

## 5. All section and the menu strip

```
─ rule (#12FFFFFF) ───────────────────────────────────────────
│strip│ All                                     Collapse all │
│ 48  │ 1Password                                            │
│     │ AAX Converter Pro                                     │
│     │ ▼ Accessibility                                    5 │
│ (⚙) │    Live captions …                                    │
│ (▤) │ …                                                    │
│ (⏻) │ Adobe Acrobat                                        │
└─────┴──────────────────────────────── (viewport bottom) ────┘
```

The All section is a two-column block **inside** the body's `ScrollViewer`, directly after the
rule line that ends Newly installed (or Pinned, if Newly installed is hidden):

- **Left column — the menu strip.** It has no title. Width **48** (40 button + 8 right padding),
  then a **1px vertical line** in Rule (`#12FFFFFF`) on its right edge, then **10** to the All
  column. It starts at the rule line and runs the **full height of the All section**: the "All"
  header sits to its right, not above it.
- **Right column — the All header and list**, exactly as today, just narrower.
- **Minimum height of the block: 154** (the button stack: 3 × 40 + 2 × 6 gaps + 8 top + 14
  bottom), so the strip can always hold its buttons even when the list is short.

**Buttons** (top to bottom: Settings, Windows Start menu, Power; Power is at the bottom):

| | Settings | Windows Start menu | Power |
|---|---|---|---|
| Glyph | Segoe Fluent Icons **E713** | Custom path (below) | Segoe Fluent Icons **E7E8** |
| Tooltip / `AutomationProperties.Name` | Settings | Windows Start menu | Power |
| Action | Close the menu, open the settings window | Close the menu, open the real Windows Start menu | Toggle the power menu |

- Each button: **40 × 40 circle**, 1px border BorderStrong `#24FFFFFF`, background Fill5
  `#0DFFFFFF`, glyph 16, `#CCE9ECF2`. Hover: background Fill10 `#1AFFFFFF`, glyph Ink
  `#E9ECF2`. Pressed: background `#24FFFFFF`. Power keeps the hover look while its menu is open.
  (This is round 2's power button style, reused.)
- Gap between buttons **6**. Stack padding: 8 top, 14 bottom, 8 right, 0 left.
- **Windows Start menu glyph** (no Windows logo; it's a trademark): a 16 × 16 `Path`, stroke 1.3,
  no fill, round caps:
  `M4.5,2.5 H11.5 A2,2 0 0 1 13.5,4.5 V11.5 A2,2 0 0 1 11.5,13.5 H4.5 A2,2 0 0 1 2.5,11.5 V4.5 A2,2 0 0 1 4.5,2.5 Z M5,6 H11 M5,8.5 H11 M5,11 H8.5`
- All three buttons are **always shown**, whether "Replace the Windows Start button" is on or off.

**Sticky buttons.** The strip scrolls with the All section, but the button stack **sticks to
the bottom of the visible area** while any of the All section is on screen (screenshot 03).
In WPF: keep the stack in the strip, give it a `TranslateTransform`, and on
`ScrollViewer.ScrollChanged`, `SizeChanged` and layout updates set:

```
sectionTop   = All section's Y in the ScrollViewer content
sectionH     = All section's ActualHeight
viewBottom   = VerticalOffset + ViewportHeight
stackTop     = clamp(viewBottom − sectionTop − stackH, 0, sectionH − stackH)
stack.Y      = stackTop            // position within the strip
```

`stackTop = sectionH − stackH` is the natural spot at the bottom of the strip; the clamp lets
it rise to the viewport bottom but never above the strip's top.

**Power menu** (screenshot 04): same surface, items and commands as round 2, 180 wide. It opens
**to the right of the Power button**: left edge 8 right of the button, **bottom edge aligned with
the button's bottom**. Clicking Power again, Esc, clicking outside, or scrolling closes it.
Opening it puts focus on "Sign out"; Up/Down move through items; closing returns focus to Power.

**Search view** (screenshot 05): while a query is shown, the body shows the same two-column
layout: the strip on the left (min height = the viewport, so the buttons sit at the bottom-left)
and the search results on the right (results label, then rows, as in round 2 but with Ink50 —
see section 9). Clearing the query restores the browse view with the same scroll position and
open folders (round-2 rule).

## 6. Automatic Pinned row reduction

**Rule:** when the menu opens (and whenever the inputs below change while it's open and
"Show all" is collapsed), `visibleRows` is the **largest `r` from `pinnedRowsMax` down to 1** such
that, at scroll offset 0, the whole button stack is visible:

```
allSectionTop(r) + 154 ≤ ViewportHeight
allSectionTop(r) = pinnedHeaderH + r × tileRowH + pinnedBottomPad
                   + (newlyInstalledVisible ? ruleH + newlyHeaderH + newlyRowH + newlyBottomPad : 0)
                   + ruleH
```

Measure the component heights from the real layout (they depend on font metrics and DPI), or
lay out at `pinnedRowsMax` and step down until it fits. **Never below 1 row.** Recompute on:
menu open, settings change, Newly installed appearing/disappearing (pinning or launching an
app), DPI or monitor change. Don't recompute while the user is dragging in Pinned.

Prototype results (approximate, browser fonts): 1080p / 75 % / 8 columns shows 4 rows with
Newly installed visible and max 5 → **reduced to 4** (screenshot 07); with no new apps, 5 fit
(screenshot 08).

## 7. Settings window (screenshot 06)

A normal, non-resizable top-level window, **one instance** (opening it again activates the
existing one). Opened from the strip's Settings button and from the tray menu.

- **Title bar:** the standard Windows caption ("Otto Start settings"), switched to dark with
  `DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE /*20*/, 1)`. No minimize/maximize
  (`ResizeMode=NoResize`, keep close). `ShowInTaskbar=True`. Centered on the menu's monitor.
- **Size:** width **520**, height sized to content (`SizeToContent=Height`). Background Surface
  `#151B26`.
- **Body padding** 8,24,20 (top, sides, bottom). Footer: 1px top line Rule, padding 14,24,18.
- **Section heading:** 14 SemiBold Ink, margin 18 above, 6 below. Sections: "Start button",
  "Startup", "Layout".
- **Setting row:** min height 56, padding 8 vertical, gap 16 between text and control,
  1px bottom line Rule except the last row in a section.
  - Label 13.5 Ink92; optional description 12 Ink60 (line height 1.4), 2 below the label.
- **Changes apply at once** and are saved immediately (debounce the slider 300 ms). No Save
  button. The menu reads settings each time it opens (the menu is already closed while this
  window is active).
- **Footer:** "Restore defaults" text button on the left (13, accent, no background; restores
  every setting to its default and applies at once), **Close** button on the right (height 32,
  padding 0,16, radius 7, 1px BorderStrong, transparent, 13; hover Hover). Esc also closes.

Rows and controls:

| Section | Label | Description | Control | Default | Range |
|---|---|---|---|---|---|
| Start button | Replace the Windows Start button | The Win key, Ctrl+Esc and a left-click on Start open Otto Start. Right-click on Start still shows the Windows menu. | Toggle | Off | — |
| Startup | Start Otto Start when I sign in | — | Toggle | Off | — |
| Layout | Pinned columns | The menu is as wide as these columns need. | Stepper | 8 | 4–8 |
| Layout | Pinned rows before "Show all" | On small screens Otto Start may show fewer so the menu buttons stay visible. | Stepper | 4 | 1–5 |
| Layout | Menu height | Share of the screen above the taskbar. | Slider + value | 75 % | 50–90 %, step 5 |
| Layout | Position | — | Dropdown: Left, Centered | Left | — |

**Controls:**
- **Toggle switch:** 40 × 20, radius 10. Off: 1px border Ink60, transparent track, 12 knob in
  Ink78 at 3 from the left. On: track and border Accent, 14 knob in OnIcon `#0B0D12` at the right.
  Knob slides in ≤ 100 ms (skip when animations are off). `AutomationProperties.Name` = the label;
  it's a `ToggleButton` (Toggle pattern).
- **Stepper:** [−] value [+]. Buttons 32 × 32, radius 7, 1px BorderStrong, Fill5, glyph 15 Ink
  (Segoe Fluent E738 minus / E710 plus); hover Fill10; disabled at the range ends (opacity 0.4).
  Value 13.5, 40 wide, centered, tabular figures. Up/Down arrow keys also change it. Expose as a
  RangeValue (e.g. a styled `Slider` or a custom control with `RangeValuePattern`).
- **Slider:** 220 wide total; track 4 high, radius 2, Fill10; filled part and thumb Accent;
  thumb 16 circle. Value text to its right ("75 %"), 13.5, 40 wide, right-aligned.
- **Dropdown:** `ComboBox` height 32, min width 140, radius 7, 1px BorderStrong, Fill5, 13; the
  drop-down list uses the popup surface (SurfaceRaised, BorderPopup, radius 10) with round-2
  menu-item styling.

**Tray icon:** keep it. Its right-click menu becomes **"Settings…"** then **"Exit"**. Standard
Windows tray menu look; no styling work.

## 8. System integration

**Replace the Windows Start button** (only while the setting is on; install/uninstall hooks
when it changes):
- `WH_KEYBOARD_LL` hook:
  - **Lone Win press:** on LWin/RWin down, remember it and inject a harmless dummy key
    (e.g. `VK 0xE8`, unassigned) so the shell treats the press as a combo and won't open Start.
    If any other key goes down before Win goes up, it was a shortcut (Win+E, Win+X…): do nothing
    more. If Win goes up with no other key, open Otto Start.
  - **Ctrl+Esc:** swallow Esc while Ctrl is down; open Otto Start.
- `WH_MOUSE_LL` hook: on left button down inside the Start button's screen rectangle, swallow
  the down and its matching up and open Otto Start. **Right-click passes through** (Win+X menu).
  Find the Start button with UI Automation (taskbar `Shell_TrayWnd`, and
  `Shell_SecondaryTrayWnd` for other monitors, child with AutomationId `StartButton`); refresh the
  rectangles when the taskbar moves/resizes, on DPI change, and on `TaskbarCreated`.
- Keep hook callbacks tiny (post work to the dispatcher); Windows unhooks slow LL hooks.
- Known limitation: LL hooks don't see input while an elevated window has focus unless Otto runs
  elevated or with `uiAccess`. Note it; don't solve it in this round.
- Tag every input Otto injects with a private `dwExtraInfo` value and let the hooks ignore
  injected input carrying it.

**Windows Start menu button:** close Otto Start, then inject **Ctrl+Esc** via `SendInput`
(tagged as above so Otto's own hook ignores it). Works with Replace on or off.

**Start when I sign in:** `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value
`OttoStart` = `"<exe path>" --background` (use `StartupTask` instead if the app is
MSIX-packaged). When the settings window opens, read the toggle's state from the registry, not
from settings.json, since the user can turn it off in Task Manager.

**Settings storage:** `%LOCALAPPDATA%\Otto\StartMenu\settings.json` (schema in
`settings.schema.json`), written with the same temp-file-then-rename pattern as state.json.
Missing or invalid values fall back to defaults; out-of-range numbers are clamped.

## 9. Tokens

All round-2 tokens stay, except:
- **Ink45 (`#73E9ECF2`) and Ink42 (`#6BE9ECF2`) are removed.** They failed 4.5:1 on Surface
  (3.96 and 3.61). The search results label and the folder line under each search result use
  **Ink50 `#80E9ECF2`** (4.59:1). **Ink50 is the dimmest text colour allowed anywhere.**
- New use: **Ink80 `#CCE9ECF2`** for strip glyphs (already used by round 2's power glyph).
- New sizes: strip 48 wide; strip button 40, glyph 16, gap 6; settings window 520 wide.

## 10. Accessibility and keyboard
- **Strip:** `ToolBar` semantics (or a `ItemsControl` with `AutomationProperties.Name="Menu"`,
  vertical). Button names as in the table. Power reports its expanded state
  (`ExpandCollapsePattern`) and has `aria-haspopup`-equivalent behaviour (opens a `Menu`).
- **Tab order** (panel uses `KeyboardNavigation.TabNavigation="Cycle"`): search → Pinned
  Show all → Pinned grid → open folder panel → Newly installed → All Expand/Collapse → All
  list → **strip: Settings → Windows Start menu → Power**. Because the order cycles,
  **Shift+Tab from the search field lands on Power.** Inside the strip, Up/Down arrows move
  between the three buttons.
- Focus outline on strip buttons: 2px Accent, 2px gap, fully round (round-2 rule).
- **High contrast:** strip buttons use `SystemColors.ButtonFaceBrush` background,
  `ButtonTextBrush` glyph and `WindowTextBrush` border; hover `HighlightBrush` /
  `HighlightTextBrush`. The strip's divider line uses `WindowTextBrush`. Settings window controls
  use the system brushes the same way (toggle "on" = `HighlightBrush`).
- **Narrator:** settings toggles announce label + on/off; steppers and slider announce label +
  value; the auto row reduction is silent.
- Everything from round 2's Accessibility and Keyboard sections still applies.

---

## Screenshots
| File | State |
|---|---|
| `01-default-1440p.png` | 1440p, 75 %, 8 columns, Left. 4 Pinned rows, Newly installed (4 cells), All with strip; buttons at the bottom-left |
| `02-no-newly-installed.png` | Same with no new apps: Newly installed hidden |
| `03-scrolled-to-all.png` | Scrolled into All: strip line runs up past the top; buttons stay at the bottom |
| `04-power-menu.png` | Power menu opened from the strip, to the right, bottom-aligned |
| `05-search.png` | Search for "ad": strip on the left, results on the right, Ink50 label and folder lines |
| `06-settings-window.png` | Settings window over the menu (prototype only; in the app the menu is closed by then) |
| `07-1080p-max5-reduced-to-4.png` | 1080p, rows max 5 → reduced to 4 so the buttons are visible |
| `08-1080p-max5-no-newly-installed.png` | 1080p, rows max 5, no new apps → all 5 rows fit |
| `09-7-columns.png` | 7 columns: panel 780 wide; Newly installed 3 wider cells |
| `10-6-columns-centered.png` | 6 columns, position Centered |

## Acceptance criteria

**Geometry**
- [ ] Width = columns × 106 + 36 (capped); height = % of the work area (capped); bottom 8 above
      the taskbar; Left = 8 from the work area's left, or centered.
- [ ] Search field spans the header; no power button in the header.

**Pinned / Newly installed**
- [ ] Pinned uses the configured column count with fixed 106 columns.
- [ ] "Show all" appears only when pins are hidden.
- [ ] Newly installed is one row of `floor(columns / 2)` equal cells filling the row; newest
      first; hidden when empty.

**Menu strip**
- [ ] Strip is 48 wide with a 1px line, starts at the rule above All, runs the full All height;
      the "All" header is to its right.
- [ ] Settings, Windows Start menu, Power from top to bottom; always all three.
- [ ] The buttons stay at the bottom of the visible area while scrolling through All and never
      rise above the strip's top.
- [ ] The All block is never shorter than 154.
- [ ] Power menu opens to the right, bottom-aligned; closes on Esc, outside click, scroll, or
      clicking Power.
- [ ] Search view keeps the strip with buttons at the bottom-left.

**Row reduction**
- [ ] On open, the full button stack is visible at scroll 0, using the most rows ≤ max that
      allow it (never below 1).
- [ ] On a 1080p monitor at 100 % and 75 %, the buttons are visible on open with and without
      Newly installed.
- [ ] Expanding "Show all" may push the buttons out of view; collapsing restores them.

**Settings**
- [ ] Opens from the strip and from the tray menu ("Settings…" above "Exit"); single instance.
- [ ] Every control applies and saves immediately; Restore defaults works; values survive a
      restart; ranges and defaults as in the table.
- [ ] Replace on: lone Win, Ctrl+Esc and left-click on Start open Otto Start; Win+shortcuts and
      right-click on Start behave normally. Replace off: no hooks installed.
- [ ] Windows Start menu button opens the real Start menu in both modes.
- [ ] Start-at-sign-in toggle writes/removes the Run value and reflects its real state.

**Tokens / accessibility**
- [ ] No text dimmer than Ink50; search label and folder line use Ink50.
- [ ] Tab order ends in the strip; Shift+Tab from search reaches Power; arrows move within the
      strip; focus outlines visible; high-contrast brushes applied; Narrator names correct.

## Files
- `README.md` — this document.
- `settings.schema.json` — JSON Schema for settings.json, with an example.
- `prototype/otto-start-round3.html` — interactive reference (single file, no dependencies).
- `screenshots/01–10` — one image per state above.
- `reference/brief-round3.md` — the brief these decisions came from.
