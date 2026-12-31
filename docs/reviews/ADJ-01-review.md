# ADJ-01 independent review

## 2026-12-30 — Codex validation of manual adjustments

Reviewed the uncommitted manual slice against main at 9f96406. LED-02
and PART-01 meet the reviewed component prerequisites. Scope included the
rules, HTTP and application contracts, transaction, migration, ledger,
reversal changes, UI, tests and acceptance notes. Unrelated LED changes
were excluded. Validation only was requested.

### Findings

- **ADJ01-R01 — P1 open. An old draft can be submitted with a new sign or
  participant.** In web/src/pages/AdjustmentsPanel.tsx:99–101, 225–227 and
  248–251, the form retains the points, reason and independent relationship
  but takes the current participant and latest ledger version on submission.
  A Chromium probe entered five points with reason "Deduct five" for a
  winner at version 1. After a refresh changed that participant to a loser
  with a shortage, the enabled button sent the unchanged draft at version 2.
  D101 would now apply a credit. In another run selecting a second eligible
  winner sent the first participant's draft for the second. Both require
  a click, but the server's stale-version check cannot detect the change.
  Bind unsent drafts to participant and reviewed version. Clear them or
  require explicit review on either change, preserving exact pending retries.
  Cover both transitions and a 409 followed by a refresh.
- **ADJ01-R02 — P2 open. Participating Players cannot read adjustments.**
  backend/src/Poker.Infrastructure/Persistence/GameStore.Adjustments.cs:21–24
  and web/src/pages/ImmediateGame.tsx:458 require ReadGroupData, which
  excludes all Players. This conflicts with D148 and the
  [access matrix](../auth-06-account-access-design.md). AdjustmentTests.cs:291–324
  verifies an unlinked account only. Use game participation authorization
  as in GameStore.Returns.cs:38, expose the read-only tab for authorized
  games, and align docs/api-design.md:31–35. Verify linked reads including
  history, denied writes, unrelated games, cross-group denial and revocation.
- **ADJ01-R03 — P2 open. Preview sequencing blocks final acceptance.**
  docs/roadmap/implementation-backlog.md:441,459 and
  docs/roadmap/task-dependencies.md:53 require ADJ-01 to confirm a preview
  supplied by ADJ-02, which requires completed ADJ-01. The approved manual
  scope leaves this outstanding. Seek approval for a reviewed manual
  prerequisite for ADJ-02 or an explicit reassignment of confirmation
  ownership. Preserve actor, reason, version, permission and cap checks.

### Acceptance and validation

- AC-ADJ-01 and TC-ADJ-01 are partial. Manual original and corrected points,
  linked reversal, independent deductions and T13 signs and caps have local
  coverage. D148 reads and draft isolation fail review. Auto Adjust,
  integrated T12–T13, historical reporting, live full-stack organizer
  acceptance and hosted CI for this revision remain unverified.
- In-memory Vite and Playwright Chromium probes via `node --input-type=module`
  in web rendered AdjustmentsPanel with synthetic responses. They inspected
  outbound requests without persisting financial data. R01 reproduced.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 127/127.
  `npm.cmd --prefix web run typecheck` and
  `npm.cmd --prefix contracts/typescript run check` passed.
  `npm.cmd --prefix web run lint -- src/pages/AdjustmentsPanel.tsx src/pages/ImmediateGame.tsx`
  passed with a Fast Refresh warning at ImmediateGame.tsx:118.
- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 258/258 with zero skipped. The opt-in browser journey covers
  invitations and reversal access, not the new adjustments panel.
- `python tools/check_docs.py` and `git diff --check` passed.

### Decision

**Not ready.** R01–R03 remain open. No fixes, gate changes or completion
were authorized by this validation.

## 2026-12-30 — Codex independent revalidation of the manual component

Reviewed the revised ADJ-01 working tree against 9f96406, including the
manual prerequisite in the backlog and dependency register. Unrelated LED
changes were excluded. The user requested revalidation only.

### Findings

- **ADJ01-R01 resolved.** AdjustmentsPanel binds the draft to the participant
  and reviewed version. Both original Chromium reproductions now clear points
  and reason, disable submission and send no write. Web tests also verify
  clearing on HTTP 409 and identical key and payload on uncertain retries.
