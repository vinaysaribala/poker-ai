# LED-01 validation

## 2026-12-24 - Copilot independent review

### Scope

Reviewed the LED-01 working tree against base `b460035`, including buy-in
rules, HTTP endpoints, authorization, persistence, transaction and realtime
integration, migration, web flow, tests and related documentation. Existing
MNY-01 work was considered as the component-ready prerequisite, not re-reviewed
as a new task. Hosted CI and production were not inspected.

### Acceptance

- **AC-LED-01: Not fully verified.** Focused tests cover even ratios, caps,
  exact half-minor units, invalid input and transactional writes. The direct
  player web journey is blocked by LED01-R02; unsafe finalization after a
  financial entry is described in LED01-R01.
- **TC-LED-01: Partially passed.** The focused tests exercised buy-in
  boundaries, PostgreSQL precision, concurrent writes and the T14 component
  calculation. T10's reversal/replay portion depends on LED-03 and has not
  been verified here. Browser tests use mocked API responses.
- **TC-TXN-01 product integration: Partially passed.** The automated HTTP
  test verifies commit, same-key retry, one entry/audit/outbox event and
  SignalR-triggered read. LED01-R03 leaves recovery after navigation or reload
  unverified and unsafe in the actual client.

### Findings

1. **LED01-R01 - P1 - Open: A purchased game can be finalized without settlement.**
   `backend/src/Poker.Infrastructure/Persistence/GameStore.cs:146` transitions
   an active game with two participants straight to `Finalized`, without
   checking for returns, a reconciled preview or confirmed transfers. This
   pre-existing lifecycle path becomes financially consequential now that
   `backend/src/Poker.Infrastructure/Persistence/GameStore.BuyIns.cs:128`
   records real buy-ins: add two participants, record a purchase, then end the
   game. It is finalized despite missing returns and settlement, contrary to
   FR-06/FR-08 and the required missing-return block. Until SET-05 supplies
   the real confirmation flow, prevent financial games from reaching finalized
   state through this provisional transition and test the server boundary.

2. **LED01-R02 - P1 - Open: Direct-entry players cannot reach the buy-in UI.**
   `web/src/pages/ImmediateGame.tsx:182` requires the group profiles request
   to succeed before it stores any games. The profiles endpoint denies
   players (`backend/src/Poker.Infrastructure/Persistence/GroupStore.cs:96`),
   so its 403 rejects the entire `Promise.all`; no game is selected and the
   new buy-in panel is never mounted, even when direct self-entry is permitted.
   The backend-only player test does not cover this browser path, and the
   Playwright fixture returns profiles successfully. Load the authorized
   player-facing game flow independently of organizer-only profiles without
   broadening profile visibility; test a player session with a real or
   correctly permissioned API.

3. **LED01-R03 - P2 - Open: Uncertain purchase retry is lost on navigation.**
   `web/src/pages/BuyInPanel.tsx:52` stores the pending key and original request
   only in component state; `web/src/pages/ImmediateGame.tsx:432` remounts the
   panel when changing games, and a reload also discards it. After a response
   is lost, switching games or reloading removes the retry warning and enables
   a new key. If the original committed, repeating the purchase can create a
   second financial entry. Preserve or otherwise safely reconcile the
   unresolved command across these lifecycle changes, scoped to the actor and
   game, and test a lost response followed by navigation/reload.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~BuyIn|FullyQualifiedName~SettlementMoneyTests'` passed
  26/26 against an isolated disposable PostgreSQL 16 container, removed after
  the run.
- `npm.cmd --prefix .\web run typecheck` and
  `npm.cmd --prefix .\contracts\typescript run check` passed.
- From `web`, `node .\node_modules\@playwright\test\cli.js test
  led-01.spec.ts --workers=1` passed 2/2 (desktop and phone), using mocked
  identity, realtime and API responses. An initial invocation with a
  backslash-containing test filter found no tests; the corrected run passed.
- `python tools\check_docs.py` passed 82 files; `git diff --check` passed
  for tracked changes. The implementation record reports a prior 105/105
  backend run, not independently rerun in full here.

### Decision

**Not ready.** Resolve LED01-R01 through LED01-R03 and independently revalidate
the affected acceptance and integration paths. T10 reversal verification
remains downstream. No implementation fixes, task-status changes, commits or
pushes were authorized by this review.

## 2026-12-24 - Copilot independent revalidation

### Scope and acceptance

