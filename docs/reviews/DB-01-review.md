# DB-01 validation

## 2026-12-17 — Codex

### Scope and acceptance

Reviewed the working tree against `635ece7` including the EF model, migration,
SQL, API registration, PostgreSQL test harness, CI and documentation.
FND-02 is complete. DB-01 remains in progress.

- **AC-DB-01 failed.** Migration and rollback are documented. Ordinary
  uniqueness tests passed, but ownership, scoping and precision failed.
- **TC-DB-01 failed.** Empty database migration and rollback passed.
  Cross-group query isolation has no regression test. The duplicate-key test
  passed but does not exercise stale game versions. Group creation at M2,
  hosted CI and least-privilege runtime access were not verified.

### Findings

Line references below use
`src/Poker.Infrastructure/Persistence/Configurations/BaselineConfigurations.cs`
unless specified. All findings are open.

1. **DB01-R01 · P1 — Cross-group and cross-game references** (127–134,
   154–161). PostgreSQL accepted a game A participant with a group B profile,
   then a game B financial entry for that game A participant. A join returned
   both mismatches. Group-filtered reports could include another group's
   data. Enforce matching group on both participant references and matching
   game on the entry/participant pair using composite foreign keys. Test
   each invalid link separately and verify reads with two groups.
2. **DB01-R02 · P1 — Conflicting owners** (25–38, 71). Two different
   accounts both acquired membership role 2 (Owner) in the same active
   group despite one OwnerAccountId. Ownership checks can disagree.
   Derive ownership from a single source or enforce consistency and
   uniqueness across both representations. Test transfers, mismatches and
   the ownerless archive exception against database-design.md line 110.
3. **DB01-R03 · P1 — Monetary precision** (103, 143–148). PostgreSQL
   silently stored 10.009 as 10.01 and accepted 0.51 minor units. The
   existing 0.001 test fails only because rounding gives zero. Validate
   scale before coercion, enforce exact monetary units and distinguish
   fractional intermediate values from whole minor-unit amounts. Test
   positive overprecision, fractional minor units and valid boundaries.
4. **DB01-R04 · P1 — Stale game writes succeed** (106–108). The token
   is never generated and the context does not advance it. Two successive
   updates using the same original version 1 both succeeded and returned
   version 1. Advance the version atomically on each game change and prove
   the second of two stale EF contexts gets a concurrency conflict.
5. **DB01-R05 · P2 — Invalid game settings** (31, 89–97). Three-character
   currency checks allow unsupported codes and positivity allows a ratio
   of 201, making a half buy-in worth 100.5 points. Enforce the approved
   USD/INR list for groups and games and positive even ratios within D085
   limits. Test odd, excessive and unsupported values (requirements lines
   39–40).
6. **DB01-R06 · P2 — Unrelated failures count as concurrency evidence**
   (`tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:311–314`).
   Any fault counts as a conflict, so one connection error plus one
   successful insert passes. Require PostgreSQL 23505 on the expected
   actor/key index, propagate other exceptions and fail on cancellation.

### Validation

Used a fresh `postgres:16-alpine` container with a random loopback port
and ephemeral credentials via POKER_TEST_DATABASE. Stopped and removed it
after testing. No existing database was targeted.

```powershell
dotnet restore Poker.slnx
dotnet format Poker.slnx --verify-no-changes
dotnet build Poker.slnx --configuration Release --no-restore
dotnet test Poker.slnx --configuration Release --no-build
python -m unittest discover -s tools/tests -p "test_*.py"
git diff --check
```

All passed. Release build had zero warnings and errors. All 13 .NET
tests (5 database, 8 API) and 22 Python tests passed. Git warned about
line endings. Ran the checked SQL twice via
`docker exec -i $id psql -q -v ON_ERROR_STOP=1 -U postgres` successfully,
then ran the synthetic R01–R04 probes in a rolled-back transaction.
R05 and R06 are inspection findings.

`npm.cmd --prefix contracts/typescript run check` failed locally.
`git ls-files --eol contracts/generated/*` showed LF in Git and CRLF
in the working tree. Generator stdout matched the Git index byte for byte
and matched the working copy after newline normalization. No API drift found.

### Decision and follow-up

**Not ready.** Retest DB01-R01 through DB01-R06 after separately approved
corrections. Validation only was authorized. No implementation changes,
publication or closure approved.

## 2026-12-17 — Codex revalidation

### Scope and acceptance

