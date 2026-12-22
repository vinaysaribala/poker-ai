# GAME-01 validation

## 2026-12-22 — Codex

Local working tree based on `40d6d0a`. DB-01, API-01, AUTH-02 and GRP-01
have local completion evidence. Scope covers immediate games, roster, settings
snapshots and authorization. Financial settlement is outside this check.

### Acceptance

- **AC-GAME-01 failed.** Repeated start is accepted. Creation copies currency,
  time zone, amount and points at GameStore.cs:65–68. The owner test checks
  initial currency and amount. A full create, change group defaults and reread
  comparison of all four fields was not verified.
- **TC-GAME-01 partially passed.** Owner creation and end, player creation
  denial, unknown operation and stale writes passed. The browser regression
  suite failed. The authorized lifecycle journey and role matrix remain unverified.

### Open findings

1. **GAME01-R01 · P1 — Stale group and session data.**
   `web/src/pages/ImmediateGame.tsx:91–105,116–130,215–229` retains games and
   profiles when the session disappears or the selected group changes. If the
   second request fails, the first group's roster remains visible under the new
   selection. The heading also uses a separate shell group name. Clear scoped
   state immediately, derive the heading from the selected group and discard
   late reads and writes. Test switching groups with a failed load and sign-out.
2. **GAME01-R02 · P1 — Repeated start creates false history.**
   `backend/src/Poker.Infrastructure/Persistence/GameStore.cs:69–71,126–129,161–162`
   creates an active game, accepts start only while active and advances the
   version and audit log without changing state. Define one start boundary
   and reject duplicate starts without writes. Test with a current version.
3. **GAME01-R03 · P2 — Host management incomplete (D130).**
   `GameStore.cs:88,211–223` sets a host only on explicit creation or addition.
   `web/src/pages/ImmediateGame.tsx:191,303–316` ignores a selected host
   different from the new participant. Existing participants cannot be
   designated or cleared independently. Default a participating creator
   appropriately and support changing or clearing the host on the roster.
4. **GAME01-R04 · P2 — Wrong calendar date (D078).**
   `web/src/pages/ImmediateGame.tsx:246–249` uses the browser zone for the
   start date. Use the game's saved zone and test a UTC instant spanning
   different local dates on the device and in the group.
5. **GAME01-R05 · P2 — Web regression and missing lifecycle journey.**
   `web/src/App.test.tsx:42,300` and `web/e2e/ux-02.spec.ts:28,83` still
   target the removed Review open game control. Preserve keyboard, dialog and
   viewport checks on the new flow. Add authorized creation, roster changes,
   start and end against a disposable API with synthetic identities.
