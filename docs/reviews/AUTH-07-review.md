# AUTH-07 independent validation

## 2026-12-29 — Codex

**Scope.** Working tree on `feat/auth-07-profile-access` against `c4866cf`.
Reviewed the local D148 task card, design, progress, changed authorization,
ledger queries, invitations, web controls and tests. AUTH-02, GRP-01, GAME-01,
REAL-01 and AUTH-06 have recorded local prerequisite evidence. Live providers,
deployment and future game sections are outside this review.

### Findings

- **AUTH07-R01 · P1 · Open — No working profile claim.**
  `backend/src/Poker.Infrastructure/Persistence/InvitationStore.cs:149,230`
  returns Unavailable on legacy claim submission and approval.
  `web/src/pages/Invitations.tsx:56` offers membership only. No replacement
  contact store, proof flow or owner claim transaction is present. Neither
  email nor mobile can link a new Player to existing game history. Keep
  the legacy denial and implement the separate AUTH-06 flow with synthetic
  contact verification, owner-only decisions and atomic, audited linking.
  Exercise mismatches, ambiguity, replay, contact edits and concurrent decisions.
- **AUTH07-R02 · P1 · Open — Group events disclose unrelated games.**
  `backend/src/Poker.Api/Realtime/GameRealtimeHub.cs:14–36` accepts group
  membership. `RealtimeSubscriptionCoordinator.cs:258–266` sends the full
  change to every group subscriber before checking game subscriptions.
  `backend/src/Poker.Infrastructure/Persistence/GameStore.cs:84–89` records
  the game ID and version. A Player in game A can receive game B metadata.
  Filter by current resource authorization before delivery and invalidate
  subscriptions and cached data on loss of access. Test unrelated games,
  revocation during delivery and reconnect. This finding is from code inspection.
- **AUTH07-R03 · P2 · Open — Browser regression still exercises retired controls.**
  `web/e2e/auth-03.spec.ts:93–111` expects the profile picker and manager
  checkbox removed from `web/src/pages/InvitationManager.tsx:70–84`.
  Both browser projects fail at line 93. Preserve membership-only coverage,
  assert legacy claims cannot be approved and exercise the new owner flow
  separately on desktop and phone.
- **AUTH07-R04 · P2 · Open — Upgrade and rollback remain unspecified in code.**
  `backend/src/Poker.Application/Groups/GroupService.cs:69` rejects old modes
  while `backend/src/Poker.Infrastructure/Persistence/GroupStore.cs:203,212`
  reads stored values and updates them on settings save. Existing groups can
  still return modes the API rejects. No versioned transition covers those
  rows or retained legacy claims. Provide a tested upgrade and safe rollback
  preserving history, accepted links and membership-only requests without
  restoring Player writes or unverified approvals.

### Acceptance and validation

**AC-AUTH-07 — Failed.** Participating reads and Player write denials have
partial coverage. Claim linking and realtime isolation fail R01 and R02.
**TC-AUTH-07 — Failed.** Browser regressions failed. The two-group proof
matrix, migration, replacement API contracts, cache eviction and realtime
race evidence remain unverified.

- `dotnet test backend/Poker.slnx --no-restore -c Release --verbosity quiet`
  initially reported 81 failures. A focused rerun exposed Windows event log
  access denial. With logging access, `dotnet test backend/Poker.slnx --no-build -c Release`
  passed 185/185.
- `npm.cmd --prefix web run test` passed 112/112.
  `npm.cmd --prefix web run typecheck` passed.
- `npm.cmd --prefix web run test:e2e -- auth-03.spec.ts --reporter=list --timeout=15000`
  failed 2/2. The full browser suite and hosted CI were not run.
- `python tools/check_docs.py` passed 99 documents before this entry.
  `git diff --check` passed with line-ending warnings.

**Decision — Not ready.** Revalidate R01–R04 after separately approved fixes.
No implementation, status change or publication authorized by validation.

## 2026-12-29 — Independent revalidation

