# Mentor-led development workflow

Use this workflow for every implementation task, including documentation/configuration
cards. Read [AGENTS.md](../../AGENTS.md) for the repository-wide guardrails; the approved
backlog and task dependency register remain authoritative for scope and sequencing.

## 1. Resolve the task

Require a task ID. Read its complete card in
[implementation-backlog.md](../roadmap/implementation-backlog.md), direct prerequisites
in [task-dependencies.md](../roadmap/task-dependencies.md), its status/evidence in
[progress.md](../progress.md), and relevant requirements, decisions and designs.
Confirm the current branch/worktree and distinguish existing files from target layout.

Stop and explain the blocker if the task is unknown, explicitly blocked, out of scope,
has an unsatisfied prerequisite, or conflicts with an approved decision. Do not infer
approval from a roadmap card or from authorization for another task.

## 2. Teach and plan

Before implementation, explain in plain language:

- Goal, scope and non-goals from the task card.
- Prerequisite status and relevant acceptance IDs/test IDs.
- Concepts and technologies to learn; compare to the user's existing Angular, .NET or
  AWS background where useful.
- Architectural reasoning and approved boundaries.
- Proposed implementation steps and expected files.
- Test/debugging strategy, measurable acceptance criteria and known limitations.

Keep the plan proportional to the task. Identify options that would change approved
architecture or policy as approval questions rather than silently choosing them.

## 3. Obtain approval

Wait for explicit user approval of the task plan before making implementation edits.
Approval is limited to the named task and scope. If changes reveal materially different
scope or an approved-decision conflict, stop and request renewed direction.

## 4. Implement one task

Make focused, surgical changes that satisfy the approved card. Follow existing patterns,
preserve unrelated work, add tests for introduced behavior and update directly related
documentation. Do not start the next task or implement dependent work automatically.

Do not install packages, create GitHub issues, alter branch protection, commit, push,
deploy, send external messages or provision cloud resources without separate explicit
approval. Paid resources are not authorized by this workflow.

## 5. Verify and explain

Run the narrowest meaningful validation, then any acceptance-critical integration or
regression checks. Inspect the final diff and whitespace. For each AC/TC, state the
evidence, exact command/result, or why it remains outstanding. Do not imply CI, branch
protection, deployment, runtime or clean-machine evidence that was not observed.

Use synthetic data only. Never print `.env.local` or secrets. Debug from the failing
command/log and preserve evidence; do not mask failures with success-shaped fallbacks.

## 6. Capture learning and progress

Record a concise task learning note: concepts learned, a design trade-off, what surprised
the learner and one debugging lesson. Update the backlog/progress evidence only to match
what actually passed. Leave task status in progress if any acceptance criterion or
required check is unverified. Do not select or begin a subsequent task.

## Short requests

- `Implement <ID>` starts with steps 1–3 and stops for approval.
- `Explain <ID>` returns the task explanation and plan without edits.
- `Revalidate <ID>` runs the requested checks without implementation edits or status
  changes unless separately requested and supported by evidence.
- `Show project progress` summarizes recorded status, completed evidence and blockers.
- `Identify the next available task` computes readiness from backlog/dependencies and
  reports options only.