6. **GAME01-R06 · P2 — Incomplete API coverage.**
   `backend/tests/Poker.Api.IntegrationTests/GameLifecycleApiTests.cs:136–183`
   uses stale versions for participant addition and archive. These checks
   cannot establish rejection of invalid transitions with a current version.
   Cover successful add/remove, delegated and denied organizers, cross-group
   access, archived writes, restore, reopen and snapshot stability.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` initially
  encountered 34 failures with PostgreSQL unavailable. The same command with
  POKER_TEST_DATABASE pointing to disposable PostgreSQL 16 passed 50/50.
  The temporary container was stopped and auto-removed.
- `npm.cmd --prefix .\web run test` failed 5/63 in App.test.tsx, 58 passed.
- `npm.cmd --prefix .\web run test:e2e -- ux-02.spec.ts --max-failures=2 --timeout=15000`
  failed two viewport checks waiting for Review open game. Two interrupted,
  four did not run.
- `git diff --check` passed for tracked changes. Hosted CI was not verified.

**Not ready.** R01–R06 remain open. No fixes or completion authorized.

## Approved finding fixes — 2026-12-22

- **GAME01-R01 — Fixed in implementation; stale-read test not added.** Session
  and group effects now clear scoped games/profiles immediately, generation guards
  discard late reads/writes, and the heading uses the selected group.
- **GAME01-R02 — Fixed and tested.** Repeated `start` returns a validation error
  without advancing version or audit history.
- **GAME01-R03 — Fixed and tested.** Creation defaults the host to a linked
  participating creator profile; a host endpoint can set or clear the host, and
  the roster exposes set/clear host actions.
- **GAME01-R04 — Fixed and tested.** The UI formats the start instant using
  `game.timeZoneId`; a unit assertion covers UTC versus Los Angeles across year.
- **GAME01-R05 — Fixed and tested.** Removed stale review-open assertions and
  updated unit/E2E checks for server-backed controls. Playwright passed 8/8
  across desktop and phone viewports.
- **GAME01-R06 — Fixed and tested.** Expanded integration coverage includes
  successful add/remove, host set/clear, duplicate start, player denial,
  cross-group denial, archived write rejection, reopen/archive/restore and
  historical snapshot stability.

## 2026-12-22 — Codex independent revalidation

Working tree based on `40d6d0a`. Rechecked AC-GAME-01 and TC-GAME-01.
Lifecycle and historical settings checks passed for the exercised cases.
The authorized browser journey and complete role matrix remain unverified.

- **GAME01-R01 · Resolved by inspection for stale data.** ImmediateGame.tsx
  clears scoped records on group and session changes and guards late responses.
  Failed-load and sign-out regression tests are still absent. See R07.
- **GAME01-R02 · Resolved.** GameStore.cs:130 rejects start before writes.
  The integration test rejects duplicate start and reuses the current version.
- **GAME01-R03 · P2 · Partially resolved.** Creator fallback and roster
  set/clear actions exist. At `web/src/pages/ImmediateGame.tsx:226,382–390`
  the add form still offers every profile as host but sends only whether the
  selection equals the new player. Adding B with A selected silently ignores
  A. Offer a checkbox for the new player and use roster actions for others,
  or persist the selected host. Cover mismatched selections.
- **GAME01-R04 · Resolved.** The saved zone drives date formatting. The
  UTC versus Los Angeles year-boundary test passed.
- **GAME01-R05 · P2 · Partially resolved.** Regression checks pass.
  `web/e2e/ux-02.spec.ts:11–74` checks navigation, focus, accessibility
  and width. Add a signed-in synthetic browser journey through creation
  (immediate start), roster changes, end confirmation and persisted state.
- **GAME01-R06 · P2 · Partially resolved.** GameLifecycleApiTests.cs:162–300
  verifies roster changes, owner lifecycle, player denial, cross-group
  isolation, archived write rejection and all four snapshot fields.
  Lines 130 and 214 exercise one default organizer adding a participant.
  Verify the same protected operation with and without delegated permission
  and assert the restored state, beyond the HTTP status at line 300.
- **GAME01-R07 · P2 · Open.** `web/src/pages/ImmediateGame.tsx:164–175,270–278`
  increments the generation on group change but only the original generation
  can clear busy. An in-memory Playwright probe with synthetic auth and HTTP
  responses held Alpha's create request, selected Beta, returned 409 and
  waited for network idle. Beta was displayed with Create still disabled.
  Reset pending state when changing scope and keep late completions isolated.
  Test switching during a write and starting a new operation in Beta.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 50/50
  using disposable PostgreSQL 16. Container stopped and removed.
- `npm.cmd --prefix .\web run test` passed 61/61.
- `npm.cmd --prefix .\web run test:e2e -- ux-02.spec.ts` passed 8/8.
- `npm.cmd --prefix .\web run typecheck` passed.
- `npm.cmd --prefix .\web run lint` exited successfully with Fast Refresh
  and state-in-effect warnings at ImmediateGame.tsx:61,142.
- `git diff --check` passed for tracked changes. Hosted CI unverified.

**Not ready.** R03, R05, R06 and R07 remain open. No additional fixes or
task closure authorized.

## 2026-12-22 — Approved follow-up fixes

- **GAME01-R03 — Fixed.** The add form now exposes an explicit
  “Make this participant the host” checkbox. It sends `isHost` for the selected
  new profile, while existing roster entries use set/clear host actions.
- **GAME01-R05 — Fixed.** A signed-in synthetic Playwright journey covers create,
  adding Alex as host, adding Sam, confirmed end, final state and reload persistence.
- **GAME01-R06 — Fixed.** Integration coverage distinguishes an organizer with
  explicit `AddPlayersToGames` permission from an organizer with `None`, verifies
  the denied and allowed HTTP outcomes, and asserts restore returns Active with
  the original snapshot.
- **GAME01-R07 — Fixed.** Group scope changes reset busy/dialog/draft state.
  Late completions are generation-guarded, and Playwright verifies a held Alpha
  request cannot keep Beta's create operation disabled.

## 2026-12-22 — Codex follow-up revalidation

Working tree based on `40d6d0a`. Rechecked the four follow-up fixes against
AC-GAME-01 and TC-GAME-01. R01, R02 and R04 remain resolved.

- **GAME01-R03 resolved.** ImmediateGame.tsx:232,388–395 sends the checkbox
  value for the selected participant. Existing participants have separate
  host actions. The synthetic journey selects the checkbox and API tests
  exercise setting and clearing the host.
- **GAME01-R05 partially resolved.** The desktop and phone journeys at
  web/e2e/ux-02.spec.ts:44–152 exercise immediate creation, adding two
  participants, confirming end and reloading the finalized view. Lines
  45–128 supply both the identity and the API responses. Reload reads the
  test's in-memory game. The original browser-to-disposable-API check
  remains unverified. Exercise the same flow with an authorized test
  identity against the real local API and verify roster and state on reload.
- **GAME01-R06 resolved.** GameLifecycleApiTests.cs:143–151,242–252
  exercises denied and permitted organizers on participant addition.
  Lines 289–295 verify all four settings after a group edit. Lines 334–337
  verify Active, UTC and the original buy-in after restore. The suite also
  passed duplicate-start, stale-version, cross-group and archived-write checks.
- **GAME01-R07 resolved.** ImmediateGame.tsx resets busy on scope changes.
  The new Playwright test created a Beta game while Alpha was pending.
  The original standalone Playwright probe also confirmed Beta's Create
  button remained enabled after Alpha returned 409 and requests settled.

### Commands and results

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 50/50
  on disposable PostgreSQL 16. The container was stopped and removed.
- `npm.cmd --prefix .\web run test` passed 61/61.
- `npm.cmd --prefix .\web run test:e2e -- ux-02.spec.ts` passed 12/12.
- `npm.cmd --prefix .\web run typecheck` passed.
- `npm.cmd --prefix .\web run lint` exited successfully with two warnings
  in ImmediateGame.tsx at lines 63 and 146 (Fast Refresh and state in effect).
- `git diff --check` passed for tracked changes. Hosted CI unverified.

**Not ready for completion.** The tested lifecycle and snapshot behavior
passed. R05 remains open for integrated browser evidence. No new findings,
implementation edits or task status changes.

## 2026-12-22 — Codex completion revalidation

Revalidated GAME-01 against the backlog and TC-GAME-01 in the current working
tree based on `40d6d0a`. No application code was changed during this
completion revalidation.

### Acceptance

- **AC-GAME-01 — Passed locally.** The lifecycle integration suite passed and
  exercises valid transitions, invalid/repeated operations, stale versions and
  persistence of all four game-setting snapshot fields.
- **TC-GAME-01 — Passed locally.** The backend integration suite verifies
  lifecycle and role behavior; the desktop/phone Playwright suite verifies the
  signed-in synthetic UI flow. For the real-API browser journey, the user
  attested that the UI used the local API and synthetic profiles and that roster
  and lifecycle state were verified after refresh. This is user-attested
  evidence, not an independently observed session.
- **GAME01-R01–R07 — No remaining acceptance blocker identified.** Earlier
  resolved findings remain resolved; the user's real-API journey supplies the
  final outstanding R05 evidence. R05's automated browser coverage remains
  synthetic/mocked, with real-API browser evidence specifically user-attested.

### Validation

- `dotnet test .\backend\Poker.slnx --configuration Release` — passed 50/50.
- `Set-Location .\web; npm run test` — passed 61/61.
- `Set-Location .\web; npm run test:e2e -- e2e/ux-02.spec.ts` — passed 12/12
  across desktop and phone.
- `Set-Location .\web; npm run typecheck` — passed.
- `Set-Location .\web; npm run build` — passed.
- `Set-Location .\web; npm run lint` — exited successfully with two existing
  warnings in `ImmediateGame.tsx` (Fast Refresh and state update in effect).
- `Set-Location .\contracts\typescript; npm run check` — passed.
- `python .\tools\check_docs.py` — passed for 75 files.
- `git diff --check` — passed after the documentation update.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore` —
  failed with `ENDOFLINE` diagnostics. No application-code formatting changes
  were made within the approved documentation-only completion scope.
