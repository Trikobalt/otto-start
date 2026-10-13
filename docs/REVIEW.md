# Review — Step 1 (Scaffold)

_Reviewed: 2026-10-12 by reviewer. Scope: uncommitted working tree (CLAUDE.md, docs/STATUS.md,
OttoStart.sln, global.json, src/OttoStart/*, src/OttoStart.Core/*, tests/OttoStart.Core.Tests/*).
The untracked `.claude/agents/` files were not reviewed._

## Verification
- `dotnet build` (SDK 10.0.401, resolved through `global.json`): succeeded, 0 warnings, 0 errors.
  A `--no-incremental` rebuild also gives 0 warnings.
- `dotnet test`: 1 passed, 0 failed.
- Empty app: started `src/OttoStart/bin/Debug/net10.0-windows/OttoStart.exe`. A window titled
  "Otto Start" opened. It closed via CloseMainWindow with exit code 0.
- Build outputs: `bin/` and `obj/` under all three projects show as ignored (`git status --ignored`,
  `git check-ignore` → `.gitignore:1/2`). None are tracked, and none appear in the untracked list.
  `dotnet test` created no `TestResults/`. Nothing generated is about to be committed.

## Plan conformance (step 1)
- `OttoStart.sln` contains all three projects, grouped into `src` and `tests` solution folders. ✔
- `src/OttoStart`: WPF, `net10.0-windows`, `WinExe`, references Core. ✔
- `src/OttoStart.Core`: class library with no `UseWPF`/`UseWindowsForms`. ✔ (It targets
  `net10.0-windows`; see finding 1.)
- `tests/OttoStart.Core.Tests`: xUnit, references Core only. ✔
- The CLAUDE.md Build/Run/Test/Conventions sections are filled in, and the Layout section is updated. The
  commands are correct: all three were run from the project root. ✔
- Dependency direction (App → Core, Tests → Core, Core → nothing) matches CLAUDE.md. ✔
- The files I checked (`App.xaml.cs`, `MainWindow.xaml.cs`, `ScaffoldTests.cs`) use file-scoped
  namespaces that match their folders. ✔

## Findings

1. **docs/STATUS.md:24–29 (divergence from process)**: the decision to have Core target
   `net10.0-windows` instead of `net10.0` is recorded only in STATUS.md, not in DECISIONS.md.
   Scenario: STATUS.md is rewritten after every session, so once step 2 updates it, the reasoning is
   lost. CLAUDE.md:33 would still state the TFM with no reason, and a later role could "fix" Core
   back to `net10.0`. That would break the IShellLink/AUMID work that steps 2–3 plan to put in Core.
   Fix: append a DECISIONS.md entry (decision, why, alternative rejected: a portable `net10.0` Core
   with the shell interop in the app). Non-blocking.

No correctness, security, data-loss, or missing-test defects found. For an empty Core, a smoke
test that only checks that the assembly loads is enough.

## Verdict
**approve**: the step meets its plan and verification criteria. Finding 1 is a docs follow-up that
the orchestrator can handle before or with the commit.
