# LED-03 independent validation

## Scope

2026-12-26 · Codex · Working tree against 61d10c4, including untracked reversal
sources and tests, transaction and ledger changes, planning, API, generated
contract changes and web UI. LED-01, LED-02 and PART-01 meet the component gates.
Reviewed local behavior only. No deployment or changes to shared game data.

## Acceptance

- **Passed for a purchase** — AC-LED-03 compensation, preserved original,
  reason, same-key replay, restored totals and single audit/outbox effect.
  Invalid reason and missing target leave no partial entry.
- **Failed** — privileged correction and usable web selection. See R01–R03.
- **Not verified** — TC-LED-03 concurrent reversal, rollback after staging,
  different-key duplicate, G02–G05, full T10 cap reuse and return replay,
  T11–T13 integrated expense, rejoin, adjustment and instruction behavior.
  Later REC-01 application remains separate. Hosted CI and browser acceptance
  were not verified.

## Findings

1. **LED03-R01 · P1 · Open — Adjustment authorization.**
   `backend/src/Poker.Infrastructure/Persistence/GameStore.Reversals.cs:86`
   checks ReverseTransactions alone. Lines 101–105 admit an adjustment directly
   and lines 129–149 add linked adjustments on return reversal. An organizer
   with only reversal permission can therefore reverse adjustments despite
   D111 and the check in ParticipantPlanningStore.cs:129–132. Enforce D111
   inside the transaction for direct and linked targets, including replay,
   or defer unsupported targets. Test both permission combinations and no
   side effects on denial.
2. **LED03-R02 · P1 · Open — No way to select an original purchase.**
   `web/src/pages/ReversalsPanel.tsx:139` requires a UUID. Lines 128–131
   show only entries already reversed. BuyInPanel.tsx:233 shows participant
   totals, leaving an organizer without a source for the purchase ID in the
   normal UI. Provide authorized timestamped originals with participant,
   amount and type, and select the target from that history. Verify correction
   of one of two purchases without developer tools (UI design line 89).
3. **LED03-R03 · P1 · Open — Stale corrections cannot recover in place.**
   `web/src/pages/ReversalsPanel.tsx:82` ignores game.rowVersion. Record a
   purchase with the panel mounted and line 118 still sends the previous
   ledger version. A 409 enters the uncertain-save path at line 100 and
   line 143 retries the same stale request. Refresh on version changes,
   require a current ledger and reconfirm after conflict. Reserve same-key
   recovery for uncertain outcomes and separate a failed refresh from a
   failed write. Test this sequence in the UI.
4. **LED03-R04 · P2 · Open — Transaction guard permits unrelated writes.**
   `backend/src/Poker.Infrastructure/Persistence/FinancialCommandTransaction.cs:207–212`
   accepts added reversal links for any operation and accepts every proposal
   state for non-reversal commands because the rejection condition is false.
   Reversals can also modify arbitrary tracked games. Restrict changes to
   scoped links and same-game draft cancellations, reject game edits and
   require a link for every marker. Test rejection and rollback.
5. **LED03-R05 · P2 · Open — Misleading success message.**
   `web/src/pages/ReversalsPanel.tsx:91` claims a recalculated preview.
   GameStore.Reversals.cs:182–192 cancels drafts and returns a receipt.
   Report invalidation and show refreshed results only when available.
6. **LED03-R06 · P2 · Open — Incomplete reversal proof.**
   `backend/tests/Poker.Api.IntegrationTests/ReversalTests.cs:77` exercises
   invalid and missing targets, never a second key against a reversed entry.
   ParticipantPlanningApiTests.cs:283–289 expects success for an orphan marker
   with no original or link. Exercise actual linked history, reject inconsistent
   history, race two keys and inject a post-staging failure. Assert unchanged
   version, audit, commands and outbox on rollback. Cover return, linked and
   unrelated adjustments, expense, D100 settings history and T10 capacity reuse.

## Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter FullyQualifiedName~Reversal`
  initially hit Windows event-log access denial in three fixtures. Rerun
  outside the sandbox passed 5/5. The filter omits the purchase replay test,
  which ran in the full suite.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 153/153
  outside the sandbox.
- `npm.cmd --prefix web run typecheck` passed.
- `npm.cmd --prefix web run lint` passed with warnings at ReversalsPanel.tsx:75
  and ImmediateGame.tsx:94.
- `npm.cmd --prefix web run test` passed 89/89. No dedicated reversal panel
  test was found. UI findings are from source inspection.
- `git diff --check` passed for tracked changes with line-ending warnings.

## Decision

**Not ready.** R01–R06 remain open. Fixes have not been approved. No task
status change or implementation edits.

## 2026-12-26 — Approved finding fixes

The user explicitly approved fixes for LED03-R01 through LED03-R06.

1. **LED03-R01 — Fixed for direct and linked authorization.** Reversal
   authorization now requires D111 adjustment permission for direct adjustments
   and for linked adjustments on return reversal, including the replay path.
2. **LED03-R02 — Fixed.** The reversal ledger now exposes active timestamped
   original entries and the web panel selects those entries instead of
   requiring a UUID.
3. **LED03-R03 — Fixed for stale-version recovery.** The panel observes the
   game row version, refreshes ledgers on changes, reconfirms stale conflicts,
   and reserves uncertainty retry for write/recovery outcomes. 409 responses
   refresh without retrying the stale key.
4. **LED03-R04 — Fixed.** The transaction guard now restricts reversal
   operations to same-game draft cancellation, same-game markers and scoped
   original links. Cross-game links and non-draft proposal changes are rejected.
5. **LED03-R05 — Fixed.** The web success message no longer claims balances or
   previews were recalculated; it reports draft-preview invalidation.
6. **LED03-R06 — Partially fixed.** Same-key replay and a second key against
   the reversed purchase are covered in the integration suite. Additional
   linked adjustment, expense, D100, concurrency and injected post-staging
   rollback scenarios remain outstanding and are not claimed here.

### Fix validation

- Full backend suite: 153/153 passed.
- Reversal-focused filter: 5/5 passed.
- Web unit suite: 91/91 passed.
- Web typecheck passed.
- OpenAPI and TypeScript contract checks passed.
- `git diff --check` passed.

Hosted CI, browser acceptance and the remaining R06 scenarios were not
verified. No task completion or status change is claimed.

## 2026-12-26 — Independent revalidation

Codex reviewed the revised working tree against 61d10c4, including untracked
sources and tests. The preceding entry records approval for R01–R06. This
pass changes only the review record. No approval for new fixes is inferred.

### Findings and retest

- **LED03-R07 · P1 · New, open.** `web/src/pages/ReversalsPanel.tsx:158–160`
  labels minor units as currency. GameStore.Reversals.cs:72 passes the stored
  amount through. A 10.00 USD expense stores 1000 cents and appears as 1000 USD
  in the correction picker. Buy-ins have the same issue. Format using the
  currency scale and preserve fractional cents for half purchases. Assert
  labels against realistic server payloads before submitting a correction.
- **LED03-R03 · P1 · Partial, open.** Row version changes and 409 now trigger
  reloads. `web/src/pages/ReversalsPanel.tsx:108–114` still treats a failed
  game GET after a confirmed POST, and definite 400/403 failures, as uncertain
  writes. Lines 132 and 168 allow submission against the previous ledger
  during refresh or after refresh failure. Separate refresh errors from write
  retry and gate submission on a current selection and version.
  `web/src/pages/ReversalsPanel.test.tsx:69–84` never submits, so its 409 stub
  is unused. Drive the POST, assert refetch, no retry prompt and reconfirmation.
