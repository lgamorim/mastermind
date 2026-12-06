# Workflow

- Because the solo workflow merges without a PR, a finished `feature/` branch
  is pushed (on the maintainer's approval, as every push is) and its CI run
  must be green before the maintainer approves the squash-merge.
- This repo runs the two-role implement/review flow from
  `overlays/workflow-agent-review-solo.md`. When a `feature/` branch is
  complete, the implementer ends by invoking the `code-reviewer` subagent
  (`.claude/agents/code-reviewer.md`) with the branch, its base (`master`) and
  the tip commit it is to review, and with the handoff summary (intent, tests
  added, deliberate deviations) as the only text the implementer wrote; it
  relays the findings report verbatim, and the maintainer adjudicates the
  findings and authorizes the squash-merge.
- Follow-up reviews are the maintainer's to start. After a fix round, one runs
  only if the maintainer asks for it, and the maintainer may waive it instead.
  Its reviewed commit (the one the full review's report names) and its list of
  accepted findings come from the maintainer's adjudication: the implementer
  passes them on unchanged, with the fix round's handoff summary, and never
  chooses them.
- `<Version>` in `Directory.Build.props` follows a `-pre` cycle. The first
  change after a release bumps it to the next minor with `-pre`
  (`1.4.0-pre`), which the web game's footer shows as written. A release is a
  commit of its own that only drops `-pre` ("Bump the version to `1.4.0`"),
  tagged `v1.4.0`. `AppVersionTests` holds the shape: `major.minor.patch`,
  optionally `-pre`.