- Hosted CI and production behavior were not verified.

The required lifecycle diagram and synthetic walkthrough are now in the
[GAME-01 learning notes](../learning/GAME-01-immediate-game-notes.md).

**Ready with caveats.** Local acceptance checks pass and the remaining browser
journey is user-attested. Hosted CI/production are unverified, and the
solution-wide format check reports line-ending diagnostics.

## 2026-12-22 — Codex post-completion revalidation

Working tree based on `40d6d0a`. AC-GAME-01 and TC-GAME-01 remain locally
accepted. R01–R07 remain closed. R05 relies on the recorded user-attested
real-API walkthrough. The automated browser run used synthetic responses.

### New findings

- **GAME01-R08 · P2 · Open.** The required format command in
  `.github/workflows/quality.yml:40` fails locally. Examples include
  `backend/src/Poker.Api/Games/GameEndpoints.cs:1` (ENDOFLINE) and
  `backend/src/Poker.Infrastructure/Persistence/Migrations/20261222120731_Game01ImmediateLifecycle.cs:1`
  (CHARSET). Normalize task-owned files to LF and UTF-8 per .editorconfig
  and rerun verification. Hosted results are unknown.
- **GAME01-R09 · P3 · Open.** `web/e2e/ux-02.spec.ts:108–123,157–164`
  uses current roster length plus one for IDs and join order. Removing Alex
  leaves Sam at 2, then adding Alex again also assigns 2. React reported
  duplicate row keys during the passing test. Use a monotonic fixture counter
  and assert both rows survive the reload. This concerns the mock fixture.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 50/50
  using a disposable PostgreSQL 16 container, removed afterward.