- **LED03-R04 · P2 · Partial, open.**
  `backend/src/Poker.Infrastructure/Persistence/FinancialCommandTransaction.cs:208–216`
  now scopes draft cancellation and lines 284–287 check marker coverage.
  Added links still pass the guard for non-reversal operations, whose callbacks
  skip link validation at line 274. Same-game entity mutations remain allowed.
  Restrict links to reversal commands, reject callback game edits and allow
  only the draft status change. Test rollback for disallowed mutations.
- **LED03-R06 · P2 · Partial, open.**
  `backend/tests/Poker.Api.IntegrationTests/ReversalTests.cs:39–50` resends
  version 2 after the reversal advanced it to 3 and accepts 409. This can
  pass on stale version alone. Use the returned version and assert duplicate
  rejection with unchanged state. ParticipantPlanningApiTests.cs:283–289
  still accepts an orphan marker. Concurrent commands, post-staging rollback,
  linked and unrelated adjustments, expenses and D100 remain unverified.
- **LED03-R01 · P1 · Original bypass closed by inspection.**
  GameStore.Reversals.cs:132–150 checks adjustment permission for direct
  and linked corrections before replay. Permission combinations and revocation
  on replay still lack focused runtime proof.
- **LED03-R02 · P1 · Closed for selection.** The panel test selects an
  original without a UUID. Monetary labels are tracked separately in R07.
- **LED03-R05 · P2 · Closed.** The tested success message reports invalidation.

### Validation and acceptance

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Reversal|FullyQualifiedName~ReversesPurchase'` passed 6/6.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 153/153,
  including the OpenAPI snapshot. Both backend runs used elevated test access.
- `npm.cmd --prefix web run test -- ReversalsPanel` passed 2/2 with the
  409 coverage limitation above. `npm.cmd --prefix web run test` passed 91/91.
- `npm.cmd --prefix web run typecheck` and `npm.cmd --prefix contracts/typescript run check`
  passed. `npm.cmd --prefix web run lint` passed with warnings at
  ReversalsPanel.tsx:87 and ImmediateGame.tsx:94. `git diff --check` passed
  for tracked changes.

**Not ready.** AC-LED-03 purchase compensation, history, reason and same-key
replay passed. Financial display and recovery failed inspection. TC-LED-03
concurrency, rollback and full G02–G05 and T10–T13 remain unverified, as do
browser acceptance and hosted CI. No task status change.

## 2026-12-26 — R03, R04, R06 and R07 fix disposition

- **LED03-R03 — Fixed for reported stale-write paths.** The reversal panel
  gates submit on an loaded, refreshed ledger matching the game row version.
  409 responses refresh and reconfirm without an uncertain-key retry; 400/403
  failures are definite and show no retry prompt. Network/write uncertainty
  retains the same-key retry path. Focused tests drive a stale POST and assert
  refresh plus no retry prompt.
- **LED03-R04 — Fixed.** Reversal links are permitted only for reversal
  commands. The guard rejects tracked game edits and non-draft proposal status
  changes, requires one link per reversal marker, and rejects orphan or
  cross-game original links.
- **LED03-R06 — Partially fixed.** Same-key replay preserves the original
  fingerprint and is replayed after a purchase reversal. A different key uses
  the returned current version and is rejected without advancing state.
  Participant transition planning rejects orphan reversal markers and
  inconsistent original/marker links. Concurrent reversal races, staged-failure
  injection, rollback snapshots and return/expense/D100 integration remain
  separately unverified.
- **LED03-R07 — Fixed.** The reversal ledger includes the half-minor-unit
  indicator, and the web picker formats stored minor units as currency with
  two decimals or the approved fractional-cent display for half purchases.

### Fix validation

- Focused reversal backend filter: 6/6 passed.
- Focused reversal web tests: 2/2 passed.
- Full backend suite: 153/153 passed.
- Full web unit suite: 91/91 passed.
- Web typecheck passed.
- OpenAPI and TypeScript contract checks passed.
- `git diff --check` passed.

