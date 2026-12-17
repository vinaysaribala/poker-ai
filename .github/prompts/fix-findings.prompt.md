---
name: fix-findings
agent: agent
description: Resolve only explicitly approved review findings for a backlog task.
argument-hint: FND-02
---

Task ID: ${input:task_id}

Retrieve the task card and acceptance criteria from
`docs/roadmap/implementation-backlog.md`, dependencies from
`docs/roadmap/task-dependencies.md`, test criteria from
`docs/roadmap/testing-roadmap.md`, and status/review evidence from `docs/progress.md`.
Follow `AGENTS.md` and `docs/workflows/development-workflow.md`.

Read `docs/reviews/<ID>-review.md` for the original findings and latest revalidation.
Identify the exact findings the user explicitly approved for correction. If approval,
finding identity or task scope is ambiguous, ask and stop before editing. Modify only
approved findings and directly required tests/docs. Do not expand scope, close the task,
start another task, commit, push or deploy. Run targeted regression checks and report
each finding as fixed, still open or not verifiable.