Revalidated the working tree based on `b460035`, the three recorded fixes,
their affected authorization and retry paths, and the task's component
acceptance evidence. **AC-LED-01 is not fully verified** because of LED01-R04
and LED01-R05 below. **TC-LED-01 remains partial:** focused purchase and T14
component checks pass; T10 reversal/replay remains dependent on LED-03. The
product HTTP lost-response and SignalR test passes; browser recovery across a
closed tab does not. Hosted CI and production remain unverified.

### Prior findings

- **LED01-R01 resolved.** `GameStore.cs:154` rejects the provisional end
  transition when financial entries exist. The product test verifies a
  purchased, two-participant game remains active with its version and end
  time unchanged.
- **LED01-R02 resolved for access.** The player-facing game request no longer
  depends on the organizer-only profile request, and the mocked player browser
  test passes. The newly reachable disclosure path is LED01-R04.
- **LED01-R03 resolved for the originally reported game-switch and reload
  cases.** The browser test restores the same actor-scoped key and payload
  across both, including an access-denied retry. Tab closure remains a
  separate gap, LED01-R05.

### New findings

4. **LED01-R04 - P1 - Open: Player-facing game loading exposes other players'
   participation.** `web/src/pages/ImmediateGame.tsx:193` now loads game
   views for players even when the profile directory returns 403, then renders
   every participant at line 460. The existing
   `backend/src/Poker.Infrastructure/Persistence/GameStore.cs:15` lists every
   group game for any active member, and its view construction at line 397
   includes all participant names and profile IDs without a player visibility
   check. Thus a player, including one not participating in a game, can see
   others' game participation through the newly reachable UI and API, contrary
   to FR-03/D050's own-activity default. Keep the player flow accessible but
   enforce authorized game and participant projections on the server; verify
   the real API and UI with multiple players and default visibility.

5. **LED01-R05 - P2 - Open: Closing a tab discards an uncertain purchase.**
   `web/src/pages/BuyInPanel.tsx:21` and `:126` persist the pending key only
   in `sessionStorage`, which is discarded when that tab closes. In a
   synthetic browser probe, the first purchase committed but its response was
   aborted; closing the tab and opening a fresh one showed no retry warning,
   and another purchase used a different key. The server therefore cannot
   deduplicate an accidental repeat. Provide an appropriately actor- and
   game-scoped recovery mechanism that survives tab closure, and test this
   failure path without retaining unnecessary data.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~BuyIn|FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~GameLifecycleApiTests'`
  passed 27/27 against disposable PostgreSQL 16, removed afterward.
- From `web`, `node .\node_modules\@playwright\test\cli.js test
  led-01.spec.ts --workers=1` passed 2/2 with mocked identity, API and realtime.
- An independent Playwright probe with synthetic data simulated a committed
  purchase and lost response, closed its tab, opened a fresh tab in the same
  browser context and submitted again. No retry appeared and the two
  idempotency keys differed. This was a mocked API, not a live database test.
- `npm.cmd --prefix .\web run typecheck`,
  `npm.cmd --prefix .\contracts\typescript run check`,
  `python tools\check_docs.py` and `git diff --check` passed.

### Decision

**Not ready.** Resolve LED01-R04 and LED01-R05 and independently revalidate.
No implementation fixes, task-status changes, commits or pushes are authorized
by this revalidation.

## 2026-12-24 - Copilot independent revalidation

### Prior findings

- **LED01-R01 through LED01-R03 remain resolved** for the previously verified
  cases.
- **LED01-R04 resolved.** `GameStore.ReadGamesAsync` now limits a player to
  games in which their linked account participates, and `ViewsAsync` projects
  only that player's participant row. The PostgreSQL-backed HTTP test verifies
  no game/detail/ledger access before joining, own-only list/detail/totals after
  joining, organizer visibility of both participants, and authorization of
  direct-mode purchases. The focused realtime subscription and revocation test
  also passes.
- **LED01-R05 resolved.** `BuyInPanel` persists the account-, group- and
  game-scoped pending command in `localStorage` before sending it, serializes
  operations with the browser lock, retains it when a retry is denied, and
  clears it after a successful response. The desktop and phone browser tests
  now close the tab, reopen it, retry the same command after an access-denied
  response, and confirm the same key and payload.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~BuyIn|FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~GameLifecycleApiTests|FullyQualifiedName~GroupSubscriptionsDeliverChangesAndRevokeLiveAndReconnectAccess'`
  passed 28/28 against disposable PostgreSQL 16, removed afterward.