Browser acceptance, concurrency, rollback injection and hosted CI remain
unverified. No task status change or completion claim.

## 2026-12-26 — Second independent revalidation

Codex reviewed the revised working tree against 61d10c4, including untracked
reversal files. This pass covers R03, R04, R06 and R07. R01, R02 and R05
retain their previous dispositions. Only the review record was edited.

### Findings

- **LED03-R07 · P1 · Partial, open.** Whole cents now display correctly.
  `web/src/pages/ReversalsPanel.tsx:37–39` uses the half-cent flag only to
  choose decimal places. GameStore.BuyIns.cs:151–152 stores 1001 half cents
  as 500 cents plus the flag. The picker shows 5.000 USD instead of 5.005 USD
  for half a 10.01 USD purchase (BuyInTests.cs:23). Include the extra half
  cent before scaling and assert both picker labels.
- **LED03-R03 · P1 · Partial, open.** Definite failures and refresh failures
  after success no longer trigger write retries. The 409 test now submits.
  At `web/src/pages/ReversalsPanel.tsx:138–141` only the ledger reloads.
  If the ledger advances from 3 to 4 while realtime is disconnected, the
  parent game stays at 3 and line 156 blocks reconfirmation. Refresh the
  game as well and provide recovery if refresh fails. ReversalsPanel.test.tsx:69
  returns version 3 throughout and checks the message and absence of retry,
  without proving refetch or successful resubmission against version 4.
- **LED03-R04 · P2 · Partial, open.** Non-reversal links and tracked game
  edits are now rejected. At
  `backend/src/Poker.Infrastructure/Persistence/FinancialCommandTransaction.cs:211–214`
  and lines 320–325, a callback can still change SourceGameVersion alongside
  Draft to Cancelled. This could rewrite proposal provenance. The current
  handler changes only status. Enforce that restriction in the guard and
  test rejection of a combined edit.
- **LED03-R06 · P2 · Partial, open.** ReversalTests.cs:45 now submits the
  current version with a second key. ParticipantPlanningApiTests.cs:273–292
  rejects orphan history. Reversal-specific concurrency and injected rollback
  after staging remain untested, as do integrated return, linked adjustment,
  expense and D100 cases. Add assertions for ledger, version, audit and outbox
  after a race and after rollback.

### Validation and acceptance

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Reversal|FullyQualifiedName~ReversesPurchase'` passed 6/6.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 153/153,
  including OpenAPI. Both runs used elevated test access.
