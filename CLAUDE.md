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

`Mastermind.WebApp` is a standalone Blazor WebAssembly app, not the Blazor Web
App `overlays/frontend-blazor.md` is written for: there is no server, every
component runs in the browser, and nothing is prerendered. So these parts of
the overlay have nothing to act on here: choosing a render mode (there is no
`@rendermode`), the server/HTTP-client split, Interactive Server circuits and
their DI lifetimes (Scoped is effectively a singleton, as the overlay says for
WebAssembly), prerendering and `PersistentComponentState`, static-SSR forms
(`[SupplyParameterFromForm]`, antiforgery), and server-side enforcement (the
whole game runs in the player's browser). The rest applies as written.

The browser JavaScript is a test boundary, as that overlay allows: the theme
(`theme.js`), saved games and stats (`storage.js`), the help dialog
(`dialog.js`), Firefox's drag payload (`drag-compat.js`) and the clipboard
call behind the Daily share button. bUnit tests cover each JS interop call
from the C# side (`drag-compat.js` has none: the page loads it directly); the
scripts themselves are checked by hand in the running app, in Firefox too for
the drag, and get no browser tests.

`<Version>` in `Directory.Build.props` follows a `-pre` cycle. The first change
after a release bumps it to the next minor with `-pre` (`1.4.0-pre`), which the
web game's footer shows as written. A release is a commit of its own that only
drops `-pre` ("Bump the version to `1.4.0`"), tagged `v1.4.0`.
`AppVersionTests` holds the shape: `major.minor.patch`, optionally `-pre`.

This repo runs the two-role implement/review flow from
`overlays/workflow-agent-review-solo.md`. When a `feature/` branch is complete,
the implementer ends by invoking the `code-reviewer` subagent
(`.claude/agents/code-reviewer.md`) with the branch, its base (`master`) and
the tip commit it is to review, and with the handoff summary (intent, tests
added, deliberate deviations) as the only text the implementer wrote; it relays
the findings report verbatim, and the maintainer adjudicates the findings and
authorizes the squash-merge.

Follow-up reviews are the maintainer's to start. After a fix round, one runs
only if the maintainer asks for it, and the maintainer may waive it instead.
Its reviewed commit (the one the full review's report names) and its list of
accepted findings come from the maintainer's adjudication: the implementer
passes them on unchanged, with the fix round's handoff summary, and never
chooses them.

That agent file is a filled-in copy of the claude-rules repo's
`.claude/rules/templates/reviewer-subagent.md` -- placeholders resolved to
`opus` at `high` effort, the template's copy-instructions comment dropped.
Change the reviewer's instructions there, not here. `sync.ps1` copies only the
set's modules -- the profile's and the `-Add` overlays -- never templates, so
`-Check` audits nothing about this file
and its silence is not evidence the copy is current; diff it against the
template by hand, ignoring those two deliberate differences.

`Mastermind.Core` is an internal library consumed only by the console and web
apps in this repo (never shipped as a package), so this repo follows the
`application` archetype, not `library`.
