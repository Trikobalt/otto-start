# Review: round 3 (R1 e8bdcc2, R2 06f0164, R3 b4342df), 2026-11-21

Build clean (0 warnings). `dotnet test --filter "Category!=Integration"`: 430 Core + 931 App tests pass. Not run live (hooks are
system-wide on Otto's desktop; nothing synthesized).

**Verdict: approve with fixes.** No blocker in the filters, the swallow logic or hook lifetime. One major risk (dummy-key
ordering) and one major robustness gap (activation fallback). Both are unverified live per STATUS, so fix then hand-test.

## Findings

1. **major** Takeover/StartKeyFilter.cs:313 (`OnWinDown` returns `InjectDummy`), StartButtonHooks.cs:169. The dummy key is
   injected from inside the hook while the Win *down* is still being processed. A SendInput made inside an LL hook is
   handled before the event being hooked finishes (the order AutoHotkey relies on for its mask key). The shell then sees
   dummy down, dummy up, Win down, Win up: the dummy is not between Win down and Win up, so Windows' Start menu can still
   open at the Win up, on top of Otto Start. Fix: inject at the lone Win *up* instead. In `OnWinUp`, when `lone`, return
   `new HookDecision(false, InjectDummy: true, Toggle: LoneWin)`; remove `InjectDummy` from `OnWinDown`. The hook already
   injects before returning `CallNextHookEx`, so the shell sees Win down, dummy, Win up. Update `StartKeyFilterTests`
   (the dummy moves from the down to the lone up; none on a shortcut up). Hand-test: tap Win, confirm the real Start never
   flashes; Win+E, Win+X, Win+D still work.
2. **major** PanelController.cs:~350 `ForceForeground`. On the question you asked: the tagged dummy at Win down would not
   help. SendInput goes to the foreground app's queue, and the foreground rule asks whether *this* process got the last
   input, so it grants Otto Start nothing. `AttachThreadInput` to the foreground thread is a legitimate, widely used
   route and should stay first. Gap: it fails when the foreground window is elevated (UIPI; `attached` false) and
   occasionally on 11. Then the panel shows without focus; Esc and deactivation can't close it (the log line says so).
   Fix: if still not foreground, send a tagged Alt tap with a tagged VK 0xE8 between (down Alt, down 0xE8, up 0xE8,
   up Alt; use `InjectedInput`, extend it with `SendAltTap`), then call `SetForegroundWindow` again. Alt alone would
   open the foreground app's menu bar, hence the key between. Only when no Win key is held. Log which step worked.
   Do not use SPI_SETFOREGROUNDLOCKTIMEOUT (global side effect).
3. **minor** StartButtonHooks.cs:81. If `_ready.Wait(5 s)` times out, `TryInstall` returns null but the thread may later
   install both hooks and run forever with no owner. Fix: on timeout set a `_cancelled` flag the thread checks after
   `SetWindowsHookEx` (unhook and return), and post WM_QUIT once `_threadId` is known.
4. **minor** StartKeyFilter.cs:361. A mouse press (or wheel) while Win is held does not mark a combination, so Win+click
   then release toggles Otto Start; Windows does not open Start there. Fix: in the mouse hook, call a new
   `StartKeyFilter.OnMouseDown()` that sets `_combination` when `IsWinHeld` (hook thread, same as the key filter), plus a test.
5. **minor** StartButtonHooks.cs:167,194. `Marshal.PtrToStructure` boxes on every key and every mouse move (up to 1 kHz) in
   a system-wide callback; GC pauses on a Highest-priority thread add input latency. Fix: read through an `unsafe` pointer
   (`*(MsLlHookStruct*)lParam`), or `Marshal.PtrToStructure(lParam, ref existing)`.
6. **minor** Theme/Controls.xaml:660-710. The toggle knob slides in 90 ms regardless of
   `SystemParameters.ClientAreaAnimation`. Fix: bind the duration (or skip the storyboard) when animations are off.
   Check high contrast on the knob and track in the same pass.
7. **minor** SettingsWindowController / StartupRegistration.cs:36. `IsEnabled` reads the Run value only. Task Manager's
   Startup "Disable" writes `StartupApproved\Run` and leaves the Run value, so the toggle shows On while Windows will not
   start the app (the doc comment claims otherwise). Fix: also read `HKCU\...\Explorer\StartupApproved\Run`
   (`OttoStart` binary, first byte odd = disabled) and show Off; writing On removes that value (or sets it to 0x02).
8. **minor** Takeover/StartKeyFilter.cs:337. After a missed Esc up (elevated window), a new Ctrl+Esc is read as a repeat
   of the swallowed Esc and swallowed without toggling once. Self-heals on the next press. Accept and document, or
   clear `_escSwallowed` when Ctrl was released since (track Ctrl up).

## Checked, no defect found
- Swallow pairing: Win and modifier events are never swallowed; Esc down/up and click down/up are paired by flags
  (`_escSwallowed`, `_swallowUp`) that outlive map changes and hook removal. Tagged input passes untouched. Ctrl+Shift+Esc,
  Win+Esc, Alt+Esc and right-click pass. Only left-down inside the cached Start rect is taken.
- Hook thread: callbacks do no UIA, locking or file I/O; logging goes to the thread pool; the toggle only
  `Dispatcher.BeginInvoke`s. The locator publishes an immutable map through `Volatile` (safe). Hooks are unhooked on the
  owning thread; `Dispose` is idempotent; the OS removes hooks if the process dies.
- Coordinates: the manifest is PerMonitorV2, so LL mouse points and UIA rects are both physical pixels.
- Toggle guard: Win up and Start click go through `RequestToggle`, so a deactivation-then-toggle race is ignored as designed.
- Settings store: tolerant parse, clamp, atomic temp-and-move, corrupt file gives defaults. `AppSettings` raises the
  takeover event only on change. Restore defaults keeps the sign-in toggle. One settings window (activate or restore).
- Row reduction and `StickyStack` are pure, correct at the edges (rows floor at 1, offset clamped). Tab order ends at the
  strip, so Shift+Tab from Search lands on Power.

## Tests
Pure helpers cover the key filter (repeat, missed up, shortcuts, Ctrl+Esc variants), the click filter, the map, the settings
store (corrupt, clamp) and row reduction. Missing: Win+mouse (finding 4), the dummy at the up (finding 1), hook lifecycle
(timeout, double Dispose); the last needs the `IStartButtonHooks` seam, which exists.