Retested the revised working tree at baseline `635ece7`, including migration
`20261217211737`, SQL, mappings, save validation and PostgreSQL tests.
AC-DB-01 failed ownership and precision probes. TC-DB-01 passed migration,
rollback and stale EF update checks. Two-group query isolation remains
unverified. Hosted CI and least-privilege runtime access were not tested.

### Findings and follow-up

- **DB01-R02 · P1 · Open.** Duplicate owner roles are blocked. However,
  `src/Poker.Infrastructure/Persistence/Migrations/20261217211737_Db01InitialBaseline.cs:372,420`
  skips the old group when the role stays unchanged and checks group
  membership only on group update. Created active A and B, added A's
  owner membership and changed its group and account to B's while keeping
  role 2. Commit succeeded with no owner membership for A. Even renaming
  A failed with P0001. Validate both groups at transaction completion,
  including inserts and moves, or derive ownership from a single source.
  Test valid creation and transfer as well as orphaning.
- **DB01-R03 · P1 · Open at the SQL boundary.** EF now rejects excess
  scale and uses a long for minor units. The same migration at lines 93
  and 203 still coerces numeric literals before constraints run. Direct
  inserts returned 10.01 for 10.009 and 1 for 0.51 minor units. Use a
  representation that checks original numeric scale and range before
  conversion, or restrict writes to a validated database interface.
  Add direct rejection tests for both literals.
- **DB01-R01 · P2 remaining test gap.** The original P1 defect is fixed.
  Both real mismatches failed with SQLSTATE 23503 on the expected composite
  keys. In `tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:378–385,403–413`
  the participant test mismatches both parents and the entry uses a
  nonexistent game. Either can fail on another constraint. Use two existing
  games, vary one relationship at a time, assert the constraint and verify
  scoped reads exclude the other group's rows.
- **DB01-R06 · P2 · Partially resolved.** The same test file at lines
  319–330 and 625–636 now rejects unrelated non-unique failures. Both tests
  accept any 23505. Assert the inner PostgresException.ConstraintName is
  `IX_financial_entries_ActorAccountId_IdempotencyKey` to exclude other
  uniqueness failures.
- **DB01-R04 resolved for tracked EF writes.** Two independently loaded
  game contexts produced the expected stale-write exception on the second
  save. Direct SQL writers still need to advance the version explicitly.
- **DB01-R05 resolved.** The database rejected ratios 201 and 1000002 and
  EUR on games and groups with SQLSTATE 23514.

### Validation

Repeated the six commands in the original validation block successfully.
Release build had zero warnings or errors. All 19 .NET tests (11 DB,
8 API) and 22 Python tests passed. Repeated the original psql command
with two consecutive applications of the revised SQL and the probes above.
Committed synthetic fixtures only in the new disposable PostgreSQL 16
container to verify commit-time behavior. Stopped and removed it afterward.

`npm.cmd --prefix contracts/typescript run check` again failed locally.
Generator output matched the Git index exactly and the working file after
CRLF normalization. No generated contract change was detected.

### Decision

**Not ready.** Resolve R02 and R03 and close the R01 and R06 test gaps.
Revalidation only was authorized. No corrections or task closure approved.

## 2026-12-17 — Second revalidation by Codex

### Scope and acceptance

Reviewed the working tree against `635ece7`, including the replacement
baseline migration `20261217213403`, SQL, EF mappings and revised tests.
AC-DB-01 and TC-DB-01 fail on ownership under concurrency and fractional
minor units. Migration, rollback and scoped relationship checks passed.

### Findings and follow-up

- **DB01-R02 · P1 · Open under concurrency.** The single-transaction owner
  move now fails as intended. In
  `src/Poker.Infrastructure/Persistence/Migrations/20261217213403_Db01InitialBaseline.cs:336–367`
  the deferred trigger reads owner counts without serializing related
  updates. Starting with an archived group with one owner, session A
  unarchived the group and ran `SET CONSTRAINTS ALL IMMEDIATE` inside its
  transaction. Session B deleted the owner and committed while it could
  still see the archived group. A committed. A fresh query counted one
  active group without an owner. Serialize membership and archive changes
  on the same group row before validation, locking both groups in stable
  order for moves. Add a two-session regression that checks committed state.
- **DB01-R03 · P1 · Open for minor units.** Buy-in 10.009 now fails with
  23514 on CK_games_buy_in. In the same migration at lines 195 and 205,
  PostgreSQL converts 0.51 to bigint 1 before the range check. Three
  inserts with valid references each returned 1.
  `tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:606–617` supplies
  nonexistent game and participant IDs and accepts any PostgresException,
  so a foreign-key error satisfies the test. Preserve the numeric input
  until a whole-unit and range check runs. Seed a valid game and participant,
  assert 23514 and the named amount constraint, and verify a valid control.
