# Copilot instructions

# GitHub Copilot repository instructions

Follow the repository-wide contributor and approval rules in [`AGENTS.md`](../AGENTS.md).
Use the shared [development workflow](../docs/workflows/development-workflow.md) and
[review workflow](../docs/workflows/code-review-workflow.md); these are the canonical
procedures, not duplicated prompt-specific policy.

## Authority and safety

- Resolve task IDs from `docs/roadmap/implementation-backlog.md`; verify predecessors
  in `docs/roadmap/task-dependencies.md` and status/evidence in `docs/progress.md`.
- Read relevant approved requirements/design and respect D001–D145. Do not invent
  financial policy or silently change architecture.
- Explain the plan and wait for explicit user approval before implementation edits.
  Never advance automatically to another task.
- Follow the review workflow to save reviews and revalidations only in
  `docs/reviews/<ID>-review.md`. Fixes, commits, pushes and deployment each require explicit
  approval. Never provision paid cloud resources.
- The adjacent `../pkorganizer-mobile` legacy repository is strictly read-only.
- Never use secrets or real player/financial data in examples, prompts, fixtures or logs.

Use the `.github/prompts/*.prompt.md` files for structured Copilot workflows where
prompt files are supported. Codex uses the corresponding repository skills under
`.agents/skills/`; both refer to the same workflow documents.
