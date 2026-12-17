---
name: poker-code-review
description: Independently review a Poker AI task diff against its backlog acceptance criteria, architecture, security and regression requirements. Save the review record without fixing findings.
---

Follow the shared [review workflow](../../../docs/workflows/code-review-workflow.md)
and repository rules in [AGENTS.md](../../../AGENTS.md).

1. Resolve the user-provided task ID against the backlog, dependency graph, progress,
   requirements, designs and task test matrix.
2. Inspect the full relevant diff and related call sites; avoid unrelated user changes.
3. Review correctness, architecture, security/privacy, financial integrity, regressions,
   tests, acceptance evidence and documentation.
4. Report actionable findings only, ranked P0 blocker, P1 high, P2 medium or P3 low.
   Include exact file/line, evidence, impact and minimal resolution direction.
5. Separate passed, failed and unverified checks. End with Ready, Ready with caveats or
   Not ready and explain outstanding criteria.

Save only `docs/reviews/<ID>-review.md` following the shared review workflow.
Do not fix findings, update progress, commit or push. User approval for
review does not imply approval to change code.
