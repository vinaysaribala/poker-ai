# PART-01 review

## 2026-12-26 — Schema foundation validation

### Scope

- **Reviewer:** Copilot, the same assistant that implemented the foundation.
  This is not an independent reviewer and does not satisfy the independent
  review required by the PART-01 component-ready gate.
- **Baseline:** `feefd27`, branch `feat/exp-01-expenses`; reviewed the
  uncommitted PART-01 schema foundation, its tests and relevant existing writers.
  EXP-01's full implementation was not independently reviewed here.
- **Scope limit:** The approved increment is schema only. No planner,
  lifecycle/reversal writer or settlement operation was claimed as implemented.

### Acceptance and findings

- **Schema checks:** Passed the focused tests described below. They exercise
  unclassified return upgrade preservation, duplicate reversal and invalid
  link rejection, settlement constraint and downgrade protection, and an empty
  database migration/rollback. This is not exhaustive proof of all constraints.
- **AC-PART-01 and component gate:** Not verified. No transition planner
  identifies affected entries or draft cancellations. Existing participant and
  return writers do not record lifecycle and return-purpose provenance.
- **TC-PART-01:** Not verified. Late/early join, removal/rejoin, payer and
  nonpayer planning, `G02–G05`, `T12–T13`, authorization and plan regression
  evidence remain outstanding.
- **REC-01 atomic application:** Not verified and remains a downstream
  prerequisite for final PART-01 acceptance.
- **Findings:** No confirmed defect in the reviewed schema-only increment.
  This does not certify the foundation for future production writers. In
  particular, reversal atomicity and calculations, full draft cancellation,
  lifecycle history, settings locks and safe concurrent use require their
  owning implementations and tests.

### Validation

- With `POKER_TEST_DATABASE` set to the verified local connection, ran
  `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~PlanningFoundation|FullyQualifiedName~EmptyDatabaseMigratesAndRollsBack' --verbosity minimal`:
  **4/4 passed**. Tests created and removed uniquely named temporary databases.
- `dotnet ef migrations has-pending-model-changes --project backend\src\Poker.Infrastructure --startup-project backend\src\Poker.Api --configuration Release --no-build`:
  passed.
- `git diff --check`: passed for tracked changes. Hosted CI was not checked.
  The earlier 138/138 backend result in [progress](../progress.md) was not
  rerun in this validation.
- The new migration was not applied to the shared local database. The updated
  model requires the migration before using that database.

### Decision and follow-up

**Not ready.** PART-01's component-ready gate and final acceptance remain
unverified. A separate reviewer must assess the subsequent transition-planning
work and its required checks. Address the missing provenance without guessing
historical data, then implement the authorized transition plan and tests.
Implementation, fixes, migration, commits and pushes require their applicable
separate approvals.

## 2026-12-26 — Codex independent revalidation

### Scope and follow-up

Reviewed the PART-01 working tree on feat/exp-01-expenses at feefd27.
The earlier schema-only assessment is superseded for planning. The current
revision adds active roster provenance, return and adjustment classification,
a read-only planner, HTTP endpoint and tests. EXP-01 was considered only
where it affects participant planning. No shared database was migrated.

### Findings

1. **PART01-R01 — P1 — Open. New returns can still lack purpose.**
   backend/src/Poker.Infrastructure/Persistence/GameStore.Returns.cs:99-104,153
   accepts and persists null for a new key. In
   backend/tests/Poker.Api.IntegrationTests/ParticipantPlanningApiTests.cs:43-79,
   the first legacy request actually creates an unclassified return and the
   next classified return leaves it active. ParticipantTransitionPlanner.cs:151-154
   rejects rejoin if any active return lacks early-departure classification.
   The web form requires a purpose but API callers can still create this
   ambiguity. Require explicit classification when applying a new command.
   FinancialCommandTransaction.cs:116-138 returns matching receipts before
   the apply callback at line 179, so legacy retries can remain compatible.
   Test a pre-existing legacy receipt separately from a fresh missing-purpose
   request and verify rejection leaves no financial effects. Never infer history.
2. **PART01-R02 — P2 — Open. The planned transition and reason flow is
   unavailable in the web application.** web/src/pages/ImmediateGame.tsx:356-361,500
   offers direct roster deletion. No web/src caller invokes the plan route
   in backend/src/Poker.Api/Games/ParticipantPlanEndpoints.cs:12. The new
   return-purpose control cannot request or display a removal or rejoin plan.
   Add an authorized read-only preview with reason entry, impacts, draft
   cancellations and stale-plan handling. Keep application with REC-01.
   Test that preview sends no delete or financial write.

### Acceptance

- **Passed locally** — representative late join, early departure, absence,
  synthetic away-state rejoin, linked adjustments, payer and nonpayer
  removal inputs, draft cancellation IDs, permission checks, stale versions
  and read-only behavior. The planner safely rejects unknown history.
- **Failed** — new-write provenance enforcement and the backlog UI flow.
  AC-PART-01 and the component prerequisite remain unverified.
- **Not verified** — live away-state creation, reversal-history integration,
  complete G02–G05 and T11–T13, atomic application at REC-01 and hosted CI.
  Seeded planning cases do not demonstrate the full lifecycle.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 150/150
  using disposable PostgreSQL 16, removed after testing.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 83/83.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`
  and `git diff --check` passed.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build`
  reported no pending model changes.

### Decision

**Not ready.** R01 blocks the component gate. R02 remains open for the
task's web deliverable. No fixes or closure authorized by this review.

## 2026-12-26 — Codex independent follow-up after R01 and R02 corrections

### Scope and findings

Revalidated the PART-01 working tree based on feefd27, including return
classification, transition plans and the new participant preview. No new
actionable findings in the reviewed changes.

- **PART01-R01 (P1) — Resolved.** GameStore.Returns.cs:133-134 checks
  purpose during application of a new command. ParticipantPlanningApiTests
  verifies HTTP 400, unchanged version and no ledger, command, audit or
  outbox effects for a new unclassified return. A separately seeded legacy
  command returned its original receipt without inferring historical purpose.
  Changing the payload under that key returned a conflict.
- **PART01-R02 (P2) — Resolved.** ImmediateGame.tsx:470 mounts
  ParticipantPlansPanel for active games. The panel requires a reason for
  removal and rejoin, presents impacts and cancellations, handles denied
  access and rejects stale or delayed plans. An independent Chromium probe
  at 1280 and 390 pixels used synthetic API routes on temporary Vite.
  Removal required a reason and sent exactly one version-bound preview POST.
  The cancellation appeared, with no delete or financial write.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 151/151
  on disposable PostgreSQL 16. The container was removed.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 89/89 including
  six preview tests. Browser checks used mocked HTTP separately from the
  backend integration tests.
- `npm.cmd --prefix web run typecheck`,
  `npm.cmd --prefix contracts/typescript run check` and `git diff --check` passed.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build`
  reported no pending model changes. No shared database migration was applied.

### Acceptance and decision

**Ready with caveats.** The local PART-01 component prerequisite passed
independent review for transition plans, payer and nonpayer expense impacts,
affected entries, draft cancellations, authorization and regression checks.
Final acceptance remains unverified. Seeded away-state tests do not show a
live departure and rejoin. Reversal history, atomic execution at REC-01,
integrated T11–T13 and G02–G05 evidence and hosted CI remain outstanding.
This review does not close the task or authorize further implementation,
migrations or publication.