**Scope.** An independent code-review agent inspected the current uncommitted
`feat/auth-07-profile-access` working tree against `c4866cf`, the four findings,
the task card and the AUTH-06 design. No application code was changed. The user
reports applying the migration to the local synthetic database; this review did
not independently verify that database.

### Finding outcomes

- **AUTH07-R01 · P1 · Verification pending.** A replacement claim and synthetic
  proof flow is present. The reviewer inspected it but did not execute the
  proof, matching, decision, concurrency or privacy scenarios; resolution and
  acceptance remain unverified.
- **AUTH07-R02 · P1 · Still open — participation-loss cache race.**
  `backend/src/Poker.Api/Realtime/RealtimeSubscriptionCoordinator.cs:395`
  detects loss by comparing previously recorded visibility with current
  visibility. If participation is added and removed before delayed outbox
  events are delivered, neither snapshot need include the game. A REST
  refresh between those changes can nonetheless cache it in
  `web/src/pages/ImmediateGame.tsx:225`; both game events can then be withheld
  without clearing the stale cache. Coordinate authorization invalidation with
  cached reads or conservatively invalidate on participation changes.
- **AUTH07-R03 · P2 · Verification pending.** The browser journeys have been
  updated, but this revalidation did not run them.
- **AUTH07-R04 · P2 · Still open — rollback removes the mixed-version guards.**
  `backend/src/Poker.Infrastructure/Persistence/Migrations/20261229174958_Auth07ProfileClaims.cs:147`
  drops the triggers that prevent legacy Player entry modes and unverified
  claim approvals. Once the permitted downgrade finishes, an older API can set
  a Player entry mode or create and approve a legacy profile claim. The
  migration test at `backend/tests/Poker.Api.IntegrationTests/Db01MigrationTests.cs:170`
  demonstrates that a legacy mode can be written after downgrade. Preserve
  compatible safeguards or make the unsafe downgrade fail closed.

### Acceptance and validation

**AC-AUTH-07 and TC-AUTH-07:** Not verified; the R02 cache race and R04
rollback behavior remain actionable blockers. No tests, migrations, database
queries, hosted CI or manual journeys were run in this revalidation. Earlier
test results remain historical evidence, not independently reproduced results.

**Decision — Not ready.** R02 and R04 remain open; R01 and R03 require runtime
verification. Corrections, migration operations and publication require
separate approval.

## 2026-12-29 — Independent revalidation, follow-up

**Scope.** The independent source review of the uncommitted
`feat/auth-07-profile-access` tree against `c4866cf` was supplemented by direct
inspection and the checks below. The application database was not migrated.
Browser tests use synthetic, mocked API responses rather than a live provider.

### Finding outcomes

- **AUTH07-R01 · P1 · Resolved for the reported missing flow.** The replacement
  flow exists. Passing integration tests exercise separate email and mobile
  proofs, Owner approval, history, competing decisions, stale contacts,
  group isolation and replay. A live manual journey and the full acceptance
  matrix remain separate evidence.
- **AUTH07-R02 · P1 · Resolved for the reported disclosure and delayed-event
  race under successful delivery.** Participant removal records an
  account-targeted membership event (`backend/src/Poker.Infrastructure/Persistence/GameStore.cs:325`);
  the coordinator evicts the affected Player even when the previous visibility
  snapshot missed the game (`backend/src/Poker.Api/Realtime/RealtimeSubscriptionCoordinator.cs:310`).
  The passing delayed add/read/remove regression covers the scenario in the
  prior entry and unrelated Player isolation. The earlier conclusion that no
  such invalidation occurred overlooked this targeted event. Add/remove/add
  and notification failure remain separate cases; see R05.
- **AUTH07-R03 · P2 · Resolved.** The updated membership and owner-approved
  claim browser journey passed on desktop and phone against mocked APIs.
- **AUTH07-R04 · P2 · Resolved for current rebuilt migration tooling.**
  `backend/src/Poker.Infrastructure/Persistence/Migrations/20261229174958_Auth07ProfileClaims.cs:128`
  rejects downgrade unconditionally. Passing disposable-database tests verify
  empty and populated cases, retained data and active legacy guards. An older
  binary containing the previous unsafe `Down` is not protected by this change.

