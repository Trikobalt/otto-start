# Review — Step 8: Panel shell + theme (app)

_2026-10-13, reviewer. Scope: the uncommitted working tree (`src/OttoStart/{Panel,Theme,ViewModels}/`,
`app.manifest`, `App.xaml(.cs)`, `Program.cs`, `Host/SingleInstance.cs`, `Host/ResidentHost.cs`,
`Interop/NativeMethods.cs`, `OttoStart.csproj`, tests, CLAUDE.md, STATUS.md), checked against PLAN step 8,
the round-2 handoff README ("Shell and window", "Panel layout", "Header row", "Design tokens",
"Accessibility") and `design/notes/2026-10-12-round2-overrides.md`._

## Verification done
- `dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326/326, app 283/283 pass.
- **Tokens:** I checked every entry in `Colors.xaml`, `Typography.xaml`, `Metrics.xaml` and `Glyphs.xaml` against
  the handoff tables and component specs. All the colour ARGB values match: Ink ramp #EB/#DB/#D1/#C7/#B8/#AD/#A6/#99/#80/#73/#6B,
  fills, borders, rule, separator, accent `#8FB4FF`, merge 20 % = `#33`, thumb `#29`. The extras that are not in the
  token table (Ink80 `#CC` power glyph, Ink75 `#BF` folder glyph, Ink70 `#B3` menu icons, `#FFFFFF` menu hover) match
  their component specs. Type sizes, radii (14/12/10/9/8/7/7/6/3, round 20, thumb 4), the spacing (header 16,14, gap 8,
  body 18,0,18,18, row 10,8, grid gap 2) and the 15 glyph code points all match too. Both shadows match as well
  (90/30/270/0.6 and 40/16/0.5). WPF
  resolves "Segoe UI Variable Text", "Cascadia Mono" and "Segoe Fluent Icons" on this machine.
- **Header row / panel chrome:** the search field is 40 high, radius 20, with Fill5 + BorderStrong, padding 14,0,
  gap 10, a 14 px Ink50 glyph, 14 px Ink text with an Ink caret, and the placeholder "Search apps" in Ink50. The power
  button is 40×40 with Fill5/BorderStrong, turns Fill10 on hover, and has a 15 px Ink80 glyph that turns Ink on hover;
  its Name and tooltip are "Power". The panel is Surface with a 1 px BorderPanel edge and radius 14. These all match
  the spec.
- **Placement math** (`PanelPlacement`, `PanelGeometry`, `ScreenQuery`): every size is computed in the target
  monitor's physical pixels from `GetDpiForMonitor`. The DIP sizes are derived from those pixels, so the content
  fills the window exactly. min(680 DIP, 94 %), max height clear − 2×8, bottom 8 above the taskbar, the centring,
  and the secondary and negative-coordinate monitors are correct and tested. Auto-hide works because the
  taskbar's thickness is taken off the clear area. `app.manifest` declares `true/pm` +
  `PerMonitorV2, PerMonitor`, which is correct for WPF on .NET 10.
- **Window behaviour:** the toggle state changes before the hide, so the Deactivated event that WPF raises while
  hiding is ignored. `NoteDeactivateHide` is called only from `OnDeactivated`; Esc, Alt+F4 (Closing cancelled →
  hide) and launch don't arm the guard. Show and hide always handle the shadow and the panel together. The
  shadow is the owner of the panel, so it sits below the panel. It is WS_EX_TRANSPARENT|NOACTIVATE|TOOLWINDOW.
  Animations start before `Show` at opacity 0, so there is no flash. Reduced motion
  (`ClientAreaAnimation` off) skips the animation and the slide strip, as the spec says. `ShutdownMode` is
  explicit, and Dispose is idempotent.
- **PID hand-off:** the name is `Local\OttoStart.<SID>.Pid`, which is per session and per user. The block is created
  with the creator token's default DACL, so other users can't open it, and processes in other sessions can't see
  it. It lives as long as the owner's `SingleInstance` (the whole process). A same-user process could spoof it,
  but a same-user process can already do anything ASFW would allow, so that is not a boundary.
