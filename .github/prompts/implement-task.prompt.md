---
name: implement-task
agent: agent
description: Explain and implement one approved backlog task using the mentor-led workflow.
argument-hint: FND-03
---

Task ID: ${input:task_id}

Follow `AGENTS.md` and `docs/workflows/development-workflow.md`.
Retrieve the task card, direct dependencies and acceptance/test criteria from
`docs/roadmap/implementation-backlog.md`, `docs/roadmap/task-dependencies.md` and
`docs/roadmap/testing-roadmap.md`; verify current status in `docs/progress.md`.

Explain the task scope, non-goals, prerequisites, learning concepts, architectural
reasoning, proposed steps/files, testing strategy and acceptance criteria. If the task
is unknown, blocked or has unsatisfied prerequisites, explain why and stop.

Do not edit files in this first response. Wait for explicit user approval of this task
plan. After approval, implement only this task, run targeted checks, record learning and
update progress with verified evidence. Do not proceed to another task. Commits, pushes,
deployment, external side effects and paid resources each require separate approval.
