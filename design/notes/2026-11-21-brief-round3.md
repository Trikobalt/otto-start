# Brief for Claude Design — Otto Start, round 3 (side strip + settings)

_Written 2026-11-21. Paste everything below the line into Claude Design, along with the round-2
handoff (`handoff/2026-10-12-start-menu-round2/`) and a screenshot of the current menu._

---

Please extend the **Otto Start** start-menu design (round-2 handoff of 2026-10-12). Keep every
existing token, radius, colour and behaviour unless this brief changes it. Same visual language,
same fidelity: exact specs plus an updated interactive prototype. Target: Windows 11, WPF (C#), so
no web-only effects.

## What the menu looks like today (differs from the round-2 handoff)
- Panel max width **884 DIPs**, height **75 % of the monitor**, fixed (it does not change with content).
- Opens at the **left** of the screen, 8 DIPs from the edge, above the taskbar.
- **Pinned: 8 columns** at a 106 DIP pitch (36 DIPs body padding). "Show all" after 32 pins.
- Order in the one scrolling body: Pinned → Newly installed (3 columns, only when there are new
  apps) → All (folder rows with indented children, folders and apps in one A→Z list).
- Header row: search field + round power button (40×40) on the right.

## 1. Left side strip beside the All section
- A narrow vertical strip of **icon buttons** on the left of the **All** section only. The All
  list gets narrower by the strip's width. **Pinned and Newly installed keep their current
  width and position.** The panel width does not change.
- Buttons, bottom to top:
  1. **Power** (bottom). It moves here from the header. It opens the existing power menu (Sign
     out, Sleep, Restart, Shut down). The menu opens next to the button.
  2. **Windows Start menu**: opens the real Windows Start menu. Needed because Otto Start will
     replace the Start button.
  3. **Settings** (gear): opens the new settings window.
- Power sits at the bottom because the mouse is already near the bottom-left corner (the Start
  button) when the menu opens.
- **Open question for you:** All lives in the same scrolling body as Pinned. Should the strip
  stay fixed at the bottom-left of the panel while the body scrolls, scroll with All, or should
  the layout change so the All area has its own scroll region? Pick what reads best. The power
  button must always be reachable without scrolling.
- With power gone, the **search field takes the full header width**.
- What does the strip look like while a search query is shown (results replace the body)?
- Specify: strip width, button size, icon glyphs (Segoe Fluent Icons), hover/pressed, tooltips,
  separator (if any) between strip and All list, keyboard focus order (how Tab / arrow keys
  reach the strip), focus outline, high-contrast look, UI Automation names.

## 2. Settings window
- A small, normal window (not the borderless menu), opened from the strip's gear and from the
  tray icon menu ("Settings…", above "Exit"). Same dark look as the menu.
- Contents:
  - **Replace the Windows Start button** — on/off. When on, a lone Win key press, a left-click on
    the Start button, and Ctrl+Esc open Otto Start. Right-click on Start still shows the Windows
    power-user menu. Off by default.
  - **Start Otto Start when I sign in** — on/off.
  - **Layout:** number of Pinned columns (today 8), menu height as % of the screen (today 75 %),
    position (left or centred), pinned rows shown before "Show all" (today 4).
- Specify: window size, toggle switch, number/slider control, dropdown, section headings, whether
  changes apply at once (preferred) or need Save, and a "Restore defaults" link if it fits.

## Please deliver
- Screens: menu with the strip (with and without Newly installed), scrolled to All, search view,
  power menu opened from the strip, settings window.
- Exact specs and an updated prototype, as in round 2.
