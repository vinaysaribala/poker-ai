# Independent task reviews

Each task has one review record named `<ID>-review.md`. For example,
[FND-03](FND-03-review.md) records the initial review of repository quality gates.
Use the [review workflow](../workflows/code-review-workflow.md) to add a dated
entry for each review or revalidation. No separate index update is required.

## Record format

| Section | What to record |
|---|---|
| Scope | Task ID, date, reviewer, Git baseline, reviewed revision or working tree and exclusions |
| Acceptance | Backlog and test references, each assessed as Passed, Failed or Not verified |
| Findings | Stable ID, severity, status, file and line at review time, evidence, impact and minimal correction |
| Validation | Commands, outcomes, limitations and any external evidence |
| Decision | Readiness, outstanding evidence and explicit approval status |
| Follow-up | Date, reviewer, revision, finding IDs, retest evidence and resulting status |

Use the latest dated entry for each finding. Preserve prior entries and never
reuse an ID. A correction reported by an implementer remains pending verification
until a reviewer records the retest. A recorded recommendation alone grants no
permission to change code, publish a branch or close a task.

## Copilot and Codex handoff

For example, ask either assistant to review FND-03. To authorize a specific
correction, explicitly name its ID in a separate request, such as
`Fix FND03-R02 for FND-03 using docs/reviews/FND-03-review.md`.
Then ask for `Revalidate FND-03` to record the results against the original IDs.
