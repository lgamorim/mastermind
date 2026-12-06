# Shared rule set

- `Mastermind.Core` is an internal library consumed only by the console and
  web apps in this repo (never shipped as a package), so this repo follows the
  `application` archetype, not `library`.
- `.claude/agents/code-reviewer.md` is a filled-in copy of the claude-rules
  repo's `.claude/rules/templates/reviewer-subagent.md` -- placeholders
  resolved to `opus` at `high` effort, the template's copy-instructions
  comment dropped. Change the reviewer's instructions there, not here.
  `sync.ps1` copies only the set's modules -- the profile's and the `-Add`
  overlays -- never templates, so `-Check` audits nothing about this file and
  its silence is not evidence the copy is current; diff it against the
  template by hand, ignoring those two deliberate differences.