- `npm.cmd --prefix web run test -- ReversalsPanel` passed 2/2.
  `npm.cmd --prefix web run test` passed 91/91.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`
  and `git diff --check` passed. `npm.cmd --prefix web run lint` passed with
  warnings at ReversalsPanel.tsx:102 and ImmediateGame.tsx:94.
- Read-only Node probe of the actual formatter, with parameter types removed,
  passed for 1000 cents and failed for 500 cents with the half-cent flag.

```powershell
node -e "const src=require('fs').readFileSync('web/src/pages/ReversalsPanel.tsx','utf8');const f=eval('('+src.slice(src.indexOf('function formatEntryAmount'),src.indexOf('async function send')).replace(/: (number|string|boolean)/g,'')+')');console.log(f(1000,'USD',false), f(500,'USD',true)); process.exitCode=Number(f(500,'USD',true)!=='5.005 USD')"
```

**Not ready.** Purchase compensation and replay passed. Display failed the
half-cent probe. Recovery remains conditional on external refresh. Full
TC-LED-03 rollback, concurrency, G02–G05, T10–T13, browser and hosted CI
evidence remains outstanding. No new fixes or status change authorized.

## 2026-12-26 — R03, R04, R06 and R07 resolved

- **LED03-R07 — Resolved.** The picker adds the half-minor-unit value before
  currency scaling and formats realistic whole and half-cent amounts.
- **LED03-R03 — Resolved for the stale-write path.** A 409 refreshes both the
  reversal ledger and parent game, reports refresh success or failure, and
  provides no same-key retry prompt.
- **LED03-R04 — Resolved.** Combined proposal status and source-version edits
  are rejected, preserving settlement proposal provenance on rollback.
- **LED03-R06 — Resolved for local reversal proof.** Concurrent reversal keys,
  post-staging exception rollback, ledger, reversal, command, audit and outbox
  state are covered. Integrated return, expense, adjustment and D100 cases
  remain downstream acceptance work.

### Resolution validation

- Focused reversal filter: 9/9 passed.
- Full backend suite: 156/156 passed.
- Full web unit suite: 92/92 passed.
- Reversal panel tests: 3/3 passed.
- Web typecheck and contract check passed.
- `git diff --check` passed.

Hosted CI and browser acceptance remain unverified. No task status change or
completion claim is made.

## 2026-12-26 — Local purchase reversal acceptance

Accepted for local evidence: the purchase reversal implementation satisfies the
reported purchase-compensation path of AC-LED-03. It preserves the original
purchase, requires a reason, reverses active totals, is repeat-safe, and leaves
an attributable reversal/audit record. Local tests cover same-key replay,
different-key/revision behavior, competing reversal keys, post-staging rollback,
draft cancellation guards and reversal UI selection/formatting.

Acceptance remains incomplete. Return replay, linked versus unrelated
adjustments, expense reversal, D100 setting transitions, full T10–T13 and
G02–G05 scenarios, hosted CI and browser acceptance remain unverified. LED-03
therefore remains open; this acceptance does not complete the task or waive
remaining evidence.

## 2026-12-26 — Third independent revalidation

Codex reviewed the working tree against 61d10c4 including untracked reversal
sources and tests. Prior dispositions for R01, R02 and R05 stand. No new
findings. Only this record was edited. No new fixes or completion authorized.

### Retest and acceptance

- **LED03-R03 closed for the reported conflict.** ReversalsPanel.tsx:139–150
  requests both ledger and game after 409. The panel test observes version 4
  reaching the parent without an uncertain-write prompt. The mock ledger
  stays at 3, so a second successful submission was not demonstrated.
- **LED03-R04 closed.** FinancialCommandTransaction.cs:322–328 rejects
  changes to SourceGameVersion during cancellation. The test at
  FinancialCommandTransactionTests.cs:523 confirms the draft retains its
  version and no reversal, command, audit or outbox effect persists.
- **LED03-R07 closed.** ReversalsPanel.tsx:37–41 and the picker tests passed
  for 10.00 USD and 5.005 USD. The exact Node probe from the previous entry
  also passed with those outputs.
- **LED03-R06 partially resolved, P2 open for integrated evidence.**
  ReversalTests.cs:91–130 proves one committed effect for competing keys.
  FinancialCommandTransactionTests.cs:614–674 injects a failure after staging
  and verifies unchanged game version, original ledger and empty side tables.
  AC-LED-03 passed for purchase compensation, reason, history and replay.
  The endpoint cases in ReversalTests.cs:17–172 still use purchases only.
  Verify return replay, linked versus unrelated adjustments, expense reversal,
  cap reuse and D100 lock transitions with persisted before/after assertions.
  Full G02–G05 and T10–T13 remain unverified, including downstream integration.

### Commands

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Reversal|FullyQualifiedName~ReversesPurchase'` passed 9/9.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 156/156
  including OpenAPI. Both runs used elevated test access.
