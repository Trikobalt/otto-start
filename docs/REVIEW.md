# Review — Layout round 3 (DECISIONS 2026-10-18), 2026-10-18

Scope: uncommitted working tree (19 files). `dotnet test`: all pass (Core 402, app 811). Build clean.

## Checked, no defect found
- **PanelPlacement:** `left = clear.Left + gap` for bottom/top/no taskbar, right taskbar unchanged; uses the clear area,
  so negative-coordinate monitors, a work area offset by an app bar, and auto-hide taskbars (thickness taken off the
  clear area) all hold. Width cap 94 % keeps the right edge inside the clear area (e.g. 1280 px @200 %: 16 + 1203 =
  1219 < 1280). Height `monitor.Height * 3 / 4` is integer, rounds down, then capped at clear − 2 × gap and ≥ 0. Shadow
  rect is intersected with the clear area, so the left-side shadow is cut at the screen edge.
- **Scrollbar overlay (`Theme/Controls.xaml`):** the 18 px right padding is a margin on the content (`BodyPadding`), not
  on the ScrollViewer, so the 8 px bar covers only panel x 796–804. Rightmost content edge is 786 (tiles 785 with the
  1 px margin); the largest outward overhang anywhere in the body is the focus ring (−4 → 790) and the drop line's −1
  (→ 786); nothing reaches the bar (≥ 6 px clear). No horizontal negative margins elsewhere in the body (FolderPanelMargin
  and RowListMargin are vertical; NewDot/MiniGrid stay within their tile). Hit-testing: the bar's page buttons cover
  only padding, same as before. Only two users of the style: BodyScroller (Pinned/Newly installed/All tree) and
  SearchScroller, both with `BodyPadding` content; popups do not use it. `InVisiblePart`'s ViewportWidth now includes
  the bar strip, which only contains padding — harmless.
- **Other 6/680 assumptions:** none left in src (grep for 680, Columns, 6-column comments). Drag drop math is
  per-tile relative X, column-count independent. NavLayout uses 8 for Pinned and Folder; navigator scaling is generic.
  Popups near the left edge are clamped by PopupPlacement (existing test). Animation origin is the centre, unaffected.
- **Show all threshold 16:** `CollapsedCount` only; tests shifted to the new boundary.
- **Tests:** meaningful — placement covers every edge, rounding, cap-where-half-fit, left-to-clear-area; the scroller
  test measures the real style and fails without the overlay (95 pitch); navigator has real 8↔3 cases.

## Findings (all low, none blocking)
1. **Theme/Controls.xaml:144** — the overlay is only safe because `BodyPadding` right (18) ≥ bar (8) + focus-ring
   overhang (4); nothing enforces that coupling — if BodyPadding is ever reduced below ~13, focus rings/last-column
   tiles slide under the bar. Suggest one assertion in `BodyScroller_EightColumnGrid_96DipPitch_*`: the grid's right
   edge + 4 ≤ the bar's left edge.
2. **Folder panel labels (informational, for Otto's live look):** the open folder's grid is 768 − 32 padding = 736 /
   8 = 92 pitch, label width 92 − 2 − 8 = 82 DIPs (main grid 86); not covered by `ScalingTests` lines. More names will
   end in "…" in folders than in the main grid. Matches the decision (both grids 8 columns), so no change required.

## Verdict
**approve** (ship). Finding 1 is an optional hardening test.