- **DB01-R01 resolved.** Tests now isolate both composite relationships,
  verify named 23503 failures and check a scoped read with two groups.
  Independent mismatches failed and a group-filtered query returned only
  its one participant among three seeded groups.
- **DB01-R06 resolved.** Both duplicate-key tests require 23505 on
  IX_financial_entries_ActorAccountId_IdempotencyKey and one success.
- **DB01-R04 and DB01-R05 remain resolved.** Stale EF updates and invalid
  settings passed regression tests. Direct SQL rejected ratio 201.

### Validation

Repeated the original six validation commands successfully. Release build
had zero warnings or errors. All 20 .NET tests (12 DB and 8 API) and 22
Python tests passed. Applied the revised SQL twice with the original
psql command. Used two independent `docker exec -i $id psql -qAt -v ON_ERROR_STOP=1 -U postgres`
sessions for the ownership interleaving above. Removed the disposable
PostgreSQL 16 container after testing. Hosted CI was not verified.

`npm.cmd --prefix contracts/typescript run check` failed locally. Generator
stdout matched the Git index byte for byte and the working file after
CRLF normalization. No TypeScript contract drift detected.

### Decision

**Not ready.** R02 and R03 remain open. Only revalidation was authorized.
No implementation changes or task closure approved.

## 2026-12-17 — Third revalidation by Codex

### Scope and acceptance

Retested the working tree against `635ece7`. Migration `20261217213403`
still contains both mechanisms identified above. AC-DB-01 and TC-DB-01
remain failed on ownership under concurrency and minor-unit precision.

### Findings and validation

- **DB01-R02 · P1 · Open.** Repeated the preceding two-session sequence.
  The delete committed successfully and the final query counted one
  active group without an owner. Serialize ownership and archive changes
  for the same group and test this interleaving.
- **DB01-R03 · P1 · Open.** All three inserts with valid references
  returned 1 for 0.51. The regression test still uses random parent IDs
  and accepts any PostgreSQL exception. Check whole units before conversion
  and verify the named constraint with valid parents.
- **R01, R04, R05 and R06 remain resolved.** Repeated the original six
  commands and the second revalidation's psql probes in a fresh disposable
  PostgreSQL 16 container. All 20 .NET and 22 Python tests passed, with
  no build warnings or errors. SQL replay, rollback, scoped reads and
  invalid relationship, buy-in and ratio checks passed. Container removed.
- `npm.cmd --prefix contracts/typescript run check` failed again. Output
  matched the Git index exactly and the working copy after CRLF normalization.
  Hosted CI was not verified.

### Decision

**Not ready.** No new findings. Only revalidation was authorized.
No corrections or task closure approved.

## 2026-12-17 — Fourth revalidation by Codex

### Scope and acceptance

Working tree against `635ece7`, replacement migration `20261217214623`,
SQL export, EF mappings and revised tests. AC-DB-01 and TC-DB-01 pass
the original Read Committed scenario and precision checks. The ownership
invariant still fails with a Repeatable Read membership transaction.

### Findings and follow-up

- **DB01-R02 · P1 · Partially resolved.** At
  `src/Poker.Infrastructure/Persistence/Migrations/20261217214623_Db01InitialBaseline.cs:338–393`,
  the advisory lock orders validation but cannot refresh a transaction's
  fixed snapshot. Reproduced twice in separate PostgreSQL 16 containers.
  Start with an archived group and one owner. A unarchives it, runs
  `SET CONSTRAINTS ALL IMMEDIATE` and stays open. B begins at Repeatable
  Read, deletes the owner and attempts commit. While B waits, commit A.
  Both commits succeed. A fresh session counts one active group without
  an owner. At Read Committed B fails and the count is zero. The final
  cleanup update in the orphaned fixture also hit the owner guard.
  Make ownership changes conflict on the group row or explicitly reject
  unsafe isolation for these writes. Test both schedules and assert final
  state from a fresh connection.
- **DB01-R03 resolved.** With valid references, 0.51 and 10.009 failed
  with 23514 on the correct minor-unit and buy-in constraints. Whole
  amounts of 100 persisted. The revised test checks the constraint names.
- **R01, R04, R05 and R06 remain resolved.** Scoped links, stale EF writes,
  settings and duplicate-key checks passed.