- **Real app run** (both monitors at 100 %): I started the owner, and a second launch opened the panel:
  `activated True, foreground True, search focused True`, first frame 72 ms after the signal (the first open
  after start). A third launch closed it: "Panel closed (toggle)". The screenshot matches the header and chrome of
  `screenshots/01-default.png`: 680 wide, bottom 8 px above the taskbar, soft shadow. I also sampled
  `WindowFromPoint` 4 px inside the taskbar under the panel, every ~15 ms through the opening animation. The
  point never hit the panel window, so the temporary 16 px slide strip (which reaches 8 px over the taskbar) does
  not steal taskbar clicks.
- I killed the processes afterwards. No OttoStart process is left, no Run entry was touched, and no system
  setting was changed. The only side effect was that the cursor was moved to the primary taskbar. Scratch
  screenshots and scripts were deleted. (Short-lived zero-thread `OttoStart` entries seen right after a kill were
  handles held by the test shell, and they went away; see PLAN Risks "Stray second OttoStart.exe".)

## Findings

1. **Low (security hygiene / simplification)** — `src/OttoStart/Host/SingleInstance.cs:159-165` — when the owner's
   PID can't be read, the second instance calls `AllowSetForegroundWindow(ASFW_ANY)`. The documented reason
   ("the owner is still starting") almost never applies: the owner publishes the PID in `TryAcquire` right after it
   takes the mutex, before WPF even starts. So in practice the fallback runs only when `PublishProcessId` failed
   (for example, the name is held with a DACL we can't open, or the mapping can't be created).
   - **What goes wrong:** once publishing has failed, it fails for the whole session. From then on, every click
   on the pin gives a one-shot foreground pass to *any* process, so a background updater that calls
   SetForegroundWindow at that moment can steal focus from the user.
   - **Why it buys little:** the owner can't show a panel while it is starting anyway. The queued signal is handled
   only after `OnStartup`, hundreds of milliseconds later.
   - **Suggestion:** when the PID is unknown, skip the call; the panel then opens without focus, which the code
   already logs. Or keep ASFW_ANY but fix the comment and log it. Acceptable as is, so this is optional.

No correctness, data-loss or other security defects found.

**Test coverage:** the pure parts are well covered:
- placement at 100/125/150/200 %, the narrow 94 % case, auto-hide shown and slid away, top/left/right taskbars,
  clamping, the slide strip, and the shadow cut;
- `PanelToggle` with the real `ToggleGuard` and a manual clock, including the race and "Esc/launch don't arm";
- `CubicBezierEase` against an independent bisection;
- every colour token with its exact ARGB, frozen;
- the PID hand-off and the signal timestamp.

`PanelController` and `ScreenQuery` (Win32/UI) are verified by hand only, which fits their nature.

## Notes for QA (not defects; I could not show a failure here)
- **Toggle-race margin with a real pin click.** The panel deactivates on *mouse-down* on the taskbar, but
  Explorer launches the pinned exe on *mouse-up*. The second process then needs 61–167 ms to signal (STATUS),
  and 82–89 ms in my runs. So hold time + Explorer's process creation + .NET start-up can come close to the 300 ms
  `ToggleGuard` window. Past it, a click on the pin to close the panel reopens it instead. Measure this with real
  pin clicks. The step-14 AOT launcher should widen the margin.
- **Mixed DPI** (not testable here; both monitors are 100 %): only the panel's DPI is re-checked after `Show`. The
  shadow window is fixed up only as a side effect of the panel's re-place. Check that the shadow is the right
  size after moving between monitors at, say, 100 % and 150 %.
- **Height changes while open** (steps 9–10, e.g. Expand all): growing upwards moves the layered window's top
  edge with `SetWindowPos` before WPF re-renders. Watch for a one-frame jump of the panel content.
- **Known issue (STATUS):** if activation is refused, the panel is visible but inactive. Esc and click-away don't
  close it then; only another pin click does.

## Verdict
**approve** (finding 1 is optional)

---
_2026-10-13, orchestrator: finding 1 fixed (no ASFW_ANY fallback; constant removed); QA notes copied to PLAN Risks; 609/609 tests pass._