### New finding

- **AUTH07-R05 · P1 · Open — Failed revocation notification can leave cached
  game data visible.** `backend/src/Poker.Api/Realtime/RealtimeSubscriptionCoordinator.cs:210`
  removes the affected subscriptions before sending `AccessChanged`, and
  `TryCleanupAsync` at line 251 logs and suppresses send failures. The
  dispatcher then removes the targeted outbox event
  (`backend/src/Poker.Api/Realtime/RealtimeOutboxDispatcher.cs:49`).
  The existing synthetic transport-failure test
  (`backend/tests/Poker.Api.IntegrationTests/RealtimeSubscriptionCoordinatorTests.cs:110`)
  demonstrates that one notification can fail while processing succeeds.
  If that client remains connected, it receives neither the revocation nor
  later updates; its cached game data can remain visible despite lost access
  (`web/src/pages/ImmediateGame.tsx:269`). Ensure a failed notification cannot
  be acknowledged without reliable invalidation or a fail-closed client
  disconnection, and test the targeted outbox path and client cache behavior.

### Acceptance and validation

**AC-AUTH-07 — Failed:** R05 leaves cached access potentially unrevoked.
**TC-AUTH-07 — Not fully verified:** automated checks passed, but the
notification-failure path, add/remove/add race and live synthetic manual
journey are not verified end to end. Timing-based enumeration protections,
live providers, hosted CI and deployment are also unverified.

- `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj --no-restore`:
  206 passed, including disposable PostgreSQL migration, claim and realtime tests.
- `npm --prefix web run typecheck`: passed.
- `npm --prefix web run test -- --maxWorkers=2`: 117 passed.
- `npm --prefix web run test:e2e -- auth-03.spec.ts`: 2 passed, using mocked APIs.
- `git --no-pager diff --check`: passed for tracked changes, with line-ending warnings.

**Decision — Not ready.** Fixing R05 requires separate explicit approval.
No application code, progress status, migration, commit or deployment was
changed by this revalidation.

## 2026-12-29 — AUTH-07 revalidation after the revocation fix

**Scope.** Codex reviewed the working tree on `feat/auth-07-profile-access`
against `main` at `c4866cf`. R01–R04 retain their prior scoped resolutions.
This pass focused on R05, claim privacy and regression evidence.

### Findings

- **AUTH07-R06 · P1 · Open — Claim throttling reveals match state.**
  `backend/src/Poker.Infrastructure/Persistence/InvitationStore.Claims.cs:140–142`
  counts every recent row for the account. Lines 184–185 and 215–221 create
  an additional Pending row only for a verified match. Two otherwise equal
  challenge histories therefore reach the externally visible 409 limit at
  different times. This also breaks the six-challenge allowance documented
  in `docs/local-development.md:99`. Count actual challenge issuances
  independently of matching and later state changes. Compare the response
  sequences for matched and unmatched synthetic contacts through the limit,
  including a superseded decision. This is a code finding. The current
  unknown-contact test at `ProfileClaimTests.cs:212` does not test this boundary.
- **AUTH07-R07 · P2 · Open — UX-02 fixtures lose their selected group.**
  `web/e2e/ux-02.spec.ts:44,202` mocks authentication and REST but leaves
  realtime startup unhandled. Startup failure clears access at
  `web/src/realtime/realtimeClient.ts:118–125` and deselects the group at
  `web/src/pages/ImmediateGame.tsx:283`. Both scenarios on desktop and phone
  showed the interruption alert and timed out waiting for Create immediate
  game. Supply a connected realtime fixture as in `web/e2e/ux-04.spec.ts:26`
  for these scenarios. Preserve the fail-closed behavior and its separate tests.