- **ADJ01-R02 resolved.** GameStore uses CanReadGameAsync after checking
  membership and game scope. PostgreSQL tests verify participating Player
  reads of all results and active and reversed history, forbidden writes,
  other-game and cross-group denial, unlinking and membership revocation.
  ImmediateGame exposes the tab. The read-only panel shows history without
  entry controls. The API design matches D148.
- **ADJ01-R03 resolved.** Both roadmap documents allow ADJ-02 to use the
  reviewed manual component and retain LED-01. ADJ-01 still owns Auto Adjust
  confirmation and the remaining acceptance criteria. No new findings.

### Validation

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 259/259, zero skipped. Manual tests cover signs, break-even and
  nonnegative returns, original and corrected points, reasons, provenance,
  audit, reversal history, stale versions, replay and concurrent writes.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 130/130.
  `npm.cmd --prefix web run typecheck` and
  `npm.cmd --prefix contracts/typescript run check` passed.
  `npm.cmd --prefix web run lint -- src/pages/AdjustmentsPanel.tsx src/pages/ImmediateGame.tsx`
  passed with the existing Fast Refresh warning at ImmediateGame.tsx:118.
- In-memory Vite and Chromium probes via `node --input-type=module` in web
  passed participant change, version and direction change, and read-only
  history checks using synthetic responses. The opt-in integration browser
  test exercises invitations and reversals. Full-stack adjustment browser
  acceptance remains unverified.
- `python tools/check_docs.py` and `git diff --check` passed.

### Decision

**Ready with caveats. The ADJ-01 manual component prerequisite passed.**
LED-01 is recorded complete, so ADJ-02 is eligible. AC-ADJ-01 and TC-ADJ-01
remain partial pending Auto Adjust confirmation, integrated T12–T13 and
reporting evidence. Hosted CI for this working tree remains unverified.
No task completion, downstream work or implementation edits were authorized.

## 2026-12-30 — Codex review of Auto Adjust confirmation

Reviewed the uncommitted confirmation changes against main at 9f96406,
including preview binding, the transaction and ledger, API contracts,
browser submission and retry, and regression tests. Excluded unrelated
LED work. LED-02 and PART-01 meet their component prerequisites. The
previous manual findings remain closed. Only review was requested.

### Findings

**ADJ01-R04 — P1 open. A valid confirmation can exceed replay storage and
leave the organizer unable to submit adjustments.** In
`backend/src/Poker.Infrastructure/Persistence/GameStore.Adjustments.cs:174–178`,
each receipt repeats the reason and shared metadata. In the same directory,
`FinancialCommandTransaction.cs:217–219` serializes the entire batch and
throws above 32,768 characters before commit. The database also constrains
ResultJson to that limit. In `web/src/pages/AdjustmentsPanel.tsx:269–290,351–360,403`
the server error leaves the saved request pending, blocking new adjustments.
Retrying the unchanged request at the same game version repeats the failure.
The transaction rolls back. No partial ledger write was observed or inferred.

Reproduced the size boundary with the compiled calculator, reason validator
and receipt types using `dotnet fsi --readline- --quiet`. For 29 players at
+3 and one at −58, discrepancy −29, the calculator produced 29 deductions
of one point. A valid 200-character reason (U+4E00 repeated), independent
links and default System.Text.Json serialization produced 43,468 characters.
The escaped reasons alone require 34,800. This fits the 30-player NFR-06
scenario. The probe measured serialization, not an end-to-end HTTP failure.

Store shared receipt data once and keep a compact replay representation that
can reproduce the exact response. Preserve attributable reasons on each
ledger entry. Add a PostgreSQL test covering a 30-player batch with a
500-character non-ASCII reason, exact replay, one audit/outbox effect and
no duplicate adjustments. Verify the browser can clear the saved request
after success. Avoid treating an ambiguous server error as a definite rejection.

### Acceptance and validation

- AC-ADJ-01 and TC-ADJ-01 remain partial. Local T13 deductions and mirrored
  credits, explicit confirmation, actor and version binding, permission
  loss, recalculation, provenance rejection, replay, concurrency and linked
  reversal passed for the tested fixtures. Integrated T12–T13, historical
  reporting, hosted CI and multi-instance key availability remain unverified.
- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Confirm|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 88/88, zero skipped.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 136/136.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.

### Decision

**Not ready for Auto Adjust confirmation acceptance.** R04 blocks this
slice. No implementation changes or task closure were authorized.

## 2026-12-30 — Codex independent replay revalidation and ADJ-01 review

Reviewed the current working tree against 9f96406, focusing on R04, the
receipt converter, transaction, overflow migration, retry UI and tests.
Rechecked the earlier manual and confirmation evidence. LED-02 and PART-01
meet the component prerequisites. Unrelated LED work was excluded.

### Findings

**ADJ01-R05 — P2 open. The server can issue a preview it will always reject.**
In `backend/src/Poker.Api/Games/AdjustmentEndpoints.cs:60–64,84`, GET protects
every line, including zero adjustments, without checking the token length.
POST rejects more than 131,072 characters. An in-memory sizing probe using
`dotnet fsi --readline- --quiet`, the compiled calculator and preview DTOs,
the same proof fields, default JSON serialization and an ephemeral ASP.NET
Core Data Protection provider measured 4,832 characters at 30 participants,
30,368 at 201 and 149,686 at 1,000. Corrected points were +2, −1 and
zeros, so only one adjustment was required. This measures the proof format,
not an HTTP run at 1,000. The case exceeds the 30-player performance target,
but the roster path in GameStore.cs:212–256 has no corresponding size cap.
Refreshing cannot fix this rejection. Keep the proof bounded while binding
the reviewed lines, actor, game and version. Test that issued previews can
be confirmed across this boundary, retaining rejection of invalid tokens.

**ADJ01-R04 resolved.** PostgreSQL tests exercised 30 and 201 participants
with 500 non-ASCII characters, both provenance types, exact response replay,
changed-payload conflict, one audit and outbox effect, and persistent reasons.
The larger batch exercised overflow storage and replay after a refused
downgrade. Legacy receipt replay and ordinary oversized-command rollback
passed. R01–R03 remain closed.

### Validation and decision

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 275/275 with no skips.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 137/137.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
- An in-memory Vite/Chromium probe via `node --input-type=module` in web
  simulated HTTP 500 then success with a 500-character non-ASCII reason.
  The retry preserved the key and body, then cleared pending storage.

**Ready with caveats for local replay.** AC-ADJ-01 and TC-ADJ-01 remain
partial. R05, integrated reporting and remaining T12–T13 evidence, hosted
CI and multi-instance key availability remain open. Review only was
requested. No fixes or task completion were authorized.

## 2026-12-30 — Codex independent ADJ01-R05 revalidation

Reviewed the uncommitted ADJ-01 changes against main at 9f96406 with emphasis
on the revised preview and confirmation endpoints, application contracts,
transactional recalculation, browser retry and regression tests. LED-02 and
PART-01 meet their component prerequisites. Unrelated LED work was excluded.

### Findings

**ADJ01-R05 resolved.** Issuance and confirmation enforce the same 1,024-character
limit for v2 proofs. The protected data binds the actor, group, game, version
and fingerprint of the full ordered preview. Before writing, the transaction
rebuilds the preview and compares its fingerprint. Existing v1 confirmations
and exact retries still pass. R01–R04 remain closed. No new actionable findings.

### Acceptance and validation

- PostgreSQL-backed HTTP checks passed at 30, 201 and 1,000 participants.
  The 1,000-player cases confirmed both one and 999 nonzero adjustments.
  Each replay returned an identical response with one command, audit event
  and outbox entry. Changed ledger contents at the same version, wrong
  scope, altered proofs, stale versions and lost permissions were rejected.
- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Confirm|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 100/100, zero skipped. This was a focused run.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 137/137.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
- An in-memory Vite/Chromium probe via `node --input-type=module` in web
  used synthetic responses. After HTTP 500 the retry kept the same body
  and key and cleared pending storage on success.

### Decision

**Ready with caveats for local Auto Adjust confirmation.** AC-ADJ-01 and
TC-ADJ-01 remain partial pending integrated reporting and remaining T12–T13
journeys. Hosted CI and multi-instance key availability remain unverified.
Revalidation only was requested. No implementation or task status changed.

