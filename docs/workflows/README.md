# AI-assisted development workflows

These shared procedures are the single source of truth for task implementation and
independent review. Repository-wide constraints live in [AGENTS.md](../../AGENTS.md).
The Copilot prompts and Codex skills provide entry points; they do not replace these
workflows or the approved backlog.

## Entry points

| Intent | GitHub Copilot prompt | Codex skill |
|---|---|---|
| Implement a task | `/implement-task FND-03` | `$poker-implement-task FND-03` |
| Independently review | `/review-task FND-02` | `$poker-code-review FND-02` |
| Resolve approved findings | `/fix-findings FND-02` | `$poker-fix-findings FND-02` |
| Revalidate and close | `/complete-task FND-02` | `$poker-complete-task FND-02` |

Use the task's actual backlog ID in place of the examples. Also supported as plain
requests in either assistant:

- `Explain FND-03` — explain the card, dependencies, concepts and acceptance checks.
- `Show project progress` — summarize recorded statuses and evidence.
- `Identify the next available task` — report eligible tasks only; do not start one.
- `Revalidate FND-02` — run that task's checks without changing code or closing it.

## Procedures

- [Mentor-led development workflow](development-workflow.md)
- [Independent code-review workflow](code-review-workflow.md)
- [Review records and handoff between assistants](../reviews/README.md)

## Manual setup and harness notes

- Copilot repository instructions are supplied by `.github/copilot-instructions.md`.
  The prompt files in `.github/prompts/` use VS Code's supported `.prompt.md` format.
  Their `/name` invocation is available only in the VS Code Local chat harness per
  current VS Code documentation; that harness is deprecated and scheduled for removal
  by February 2027. For other Copilot harnesses, use the short plain-language commands
  above; the shared instructions remain the guidance.
- Codex discovers repository-scoped skills under `.agents/skills/` when launched in
  this repository or a descendant directory. Skill changes are detected automatically;
  restart Codex if they do not appear.
- The GitHub Actions workflow reports a quality status but does not itself configure
  merge protection. A repository administrator must separately require the check in
  branch protection or a ruleset. No repository protection settings are changed here.
- Verify `/` prompt discovery in Copilot and `$` skill discovery in Codex after opening
  or restarting the relevant workspace. Do not treat successful discovery as evidence
  that CI merge protection is configured.