- `npm.cmd --prefix web run test -- ReversalsPanel` passed 3/3.
- `npm.cmd --prefix web run test` passed 92/92.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`
  and `git diff --check` passed. `npm.cmd --prefix web run lint` passed with
  warnings at ReversalsPanel.tsx:103 and ImmediateGame.tsx:94.

**Ready with caveats for local purchase reversals.** Full LED-03 acceptance
is pending R06 evidence. Browser acceptance and hosted CI were not verified.

## 2026-12-26 — Automated R06 evidence completion

The remaining local automated reversal evidence has been added:

- Return reversal replay and restored missing-return state.
- Linked return adjustment reversal with unrelated adjustment preservation.
- Direct adjustment reversal and original-history preservation.
- Expense reversal replay and active expense removal.
- T10 cap reuse after reversal and D100 settings unlock after all purchases
  and the reused purchase are reversed.
- Competing keys and post-staging rollback retain unchanged ledger, version,
  audit and outbox state.

### Automated validation

- Full backend suite: 161/161 passed.
- Web unit suite: 92/92 passed.
- Reversal-focused backend suite: 13/13 passed.
- Reversal panel tests: 3/3 passed.
- Web typecheck and contract check passed.
- `git diff --check` passed.

G02–G05 remain the approved TST-01/REC-01 simulation fixtures rather than
local LED-03 endpoint operations. Browser acceptance and hosted CI remain
separate manual/operational evidence. LED-03 remains open.

## 2026-12-26 — Fourth independent revalidation

Codex reviewed the working tree against 61d10c4, including the new endpoint
tests and updates to progress and backlog. Only this record was edited.

### Findings and acceptance

**LED03-R06 closed for local automated reversal coverage.** No new LED-03
findings. R01–R05 and R07 retain their previous dispositions.
ReversalTests.cs:132–381 verifies return replay and missing-return state,
linked and direct adjustment reversal with unrelated entries preserved,
expense replay and removal from the active ledger, reuse of the purchase cap
and successful settings change after both purchases are reversed. Adjustment
fixtures seed records directly. The D100 test demonstrates the unlock case.
Earlier purchase history, reason, concurrency and rollback tests passed again.

AC-LED-03 passed for the exercised local paths. Full TC-LED-03 G02–G05 and
T10–T13 integration remains unverified. The endpoint tests do not demonstrate
complete rejoin, expense redistribution, settlement or every settings lock.
Browser acceptance and hosted CI were not verified.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Reversal|FullyQualifiedName~ReversesPurchase|FullyQualifiedName~LinkedAdjustmentReverses|FullyQualifiedName~ReversedPurchase'` passed 14/14.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 161/161
  including OpenAPI. Both backend runs used elevated test access.
- `npm.cmd --prefix web run test -- ReversalsPanel` passed 3/3.
- `npm.cmd --prefix web run test` initially failed the cross-tab sign-out
  case at IdentitySpike.test.tsx:138. `npm.cmd --prefix web run test -- IdentitySpike`
  passed 10/10 and the unchanged full rerun passed 92/92. Cause undetermined.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`
  and `git diff --check` passed. `npm.cmd --prefix web run lint` passed with
  warnings at ReversalsPanel.tsx:103 and ImmediateGame.tsx:94.

**Ready with caveats** for local reversal behavior. Keep LED-03 open for
remaining acceptance evidence. No fixes or status changes authorized.

## 2026-12-27 — LED03-R08 expense refresh

The user reported a stale expense after successful reversal and approved
this fix. The receipt now triggers a ledger read even if the game read fails.
The regression test checks that fresh ledger content appears and the reversed
expense disappears. Independent revalidation remains open.

The browser retest identified a lingering green recording confirmation.
The panel now displays it only until a newer game or reversal version arrives.
On retest the user confirmed that the expense and recording confirmation
disappeared without a reload while the reversal success message remained visible.

- `npm.cmd --prefix web run test -- ReversalsPanel ExpensesPanel ImmediateGame` passed 18/18.
- `npm.cmd --prefix web run typecheck` and `git diff --check` passed.

## 2026-12-30 — Independent review of local regression expansion

Reviewed the current uncommitted LED-03 changes against `main`. Scope was the
reversal integration-test additions in
`backend/tests/Poker.Api.IntegrationTests/ReversalTests.cs` and their related
LED-03 backlog/progress evidence. Unrelated AUTH-03 work in the same worktree
was excluded and left unchanged.

### Findings

No new actionable findings in the reviewed LED-03 diff. The new cases exercise
T10 purchase-cap restoration and same-key replay after reuse, direct signed
adjustment preservation, linked return-adjustment reversal while preserving an
unrelated adjustment, and T11/G03 I deterministic expense allocation followed
by reversal and replay. Existing R01–R07 dispositions remain as recorded above.
LED03-R08's independent revalidation is recorded below.

### Validation and acceptance

- The targeted PostgreSQL integration filter
  `FullyQualifiedName~Reversal|FullyQualifiedName~LinkedAdjustmentReverses|FullyQualifiedName~ReversedPurchase|FullyQualifiedName~ReversesPurchase|FullyQualifiedName~InvitationBrowser`
  passed 26/26 with the opt-in invitation browser test enabled.
- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend\Poker.slnx -c Release --no-restore`
  passed 237/237 with zero skipped tests.
