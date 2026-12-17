---
name: complete-task
agent: agent
description: Revalidate a task's acceptance evidence and update status only when proven complete.
argument-hint: FND-02
---

Task ID: ${input:task_id}

Retrieve the complete task card and acceptance criteria from
`docs/roadmap/implementation-backlog.md`, direct dependencies from
`docs/roadmap/task-dependencies.md`, test requirements from
`docs/roadmap/testing-roadmap.md`, and current evidence from `docs/progress.md`.
Then follow `AGENTS.md` and `docs/workflows/development-workflow.md`.

Revalidate only this task. Run available acceptance-critical checks and inspect recorded
independent/CI evidence. Report every criterion as verified, failed or outstanding.
Do not fix code unless separately asked and explicitly approved. Update backlog/progress
to Complete only if every required acceptance criterion has evidence; otherwise leave
the status in progress and explain the gap. Do not proceed to another task.
