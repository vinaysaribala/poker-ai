# Independent code-review workflow

The only permitted review edit is the task's [review record](../reviews/README.md).
Do not fix findings, reformat other files, update progress, commit or push. Follow repository constraints
in [AGENTS.md](../../AGENTS.md) and task evidence in
[the approved backlog](../roadmap/implementation-backlog.md).

## 1. Establish review scope

Require the task ID. Read the task card, predecessor graph, progress and applicable
requirements/design. Inspect the complete relevant diff against its base and working
tree status; understand related call sites and tests before judging behavior. Ignore
unrelated existing changes and never discard them.

If there is no relevant diff, say so and report whether reviewing the current tree is
still meaningful. Do not claim review of files or behavior you did not inspect.

## 2. Review against the baseline

For each applicable area, verify evidence rather than assuming a control exists:

- **Architecture:** approved module/client boundaries, task scope, compatibility,
  ownership and no unapproved decision changes.
- **Correctness:** edge cases, failure behavior, types, concurrency, data integrity
  and regressions at affected call sites.
- **Security/privacy:** trust boundaries, authorization, input/output handling, secrets,
  sensitive logs/data, dependency/workflow permissions and retention.
- **Financial integrity:** deterministic server-side calculations, exact approved rules,
  atomic/idempotent/versioned writes, auditability and explicit confirmation where
  required. Do not infer accounting policy.
- **Validation:** relevant unit, integration, contract, accessibility, security and
  acceptance checks; compare test claims with observed results.
- **Scope/docs:** AC/TC criteria, directly related documentation, progress accuracy and
  no unrelated edits.

Review tests and failure paths, not just the implementation happy path. Never inspect,
copy or print secrets to establish evidence.

## 3. Report findings with severity

Report only actionable findings. Use these levels:

- **P0 — Blocker:** severe security/data/financial integrity issue or release stopper.
- **P1 — High:** likely material defect, authorization/privacy violation, corruption or
  major acceptance failure.
- **P2 — Medium:** bounded correctness, reliability, maintainability or test gap that
  should be fixed before the task is considered ready.
- **P3 — Low:** minor issue or improvement with limited impact.

For each finding include severity, concise title, exact file and line, concrete evidence,
impact/reproduction scenario and the smallest safe direction for resolution. Avoid
speculative findings; state uncertainty and missing evidence explicitly. If no findings
are warranted, say what areas were checked and report any unverified checks separately.

## 4. Regression and acceptance assessment

Run or inspect the narrowest relevant tests when authorized and available. Do not edit
code to create a failing test. Record commands and outcomes. Map findings and validation
to the task's AC/TC; distinguish passed, failed and not run.

## 5. Save the review

For every review or revalidation, automatically create or append to
`docs/reviews/<ID>-review.md` using the exact backlog ID and the
[record format](../reviews/README.md). Inspect the diff and run checks before
writing. Record even a review with no findings. If the user requests no file
changes or writing is unavailable, return the record in chat and disclose that
it was not saved.

Read prior entries first. Assign stable IDs such as `FND03-R01` by removing the
task hyphen and using the next unused number. Carry existing IDs forward. Append
dated outcomes for revalidation, including remaining blockers and explicit approval
status. Preserve original findings, prior decisions and user edits. Exclude secrets,
personal data and raw private logs. Link the saved record in the response.

## 6. Final readiness

End with one status:

- **Ready:** no actionable findings and all task acceptance evidence is verified.
- **Ready with caveats:** no blocking findings, but non-blocking evidence is outstanding.
- **Not ready:** P0/P1 findings, failed acceptance criteria, or other material blockers.

List unresolved findings and required evidence. Never mark the task complete when criteria
remain unverified. A review does not authorize implementation of fixes; obtain explicit
user approval in a separate request before modifying code.