- `git diff --check` passed; Git reported only existing LF-to-CRLF notices.
- Web tests, hosted CI and a fresh browser revalidation of LED03-R08 were not
  run in this review.

**Not ready for full LED-03 acceptance.** No new finding was opened for the
reviewed changes. At that review point, integrated participant removal/rejoin,
adjustment-preview, draft-invalidation and settlement scenarios (including
G05 consolidation), hosted CI and independent R08 revalidation remained
outstanding. Keep LED-03 in progress.

## 2026-12-30 — LED03-R08 independent revalidation

**Ready with caveats. LED03-R08 closed for the reported UI defect.** No new
findings. The user approved revalidation only. No implementation edits.
The production panels had no pending diff, so this check examined the current
tree at bf4dbe9 and the receipt callback in ImmediateGame.

- `npm.cmd --prefix web run test -- ReversalsPanel ExpensesPanel ImmediateGame`
  passed 28/28. `npm.cmd --prefix web run typecheck` passed.
- A temporary in-memory Vite and Playwright probe (`node --input-type=module`
  from web) rendered the real ExpensesPanel and ReversalsPanel together in
  Chromium with synthetic API responses. In both runs the organizer recorded
  USD 20.00, saw Dinner and the recording confirmation, then reversed it.
  With both a successful game refresh and a forced HTTP 503, the panels made
  one fresh expense read at version 3. The row and old confirmation disappeared
  without navigation or reload. The reversal success notice remained visible.
  The recording form returned with current game data and stayed hidden on 503.
- This checks the client behavior with controlled responses. It does not
  establish live backend or hosted behavior. Full LED-03 acceptance remains
  open for downstream integrated scenarios and hosted CI.

## 2026-12-30 — LED-03 acceptance revalidation

Revalidated the current local regression changes without editing application
code. The focused checks passed:

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend\Poker.slnx -c Release --no-restore`
  passed 237/237 with zero skipped tests.
- `npm.cmd --prefix web run test -- ReversalsPanel ExpensesPanel ImmediateGame`
  passed 28/28.
- `npm.cmd --prefix web run typecheck`, `python tools\check_docs.py` and
  `git diff --check` passed.
- `gh pr checks 19 --repo vinaysaribala/poker-ai` reports Repository quality
  and Terraform static plan-only validation passed on the merged PR. These are
  historical checks for that PR revision, not hosted evidence for current
  uncommitted changes.

**Not ready for full LED-03 acceptance.** Local unit/integration and targeted
web evidence passes, and LED03-R08 is closed for the controlled-response UI
defect. Integrated participant removal/rejoin, adjustment-preview and draft
invalidation flows, G05 settlement/consolidation, and hosted CI for the current
changes remain outstanding. Keep LED-03 in progress.
