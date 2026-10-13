# Decisions

Append-only. Newest last. Do not edit past entries; supersede them with a new one.

## YYYY-MM-DD — <decision title>
**Decision:**
**Why:**
**Alternatives rejected:**

## 2026-10-12 — Stack: C# / .NET 10 / WPF, resident process
**Decision:** Build in C# on .NET 10 (LTS) with WPF. The app runs as a resident background
process started at login; the menu window is created once and shown/hidden, never recreated.
App inventory and icons are cached in memory and kept current with a FileSystemWatcher.
**Why:** Otto prefers C# and wants the menu to open instantly on every Start press. Perceived
speed comes from the resident/pre-built architecture, not the language. WPF handles the
high-fidelity custom design (solid dark panel, 14px radius, large shadow, entrance animation)
well and is mature. Win32 interop (keyboard hook, shortcut icons) via P/Invoke is familiar to
Otto from C.
**Alternatives rejected:** C++ (Otto doesn't know it; no speed benefit given the resident
design). WinUI 3 (main advantage is Mica/Acrylic, which the design doesn't use; slower cold
start, more packaging friction, harder custom borderless windows). WinForms (precise custom
styling is painful).

## 2026-10-12 — Name: "Otto Start"
**Decision:** Product name "Otto Start"; code identifier `OttoStart` (namespace, exe, startup entry).
Project folder stays `projects/startmenu`.
**Why:** Otto's choice; matches the design's "Otto menu". Explicitly provisional — can be renamed later.
**Alternatives rejected:** Plainstart, QuietStart, StartLite, OttoMenu.

## 2026-10-12 — Launch method: taskbar-pinned app now; Start-button takeover deferred
**Decision:** v1 is a normal app Otto pins to the taskbar next to the Windows Start button; no
keyboard/mouse hooks. Start-button takeover is deferred until after testing and most features are
in. When it is done, use Option A: low-level keyboard + mouse hooks from our own process
(lone Win press, Start-button click, Ctrl+Esc), non-elevated, accepting that an elevated focused
window falls back to the real Start menu.
**Why:** Get the menu itself right first; takeover is a separable, later concern.
**Alternatives rejected:** Option B, DLL injection into explorer.exe à la Open-Shell (requires C++,
breaks on Windows updates, can crash the taskbar). Running elevated (apps launched from the
menu would inherit admin rights).
**Implication for v1:** still keep the resident/pre-built design so the pinned icon opens the
menu instantly (single instance; a second launch just signals the running one).

## 2026-10-12 — v1 feature scope (Open-Shell feature review)
**Decision:** Keep it basic. In scope:
- **Pinned** works like the Windows 11 Start menu pinned area (pin/unpin, reorder, pinned folders
  per the design).
- **Newly installed** section, shown only when there are new apps; hidden otherwise.
- **Rename** apps in the menu without touching the underlying .lnk shortcut.
- **Empty folders are hidden** in the All list.
- **Run line** (run a typed command, like Win+R).
- **Search** matches only shortcut names and user-given names. Nothing else.
- **Keyboard navigation** as specified in the design (Esc, Up/Down, Left/Right, Enter).
Out of scope: recent files / jump lists ("this isn't for files").
**Why:** Otto's answers to the Open-Shell feature list.
**Alternatives rejected:** Recent files per app.

## 2026-10-12 — Power button: in scope
**Decision:** Add a power button (exact actions and placement TBD; the design omits it, so it
needs a design addition).
**Why:** Otto confirmed it is needed.

## 2026-10-12 — Newly installed rule, run line dropped, right-click menu
**Decision:**
- An app stays in **Newly installed** until the first of: 4 days pass, it is launched, or it is
  pinned. The section is hidden when empty.
- **No run line.** Supersedes the "Run line" item in "v1 feature scope" above.
- **Right-click menu on apps:** Pin / Unpin (whichever applies), Run as administrator, Open file
  location. Rename also lives here, since renaming needs an entry point (confirm with Otto).
**Why:** Otto's answers.
**Alternatives rejected:** 7-day window; run line (prefix, separate field, or button); Uninstall
and Hide-from-menu right-click items.

## 2026-10-12 — App inventory: sources, folder flattening, merge
**Decision:**
- **Sources:** both Start Menu Programs folders (all users + current user), plus installed Store /
  packaged apps from the shell's app list (shell:AppsFolder) so Settings, Calculator, Terminal etc.
  appear. Search still matches only app names (or custom names).
- **One folder level** in the All list. Shortcuts nested deeper are shown in their top-level folder.
  Display only: shortcut files on disk are never moved or modified.