- `npm.cmd --prefix .\web run test` passed 61/61.
- `npm.cmd --prefix .\web run test:e2e -- ux-02.spec.ts` encountered a Vite
  lock on the existing development server. From web,
  `node node_modules/@playwright/test/cli.js test ux-02.spec.ts` passed 12/12
  with a temporary Vite server on port 4173. The original server was left running.
- `npm.cmd --prefix .\web run typecheck` and
  `npm.cmd --prefix .\contracts\typescript run check` passed.
- `npm.cmd --prefix .\web run lint` exited successfully with warnings at
  ImmediateGame.tsx:63,148 for Fast Refresh and setting state in an effect.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore`
  exited 2. `git diff --check` passed for tracked changes.

**Ready with caveats for local functional acceptance.** Formatting remains
red. Hosted CI and production were not verified. No fixes or status changes
were authorized in this revalidation.

## 2026-12-22 — Approved fixes for GAME01-R08 and GAME01-R09

The user explicitly approved R08 and R09. Changes were limited to file
normalization and the synthetic browser fixture; GAME-01 status was not changed.

- **GAME01-R08 — Fixed for GAME-01-owned files.** Normalized all 19 task-owned
  files to UTF-8 without BOM and LF per `.editorconfig`. The scoped
  `dotnet format` verification over all GAME-01 C# files passed. The full
  solution format gate remains red; its first diagnostic is an `ENDOFLINE`
  failure in the untouched `backend/src/Poker.Api/Groups/GroupEndpoints.cs`.
  This unrelated file was not changed.
- **GAME01-R09 — Fixed.** The mock now allocates participant IDs and join
  orders from monotonic counters. After reload, the test asserts that both Alex
  and Sam remain visible, covering the former duplicate-key case.

### Checks

- Scoped `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore
  --include ...` for all GAME-01 C# files — passed.
- `dotnet format .\backend\Poker.slnx --verify-no-changes` — failed on
  `ENDOFLINE` diagnostics in untouched solution files, starting with
  `backend/src/Poker.Api/Groups/GroupEndpoints.cs`.
- `Set-Location .\web; npm run test:e2e -- e2e/ux-02.spec.ts` — passed 12/12
  across desktop and phone.
- `Set-Location .\web; npm run test` — first concurrent run had one unrelated
  GroupSettings timing failure; standalone rerun passed 61/61.
- `Set-Location .\web; npm run typecheck` — passed.
- Task-owned file encoding audit — no BOM or CRLF violations.
- `git diff --check` — passed after the review update.

Hosted CI remains unverified. R08 is resolved within GAME-01 scope, while the
solution-wide format gate remains blocked by unrelated files. R09 is resolved.

## 2026-12-22 — Codex independent R08 and R09 revalidation

Working tree based on `40d6d0a`. AC-GAME-01 and TC-GAME-01 remain locally
accepted. R01–R07 remain closed. The real-API browser walkthrough remains
user-attested. This run exercised the UI with synthetic responses and the
API separately with PostgreSQL.

- **GAME01-R08 resolved in scope.** All 19 changed or untracked task files
  were free of carriage returns and UTF-8 BOMs. With `$files` containing
  all 11 changed or new backend C# paths, `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  passed. The same command without `--include $files` exited 2 with ENDOFLINE
  in 29 unchanged files, including `backend/src/Poker.Api/Groups/GroupEndpoints.cs`.
- **GAME01-R09 resolved.** Independent counters at `web/e2e/ux-02.spec.ts:61–62,111–114`
  prevent ID and join-order reuse. Both roster rows remained visible after
  removal, re-addition and reload. No duplicate-key error appeared.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 50/50.
  The disposable PostgreSQL 16 container was removed.
- `npm.cmd --prefix .\web run test` passed 61/61.
- From web, `node node_modules/@playwright/test/cli.js test ux-02.spec.ts`
  passed 12/12 with a temporary local Vite server on port 4173.
- `npm.cmd --prefix .\web run typecheck` and `npm.cmd --prefix .\contracts\typescript run check`
  passed. `npm.cmd --prefix .\web run lint` reported the same two warnings
  at ImmediateGame.tsx:63,148.
- `git diff --check` passed for tracked changes.

**Ready with caveats.** All nine findings are closed for GAME-01. The full
format check still fails locally. Hosted CI and production remain unverified.
No implementation or task status changes.
