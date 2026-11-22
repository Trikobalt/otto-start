# Brief for Claude Design — Otto Start, round 3 (side strip + settings)

_Written 2026-11-21. Paste everything below the line into Claude Design, along with the round-2
handoff (`handoff/2026-10-12-start-menu-round2/`) and a screenshot of the current menu._

---

Please extend the **Otto Start** start-menu design (round-2 handoff of 2026-10-12). Keep every
existing token, radius, colour and behaviour unless this brief changes it. Same visual language,
same fidelity: exact specs plus an updated interactive prototype. Target: Windows 11, WPF (C#), so
no web-only effects.

## What the menu looks like today (differs from the round-2 handoff)
- Panel max width **884 DIPs**, height **75 % of the work area** (the screen minus the taskbar),
  fixed (it does not change with content). Every height percentage in this brief, including the
  setting, means a percentage of the work area.
- Opens at the **left** of the screen, 8 DIPs from the edge, above the taskbar.
- **Pinned: 8 columns** at a 106 DIP pitch (36 DIPs body padding). "Show all" after 32 pins.
- Order in the one scrolling body: Pinned → Newly installed (only when there are new apps) → All
  (folder rows with indented children, folders and apps in one A→Z list).
- Header row: search field + round power button (40×40) on the right.
- **Tray icon:** Otto Start has a notification-area (tray) icon. Its right-click menu today has
  only **"Exit"**. Round 3 adds **"Settings…"** above it. Keep the standard Windows tray menu
  look; it needs no design work.

## Token fix (changes round 2)
- Round 2's two dimmest text colours fail 4.5:1 against the panel (`#151B26`): **Ink45**
  (`#73E9ECF2`, search results label) is 3.96:1 and **Ink42** (`#6BE9ECF2`, folder line under
  each search result) is 3.61:1. **Raise both to Ink50** (`#80E9ECF2`, 4.59:1) and remove Ink45
  and Ink42 from the tokens. Ink50 is the dimmest text colour allowed anywhere, including the new
  strip and settings window.

## Size limits for Pinned and Newly installed (new)
- **Pinned:** at most **8 columns × 5 rows** before "Show all".
- **Newly installed:** **1 row**. Each cell is exactly **two Pinned tiles wide** (2 × 106 = 212
  DIPs), so its column count is half the Pinned column count, rounded down (8 Pinned columns =
  4 cells). With an odd Pinned column count the cells grow evenly to fill the row: 7 Pinned
  columns = 3 cells of about 247 DIPs, 5 = 2 cells of about 265. So a cell is never narrower
  than two Pinned tiles. It stays hidden when there are no new apps.

## 1. Menu strip inside the All section
The All section is split into two columns:

- **Left: the menu strip.** A narrow vertical column with no title, just wide enough for its
  buttons. It holds three icon buttons, stacked vertically, bottom to top:
  1. **Power** (bottom). It moves here from the header. It opens the existing power menu (Sign
     out, Sleep, Restart, Shut down). The menu opens next to the button.
  2. **Windows Start menu**: opens the real Windows Start menu. Needed because Otto Start will
     replace the Start button. **Always shown**, whether "Replace the Windows Start button" is
     on or off, so the strip always has the same three buttons.
  3. **Settings** (gear): opens the new settings window.
- **Right: the All header ("All" + Expand/Collapse all) and the All list**, as today, narrower by
  the strip's width.
- The strip runs the **full height of the All section**, starting at the divider line above it.
  The "All" header sits to the right of the strip, not above it.

Rules:
- **Pinned and Newly installed keep their current width and position.** The strip exists only
  beside All. The panel width does not change.
- **Scrolling:** the strip and the All list are one block that scrolls with the body, exactly like
  All does today. There is no separate scroll region.
- **The buttons are sticky:** they stay at the **bottom of the visible area** while any part of the
  All section is on screen, so they don't move while you scroll through All. Power sits at the
  bottom because the mouse is already near the bottom-left corner (the Start button) when the
  menu opens.
- **Minimum height:** the strip + All block is never shorter than the button stack (plus its
  padding), even when every folder is collapsed and the All list is short.
- **The buttons must be visible when the menu opens.** If Pinned + Newly installed would push the
  All section so far down that the buttons are not fully visible, **show fewer Pinned rows before
  "Show all"** (down to a minimum of 1) until they are. This matters on small screens: on a 1080p
  monitor at 100 % scaling (panel ≈ 775 DIPs tall) a mockup fit 4 Pinned rows with one row of
  Newly installed showing, but not 5. Expanding "Show all" may push the buttons out of view;
  that's acceptable because the user chose it, and collapsing brings them back.
- With power gone, the **search field takes the full header width**.
- What does the strip look like while a search query is shown (results replace the body)?
- Specify: strip width, button size, icon glyphs (Segoe Fluent Icons), hover/pressed, tooltips,
  separator (if any) between strip and All list, keyboard focus order (how Tab / arrow keys
  reach the strip), focus outline, high-contrast look, UI Automation names.

## 2. Settings window
- A small, normal window (not the borderless menu). It opens from **two places**: the Settings
  (gear) button in the menu strip, and "Settings…" in the tray icon menu. Same dark look as the
  menu.
- Contents:
  - **Replace the Windows Start button** — on/off. When on, a lone Win key press, a left-click on
    the Start button, and Ctrl+Esc open Otto Start. Right-click on Start still shows the Windows
    power-user menu. Off by default.
  - **Start Otto Start when I sign in** — on/off.
  - **Layout:** number of Pinned columns (today 8, max 8). **The panel width follows this
    setting:** it is the narrowest width that shows the chosen number of columns at the
    standard tile pitch (106 DIPs) plus the body padding (8 columns = 884 DIPs). Tiles never
    stretch to fill extra width. menu height as % of the screen (today
    75 %), position (left or centred), Pinned rows shown before "Show all" (today 4, max 5). The
    rows setting is a maximum: the automatic reduction in section 1 can show fewer.
- Specify: window size, toggle switch, number/slider control, dropdown, section headings, whether
  changes apply at once (preferred) or need Save, and a "Restore defaults" link if it fits.

## Please deliver
- Screens: menu with the strip (with and without Newly installed), scrolled to All, search view,
  power menu opened from the strip, settings window, and the menu on a 1080p screen showing the
  reduced Pinned rows.
- Exact specs and an updated prototype, as in round 2.
