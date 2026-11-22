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

## 2026-10-12 — All projects target net10.0-windows10.0.19041.0 (WinRT projection)
**Decision:** `OttoStart`, `OttoStart.Core`, and `OttoStart.Core.Tests` target
`net10.0-windows10.0.19041.0` (supersedes the `net10.0-windows` TFM in "Core and tests target
net10.0-windows"; Core still has no WPF/WinForms). The Windows TFM brings in the built-in C#/WinRT
projection, which Core uses for `Windows.Management.Deployment.PackageManager` (packaged apps:
`Package.InstalledDate`, `InstalledPath`). shell:AppsFolder itself is still read with plain COM
(`SHGetKnownFolderItem` + `IEnumShellItems`).
**Why:** The plan's install date for packaged apps is `Package.InstalledDate`, which has no Win32
equivalent; the supported way to call it from .NET 5+ is the Windows TFM. Referencing projects must
target at least the same platform version, so the app and tests move too. 19041 (Windows 10 2004)
covers every API used and is below any Windows 11 build.
**Cost accepted:** `Microsoft.Windows.SDK.NET.dll` + `WinRT.Runtime.dll` ship with the app (build
output grows from ~0.25 MB to ~25 MB); loaded once by the resident process.
**Alternatives rejected:** hand-written COM vtables for the WinRT `IPackageManager`/`IPackage`
interfaces via `RoActivateInstance` (fragile, a lot of interop for one date); install folder
timestamps as the install date (not what the plan and DECISIONS specify).

## 2026-10-12 — Newly installed: first-seen date (supersedes "uses install date")
**Decision:** Otto Start stores a `firstSeen` date per appId in state.json (an addition to the
designer's schema). When an appId is first observed, firstSeen = min(install date, now), where
install date is the .lnk creation time or `Package.InstalledDate`. After that it never changes,
so later updates don't affect it. New = firstSeen less than 4 local calendar days ago, never
launched from Otto Start, and not pinned. firstSeen entries for uninstalled apps are removed with
the rest of that app's state, so a reinstall counts as new again.
**Why:** Step 3 found that `Package.InstalledDate` is the date of the latest install *or update*.
Store auto-updates would keep putting apps back into Newly installed. The same problem affects
installers that re-create their .lnk on update (the risk accepted earlier). Using install date at
first observation keeps the first-run behavior correct: apps installed in the last 4 days still show.
**Consequence for step 7:** packaged installs aren't seen by the FileSystemWatcher. Re-scan packaged
apps in the background when the menu opens, or subscribe to PackageCatalog events.

## 2026-10-12 — Uninstall cleanup only after a 24-hour grace period
**Decision:** State for an appId (pins, rename, launched, firstSeen) is removed only when the app has
been absent from *complete* scans for at least 24 hours. state.json stores `missingSince` per
absent appId. It is set on the first complete scan without the app, cleared as soon as the app
reappears, and never set from an incomplete scan. While an app is missing it is hidden from the
UI (pins included) but its state is kept.
**Why:** Some failures look like uninstalls even in a "complete" scan: a .lnk briefly locked or
half-written by an updating installer, or an offline redirected folder. A grace period covers all of
these without having to classify every error.
**Alternatives rejected:** removing immediately on a complete scan (data loss on transient errors);
"missing from two scans in a row" (two re-scans can happen within a second of each other).

## 2026-10-12 — Step 4 product details
**Decision:**
- Pinning an app removes it from Newly installed **for good**. Unpinning it later does not bring
  it back. This is stored in a `dismissedNew` set in state.json, separate from `launched`.
- A pinned folder with only one installed app left (the other is within its 24-hour grace period)
  is still shown as a one-app folder. It's a rare, temporary state, and showing it as a plain tile
  would complicate dragging.
- State-file problems (corrupt, newer version, unreadable) are logged. Step 7 adds a simple log
  file at `%LOCALAPPDATA%\OttoStart\log.txt`. No UI for it in v1.
**Why:** Otto's rule is "until used or moved to pinned", which reads as a one-way exit. The other two
are low-stakes engineering calls.

## 2026-10-13 — Start-at-login is registered explicitly, not on every run
**Decision:** The HKCU Run entry is written only by an explicit command (`OttoStart.exe
--register-startup` / `--unregister-startup`, used by the step 14 install script). It is never
written automatically on launch.
**Why:** Development builds run from `bin\Debug` many times. Auto-registering would point login
startup at a throwaway build on Otto's machine.

## 2026-10-13 — Tray icon: WinForms NotifyIcon
**Decision:** The tray icon (see "Quit via system tray icon") is WinForms `NotifyIcon` with a
`ContextMenuStrip` ("Exit"), enabled by `<UseWindowsForms>true</UseWindowsForms>` in the app project
only. The two global usings that setting adds (`System.Drawing`, `System.Windows.Forms`) are removed
in the csproj, and `Host/TrayIcon.cs` refers to WinForms through a `Forms` alias, so WPF names
(`Application`, `Image`, ...) stay unambiguous. Core still has neither WPF nor WinForms.
**Why:** Part of the Windows Desktop runtime the app already uses: no package, no extra files. Implementer's
choice (step 7).
**Alternatives rejected:** A third-party WPF tray library (an extra dependency for one menu item);
hand-written `Shell_NotifyIcon` interop (more code to get right: taskbar re-creation, DPI, menu).

## 2026-10-13 — The taskbar pin targets a tiny native launcher
**Decision:** Step 14 adds `OttoStartLauncher.exe`, a minimal C# console app compiled with Native
AOT (no .NET runtime start-up). It calls AllowSetForegroundWindow and sets the toggle event, and
if Otto Start isn't running it starts OttoStart.exe. Otto pins the launcher, not OttoStart.exe.
**Why:** Step 8 measured 11–18 ms from signal to panel, but the second OttoStart.exe takes
60–170 ms just to start .NET before signalling, which misses the under-100 ms target. A Native AOT
exe starts in a few milliseconds.
**Alternatives rejected:** ReadyToRun on the main exe (still loads the runtime and WPF assemblies);
a C launcher (another toolchain; C# AOT is enough).

## 2026-10-13 — Pinned details that differ from the handoff
**Decision:**
- The "Show all" / "Show less" button is **hidden** when there are 12 or fewer pinned entries,
  because there's nothing more to show. It stays in the layout, so the header height doesn't change.
- **Real app icons are not clipped** to the 9/7/3 px icon radii. Those radii describe the prototype's
  colored placeholder squares; real icons have their own shapes, and Windows' Start doesn't clip
  them. The loading placeholder and the folder frame keep the radii.
- Show all, the open pinned folder, and the search text reset each time the menu closes (the
  handoff lists them as temporary state).
**Why:** Step 9 judgment calls by the implementer, accepted by the orchestrator; recorded so QA doesn't flag them.

## 2026-10-13 — All list and search details (step 10)
**Decision:**
- All-list folders are sorted A→Z by name. Child rows and folderless apps are sorted A→Z by
  display name, with appId breaking ties.
- Which folders are open lasts for the whole session, across menu opens, re-scans and searches.
  All folders start collapsed at app start, and the browse view scrolls to the top on close.
- The **"New" tag also appears on rows inside All-list folders**, not only on folderless rows.
  Most real desktop installs live in a folder, and the acceptance criterion says matching apps in
  the All list show the tag.
- Enter in the search box launches the first result. The panel shrinks to fit search results.
**Why:** The handoff leaves these open or is built around fixed categories; these are the
implementer's calls, accepted by the orchestrator.

## 2026-10-13 — Power menu activation rules (safety)
**Decision:** A power command (sign out, sleep, restart, shut down) runs only from:
(a) a left-click whose press and release both land on that item, or
(b) Enter while that item has keyboard focus that was reached by arrow-key navigation (step 13), or
(c) an explicit UI Automation Invoke on that item (e.g. Narrator's activate command), a
deliberate assistive-technology action (added 2026-10-13 after the step 13 review).
- Hovering never moves keyboard focus.
- Space never activates a power item.
- Any text input while the power menu is open closes the menu and goes to the search box.
- No confirmation dialog, matching Windows' own Start menu.
**Why:** The step 11 review found that hovering over "Shut down" left it focused, so typing a
search query containing a space would shut the PC down. Power is the one action in the app that
can't be undone.

## 2026-10-13 — Rename length cap
**Decision:** The rename box caps input at 64 UTF-16 units (WPF MaxLength). Core validates 1–64
code points after trimming. Names with many emoji may therefore be capped earlier than Core would
allow. A TooLong result can still occur (e.g. an original name over 64), and the popup then shows
its error line.
**Why:** It's simple and the difference is negligible for app names.

## 2026-10-13 — Hide uninstaller shortcuts, like Windows
**Decision:** Start Menu shortcuts that are uninstallers are hidden from Otto Start everywhere:
All list, search, Newly installed and pinning. A shortcut is an uninstaller when any of these hold:
- its target is an `.exe` whose file name starts with `unins` (covers `uninst*`, `uninstall*`, `unins000`), case-insensitive;
- its target is `msiexec.exe` with an `/x` or `/uninstall` argument;
- its name starts with "uninstall" (case-insensitive).
Prefix rules, not "contains": Wise Program Uninstaller is a real app on Otto's machine and stays
visible (amended 2026-10-13 after the step 13b real-machine scan).
Folders left empty by this are hidden as usual. Shortcut files are never touched.
**Why:** Otto's answer (2026-10-13): hide them like Windows does.
**Not included:** "Manual", readme and help-document shortcuts. Otto asked only about uninstallers.

## 2026-10-13 — Keyboard focus model (step 13)
**Decision:**
- **Search keeps focus; typing always goes there.** Printable text or Backspace while focus is on any
  other element moves focus to the search field and edits it.
- **Arrows move through items only:** the pinned grid (6 columns), the open folder (6), Newly installed (3),
  the All tree, and the search results, in visual order. In a grid, Up/Down move by a row and Left/Right
  by one item without leaving the section. Past a section's edge, the next section is entered in the
  nearest column. Down from the search field enters the body (the first result while searching), and
  Up from the top returns to it. In the All tree, Right expands a folder (or moves to its first child)
  and Left collapses it (or moves from a child to its folder). Home/End go to the section's first/last item.
- **Tab / Shift+Tab** cycle: search, power button, then each section and header button (Show all, the
  open folder's Close, Expand all) in visual order, entering a section at its first item.
- **Enter / Space** press the focused button (launch, open/close a folder, open the power menu). The
  **Menu key / Shift+F10** open the focused item's right-click menu. In the search field they open the
  field's own menu (the step 11 "first search result" stopgap is gone).
- **Esc:** close the popup; otherwise clear a non-empty search; otherwise close the panel.
- **Mouse clicks never move keyboard focus** to a tile, row, header button or the power button. A mouse
  press returns focus to the search field. Keyboard focus, and so the focus outline, only comes from
  the keyboard (or an assistive tool).
- **Focus outline:** 2 px accent (`FocusOutlineBrush`), 2 px gap, with the element's radius + 4. Panel
  elements draw it in their templates while keyboard-focused; popup buttons use a keyboard-only
  FocusVisualStyle. The search field shows it only after keyboard navigation returned to it, since it
  always has focus and shows that with its caret.
- **Popups return focus** to the item that opened them only when they were opened from the keyboard;
  after a right-click, focus stays in the search field.
- **Power menu:** the button is focusable, and Enter/Space open the menu. The safety rules above still
  hold: the menu never opens with an item armed, and only an arrow-reached item plus Enter runs a command.
**Why:** The handoff leaves keyboard behaviour to the developer. This model follows Windows' Start
(search first, typing always searches, Esc clears then closes) and WinUI (arrows within groups, Tab between
groups). Keeping the mouse from focusing items keeps the step 10 behaviour: a click doesn't take typing
away from the search field.
**Alternatives rejected:** Esc closing immediately even with a search (it loses the query by accident).
Letting clicks focus items (typing would then need a click on the search field first, and outlines
would show after mouse use). Arrows crossing into header buttons (they'd interrupt grid movement).

## 2026-10-13 — High-contrast hover
**Decision:** In high contrast, hover and the "open" state of a folder tile use
SystemColors.Highlight as the background, with HighlightText as the text color. This matches how
Windows shows hover in high-contrast themes.
**Why:** The step 13 swap made hover invisible in high contrast.

## 2026-10-13 — Tab inside popup menus
**Decision:** Tab and Shift+Tab are swallowed in popup menus (they do nothing). Arrow keys move
between items.
**Why:** Tab focused an item that looked armed but wasn't, which was misleading.

## 2026-10-14 — Dimmest text tokens raised to meet 4.5:1
**Decision:** Ink45 (search results label) and Ink42 (search result folder line, disabled menu items) are both
`#7FE9ECF2`, not the handoff's `#73E9ECF2` / `#6BE9ECF2`. On `#151B26` that is 4.54:1, the smallest alpha that meets 4.5:1
(one step below Ink50 `#80…`, 4.59:1).
**Why:** QA (step 15) measured the handoff values at 3.96:1 and 3.61:1. The handoff's Accessibility section says "all text
meets 4.5:1 against `#151B26` … the two dimmest lines are the minimum"; its token values contradict its own rule, and the
rule is the intent. The visual change is slight.
**Alternatives rejected:** keeping the handoff values (fails its own contrast rule); jumping to Ink50 (needlessly brighter).

## 2026-10-14 — Run as administrator stays off for packaged apps (known limitation)
**Decision:** v1 keeps "Run as administrator" disabled for every packaged app (step 11 behaviour). Windows' Start allows it
for a few packaged apps that declare it, e.g. Windows Terminal. Desktop apps are unaffected.
**Why:** Recorded from QA step 15 (the choice was in STATUS only). Elevating a packaged app needs a different activation
path and is rarely used; Terminal can still be started elevated from its own settings or a desktop shortcut. Candidate for v1.1.

## 2026-10-14 — Fixed panel height (Otto, hands-on test 3)
**Decision:** The panel is always the same height: half the height of the monitor it opens on (the full monitor, not the
work area), capped at work-area height − 16 so it still fits above the taskbar. It no longer grows or shrinks with its
content, in the browse view or while searching. Content that doesn't fit scrolls in the body; short content leaves
empty space at the bottom of the body. Width is unchanged (`min(680, 94 %)`). Overrides #13.
**Why:** Otto: the menu shrinking as he types is a bad experience, and it shouldn't be the full height of the screen.

## 2026-10-14 — Drag feel in Pinned (Otto, hands-on test 3)
**Decision:**
- Once a drag starts, a copy of the dragged icon (tile size, slightly translucent) follows the cursor until the drop,
  anywhere on screen. The source tile keeps its 35 % fade.
- The "not allowed" cursor never shows over the Pinned section: the pinned grid, the open folder panel, the gaps between
  them, and empty grid space all accept the drop. The normal arrow cursor is used throughout (the follower icon is
  the feedback).
- A drop that hits no tile zone, e.g. empty space after the last tile or a gap, puts the item at the **end of the top
  level** (the next open spot). From an open folder this moves the app out of the folder (the existing folder cleanup
  then applies: 1 app left → it becomes that app at the folder's place; 0 → removed).
- The existing insertion line, merge highlight and hit zones (28/44/28) stay as they are.
- Outside the Pinned section (All list, header, outside the menu) the drop is cancelled and nothing changes; there the
  follower icon dims to show that letting go won't do anything.
**Why:** Otto found the "do not enter" cursor confusing: a drag out of a folder looked forbidden until the cursor
reached a tile, and big empty areas showed it too.

## 2026-10-14 — Ungroup a pinned folder (Otto)
**Decision:** The pinned folder's right-click menu gets **Ungroup** (between Rename folder and Unpin). It replaces the
folder with its apps, in the folder's order, at the folder's position in the top level, and removes the folder (and its
name). Saved like every other change. Unpin keeps its meaning (removes the folder and its apps from Pinned).
**Why:** Otto wanted a simple way to undo a folder.

## 2026-10-14 — Letting go inside the app's own open folder changes nothing
**Decision:** When an app dragged from the open folder is released over an app tile of that same folder (its own tile or
a sibling), nothing changes; the follower dims there like outside Pinned. Only empty space (the folder panel's gaps,
the grid, the header) or a grid tile moves it out. Clarifies "Drag feel in Pinned".
**Why:** Review of the hands-on fixes: letting go on the tile you started from is an accidental drag, and a drop on a
sibling (an attempt to reorder inside the folder, which isn't supported) would otherwise break a 2-app folder apart.

## 2026-10-17 — Reorder apps inside a pinned folder (Otto)
**Decision:** Inside an open pinned folder, dragging an app onto a sibling tile of the same folder reorders it within
the folder, the way top-level Pinned reorders. This supersedes the "inside a folder isn't supported" part of 2026-10-14
"Letting go inside the app's own open folder changes nothing": letting go on the app's **own** tile still changes
nothing, and dropping on empty space or a grid tile still moves it out. No nested folders, so a drop on a sibling never
makes a folder.
**Why:** Otto, hands-on test 3: "in a folder you can't drag to organize the apps. but you can do in the root of the
pinned area."

## 2026-10-17 — A pin click that starts Otto Start also opens the menu (Otto)
**Decision:** When the taskbar launcher finds Otto Start not running, it starts it so that the menu opens as soon as
it is ready (e.g. a launcher-only command-line switch), on the monitor of the click as a toggle would. Every other
start (sign-in via the Run value, a direct `OttoStart.exe` / `dotnet run`) still starts quietly in the tray. Replaces
"It starts in the tray without opening the menu ... the next click toggles it" in `Launcher.cs` (step 14).
**Why:** Otto, hands-on test 4: after tray Exit, "clicking the taskbar restarts it ... but the menu doesn't come up."

## 2026-10-17 — All list: folders and apps in one A→Z list (Otto)
**Decision:** The All list is a single A→Z list mixing folders and folderless apps, instead of all folders first and
then the folderless apps. Supersedes the ordering part of 2026-10-13 "All list and search details (step 10)".
- A folder sorts by its own name; an app by its displayed name (a renamed app sorts under its custom name, e.g.
  "My Paint" under M).
- An expanded folder's apps stay indented under it, A→Z, and the list continues after them.
- If a folder and an app have the same name, the folder comes first. Comparison ignores case; digits and symbols come
  before letters (current comparer otherwise unchanged; appId still breaks ties between apps).
- Folders keep their chevron and count. Search results, Expand/Collapse all, and keyboard navigation (follows the new
  visual order) are otherwise unchanged. No letter headings.
**Why:** Otto: "in the all section I want both folders and apps in alphabetical together. not two different sections
like explorer does." Points 1–5 confirmed by Otto; letter headings not wanted.

## 2026-10-17 — All list: a folder with one app shows the app at the top level (Otto)
**Decision:** A Start Menu folder that contains exactly one visible app (after duplicates, hidden uninstallers and
missing apps are removed) is not shown as a folder in the All list; its app appears as a top-level row, sorted A→Z
with everything else. If a second app appears in that folder it becomes a folder again. This affects only the All
list; search results still show the app's Start Menu folder name as before.
**Why:** Otto: "if the folder only has 1 item in it, then don't show it as a folder with one child. show the child in
the upper level."

## 2026-10-17 — Round 2 fixes: implementer calls
**Decision:** Details the four 2026-10-17 entries left open:
- **Launcher start opens the menu:** the launcher starts `OttoStart.exe --open-menu x,y` (`OpenMenuSwitch`, a source file
  linked into both programs), where `x,y` is the cursor at the click in physical pixels (read per-monitor DPI aware), and
  grants foreground rights to exactly that process. The app opens the menu on the monitor at that point once the panel is
  warmed up **and** the state is loaded and the first scan adopted (so the first frame isn't empty), or after 5 s at the
  latest. If a click opened the menu meanwhile, the start-up open is dropped. A malformed or missing point falls back to
  the cursor at open time. If Otto Start is already running when the switch arrives, it is a normal toggle signal.
- **Reorder inside a folder:** a sibling tile splits at 50 % into before/after (no merge zone, as a folder can't nest) and
  shows the grid's insertion line. The hit area is the sibling's tile itself, so the 2 px gaps between folder tiles and the
  panel's padding/header still count as empty space (move out), as in 2026-10-14. A drop that leaves the order unchanged
  is not saved.
- **All list:** apps with the same name as each other keep the existing appId tie-break; the folder's count now counts
  distinct apps (duplicate appIds were already shown once as children).
**Why:** Not specified by Otto; these are the readings closest to the decisions and the existing code.

## 2026-10-17 — Round 2 review fixes: orchestrator calls
**Decision:** (Orchestrator call, from REVIEW.md findings 1–2.)
- **Start-up open vs. another app:** the launcher's start-up open is skipped if the foreground window when the menu would
  open is not the one that had it when Otto Start started (Otto clicked into another app while it was starting). Otherwise
  it opens as before. The rule lives in `StartupOpen`, with the "a click already opened it" rule.
- **Reorder inside a folder, "unchanged":** a drop counts as unchanged, and is not saved, when the order of the folder's
  *visible* apps (those in the latest scan) is unchanged, even if it would move the app across hidden apps.
**Why:** A click into another app uses up the launcher's foreground grant, so the menu would open inactive over that app
and Esc / click-away couldn't close it. A visually no-op drop shouldn't rewrite state.json or shift a hidden app's place.

## 2026-10-18 — Narrator search-count announcement: not fixing
Hands-on test 11: with Narrator on, typing in the search field reads "Search apps" and the typed letters, but the
"N apps" result count is not announced (the step 13 live-region announcement doesn't reach Narrator on the installed
build). Otto doesn't use Narrator and decided not to pursue it. Left as a known v1 limitation; revisit only if screen
reader support becomes a goal. "Folder created" and tree expand/collapse announcements were not tested.

## 2026-10-18 — Layout round 3: 8 columns, left-aligned, 75 % height (Otto)
**Decision:**
1. **8 columns** in the pinned grid and in the open folder's grid (both were 6). Keyboard navigation (NavSection
   column counts) follows. Newly installed stays 3 columns.
2. **Tighter tiles:** the column pitch is 96 DIPs (was ≈107: (680 − 36) / 6), matching the Windows 11 Start menu
   Otto showed (8 columns, ~96 px apart). So the panel's max width becomes 8 × 96 + 36 body padding = **804 DIPs**
   (was 680); still capped at 94 % of the clear area on small monitors. Tile height/vertical spacing unchanged
   (already ≈ Windows' 84 px row pitch). Labels still end with "…" when too long.
3. **Opens on the left:** with a bottom (or top, or no) taskbar the panel's left edge is 8 DIPs from the left edge
   of the clear area, instead of centred. Left/right taskbars unchanged (already against the taskbar).
4. **Height = 75 % of the monitor's height** (was 50 %), still capped at clear height − 16. Overrides 2026-10-14
   "Fixed panel height" (the fixed-height rule itself stays: it doesn't change with the content).
5. Show all threshold 12 → 16 (two rows of 8).
6. Show all threshold → 32 (four rows of 8; Otto 2026-10-18). The grid grows row by row with the pins; no empty rows are reserved.
7. Max width 804 → 884 (8 × 106 + 36; Otto: ~10 % wider).
**Test note (descenders, 2026-10-18):** widening the Newly installed caption to 216 made ScalingTests fail with "ink in the
bottom row: clipped". Not a real clip: rendered with room around the line box, descenders of tile labels, row names and
captions end within a pixel of the box bottom (Segoe UI's descent fills the box) and no ink lies outside the box at
100/150/200 %; the old check rendered a bitmap exactly the box's height and failed on the antialiased row the box edge
runs through. Its test string also had the descenders at the end, where they were always trimmed off, so they were never
checked. Styles unchanged; the test now renders with room above/below, fails only on ink in rows wholly outside the box,
and starts its string with "ÉÅgjpqy" (asserting the visible ink reaches as low as "gjpqy" and as high as "ÉÅ").
**Why:** Otto prefers his Windows 11 Start setup: 8 columns, icons a bit closer together; centred opening is
unwanted; he wants a taller menu.

## 2026-11-21 — Round 3: Start-button takeover, left strip beside All, settings window (Otto)
**Decision:**
1. Start the Start-button takeover (DECISIONS 2026-10-12, Option A: low-level hooks, non-elevated). A lone Win press, a
   left-click on Start, and Ctrl+Esc open Otto Start. **Right-click on Start passes through** (the Windows power-user
   menu stays, as does Win+X). Off by default; switched on in Settings.
2. **Left icon strip beside the All section only.** All gets narrower; Pinned and Newly installed keep their width and
   the panel width stays 884. Bottom to top: **Power** (moved from the header; Otto: the mouse is already near the
   bottom-left), **Windows Start menu** (opens the real one), **Settings** (gear). Search takes the full header width.
3. **Settings window**, opened from the strip's gear and the tray menu ("Settings…"). Contents: takeover on/off, start
   at login, layout (columns, height %, left/centred, pinned rows before Show all).
4. Claude Design works out the strip and settings window (brief: `design/notes/2026-11-21-brief-round3.md`).
**Why:** Otto wants the takeover but needs a settings window and a way to still reach the real Windows Start menu.
**Open (for design):** whether the strip stays fixed while the body scrolls or All gets its own scroll region.

## 2026-11-21 — Round 3 handoff adopted, with overrides
**Decision:** Build round 3 from `design/handoff/2026-11-21-start-menu-round3/` with the overrides in
`design/notes/2026-11-21-round3-overrides.md` (settings next to state.json; existing Run-value mechanism; existing
per-edge anchoring, height % of work area; Win/Ctrl+Esc/Start click toggle the menu; hooks on their own thread;
Pin to Start expands Pinned when the new pin would be hidden). Takeover ships off. Otto asked for the full build +
install overnight without check-ins.
**Why:** Otto reviewed the brief; the handoff matches it; overrides keep working mechanisms.

## 2026-11-21 — R1 judgment calls: settings, geometry, settings window
**Decision:**
- Width cap is now work area − 16 DIPs (README section 1), replacing the old 94 %; height is `round(clear height × %)`
  where the clear area is the work area also kept clear of an auto-hide taskbar. Centered centres in the clear area on
  every taskbar edge; Left keeps the per-edge anchoring (right taskbar: 8 from the taskbar).
- Settings live in memory (`Host/AppSettings`) after one load at start; the panel reads `Current` on every open
  (`PanelController` takes a `Func<Settings>`), the settings window writes through `Update`. `ReplaceStartButtonChanged`
  (bool) is the seam R3 subscribes to. A corrupt settings.json is not moved aside (unlike state.json): defaults, replaced
  by the next save.
- "Start Otto Start when I sign in" is on while any `OttoStart` Run value exists (whichever copy it points at), read from
  the registry whenever the window opens; settings.json `startAtSignIn` only mirrors it. **Restore defaults leaves it
  alone** (the install registers it; a restore must not silently remove Otto's start-up).
- Pinned collapsed count = columns × `VisibleRows` (R1 sets `VisibleRows` = the rows setting; R2's row reduction sets it
  lower). Newly installed shows the newest floor(columns / 2).
- Stepper and height slider are templated `Slider`s (RangeValue pattern, arrow keys free); toggle knob slides in 90 ms
  always (no animations-off check). Ink45/Ink42 removed; disabled menu items now use Ink50 (so no GrayText in high
  contrast; they look like enabled items there).
**Why:** Smallest change that fits the existing code and keeps R2/R3 seams clean.

## 2026-11-21 — R2 judgment calls: menu strip, row reduction, search view
**Decision:**
- One `MenuStripView` beside the All list (inside the body scroller) and one beside the search results, so the strip shows
  in both views; `PanelWindow.PowerButton` is the visible strip's Power button (the power menu's anchor). The rule above
  All moved from `AllAppsView` to the All block's grid (it must span the strip too). The search view's strip block has
  `MinHeight` = viewport (after the body padding), so the buttons sit bottom-left.
- Sticky stack = `StickyStack.Offset` (pure), applied on every layout pass (`LayoutUpdated`). Power menu opens to the
  right of the button, 8 away, bottoms aligned (`PopupPlacement` `besideRight`); if it doesn't fit on the right it goes
  to the left of the button. Pressed look uses a new `StripPressed` colour (Highlight in high contrast).
- Row reduction runs in `PanelWindow.FitPinnedRows` on the real layout (lay out at the setting, step down; layouts for row
  counts beyond what the pins fill are identical and measured once): after Show (before the first frame), after a DPI
  re-place, and (coalesced, Loaded priority) when the pins or Newly installed change while open or the search is cleared.
  **Not run** while dragging (re-run when the drag ends), while Show all is expanded, with a pinned folder open (its panel
  would shrink the grid under the user), or in the search view. `Pinned.RowsMax` is the setting; `VisibleRows` the result.
- Pin to Start (override 6): `PopupViewModel` calls `IPopupActions.RevealPinned(appId)` after a pin that changed the state;
  `PinnedViewModel.RevealApp` expands Pinned only if that pin is hidden. (Interface default method, so fakes need no change.)
- Strip Settings and "Windows Start menu" close the menu through the normal launch-close path, then (Settings) open the
  settings window, or (Start menu) inject Ctrl+Esc one dispatcher turn later via `IWindowsStartMenu` / `InjectedInput`.
  `InjectedInput.Tag` (0x5453544F, "OTST") is in every injected event's `dwExtraInfo`; R3's hooks must skip it (`IsOurs`).
- Keyboard: strip zones `StripSettings`, `StripStart`, `Power` are not layout sections; they are always last in the Tab
  order (Shift+Tab from search lands on Power); Up/Down move within the strip without wrapping. Power's `NavButton` exposes
  ExpandCollapse (state follows the menu; Expand/Collapse from UI Automation click it).
**Why:** Smallest changes that follow the handoff, keep existing behaviours (toggle-race guard, Esc order, popups, drag),
and leave R3 a tagged injection and a tested decision core.

## 2026-11-21 — R3 judgment calls: Start-button takeover
**Decision:**
- Code in `src/OttoStart/Takeover/`. Pure, unit-tested cores: `StartKeyFilter` (lone Win + Ctrl+Esc), `StartClickFilter`
  + `StartButtonMap` (hit-test, physical pixels). `StartButtonHooks` = one dedicated thread (message loop, both LL hooks, a
  hidden top-level window for TaskbarCreated / WM_DISPLAYCHANGE / WM_SETTINGCHANGE / WM_DPICHANGED). `StartButtonTakeover`
  (UI thread) installs/removes the hooks from `ReplaceStartButtonChanged`; disposed on Exit. Install failure: logged, the
  setting stays on, retried at the next change.
- Lone Win: the dummy VK 0xE8 (tagged) is injected from the hook at the *fresh* Win down; repeats are recognised by the
  async key state (not yet updated for the event in an LL hook), which also recovers a missed Win up. Shortcut = any other
  key down before the last Win up, the other Win key, or Ctrl/Shift/Alt already down at the Win down. Win events and
  modifiers are never swallowed. Ctrl+Esc: not taken with Shift, Alt or a Win key down; Esc repeats and its up swallowed.
- Toggles go through `ResidentHost.RequestToggle` (the launcher signal's path, so the toggle-race guard applies;
  `ToggleRequested` now carries an optional point). A Start-button click opens on the clicked point's monitor; keys open
  under the cursor (the existing default).
- Start-button rects: UIA search on a background MTA thread (`StartButtonLocator`), re-read every 2 s (one property per
  cached element; full search only when the taskbar windows change, an element is gone, or on the broadcasts above), and
  immediately when the pointer enters a taskbar (a centred taskbar moves Start as app buttons come and go).
- Hook-triggered opens have no foreground rights. When `Activate` is refused, `PanelController` retries once with
  `AttachThreadInput` to the foreground thread (no injected input; the zero-move/Alt tricks were rejected).
- Dev-only isolation: `OTTOSTART_INSTANCE_SUFFIX` (instance names) and `OTTOSTART_DATA_DIR` (state/settings/log folder,
  `Core.DataFolder`). Unset = unchanged behaviour.
- Known limitations: no hooks while an elevated window has focus (no uiAccess); swapped mouse buttons not handled.
**Why:** Override 5 (own thread), override 4 (guard), and "never stick a key / swallow a Win up" from PLAN Risks.

## 2026-11-22 — R4 review fixes: dummy at the lone Win up, activation fallback, live-checked
- The tagged VK 0xE8 dummy is injected at a *lone* Win up (before the hook passes the up on), not at the Win down: an
  injection inside an LL hook is processed before the hooked event, so at the down the shell saw dummy, Win down, Win up.
  Shortcut ups (Win+E, Win+click, Ctrl/Shift/Alt held) get no dummy. Win/modifier events are still never swallowed.
- Activation fallback order (`PanelController.ForceForeground`): SetForegroundWindow, then AttachThreadInput, then a
  tagged Alt down / 0xE8 down-up / Alt up and SetForegroundWindow again, only while no Win key is down; the step that
  worked is logged. The foreground lock timeout is never touched (this machine: 2147483647, i.e. lock on). This
  supersedes R3's "no injected input" note.
- Live on Otto's desktop (isolated instance, 80 ms SendInput gaps): lone Win opens with foreground directly (no fallback
  needed; our own dummy injection apparently counts as our last input), and the real Start never showed; Start-button
  click needed the AttachThreadInput step, which worked. The Alt-tap step was not reached live.
- Learned: on this Insider build the real Start menu is a `Windows.UI.Core.CoreWindow` of **SearchHost** (title
  "Search"); window enumeration with the cloak check doesn't see it, the foreground window does. Ctrl+Shift+Esc's Task
  Manager runs elevated: while it has focus injected input and SetCursorPos are dropped (UIPI) and the hooks are blind;
  a second-instance signal (rights passed on) brings focus back.
- Missed Esc up after Ctrl+Esc: a Ctrl up (VK_LCONTROL/RCONTROL in the hook) seen since the swallowed Esc makes the next
  Ctrl+Esc a new press. StartupApproved\Run (Task Manager's Disable, first byte odd) now shows the startup toggle Off;
  turning it On deletes that value.
**Why:** REVIEW round 3 findings 1, 2, 8 and 7; live verification asked for by the orchestrator.

## 2026-11-22 Release packages: version 1.0.0, win-x64 only
Otto Start is handed to other people as two zips built by `install/package.ps1`: self-contained and runtime-dependent
(needs the .NET 10 Desktop Runtime), both win-x64 only, both with the Native AOT launcher. No trimming (WPF), no
single-file (plain folder is safer for tray icon/icons). The single version source is `Directory.Build.props`
(`<Version>1.0.0</Version>`); the app logs it and shows it in the Settings footer. The package installer adds an HKCU
Uninstall entry (Settings > Apps); uninstall copies itself to %TEMP% to delete its own folder. Tests use
`-UninstallKeyName` so they never touch the real entry. Not code-signed (README explains SmartScreen).

## 2026-11-22 — App icons (1.0.1)
Otto's icon handoff (`design/handoff/2026-11-22-icons/`, "The strip") is adopted as is. `OttoStart.ico` is the
ApplicationIcon of both OttoStart.exe and the launcher (the taskbar pin) and the Settings window icon. The tray uses
`OttoStart-tray-light.ico` on a dark taskbar and `-dark` on a light one (`SystemUsesLightTheme`; in high contrast the
theme's window colour decides), loaded at the small-icon size for the system DPI. HostWindow raises TrayLookChanged on
WM_SETTINGCHANGE "ImmersiveColorSet", WM_SYSCOLORCHANGE and WM_DISPLAYCHANGE. Icons are WPF resources loaded with
`/OttoStart;component/` pack URIs so tests (no Application) can load them too. Version bumped to 1.0.1.

## 2026-11-22 — Close on foreground change, not only on Deactivated
Otto found the menu stayed open after a click elsewhere. Log: those opens were from the Start-button takeover, activated
by the AttachThreadInput fallback, and no Deactivated came. `Panel/ForegroundWatch` (EVENT_SYSTEM_FOREGROUND, out of
context, skips our own process) closes the open menu like a Deactivated when another process's window becomes the
foreground, once the menu has had the foreground since opening; not during a drag. Re-checked at Input priority, so stale
events act on the current foreground.
