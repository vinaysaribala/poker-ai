# TXN-01 validation

## 2026-12-22 — Codex independent review

Reviewed the working tree based on `690798b`. DB-01, API-01, GAME-01,
REAL-01 and AUTH-02 have recorded completion evidence. Scope covers the
server-side executor, migration and PostgreSQL tests. No financial endpoint
or settlement preview consumer exists in this slice.

### Open findings

1. **TXN01-R01 · P1 — New writes can advance an archived game.**
   `backend/src/Poker.Infrastructure/Persistence/FinancialCommandTransaction.cs:147–152`
   conditions the update on group, game and version. Group authorization
   checks group archival only. With an approving resource callback and a
   current version, an archived game can receive new entries despite D132.
   This is an executor-level finding by inspection. Include writable game
   state in the atomic predicate after replay handling. Test an archived
   game at its current version and assert no version or table changes.
2. **TXN01-R02 · P1 — Reversal permission accepts arbitrary entry types.**
   `backend/src/Poker.Infrastructure/Persistence/FinancialCommandTransaction.cs:199–210`
   accepts every entry for ReverseTransactions. A handler using reversal
   authority can stage an ordinary expense or buy-in without evidence of
   an original entry. This is a trusted-handler risk identified by inspection.
   Until reversals have validated original-entry linkage, reject unsupported
   reversal commands. Test a reversal-only organizer staging an unrelated
   entry and assert no durable changes. See D009.
3. **TXN01-R03 · P2 — Failure injection omits a write.**
   `backend/tests/Poker.Api.IntegrationTests/FinancialCommandTransactionTests.cs:549–590`
   covers six writes but omits the poker_groups UPDATE that persists
   RealtimeVersion alongside the outbox. Add that trigger case and verify
   the injected exception's SQLSTATE and marker for each case. Currently any
   PostgreSQL error can satisfy the exception assertion. Retain the existing
   checks for both versions and all tables.
4. **TXN01-R04 · P2 — Migration formatting failed.**
   `backend/src/Poker.Infrastructure/Persistence/Migrations/20261222202056_Txn01FinancialCommands.cs:1–124`
   reports ENDOFLINE and CHARSET. Normalize to LF and UTF-8 without BOM
   and rerun the scoped formatter.

### Acceptance

- **AC-TXN-01 passed for the specified scenarios.** Concurrent distinct
  writes on one version commit once. Identical retries return the stored
  result. Changed payload conflicts. Failure between ledger and audit
  rolls back. Resource and membership reauthorization tests passed.
- **TC-TXN-01 passed at the database boundary.** A simulated lost response
  followed by a retry produces one entry, command, audit and pending outbox
  record. Live delivery and actual preview invalidation remain unverified.
  The game version is the intended future invalidation token.
- **Definition of done incomplete.** See R03 for the missing failure case.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 70/70,
  including 15 financial transaction cases, using disposable PostgreSQL 16.
  The container was removed. The application database was untouched.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build`
  reported no pending model changes.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  exited 2 with all 12 changed or new backend C# paths in `$files`.
- `git diff --check` passed for tracked changes. Hosted CI was not verified.

**Not ready.** R01–R04 remain open. No fixes, status changes or publication
authorized by this review.

## 2026-12-22 — Codex independent revalidation

Working tree based on `690798b`. All four findings resolved.

- **TXN01-R01 resolved.** FinancialCommandTransaction.cs:150–156 requires
  Active in the conditional update after replay handling. Current-version
  writes to archived and finalized games left both versions and all tables
  unchanged. An authorized retry after archival returned the original result.
- **TXN01-R02 resolved.** Lines 90–91 reject unsupported reversals before
  execution. The reversal-only organizer test confirmed zero writes and no
  callback invocation. Validated reversal support remains future work.
- **TXN01-R03 resolved.** FinancialCommandTransactionTests.cs:674–718 now
  covers seven writes, including the group version update, and checks P0001
  plus the exact table and operation marker. All rollback assertions passed.
- **TXN01-R04 resolved.** The migration now uses LF. Scoped formatting passed.

### Checks

Disposable PostgreSQL 16 was stopped and removed after both runs.

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter FullyQualifiedName~FinancialCommandTransactionTests` passed 20/20.
- `dotnet test .\backend\Poker.slnx -c Release --no-build` passed 75/75 including those 20.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files` passed with all 12 modified or new backend C# paths.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build` reported no pending changes.
- `git diff --check` passed for tracked changes.

