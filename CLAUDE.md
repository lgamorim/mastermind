# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
# Build entire solution
dotnet build Mastermind.slnx

# Run all tests
dotnet test Mastermind.slnx

# Run tests for a single project
dotnet test test/Mastermind.Core.UnitTests
dotnet test test/Mastermind.ConsoleApp.UnitTests
dotnet test test/Mastermind.WebApp.UnitTests

# Run a single test by name
dotnet test test/Mastermind.Core.UnitTests --filter "FullyQualifiedName~MethodName"

# Verify formatting (CI fails on any change dotnet format would make)
dotnet format Mastermind.slnx --verify-no-changes

# Run the console app
dotnet run --project src/Mastermind.ConsoleApp
dotnet run --project src/Mastermind.ConsoleApp -- DEBUG

# Run the web app
dotnet run --project src/Mastermind.WebApp
# Then open http://localhost:5012 (or the port printed by dotnet)
```

`global.json` pins the .NET SDK, so these commands run the same SDK here as in
CI; install that version (or a later patch in its feature band) to build.

## Continuous integration

`.github/workflows/ci.yml` runs the format, build and test gates on every push
to `master` and to `feature/` branches, and publishes the web app on both; only
`master` deploys it to GitHub Pages. Because the solo workflow merges without
a PR, a finished `feature/` branch is pushed (on the maintainer's approval, as
every push is) and its CI run must be green before the maintainer approves the
squash-merge.

## Conventions
@.claude/rules/core/coding-standards.md
@.claude/rules/core/design-principles.md
@.claude/rules/core/architecture.md
@.claude/rules/core/testing-philosophy.md
@.claude/rules/core/workflow-core.md
@.claude/rules/overlays/workflow-solo.md
@.claude/rules/archetype/application.md
@.claude/rules/overlays/frontend-blazor.md
@.claude/rules/overlays/workflow-agent-review-solo.md

These are copied from the shared [claude-rules](https://github.com/lgamorim/claude-rules)
repository via its `tools/sync.ps1`, composed as `application-solo -Add
frontend-blazor,workflow-agent-review-solo`. Adding overlays makes the set a
composition that matches no profile, so the modules are imported directly rather
than through a profile manifest. The sync stamps its source commit and that
composition into `.claude/rules/.sync-source`, so re-audit for drift from the
claude-rules checkout with `-Target` and `-Check` alone -- it reads the set
from the stamp and lists the upstream commits since the stamped one that
touched a file in the set:

```powershell
./tools/sync.ps1 -Target <path-to>\mastermind -Check
```

Flags passed with `-Check` must describe the stamped set, or it reports both
sets and stops. A re-sync still takes the flags, which it re-stamps:

```powershell
./tools/sync.ps1 -Target <path-to>\mastermind -Profile application-solo -Add frontend-blazor,workflow-agent-review-solo
```

This repo runs the two-role implement/review flow from
`overlays/workflow-agent-review-solo.md`. When a `feature/` branch is complete,
the implementer ends by invoking the `code-reviewer` subagent
(`.claude/agents/code-reviewer.md`), passing only the handoff summary (intent,
tests added, deliberate deviations), and relays its findings report verbatim;
the maintainer adjudicates the findings and authorizes the squash-merge.

That agent file is a filled-in copy of the claude-rules repo's
`.claude/rules/templates/reviewer-subagent.md` -- placeholders resolved to
`opus` at `high` effort, the template's copy-instructions comment dropped.
Change the reviewer's instructions there, not here. `sync.ps1` copies only the
profile's modules, never templates, so `-Check` audits nothing about this file
and its silence is not evidence the copy is current; diff it against the
template by hand, ignoring those two deliberate differences.

`Mastermind.Core` is an internal library consumed only by the console and web
apps in this repo (never shipped as a package), so this repo follows the
`application` archetype, not `library`.
