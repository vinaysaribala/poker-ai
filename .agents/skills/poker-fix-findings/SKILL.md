---
name: poker-fix-findings
description: Resolve only explicitly approved findings from a Poker AI code review, then run focused regression checks. Use for Fix approved findings for FND-02; ask before editing if exact approval is unclear.
---

Follow [AGENTS.md](../../../AGENTS.md) and the shared
[development workflow](../../../docs/workflows/development-workflow.md).

1. Resolve the task ID and review findings against the backlog, dependency graph,
   progress, acceptance/test criteria and latest entries in `docs/reviews/<ID>-review.md`.
2. Confirm the user's explicit approval names the findings to fix. If approval or scope
   is ambiguous, ask and stop before editing.
3. Change only the approved findings and directly necessary tests/documentation.
4. Run targeted tests and relevant regression checks; report each finding as fixed,
   still open or not verifiable.

Do not independently broaden scope, mark the task complete, start another task, commit,
push or deploy. These operations need their own explicit approval.