**Ready with caveats for the transaction foundation.** AC-TXN-01 passed.
TC-TXN-01 proves a simulated lost-response retry yields one committed effect
and one logical outbox record. Live delivery, settlement-preview invalidation
by a consumer and hosted CI remain unverified. No implementation or task
status changes.

## 2026-12-22 — Completion revalidation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~FinancialCommandTransactionTests'` passed 20/20 using
  disposable databases on the local PostgreSQL instance.
- AC-TXN-01 remains supported by the transaction tests. TC-TXN-01 is verified
  only at the database boundary: the retry produces one effect and one
  pending outbox record, not a delivered realtime event.
- The required end-to-end lost-response case remains outstanding. LED-01 is
  assigned live command, retry, persistence and client synchronization
  verification, but depends on TXN-01. SET-05 is assigned preview
  invalidation, stale-confirmation rejection and regeneration verification.
  Neither downstream check has passed.

**Not ready for task completion:** the existing TXN-01 end-to-end definition
of done remains unverified. No implementation changes were authorized by this
completion check.

## 2026-12-22 — Codex independent end-to-end revalidation

Working tree based on `690798b`. R01–R04 remain resolved. AC-TXN-01 passed
for concurrency, identical retries, changed payloads and rollback at seven
write points. **TC-TXN-01 passed end to end** in both runs.

In `backend/tests/Poker.Api.IntegrationTests/FinancialCommandEndToEndTests.cs:194–286`,
the test-only Kestrel route used the registered executor and synthetic JWT.
A separate PostgreSQL connection saw the committed effect while the HTTP
response was still pending. The server aborted that response. Retrying the
same key and body returned the stored result with one apply, one command,
one ledger entry, one audit and one unchanged outbox event. Neither version
advanced on replay. The test then started the actual dispatcher and the
authorized WebSocket client received the matching event ID and versions.
The outbox drained. This verifies one logical event under at-least-once
delivery. The standard production-configured test host returned 404 for
the test route.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter FullyQualifiedName~FinancialCommand` passed 21/21.
- `dotnet test .\backend\Poker.slnx -c Release --no-build` passed 76/76 including those 21. Disposable PostgreSQL 16 was removed.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files` passed for the 13 changed or new backend C# files.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build` reported no pending changes.
- `git diff --check` passed for tracked changes.

**Ready for local completion.** No open TXN-01 findings. Hosted CI remains
unverified. LED-01 product command delivery and SET-05 preview invalidation
remain outstanding separately. Implementation and task status unchanged.

## 2026-12-22 — Final completion revalidation

- AC-TXN-01 and TC-TXN-01 passed. The transaction, lost-response HTTP and
  SignalR, game lifecycle, migration and realtime filter passed 51/51:
  `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~FinancialCommand|FullyQualifiedName~GameLifecycle|FullyQualifiedName~Db01MigrationTests|FullyQualifiedName~RealtimeApiTests'`.
- Scoped `dotnet format --verify-no-changes` passed for all 13 task C# files;
  EF reported no pending model changes and `python .\tools\check_docs.py`
  passed 79 files. The disposable PostgreSQL 16 container was removed.
- R01–R04 remain resolved per the independent revalidation. Hosted CI and
  the LED-01 and SET-05 product integrations remain unverified.

**Ready for local completion.** This does not claim hosted or downstream
integration evidence.
