# References

## Open-Shell-Menu — https://github.com/Open-Shell/Open-Shell-Menu
_Noted 2026-09-20_

- Fork of Classic Shell. C++, MIT license — code may be borrowed with attribution.
- Supports Win 7–11 incl. ARM. Actively maintained through Windows 11.
- Mechanism: injects a DLL into `explorer.exe` (`Src/StartMenu/StartMenuDLL`) to take over
  the Start button and Win key. Robust, but tied to Explorer internals and broken by
  major Windows updates. Best available reference for Start-button interception on Win 11.
- Our plan (deferred, see DECISIONS 2026-10-12): low-level keyboard + mouse hooks (WH_KEYBOARD_LL) from our own process instead
  of injection. Known limitation: a non-elevated hook cannot see input while an elevated
  window has focus.
- Features Otto wants borrowed: <!-- FILL: pending Otto's answer -->
- Explicitly NOT wanted: it does not restrict search to the shortcut folders; no interest
  in the Explorer toolbar / IE / copy-UI parts.