### Validation

Repeated all six original validation commands successfully. Release build
had no warnings or errors. All 21 .NET and 22 Python tests passed.
Repeated the second revalidation's psql commands with the schedules above.
Corrected a quoting error in the first manual amount probe and reran the
full SQL sequence on a fresh instance. SQL replay and EF rollback passed.
Both disposable containers were removed. Hosted CI remains unverified.

`npm.cmd --prefix contracts/typescript run check` failed on working-tree
line endings. Generated bytes matched the Git index and the working copy
after CRLF normalization.

### Decision

**Not ready.** Only R02 remains open. Revalidation alone was authorized.
No implementation changes or task closure approved.

## 2026-12-17 — Fifth revalidation by Codex

### Scope and acceptance

Retested the working tree against `635ece7`, including the revised migration
`20261217214623`, SQL export and new Repeatable Read test. AC-DB-01 and
TC-DB-01 still fail when the owner deletion commits first.

### Findings and follow-up

**DB01-R02 · P1 · Partially resolved.** In
`src/Poker.Infrastructure/Persistence/Migrations/20261217214623_Db01InitialBaseline.cs:346–380`,
the membership trigger locks the group row without changing its version.
The original unarchive-first sequence now leaves zero ownerless active
groups at both isolation levels. The reverse order still fails.

1. Start with an archived group and one owner. In A, begin Repeatable Read
   and read the owner count (one) to establish a snapshot.
2. In B, delete that owner and commit while the group is archived.
3. In A, unarchive the group and commit. Both commits succeeded. A fresh
   connection counted one active group without an owner. At Read Committed,
   A failed and the same query returned zero.

Make membership changes that affect ownership advance a shared group
version in the transaction, or reject unsupported isolation levels for
these writes. Add this order beside the unarchive-first test at
`tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:551` and assert
the final state from a separate connection.

### Validation

R01 and R03–R06 remain resolved. Repeated the original six commands.
Release build passed with zero warnings or errors. All 22 .NET and 22
Python tests passed. Replayed the SQL twice and repeated the prior psql
probes with both transaction orders. Migration, rollback, precision,
scoping and ratio checks passed. Removed the disposable PostgreSQL 16
container. Hosted CI was not verified.

`npm.cmd --prefix contracts/typescript run check` failed locally. Generator
output matched the Git index exactly and the working file after CRLF
normalization.

### Decision

**Not ready.** R02 remains open. Only revalidation was authorized.
No fixes or task closure approved.

## 2026-12-17 — Sixth revalidation by Codex

### Scope and acceptance

Working tree against `635ece7`, migration `20261217220410`, exported SQL,
owner version mapping and revised tests. Both orders of owner deletion
and unarchiving passed at Read Committed and Repeatable Read. AC-DB-01
and TC-DB-01 still fail for a concurrent membership move.

### Findings and follow-up

**DB01-R02 · P1 · Open for moves.** In
`src/Poker.Infrastructure/Persistence/Migrations/20261217220410_Db01InitialBaseline.cs:359–366`,
an UPDATE advances only the new group's OwnerVersion. The old group
loses an owner without changing its version.

1. Start with two archived groups, one owner in the source and none in
   the destination. A begins Repeatable Read and reads the source owner.
2. B changes that membership's GroupId to the destination and commits.
3. A unarchives the source and commits. Both sessions exited successfully.
   A fresh query found one active group without any owner.

Advance both distinct group versions in stable ID order on a move, or
reject reassignment if memberships must stay in their original group.
Retest both transaction orders with a fresh final-state query.

### Validation

Repeated the six original commands successfully. Release build had no
warnings or errors. All 25 .NET and 22 Python tests passed. Repeated the
prior psql checks in a fresh disposable PostgreSQL 16 container with
OwnerVersion initialized to 1. All four deletion schedules left zero
ownerless active groups. Only the separate move probe failed. SQL replay,
rollback, precision, scoped relationships, stale game writes, settings and
idempotency passed. R01 and R03–R06 remain resolved. Container removed.

`npm.cmd --prefix contracts/typescript run check` still failed locally.
Generated bytes matched the Git index and the working file after CRLF
normalization. Hosted CI was not verified.

### Decision

**Not ready.** Only revalidation was authorized. No implementation
changes or task closure approved.

## 2026-12-17 — Seventh revalidation by Codex

### Scope and acceptance

Retested the working tree against `635ece7`, including revised migration
`20261217220410`, SQL export and membership move tests. AC-DB-01 and
TC-DB-01 passed locally with independent concurrent probes. The M2 group
creation journey and hosted CI remain unverified.

