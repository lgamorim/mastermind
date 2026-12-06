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

# Run a single test by name. Arguments after -- go to the test runner
# (Microsoft.Testing.Platform); dotnet test's own --filter would be ignored
# and the whole project would run.
dotnet test test/Mastermind.Core.UnitTests -- --filter-method "*MethodName"

# Collect code coverage: a Cobertura report per test project, under its
# bin/<configuration>/net10.0/TestResults
dotnet test Mastermind.slnx -- --coverage --coverage-output-format cobertura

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
`master` deploys it to GitHub Pages. How a finished branch's CI run gates its
merge is a project rule in `.claude/rules/project/workflow.md`.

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

Reading the set from the stamp needs a claude-rules checkout at the stamped
commit or later; an older one does not know the stamp's composition lines, so
pass it the full flags of the re-sync below together with `-Check`. Listing
the commits needs `git` and the stamped commit in that checkout; without it,
`-Check` still audits the files and says to fetch. Flags passed with `-Check`
must describe the stamped set, or it reports both sets and stops, and `-Add`
or `-Workflow` without `-Profile` is refused. A re-sync still takes the flags,
which it re-stamps:

```powershell
./tools/sync.ps1 -Target <path-to>\mastermind -Profile application-solo -Add frontend-blazor,workflow-agent-review-solo
```

The project's own rules live in `.claude/rules/project/`, which Claude Code
loads without an import: `workflow.md` (the CI gate before a merge, the
review flow, and the `-pre` version cycle), `rule-set.md` (why this repo
follows the `application` archetype, and how the `code-reviewer` agent is
kept in step with its template), and `web-app.md`, path-scoped to the web
app and its tests (which parts of `overlays/frontend-blazor.md` apply to a
standalone WebAssembly app, and its JavaScript test boundary). A new
convention or correction for this repo is recorded there, as
`core/workflow-core.md` requires.
