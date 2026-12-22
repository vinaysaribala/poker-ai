# GRP-01 validation

## 2026-12-21 — Codex

Reviewed the local working tree against 6403f49 for AC-GRP-01 and TC-GRP-01.
DB-01, API-01, AUTH-02 and UX-02 are recorded complete. This was a focused
acceptance check. Full independent diff review and hosted CI remain outstanding.

### Acceptance

- Passed locally — defaults, currency and zone validation, delegated settings
  access, player and undelegated organizer denial, stale versions, accountless
  profiles and preservation of existing game settings.
- Not verified — daylight-saving boundaries and live authenticated E2E.
  Applying defaults to new games belongs to GAME-01.

### Open findings

- **GRP01-R01 · P2** — `web/e2e/grp-01.spec.ts:17–31` substitutes identity
  and API responses. Token acquisition, API authorization and persistence
  through the browser remain unproven. The local environment lacks
  `VITE_POKER_API_SCOPE` required by `web/src/pages/GroupSettings.tsx:68`.
  Configure the registered scope and provider, then verify a synthetic
  authorized save, reload and read-only player view against the real API.
- **GRP01-R02 · P2** — `backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationApiTests.cs:750,823`
  checks zone identifiers and snapshot preservation. Incorrect local times
  around DST could pass. Verify group-local results for UTC instants on both
  sides of spring and autumn transitions using the persisted group zone.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 48/48
  outside the sandbox after 16 failures with Windows Event Log errors.
- `npm.cmd --prefix .\web run test` passed 63/63.
- `npm.cmd --prefix .\web run test:e2e -- grp-01.spec.ts ux-02.spec.ts`
  passed 10/10 on rerun using the existing test server after teardown stalled.
- `git diff --check` passed for tracked changes.

**Not ready.** Both required evidence gaps remain open. No fixes or task
closure approved. Progress and implementation unchanged.

## 2026-12-21 — Independent revalidation

### Scope

Independent code reviewer assessed the GRP-01 working tree against `6403f49`,
including group API, application, persistence, migrations, client and tests.
The reviewer reported no new significant findings. The local environment files
and their values were excluded.

### Acceptance and finding outcomes

- **GRP01-R01 · P2 · Open:** The user reported signing in with two test accounts,
  saving and reloading settings as the original group owner, and seeing that
  group as read-only with the second account. A local database fixture granted
  the second account player membership; it did not link a profile. This is
  useful live-flow evidence, but the reviewer did not personally observe the
  browser/provider journey. An organizer-role save, player-visible default and
  server rejection of a player write in that journey were not independently
  verified. The fixture does not test invitation or profile linking, which are
  outside GRP-01. The Playwright group journey still substitutes identity and
  API responses.
- **GRP01-R02 · P2 · Resolved for the identified server-side evidence gap:**
  `GroupAuthorizationApiTests.cs:830` now persists a group zone and UTC game
  instants, then checks exact local times and offsets immediately across both
  2026 New York DST transitions. The test validates persisted values and .NET
  conversion; it does not exercise a product game-time display, which is not
  implemented in this task.
- **AC-GRP-01 / TC-GRP-01:** Automated settings validation, role enforcement,
  persistence and the stated DST boundary test passed. The independent
  authenticated browser-to-API evidence above remains outstanding. Applying
  defaults to new games belongs to GAME-01.

### Validation

- Independent reviewer: `dotnet test .\backend\Poker.slnx -c Release --no-restore`
  passed 49/49 using synthetic JWTs and disposable PostgreSQL databases.