### Findings and follow-up

- **DB01-R02 resolved.** Owner moves now advance both source and destination
  versions. Across deletion and movement, each operation order and both
  Read Committed and Repeatable Read, all eight overlapping schedules
  left zero active groups without owners. A fresh connection verified each
  outcome. R01 and R03–R06 remain resolved.
- **DB01-R07 · P2 · Open regression coverage gap.** At
  `tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:618–624,678–684`
  both branches commit before starting the second transaction. They cannot
  detect the stale snapshot from the sixth review. Keep two transactions
  open, establish the unarchive snapshot before the move commits and test
  the opposite order with the unarchive write pending. Verify the expected
  rejection and committed state from a fresh connection. Independent probes
  covered this gap for the reviewed revision.

### Validation

Repeated all six original commands successfully. Release build had zero
warnings or errors. All 29 .NET tests and 22 Python tests passed. Repeated
the preceding psql checks in a disposable PostgreSQL 16 container, replacing
deletion with a GroupId update for four additional schedules. Migration,
rollback, SQL replay, precision, scoping, settings and idempotency passed.
Removed the container.

`npm.cmd --prefix contracts/typescript run check` failed locally. Generator
stdout matched the Git index byte for byte and the working copy after CRLF
normalization. No contract drift detected.

### Decision

**Ready with caveats.** No remaining reproduced data integrity failure.
R07 and hosted evidence remain outstanding. Only revalidation was
authorized. No implementation changes or task closure approved.

## 2026-12-17 — Implementation correction pass

### Scope

Corrected R07 and the remaining owner-version, migration, EF reload,
concurrency-test and generated-file line-ending gaps within the approved
DB-01 correction pass.

### R07 and concurrency findings

- R07 now uses two live PostgreSQL transactions for move/unarchive schedules.
  Each transaction establishes an explicit Read Committed or Repeatable Read
  snapshot, and independent fresh-connection verification checks the final
  owner/archive state.
- The test matrix covers move-first and unarchive-first orders in both
  isolation levels. It accepts only owner-preserving states or explicit
  ownership, serialization, lock and timeout PostgreSQL failures.
- Owner membership moves update source and destination `OwnerVersion` values
  in stable UUID order. EF reloads affected tracked groups after membership
  writes so consecutive writes use fresh versions.
- Same-context consecutive moves and stale-context archive writes were added
  to verify database-generated version refresh and stale optimistic writes.
- Duplicate trigger drops were removed from migration Up/Down cleanup.

### Validation

- 31 .NET tests passed: 23 PostgreSQL/DB-01 scenarios and 8 API contract tests.
- 22 Python tests passed.
- Documentation validation and Compose configuration passed.
- Forced Release build had zero warnings and zero errors.
- OpenAPI generation/TypeScript `--check` passed.
- Generated contract and OpenAPI working copies are LF, matched by narrowly
  scoped `.gitattributes` rules.
- A disposable PostgreSQL 16 container applied the migration, rolled back to
  zero, reapplied, and replayed the idempotent SQL twice. Trigger counts
  confirmed one membership owner trigger and one group owner trigger.

### Decision

**In progress.** R07 and the remaining authorized DB-01 corrections pass
local implementation evidence. Hosted CI, M2 group journey and independent
review remain separately gated. No DB-01 completion or publication was
claimed.

## 2026-12-17 — Eighth independent revalidation by Codex

### Scope and acceptance

Working tree against `635ece7`, migration `20261217224408`, revised EF
tracking, ownership schedules, generated artifacts and documentation.
AC-DB-01 and TC-DB-01 passed locally with independent SQL probes.
R01–R06 remain resolved. Hosted DB-01 CI was not verified. The group
creation journey belongs to M2.

### Findings and follow-up

**DB01-R07 · P2 · Partially resolved, automation only.** Both transactions
now overlap. At `tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:635–689`
the move-first branch updates the group from the unarchive session before
awaiting the move commit. The deferred move trigger then waits on the
group lock held by that session. The test cannot release it until the
move commit returns. The helper at lines 1389–1403 accepts lock timeout.
Replaying that sequence with two psql connections and a two-second lock
timeout reproduced a canceled move and a successful unarchive in both
isolation levels. The original stale-snapshot case therefore remains
uncovered by this branch.

