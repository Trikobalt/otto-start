# Brief for Claude Design — Otto Start, round 2

_Written 2026-10-12. Paste everything below the line into Claude Design, along with the original
handoff (`handoff/2026-09-20-start-menu-redesign/`)._

---

Please extend the existing **Otto Start** start-menu design (the "Otto menu" handoff of 2026-09-20).
Keep every existing token, size, radius, color and behavior unchanged. Add the four pieces below in
the same visual language, at the same fidelity, with exact specs and an updated interactive
prototype. Target platform: Windows 11, built in WPF (C#), so no web-only effects.

## 1. "Newly installed" section
- Shows apps installed recently. **Hidden completely when there are none.** No empty state.
- An app leaves the section when the first of these happens: 4 days pass, it is launched, or it is
  pinned.
- Usually 0–3 apps; must still look right with ~8.
- Placement is your call. Suggestion: between Pinned and All, compact (single row or short list).
- Please show both states: menu with the section, and the same menu without it.

## 2. Power button
- Currently the design has no power button. Add one.
- Proposed actions: Sign out, Sleep, Restart, Shut down (one control that opens a small menu).
- Placement is your call (e.g. a footer row or the search row). It should not compete with search.

## 3. Right-click (context) menu on apps
- Applies to app tiles in Pinned, rows in All, rows in Newly installed, and search results.
- Items, in this order:
  - **Pin to Start** / **Unpin from Start** (whichever applies)
  - **Rename**
  - **Run as administrator**
  - **Open file location**
- Folder tiles in Pinned also need a context menu: at least **Rename folder** and **Unpin**.
- Specify the menu surface, item height, hover, separators, keyboard focus, and position relative to
  the cursor and panel edges.

## 4. Rename
- Changes only the name shown in Otto Start. The real shortcut is untouched.
- Need: how renaming looks (inline edit on the tile/row vs. a small dialog), plus a way to
  **reset to the original name**.
- Show long names and how they truncate in tiles vs. rows.

## 5. Pinned area interactions (works like the Windows 11 Start pinned area)
- Drag to reorder pinned tiles.
- Drag a tile onto another tile to create a pinned folder; drag onto a folder to add to it.
- Specify drag feedback: lifted tile, insertion indicator, "drop into folder" highlight.

## Not wanted
No account row, no recommended/recent files, no web results, no run line. Search stays apps-only.

## Deliverables
Updated README spec (same format as the first handoff, with a changelog of what was added) and the
updated interactive HTML prototype.