- Revalidation: `dotnet test .\backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~GroupAuthorizationApiTests"` passed 7/7.
- `npm.cmd --prefix .\web run test -- GroupSettings authClient` passed 26/26.
- `npm.cmd --prefix .\web run typecheck` passed.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project .\backend\src\Poker.Infrastructure\Poker.Infrastructure.csproj --startup-project .\backend\src\Poker.Api\Poker.Api.csproj --configuration Release --no-build` passed.
- `git diff --check` passed for tracked changes. Hosted CI and production behavior
  were not verified.

**Not ready.** GRP01-R01 remains open pending independently verified live
browser-to-API evidence. This review does not authorize fixes or task completion.

## 2026-12-21 — Codex follow-up revalidation

Rechecked AC-GRP-01 and TC-GRP-01 in the working tree based on `6403f49`.

- **GRP01-R01 · P2 · Open for live E2E evidence.** The web API scope and
  API authority, issuer and audience are now populated locally. The earlier
  two-account report supports an owner save, reload and read-only player
  view. It does not record which changed default the player saw.
  `web/e2e/grp-01.spec.ts:17–31` still replaces authentication and HTTP
  responses. No live authenticated journey was independently observed in
  this run. Capture the changed value after reload and in the second
  account's read-only view through the real API. Delegated organizer success
  and player rejection are covered separately by HTTP integration tests.
- **GRP01-R02 · Resolved.** The passing test at
  `backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationApiTests.cs:831`
  covers four persisted UTC instants across both New York transitions.
  This verifies conversion and offsets. Future game display is outside this check.
- Settings validation, role enforcement, persistence and stale writes passed.
  No new findings. Hosted CI was not checked.

### Commands

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 49/49.
- `npm.cmd --prefix .\web run test` passed 63/63.
- `npm.cmd --prefix .\web run test:e2e -- grp-01.spec.ts ux-02.spec.ts`
  passed 10/10 after retrying separately following a Vite command lock.
- `git diff --check` passed for tracked changes.

**Not ready.** Live cross-account verification remains incomplete. No fixes
or completion were authorized. Implementation and progress are unchanged.

## 2026-12-21 — Manual-evidence revalidation

### Scope and acceptance

Revalidated the working tree against `6403f49` and the GRP-01 task matrix.
The user explicitly confirmed a live authenticated browser-to-real-API
journey: the group owner saved settings, the values persisted after refresh,
and a second account with the Player role saw the exact updated values but
could not edit them. This is user-attested evidence, not a reviewer-observed
run. The player's membership was seeded in a disposable local database; no
accountless profile was linked and invitations were not tested.

- **GRP01-R01 · Resolved:** The reported live authorized save, reload and
  read-only player view satisfy the original finding.
- **GRP01-R02 · Resolved:** The previously reviewed persisted-zone and UTC
  boundary test remains in place. It does not test a future game-time display.
- **GRP01-R03 · P2 · Open:** The task matrix at
  `docs/roadmap/implementation-backlog.md:960` requires an end-to-end journey
  in which an authorized organizer changes settings and a player sees the
  default. The live journey used an Owner, not a delegated Organizer.
  `web/e2e/grp-01.spec.ts:17` replaces identity and API responses, while
  `backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationApiTests.cs:763`
  tests delegated-organizer authorization separately. These checks do not
  establish the exact organizer-to-player browser-to-real-API journey. Verify
  that journey with a synthetic delegated Organizer and Player.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 49/49.
- `npm.cmd --prefix .\web run test` passed 63/63.
- `python tools\check_docs.py` passed before this record update.
- `git diff --check` passed for tracked changes.
- The independent reviewer reassessed the user-attested evidence and confirmed
  the distinction between the resolved original finding and the outstanding
  organizer E2E criterion. Hosted CI and production behavior were not verified.

**Not ready for completion.** GRP01-R03 remains open. This revalidation does
not authorize implementation changes, a status update, commit or push.

## 2026-12-21 — Manual revalidation of GRP01-R03

**GRP01-R03 · Resolved.** The user confirmed that they revalidated R03
and it worked as expected. This covers the live browser-to-API journey in
the [GRP-01 test matrix](../roadmap/implementation-backlog.md#L960) where a
delegated Organizer changes a setting and a Player sees the correct default.
Codex recorded the user's result against the working tree based on `6403f49`.
The reviewer did not independently observe the journey or rerun the suites
during this evidence update.

**Ready with caveats.** R01 and R02 remain resolved. All three findings
are closed. Hosted CI remains unverified. Task status is unchanged.

## 2026-12-21 — Completion revalidation

The independent reviewer reassessed the user-attested live browser-to-API
journey: a distinct delegated Organizer saved and reloaded a setting, and a
Player saw the updated value read-only. This satisfies GRP01-R03 and the
organizer-to-player task-matrix journey. GRP01-R01 and GRP01-R02 remain
resolved. The reviewer did not personally observe the live journey. Organizer
and Player memberships were seeded in disposable local PostgreSQL; this is
not evidence for invitation or account/profile linking.

### Acceptance and validation

- **AC-GRP-01:** Settings validation, persistence and authorized-role
  enforcement passed locally, supported by HTTP integration tests and the
  user-attested browser journey.
- **TC-GRP-01:** Role, validation and persisted-zone DST boundary tests passed.
  The user-attested live organizer-to-player journey complements the synthetic
  browser tests. Game-local time rendering is not implemented and was not tested.
- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 49/49.
- `npm.cmd --prefix .\web run test` passed 63/63; `run typecheck`, `run lint`
  and `run build` passed. The build reported a greater-than-500-kB chunk warning.
- GRP-01 and UX-02 Playwright tests passed 10/10 using a session-only
  configuration targeting the existing local Vite server. The normal command
  initially could not start another Vite server because that server was already
  running. The tests use synthetic responses and do not independently observe
  the user's provider journey.
- `npm.cmd --prefix .\contracts\typescript run check` and the EF pending-model
  check passed. `git diff --check` passed for tracked changes.

**Ready with caveats for local completion.** Hosted CI and production behavior
remain unverified. Invitation/profile linking and new-game application of
defaults are separate tasks; no deployment or production readiness is implied.
