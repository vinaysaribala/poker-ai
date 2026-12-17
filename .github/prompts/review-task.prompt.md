---
name: review-task
agent: agent
description: Independently review one task and save its findings and acceptance evidence.
argument-hint: FND-02
---

Task ID: ${input:task_id}

Follow `AGENTS.md` and `docs/workflows/code-review-workflow.md`. Retrieve this task's
requirements and acceptance criteria from
`docs/roadmap/implementation-backlog.md`, predecessors from
`docs/roadmap/task-dependencies.md`, test criteria from
`docs/roadmap/testing-roadmap.md`, and status from `docs/progress.md`. Inspect the
relevant Git diff and related code. Save only the task review record in
`docs/reviews/<ID>-review.md` following the shared workflow. Do not fix findings.

Report actionable findings with P0/P1/P2/P3 severity, exact file/line, evidence, impact
and a minimal resolution direction. Verify architecture, security/privacy, financial
integrity where applicable, regressions, tests and acceptance criteria. Separate passed,
failed and unverified checks. Finish with Ready, Ready with caveats or Not ready. Do not
mark the task complete or begin another task.