- **Merge** same-named top-level folders from the two locations into one.
- Defaults (not separately asked): the same target appearing twice (both locations, or both a .lnk and
  a Store entry) is shown once; different apps that share a name after flattening are both shown.
**Why:** Otto's answers to question 5.
**Alternatives rejected:** Showing nested folders; shortcut folders only (would miss Store/built-in apps).

## 2026-10-12 — Inventory edge cases confirmed; design additions go back to Claude Design
**Decision:** Otto confirmed the duplicate/same-name defaults above. The new UI (Newly installed
section, power button, right-click menu, rename, pinned drag interactions) goes back to Claude
Design for a round-2 handoff; brief at `design/notes/2026-10-12-brief-for-claude-design.md`.
Non-UI work (inventory, search, pin storage, resident process, base panel) can proceed meanwhile.
No settings window in v1.
**Why:** Keep one source of truth for the high-fidelity design.
**Alternatives rejected:** Orchestrator designing the additions in the existing style.

## 2026-10-12 — Quit via system tray icon
**Decision:** Otto Start shows a system tray icon with an "Exit" item. (WPF has no built-in tray
icon; use WinForms NotifyIcon via `<UseWindowsForms>` or a small library — implementer's choice,
recorded here when made.)
**Why:** Standard for resident apps; available in phase 1, before the round-2 power menu exists.
**Alternatives rejected:** "Exit Otto Start" in the round-2 power menu only.

## 2026-10-12 — Multi-monitor: open on the clicked taskbar's monitor
**Decision:** The panel opens on the monitor whose taskbar was clicked (in practice: the monitor
containing the cursor at signal time), matching Windows' own Start menu.
**Why:** Otto's choice.
**Alternatives rejected:** Always the primary monitor.

## 2026-10-12 — Core and tests target net10.0-windows
**Decision:** `OttoStart.Core` and `OttoStart.Core.Tests` target `net10.0-windows` (not `net10.0`).
Core still must not reference WPF or WinForms (CLAUDE.md conventions).
**Why:** Steps 2–3 put .lnk resolution (IShellLink) and packaged-app enumeration in Core, and the
tests exercise them against real .lnk files in temp dirs. The app is Windows-only anyway.
**Alternatives rejected:** `net10.0` Core with all shell interop in the WPF project (Core logic
would be untestable against real shortcuts).

## 2026-10-12 — Round-2 design adopted, with overrides
**Decision:** `design/handoff/2026-10-12-start-menu-round2/` is the UI spec for v1 and supersedes the
2026-09-20 handoff. Where it conflicts with earlier decisions, the overrides are listed in
`design/notes/2026-10-12-round2-overrides.md`. Main ones: All-list folders are the real Start Menu
folders, not the designer's fixed 5 categories (all start collapsed); .NET 10; multi-monitor
positioning; state at `%LOCALAPPDATA%\OttoStart\state.json` using the designer's schema; fixed
accent `#8FB4FF`.
**Why:** Otto's earlier answers take precedence; the rest of the design is followed as written.

## 2026-10-12 — Newly installed uses install date (supersedes first-seen baseline)
**Decision:** Follow the handoff rule: new = installed less than 4 local calendar days ago, never
launched from Otto Start, not pinned anywhere. Install date = `Package.InstalledDate` for packaged
apps, the shortcut's creation time for desktop apps. Drop the first-seen baseline from the plan.
**Why:** Simpler, needs no stored timestamps, and correct on the very first run. Same outcome Otto
asked for (4 days, or until launched or pinned).
**Risk accepted:** an installer that re-creates its shortcut on update can make an app show as new
again (unless it was already launched from Otto Start).
**Alternatives rejected:** first-seen timestamps stored in state (extra state, wrong on first run).

## 2026-10-12 — Orchestrator runs the full dev cycle
**Decision:** The orchestrator runs implement → review → fix → commit for every plan step without
checking in, and stops to ask Otto only when the design is unclear or a decision lacks information.
**Why:** Otto's instruction; Otto will check the work much later.

## 2026-10-12 — Which Start Menu files count as apps
**Decision:** `.lnk` files are apps. `.url` files are apps only when their URL scheme is an
app protocol (e.g. `steam://`, `com.epicgames.launcher://`, `ms-settings:`); web and document
schemes are excluded: `http`, `https`, `file`, `ftp`, `mailto`, `news`. All other files (desktop.ini,
.txt, .chm, .pdf, .exe, .appref-ms) are ignored.
**Why:** Steam and other launchers install games as protocol `.url` files; web/document links are
the "Website"/"Manual" clutter, not apps.
**Alternatives rejected:** .lnk only (drops Steam games); all .url files (web links appear as apps).
**Open for Otto:** whether to also hide "Uninstall X" shortcuts the way Windows does (batched
question, not blocking).