## 2026-12-30 — Merge-readiness review

Reviewed the working tree against main `9f96406`, including the shared ADJ-01
and ADJ-02 implementation, tests, contracts, migrations, documentation and
the separately approved LED evidence and dependency changes. LED-02 and
PART-01 meet the previously reviewed component prerequisites. Earlier
ADJ01-R01 through R05 retain their recorded resolutions.

### Findings

**ADJ01-R06 — P2 open. An uncertain Auto Adjust retry can lose its recovery
record.** [AdjustmentsPanel.tsx](../../web/src/pages/AdjustmentsPanel.tsx#L274)
clears a saved request after HTTP 400, even when an earlier attempt had an
ambiguous outcome. In [AdjustmentEndpoints.cs](../../backend/src/Poker.Api/Games/AdjustmentEndpoints.cs#L103),
proof validation precedes the authorized idempotency lookup; an instance that
cannot read the saved proof returns 400 before looking up an already committed
command. This can occur if the retry reaches an instance without the necessary
data-protection key; shared hosted keys are not verified. The UI then removes
the key and payload and stops warning that the adjustment may have committed.
An in-memory Vite/Chromium probe with synthetic responses returned 500 followed
by the endpoint's 400 validation response: local storage went from one saved
request to none and the retry button disappeared. The probe did not exercise a
real server or establish an actual commit. Preserve uncertain recovery until
the original outcome is established, and provide an authorized, exact-payload
replay or reconciliation path that works when a previously valid proof cannot
be read. Test the lost-response, unreadable-proof and recovery sequence.

**ADJ01-R07 — P2 open. The existing game-section browser regression fails.**
[ImmediateGame.tsx](../../web/src/pages/ImmediateGame.tsx#L780) mounts the
adjustments panel even when its tab is hidden. The existing
[ux-04.spec.ts](../../web/e2e/ux-04.spec.ts#L177) mock has no adjustment-ledger
route and returns a game object instead. The panel reads `data.totals.some`
and the React tree fails. Both desktop and phone cases failed before completing
their game-section checks. Update the synthetic API fixture to return a valid
adjustment ledger and rerun the browser regression; this result alone does not
establish that a correctly shaped live API response causes a product crash.

### Acceptance and validation

- **AC-ADJ-01 — Not fully verified.** Local manual and automatic adjustment
  component cases passed, but the uncertain-retry recovery in R06 fails.
  The ADJ-03 adjustment component gate requires safe retry behavior and should
  not be relied on until R06 is resolved and independently revalidated.
- **TC-ADJ-01 — Not fully verified.** Sign, bounds, reversal, idempotency,
  large-roster and component T13 checks passed locally. Full T12–T13,
  downstream reporting and live full-stack adjustment acceptance remain
  outstanding. Hosted CI for this working tree is unverified.
- `dotnet test backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~Adjustment|FullyQualifiedName~AutoPreview|FullyQualifiedName~AutoConfirmation|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 103/103, zero skipped.
- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend\Poker.slnx -c Release --no-restore`
  failed: 253 passed, 30 failed, none skipped. One failure timed out opening
  PostgreSQL during fixture setup; the other 29 reported port 5000 already in
  use during setup. These results do not establish product-test failures.
  The focused retry above passed, but the full suite has not passed this run.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 137/137.
  Web typecheck and build passed; build warned about a chunk over 500 kB.
  `npm.cmd --prefix web run lint` passed with two existing warnings.
- `npm.cmd --prefix web run test:e2e -- ux-04.spec.ts --workers=1`
  failed 2/2 with the fixture mismatch described in R07.
- Generated TypeScript contract and documentation checks passed, as did
  `git diff --check`. Migration tests used disposable databases; no application
  database migration was applied.

### Decision

**Not ready for merge.** Resolve R06 and R07 with separate approval, then
independently revalidate and rerun the failed checks. Keep ADJ-01 in progress;
hosted CI and the outstanding integrated criteria are not waived. This review
does not authorize fixes, status changes, a commit, push or deployment.

## 2026-12-31 — Codex combined revalidation with ADJ-02

Rechecked R06 and R07 and the shared adjustment gates in the working tree
against 9f96406. LED-02 and PART-01 meet their component prerequisites.
Unrelated LED changes were excluded. R01–R05 retain their prior dispositions.

### Findings

**ADJ01-R08 — P2 open. An uncommitted stale retry can block all new
adjustments for this account and game.** In web/src/pages/AdjustmentsPanel.tsx
lines 243–276 and 353–405, an already saved request survives every rejection.
If the first attempt never committed and another organizer advances the
version, an exact retry has no stored receipt and cannot satisfy the version
check in FinancialCommandTransaction.cs:134–199. Each further attempt uses
the same obsolete version. Restoring the request on reload leaves manual
entry and preview disabled. The test at AdjustmentsPanel.test.tsx:311–339
simulates eventual success even for a 409, which cannot happen in this case.

An in-memory Chromium probe with synthetic responses reproduced HTTP 500,
then two 409 responses with the same payload and key. After the game advanced
to version 2 the panel still offered only the version 1 retry. Add an
authorized, definitive outcome for an absent command whose version is
obsolete, distinct from a key mismatch or an ambiguous rejection. Allow
fresh review after that outcome. Preserve uncertain requests until resolved.
Test both a committed lost response and an uncommitted request overtaken by
another write, including a reload. Do not clear requests on every 409.

**ADJ01-R06 resolved for committed receipt recovery.** The PostgreSQL
lost-response test recovered the authorized exact receipt with a different
data-protection provider. Unreadable proofs could not authorize new writes.
Actor, payload and revoked permission checks passed. The Chromium probe
retained the original key and request after 500 then 400 and cleared them
after success. R08 concerns an absent receipt.

**ADJ01-R07 resolved.** The game fixtures now supply adjustment ledgers.
Desktop and phone game-section tests passed.

### Validation and decision

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 284/284 with zero skipped. Previous setup failures did not recur.
- `npm.cmd --prefix web run test -- --maxWorkers=2` passed 141/141.
  `npm.cmd --prefix web run test:e2e -- --workers=1` passed 36/36.
  The separate synthetic Vite/Chromium probe via `node --input-type=module`
  in web initially timed out at navigation and ran successfully with a
  longer navigation timeout. It reproduced R08.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
  `npm.cmd --prefix web run lint` passed with existing warnings in
  ReversalsPanel and ImmediateGame.

**Not ready for combined merge.** R08 prevents relying on safe retry for
the ADJ-03 prerequisite. Local sign, cap, audit, reversal, replay and T13
component checks passed. Full AC/TC evidence still needs integrated T12–T13,
reporting, settlement and hosted CI. Revalidation only was authorized.

## 2026-12-31 — Independent R08 revalidation

Codex reviewed the current working tree against 9f96406, focusing on the
transaction, both adjustment endpoints, saved requests and ADJ-02 preview
availability. LED-02 and PART-01 meet their component prerequisites.

**ADJ01-R08 resolved.** Authorization and command lookup precede the
version check. Exact committed retries replay the receipt. Only an absent
command with no conflicting legacy key and a strictly newer game version
produces the dedicated stale-uncommitted response. The delayed original
cannot subsequently commit. PostgreSQL tests covered manual and automatic
requests, lost responses, unreadable proofs, revoked access, changed keys
and concurrent writes. The UI preserves uncertain retries on ordinary
conflicts, clears the matching definitively stale request and prevents
new submissions when game refresh fails. R01–R07 remain closed. No new
actionable findings.

### Validation

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 289/289, zero skipped.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 145/145.
- `npm.cmd --prefix web run test:e2e -- adj-01.spec.ts ux-04.spec.ts --workers=1`
  passed 6/6. Desktop and phone used synthetic API responses to check
  manual and automatic recovery across reloads and game-section behavior.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
  `npm.cmd --prefix web run lint` passed with existing warnings in
  ReversalsPanel and ImmediateGame.

**Ready with caveats.** The local adjustment prerequisite for ADJ-03
passes again. R08 no longer blocks the combined change. Full AC-ADJ-01
and TC-ADJ-01 remain open for integrated reporting, remaining T12–T13
and downstream settlement evidence. Hosted CI remains unverified.
Revalidation only was authorized. No task status or implementation changed.