- From `web`, `node .\node_modules\@playwright\test\cli.js test
  led-01.spec.ts --workers=1` passed 2/2 (desktop and phone).
- `npm.cmd --prefix .\web run typecheck` passed;
  `npm.cmd --prefix .\web run test -- --maxWorkers=3` passed 70/70;
  `npm.cmd --prefix .\contracts\typescript run check` passed.
- `python tools\check_docs.py` passed (83 files), and `git diff --check`
  passed. It emitted line-ending normalization warnings for existing modified
  files; no whitespace errors were reported.
- Hosted CI, production behavior, and the complete backend suite were not
  rerun in this revalidation.

### Acceptance and decision

The reported R04 privacy and R05 tab-recovery cases are resolved by the current
implementation and focused tests. **TC-LED-01 remains partial:** T14 and the
focused buy-in, persistence, duplicate/concurrency and authorization checks
passed, but T10 reversal/replay evidence remains downstream in LED-03. Hosted
CI also remains outstanding.

**Not ready.** No new findings from these checks. Preserve the outstanding T10
reversal/replay and hosted-CI evidence; this revalidation does not change task
status or authorize implementation changes, commits or pushes.

## 2026-12-24 — Codex final revalidation

### Scope and acceptance

Revalidated the current working tree based on `b460035`, including buy-in
validation, persistence, actor/game scoping, retry recovery, realtime
integration, the player UI, and the game-switch regression. **The
independently reviewed component-ready gate remains passed.** Final
TC-LED-01 acceptance remains incomplete: T10 reversal/replay is downstream in
LED-03 and hosted CI is outstanding.

### Prior findings

- **LED01-R01 through LED01-R05 remain resolved** for the reported cases.
- The final browser regression exposed duplicate React sibling keys on the
  buy-in and returns panels. The panels now have distinct keys; the LED-01
  game-switch retry case passes on desktop and phone. No additional finding.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 113/113
  against disposable PostgreSQL 16; the container was removed.
- `npm.cmd --prefix .\web run test -- --maxWorkers=3` passed 76/76;
  `npm.cmd --prefix .\web run test:e2e` passed 28/28 across desktop and phone.
- Web typecheck, lint, production build, contract check, docs check
  (85 files), scoped C# formatting (24 changed files), and `git diff --check`
  passed. Lint retains the existing Fast Refresh warning; build retains the
  large-chunk advisory. Hosted CI and T10 reversal/replay were not verified.

### Decision

**Ready with caveats for dependent work; not ready for task closure.**
Preserve T10 reversal/replay and hosted CI as outstanding.

## 2026-12-30 — Completion revalidation

### Scope and acceptance

Revalidated LED-01 on merged main `9f96406`, including the LED-03 test
expansion from PR #29. TXN-01 is complete locally, MNY-01 is component-ready,
and UX-03 is complete. LED01-R01 through LED01-R05 retain their recorded
resolved dispositions.

- **AC-LED-01 — Passed.** Purchase rules, exact storage and permitted
  increments, authorization, idempotency and concurrent writes have local
  component and PostgreSQL evidence.
- **TC-LED-01 — Passed for task-owned cases.** T10 exercises the 9.5/10
  boundary, rejection of +1, acceptance of +0.5, reversal, capacity reuse and
  replay without releasing capacity twice. The return input `0.333` at 200
  points per buy-in is rejected. D085 limits and T14 exact negative-floor
  and joining-order rounding have focused tests. Full Game 01 settlement
  integration remains downstream and is not claimed here.
- **Hosted CI — Passed.** PR #29 Repository quality and Terraform plan-only
  checks passed on head `6814d496eeab0690b6e33982363199f398393d15`;
  the merge commit is `9f9640667a65e774feee1cf5b9b3cbacb9d0c579`.

### Validation

- `dotnet test backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~BuyIn|FullyQualifiedName~Return|FullyQualifiedName~Reversal|FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~ReversedPurchase|FullyQualifiedName~ReversesPurchase'`
  passed 70/70, with zero skipped.
- `dotnet test backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~ExpenseRulesTests|FullyQualifiedName~ExpenseInr'`
  passed 14/14.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 124/124.
  `npm.cmd --prefix web run test:e2e -- led-01.spec.ts --workers=1`
  passed 2/2 with mocked API and identity.
- Web typecheck and generated TypeScript contract check passed.

### Decision

**Ready for task closure.** No new finding. The user requested completion;
production hosting and downstream composed settlement scenarios are not
claimed as verified.
