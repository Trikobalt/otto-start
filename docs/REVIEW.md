# Review — Step 11: Popups (app), re-review after fixes

_2026-10-13, reviewer. Scope: the uncommitted working tree on top of `a1de07b`, re-checked after the implementer's fixes
for the five findings of the first step 11 review. New since then: `Panel/MenuInput`, `Panel/PopupActivation`,
`Panel/RightReleaseSwallow` and their tests, `PopupContentMargin`, the PopupWindow/PopupController/PanelWindow/
PanelController wiring, DECISIONS "Power menu activation rules (safety)" and "Rename length cap", and STATUS. The rest of
step 11 was reviewed in the first pass, and the "checked and found sound" notes there still hold. Review by code
reading and the test suites only. The real UI was not driven, and no power item was invoked._

`dotnet build`: 0 warnings, 0 errors. `dotnet test`: Core 326 passed, app 493 passed. `state.json` SHA-256 was unchanged
across the run (`325531BF…`). No OttoStart process was left running.

## Status of the earlier findings

1. **Power item ran from hover-focus + Enter/Space: fixed.**
   - **Hover:** `OnPreviewMouseMove` focusing is gone, so hovering no longer moves keyboard focus.
   - **Enter:** `MenuInput.KeyDown` activates only the item recorded by `FocusedByKeyboard`, compared by reference, and
     only if it is enabled.
   - **Space:** swallowed on key-down for menu items and for the popup itself, and its key-up is swallowed too, so
     ButtonBase never clicks.
   - **Typed text:** printable text in the power menu closes the menu and goes to the search field.
   - **Adversarial check.** Every path that could run a power item without a click on it or arrow+Enter on it is
     closed:
     - *"First item of a keyboard-opened menu" cannot apply to the power menu.* `FocusInitial(firstItem)` gets
       `_focusFirstItem && !replaced`. The power menu opens only through `PanelController.PowerClicked`, which calls
       `PopupController.TogglePower`, which sets `_focusFirstItem = false` before `ViewModel.TogglePower()`. A grep finds
       no other caller of `PopupViewModel.TogglePower` in `src/`. ⏻ is not focusable, and a mouse press on it while
       another popup is open is consumed by `DismissPopup`, so a keyboard-opened app menu can never turn into a power
       menu with `_focusFirstItem` still true.
     - *No stale keyboard item.* `Input.Opened()` clears `_keyboardItem` in every `FocusInitial`, which runs
       synchronously in every Opened/Replaced. Power items are new instances on every open, so even a stale reference
       could not match.
     - *Focus reached other ways does not arm Enter.* Tab, with `TabNavigation=Cycle`, moves focus without
       `FocusedByKeyboard`. So does a mouse press on an item released elsewhere (ButtonBase focuses on press). Enter then
       finds `focused != _keyboardItem` and swallows the key.
     - *The arrow-reached case.* Arrow to "Shut down", press the mouse on "Sign out" and drag off, then press on
       "Shut down" and drag off, then Enter: this runs Shut down. That is arrow+Enter on the same item, which the decision
       allows.
     - *The NotHandled-Enter branch.* It executes the focused Button only when `MenuInput` saw no menu item. A focused
       power Button always resolves through `FindMenuButton`, so this branch cannot reach one.
     - *Other activation routes.* Access keys are off (`RecognizesAccessKey=False`), right-clicks do not click Buttons,
       and a double-click on ⏻ opens and then dismisses.
     - *Covered by unit tests.* The `MenuInputTests` reviewer scenario, Hover_NeverArmsEnter, Enter only after arrows,
       Space never, disabled items, reopen clears.

2. **Deferred-Deactivated logic untested: fixed.** `PopupActivation` (Classify, Decide, ShouldDefer) is pure and
   unit-tested, including:
   - the popup taking activation,
   - a click in the panel,
   - a pin click followed by the signal (stays closed),
   - no foreground window counting as elsewhere,
   - a deliberate close followed by the check,
   - a close when the panel was already closed (the guard is not marked).

   `PanelController` and `PopupController` call it, and the behaviour is unchanged from what I traced in the first
   pass.
3. **`_swallowRightUp` stuck: fixed.** `RightReleaseSwallow` re-arms or clears on every press in the panel
   (`OnPress(closedPopup, isRight)`) and is reset on panel hide (`PanelController.Hide` → `ResetPointerState`). Tests
   cover the release that happens off the panel.
4. **Popup content inset: fixed.** `Body` margin is now `PopupContentMargin` = 5, so items are 214 wide in 224, and the
   app menu is 147 tall, which matches the prototype's border-box.
5. **MaxLength in UTF-16 units vs Core code points: resolved by decision.** DECISIONS 2026-10-13 "Rename length cap"
   records it, and the STATUS wording is corrected.

## Remaining findings (none blocking)

1. **src/OttoStart/Panel/MenuInput.cs:75-77 / PopupWindow.xaml.cs:111-113**: nit, safe direction. Space's key-down is
   marked handled. In WPF that stops the key's translation to a character, so no TextInput follows. As a result, a space
   typed while the power menu is still open is *not* routed to the search field, and the menu stays open. This
   contradicts the code comment ("the space then arrives as text") and DECISIONS ("any text input … goes to the search
   box"). Example: open ⏻ and press Space. Nothing happens, and the menu stays open. Typing "visual studio" still works,
   because the "v" already closed the menu. Fix if wanted: for Space in the power menu, return RouteToSearch (route " ")
   instead of Swallow.
2. **src/OttoStart/Panel/PopupController.cs:119/226**: hardening, optional. The guarantee that a power menu never opens
   with its first item keyboard-armed currently rests on one assignment (`_focusFirstItem = false` in `TogglePower`). A
   later step could add a keyboard route to the power menu (step 13 makes ⏻ focusable) and set the flag differently. To
   make the rule local, have `FocusInitial` never call `FocusedByKeyboard` when `IsPowerOpen`, or require arrow
   navigation in the power menu even after a keyboard open.

## Verdict
**Approve.** All five earlier findings are fixed or resolved by decision. I found no key, mouse or focus sequence that runs
a power command without a click on its item or arrow+Enter on it. The two remaining items are optional.

---
_2026-10-13, orchestrator: remaining items 1 (Space routes to search) and 2 (power menu never arms an item on open, by popup kind) done and verified; 825/825 tests pass._