Keep both initial reads. Commit the move before issuing the unarchive
UPDATE, require the move to succeed, and verify the stale unarchive is
rejected or matches zero rows under the version predicate. Require the
source to remain archived and its owner to be in the destination. Fail
this branch on timeout. The independent schedule passed this ordering.

### Validation

- Repeated the original six commands. All 31 .NET and 22 Python tests
  passed. Restore, format, Release build and diff checks passed.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Poker.Infrastructure --startup-project src/Poker.Api --configuration Release --no-build`
  found no drift. With the same flags, `migrations script 0 Db01InitialBaseline --idempotent`
  matched the checked SQL after newline and outer whitespace normalization.
- Repeated the seventh review's eight independent PostgreSQL 16 schedules.
  Fresh queries found zero ownerless active groups in all eight. Migration,
  rollback, SQL replay, precision, isolation and stale-write checks passed.
  A second container isolated the R07 timeout. Both were removed.
- `docker compose --env-file .env.example config --quiet` and
  `npm.cmd --prefix contracts/typescript run check` passed. Both contract
  files now use LF. The prior TypeScript failure is resolved.

### Decision

**Ready with caveats.** No reproduced data integrity defect. R07 remains
an automated regression coverage gap. Revalidation only was authorized.
No implementation edits, publication or task closure approved.

## 2026-12-17 — R07 automation correction

### Scope

Replaced the R07 move/unarchive coverage with two live PostgreSQL transactions
that establish explicit Read Committed or Repeatable Read snapshots, perform
the move-first and unarchive-first sequences, commit or reject the applicable
transaction, and verify final owner/archive state with a fresh connection.

### Validation

- R07 theory passed 4/4 cases.
- Full .NET suite passed 31/31 tests.
- Python suite passed 22/22 tests.
- No `Task.Delay` synchronization remains in the R07 or shared-owner schedule.
- PostgreSQL error assertions reject unrelated exceptions.
- Hosted CI remains unverified; no branch push or pull request was created.

## 2026-12-18 — Hosted CI and completion evidence

### Scope

The corrected DB-01 implementation was committed as `68dc43c10a92301cb04ddc3bbd3243850839c0eb`
and published in [PR #4](https://github.com/vinaysaribala/poker-ai/pull/4).

### Validation

- `Repository quality` passed on hosted GitHub Actions.
- `Terraform static plan-only validation` passed on hosted GitHub Actions.
- PR #4 is mergeable and all reported status checks are successful.
- R07 stale-snapshot automation passed 4/4 local theory cases.
- The full local .NET suite passed 31/31 tests and Python suite passed 22/22 tests.
- Migration drift, documentation, Compose, TypeScript and local migration replay
  passed.

### Decision

**Complete locally and in hosted CI.** DB-01 acceptance and test evidence is
verified. Hosted CI is not a merge or deployment approval. The M2 group
creation journey and independent follow-up review remain separate gates.

## 2026-12-18 UTC — Independent DB-01 revalidation by Codex

### Scope and acceptance

Reviewed PR #4 at `e43802d` against `635ece7`. AC-DB-01 and TC-DB-01
passed for the database baseline. The group creation journey belongs to M2.

### Findings and follow-up

**DB01-R07 resolved.** Both connections establish their initial reads.
The move-first branch now requires the membership move to commit before
the stale unarchive statement runs. That statement must affect zero rows
or raise 40001 or P0001. The earlier lock timeout cannot satisfy this
check. A fresh context checks the committed ownership state. All four
theory cases passed. R01–R06 remain resolved. No new blocking findings.

### Validation

- Repeated the original validation commands and the eighth review's EF,
  Compose and TypeScript commands. Restore, format, Release build (zero
  warnings or errors), 31 .NET tests, 22 Python tests, Compose and
  TypeScript passed. No pending model changes. Generated SQL matched the
  export after newline and outer whitespace normalization.
- Replayed the SQL twice in a disposable PostgreSQL 16 container. All
  eight independent deletion and move schedules left zero ownerless
  active groups. Migration, rollback, relationship and precision checks
  passed. Removed the container.
- `git diff --check 635ece7...HEAD` passed. Verified the head and mergeable
  state with `gh pr view 4`. `gh pr checks 4 --watch --interval 5` confirmed
  [Repository quality](https://github.com/vinaysaribala/poker-ai/actions/runs/50201144627)
  and [Terraform static plan-only validation](https://github.com/vinaysaribala/poker-ai/actions/runs/50201144626)
  passed for this revision.

### Decision

**Ready.** No outstanding DB-01 findings. Revalidation only was authorized.
This review entry is local and was not part of the hosted checks.