- **AUTH07-R05 · P1 · Resolved for the reported failure.**
  `backend/src/Poker.Api/Realtime/RealtimeSubscriptionCoordinator.cs:238–289`
  aborts on failed notification and propagates a double failure for retry.
  Pending eviction blocks renewed access. The PostgreSQL outbox retry test at
  `backend/tests/Poker.Api.IntegrationTests/RealtimeApiTests.cs:301` passed,
  as did coordinator abort tests and web cache invalidation tests for
  interruption, stale refreshes and close.

### Acceptance and validation

**AC-AUTH-07 — Partial.** Local proof, owner approval, scoped reads, denied
writes and revocation have passing coverage. Contact privacy fails R06.
**TC-AUTH-07 — Failed.** R07 blocks the full browser regression suite.

- `dotnet test backend/Poker.slnx -c Release --no-restore` with a dynamic
  loopback port passed 209/209.
- `npm.cmd --prefix web run typecheck` and
  `npm.cmd --prefix contracts/typescript run check` passed.
- `npm.cmd --prefix web run test -- --maxWorkers=2` passed 120/120.
- `npm.cmd --prefix web run test:e2e -- --workers=2 --reporter=list` passed
  30/34. All four failures were the two UX-02 cases above. The mocked
  invitation and claim journey passed on both devices.
- `python tools/check_docs.py` passed 100 files. `git diff main --check`
  passed for tracked changes.
- Not verified here: live two-account manual acceptance, a distinct
  add/remove/add race, timing equivalence, hosted CI or production services.

**Decision — Not ready.** R06 and R07 require separate approval for fixes.
This pass changed only the review record.

## 2026-12-29 — Codex revalidation of R06 and R07

**Scope.** Reviewed the working tree on `feat/auth-07-profile-access` against
`main` at `c4866cf`, including the untracked claim store, migration and tests.
R01–R05 retain their prior scoped resolutions. No new findings.

### Findings

- **AUTH07-R06 · P1 · Resolved.** The count at
  `backend/src/Poker.Infrastructure/Persistence/InvitationStore.Claims.cs:140–143`
  now includes only issued challenges. Migration
  `20261229213519_Auth07ClaimIssuanceKind` backfills the type and prevents
  subsequent changes. The regressions in
  `backend/tests/Poker.Api.IntegrationTests/ProfileClaimTests.cs:229,272`
  verified identical limits for matched and unmatched contacts including
  superseded decisions, expiry of the rate window and concurrent starts.
  Read-only checks on local `poker_ai` confirmed the migration history,
  non-null IsChallenge column and enabled issuance trigger.
- **AUTH07-R07 · P2 · Resolved.** The two signed-in scenarios in
  `web/e2e/ux-02.spec.ts:11,52,211` explicitly simulate a connected realtime
  session. Both passed on desktop and phone. Production disconnect handling
  remains separate and its unit tests passed.

### Acceptance and checks

- **AC-AUTH-07 — Passed for automated local synthetic coverage.** Claims,
  owner decisions, group isolation, participating-game reads, denied writes
  and revocation passed their covered scenarios.
- **TC-AUTH-07 — Automated regression suite passed.** No new live manual
  evidence was supplied. The browser journeys use fixtures. An exact
  add/remove/add interleaving and timing equivalence remain unverified.
- `dotnet test backend/Poker.slnx -c Release --no-restore` using dynamic
  loopback ports passed 213/213.
- `npm.cmd --prefix web run test -- --maxWorkers=2` passed 120/120.
  `npm.cmd --prefix web run test:e2e -- --workers=2 --reporter=list`
  passed 34/34.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` (100 files) and `git diff main --check` passed.

**Decision — Ready with caveats.** No open review findings. Live two-account
synthetic validation remains outstanding before closure. Hosted CI and live
provider delivery were not verified. No fixes, task closure or publication
were performed.

## 2026-12-29 — Independent manual acceptance

The user confirmed that they independently verified all AUTH-07 test cases
and that all passed. This supplies the outstanding manual evidence for the
local synthetic scope. The preceding automated revalidation resolved R01–R07.
AC-AUTH-07 and TC-AUTH-07 are accepted locally. The user supplied an overall
result without individual traces. Hosted CI, multi-instance delivery and
live providers remain separate from this acceptance.
