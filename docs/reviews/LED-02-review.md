# LED-02 validation

## 2026-12-24 — Codex independent review

### Scope

Reviewed LED-02 returns in the working tree at b460035, including domain,
API, transaction integration, contracts, UI and tests. LED-01 meets its
component prerequisite. Earlier ledger and money changes were outside
scope except where used by returns.

### Acceptance

- AC-LED-02 excess counts, atomic validation and provisional settlement
  block passed locally. The test posts 850 against 400 and then a separate
  1,700 against 1,500 issued, so the cumulative total is 2,550. The exact
  1,700 aggregate scenario is not independently demonstrated by this fixture.
- FR-05/D006 explicit zero failed in the product UI and read projection.
- TC-LED-02 exact conversion, numeric boundaries, retry, authorization and
  competing commands passed locally. T10 reversal/replay remains unverified
  until LED-03. T14 component tests passed. REC-01 reconciliation and
  hosted CI were not verified.

### Findings

1. **LED02-R01 — P1 — Open. Missing returns look like recorded zero.**
   backend/src/Poker.Infrastructure/Persistence/GameStore.Returns.cs:60
   substitutes zero for a missing aggregate. ReturnTotal at
   backend/src/Poker.Application/Financial/Returns.cs:21 carries no presence
   flag. web/src/pages/ReturnsPanel.tsx:80,222,287 displays zero and enables
   submission on an untouched form. ReturnsPanel.test.tsx:105 clicks without
   entering zero. An operator cannot identify missing counts and can record
   a loss by accepting the default. Preserve presence in GET and the UI,
   require deliberate zero entry and test missing versus zero after reload.
2. **LED02-R02 — P1 — Open. A prior draft can post to another player.**
   web/src/pages/ReturnsPanel.tsx:113,176-178,231,291-296 retains shared
   values after success and when switching or automatically replacing the
   selected participant. A Chromium probe recorded 850 for Alice, selected
   Bob and clicked Record return without editing. The second POST contained
   Bob, 850 and version 2. The new key permits another financial effect.
   Scope drafts to the participant, clear confirmed input and require fresh
   input when selection changes. Test both modes and participant removal.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 113/113
  with disposable PostgreSQL.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 73/73.
- `npm.cmd --prefix web run typecheck`,
  `npm.cmd --prefix contracts/typescript run check` and
  `git diff --check` passed.
- Inline Node Playwright probe on temporary Vite at /games/immediate with
  mocked auth and API reproduced both UI findings. No live provider or
  end-to-end browser-to-database run.

### Decision

**Not ready.** Both findings require explicit fix approval and revalidation.
No implementation, status change or publication authorized by this review.

## 2026-12-24 — Approved finding fixes and revalidation

The user explicitly approved LED02-R01 and LED02-R02 via `/autoApprove`.

- **LED02-R01 — Fixed.** `ReturnTotal` and GET now carry `hasRecordedReturn`.
  A participant with no Return entry remains visibly unrecorded even though
  its numeric total is zero. The UI starts with a blank amount and only records
  zero after deliberate input. API integration and UI tests distinguish the
  missing state from an explicit zero after the ledger reload.
- **LED02-R02 — Fixed.** Participant selection and draft values are managed as
  one form state. Selecting another participant or automatically replacing a
  removed participant clears both input modes; a successful save also clears
  the confirmed amount. UI tests cover both entry modes, participant removal
  and post-save clearing.
- `dotnet build .\backend\Poker.slnx -c Release --no-restore` passed with no
  warnings or errors.
- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~Return|FullyQualifiedName~ApiContractTests'` passed
  24/24 against disposable PostgreSQL 16; the container was stopped and
  removed afterward.
- `npm.cmd --prefix .\web run test -- --maxWorkers=3` passed 76/76; the
  final focused `ReturnsPanel` run passed 6/6. Web typecheck passed. Web lint
  reports only the pre-existing `ImmediateGame.tsx` Fast Refresh warning.
- `npm.cmd --prefix .\contracts\typescript run check`, docs validation and
  `git diff --check` passed. The generated TypeScript contract matches the
  updated OpenAPI snapshot.

**Finding disposition:** LED02-R01 and LED02-R02 are fixed. LED-02 remains in
progress: T10 reversal/replay depends on LED-03, and hosted CI/REC-01 evidence
remain outstanding. No completion, commit or push is claimed.

## 2026-12-24 — Codex final revalidation

### Scope and acceptance

Revalidated the current working tree based on `b460035`, including return
conversion, cumulative limits, explicit-zero presence, authorization,
idempotency, UI draft isolation, and the task dependency graph. The reported
implementation cases for AC-LED-02 and the approved fixes remain locally
verified. T10 reversal/replay and hosted CI remain unverified.

### Prior findings

- **LED02-R01 and LED02-R02 remain fixed** for the reported cases.

### New finding

3. **LED02-R03 — P2 — Open: T10 acceptance and LED-03 sequencing are
   circular.** `docs/roadmap/implementation-backlog.md:308,313` requires T10
   for LED-02 and states that T10 reversal/replay depends on LED-03.
   `docs/roadmap/task-dependencies.md:55` makes LED-02 a prerequisite of
   LED-03 without a component-ready qualifier. Consequently LED-02 cannot
   satisfy its final acceptance before LED-03, while LED-03 cannot start until
   LED-02 is complete. Add an independently reviewed LED-02 component-ready
   gate for downstream work, keep T10 reversal/replay mandatory for final
   completion, and update the dependency edge to that gate. No roadmap/status
   change is authorized by this review.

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

**Not ready.** LED02-R03 is an unresolved task-sequencing blocker. T10
reversal/replay and hosted CI are also outstanding. Do not mark LED-02
complete or merge as a fully accepted task until the sequencing finding is
resolved and required evidence is recorded.

## 2026-12-24 — Approved LED02-R03 correction and revalidation

The user explicitly approved a roadmap-only correction for **LED02-R03**.
The backlog now defines an independently reviewed LED-02 component-ready
gate. Both PART-01 and LED-03 use that gate, allowing the transition plan and
then reversal work to proceed without the indirect LED-02 → LED-03 → PART-01
→ LED-02 dependency cycle. T10 reversal/replay remains mandatory final LED-02
evidence. No acceptance criterion was removed or waived.

### Revalidation

- **LED02-R01 and LED02-R02 remain fixed** for the reported cases.
- **LED02-R03 resolved.** The backlog, dependency graph and progress now
  consistently distinguish LED-02 component readiness from final completion.
  PART-01 and LED-03 are unblocked by the gate, subject to their other
  prerequisites.
  AC-LED-02 local evidence covers both approved excess-return examples,
  explicit-zero versus missing returns, exact/inexact conversion, D085
  cumulative limits, transactional writes, authorization, same-key replay,
  concurrency and the UI draft cases. The new gate permits LED-03 work but
  does not waive T10.
- **T10 reversal/replay remains unverified** until LED-03 integration. LED-02
  remains In progress and is not complete.

### Checks and decision

- Local checks remain: backend 113/113, web 76/76, E2E 28/28, typecheck,
  lint, production build, contract check, docs check, scoped C# format and
  `git diff --check` passed.
- PR #16's Repository quality and Terraform plan-only checks passed for
  revision `3e853ff`; the sequencing correction is documentation-only.
  Hosted checks for the correction PR must also pass before final acceptance.

**Ready with caveats for LED-03 dependent work; not ready for LED-02 closure.**
The component-ready prerequisite is verified. Preserve T10 reversal/replay
as mandatory final evidence.

## 2026-12-30 — Completion revalidation

### Scope and acceptance

Revalidated LED-02 on merged main `9f96406`. LED-01's independently reviewed
component-ready prerequisite passed. LED02-R01 through LED02-R03 retain their
recorded resolved dispositions.

- **AC-LED-02 — Partially verified.** Local PostgreSQL tests accept Alice's
  850 returned against 400 issued, reject invalid and over-limit input
  atomically, and block a provisional end transition after a financial entry.
  The existing excess-return test records another 1,700 for a second player:
  the aggregate is 2,550 returned against 1,500 issued, not the specified
  1,700 against 1,500. An actual settlement preview/confirmation that blocks
  specifically on the unresolved discrepancy remains unverified; the
  provisional end guard rejects financial games generally.
- **TC-LED-02 — Partially verified.** Local exact/inexact conversion,
  explicit zero, limits, retries, concurrent returns and T14 component checks
  passed. The LED-03 return reversal test preserves the original and replays
  the same result; the T10 cap reversal/replay and `0.333` rejection also pass.
  Full Game 01 reconciliation and settlement are downstream.
- **Hosted CI — Passed.** PR #29 Repository quality and Terraform plan-only
  checks passed on head `6814d496eeab0690b6e33982363199f398393d15`;
  the merge commit is `9f9640667a65e774feee1cf5b9b3cbacb9d0c579`.

### Validation

- `dotnet test backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~BuyIn|FullyQualifiedName~Return|FullyQualifiedName~Reversal|FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~ReversedPurchase|FullyQualifiedName~ReversesPurchase'`
  passed 70/70, with zero skipped.
- `npm.cmd --prefix web run test -- BuyInPanel ReturnsPanel` passed 7/7 in
  one test file, and `npm.cmd --prefix web run test -- --maxWorkers=3`
  passed 124/124. Web typecheck and generated TypeScript contract check passed.

### Decision

**Not ready for task closure.** Keep LED-02 In progress until the exact
game-wide excess-return case and reconciliation-dependent settlement block
are verified. The user's completion request does not authorize implementation
edits or waive missing evidence.

## 2026-12-30 — Independent validation of exact excess returns

Reviewed the working tree against 9f96406. LED-01's component prerequisite
is satisfied. LED02-R01 through R03 retain their previous dispositions.
Only validation was approved.

### Findings

- **LED02-R04 — P2, open.** [Dependency register](../roadmap/task-dependencies.md#dependency-register)
  lines 52, 60, 63 and 65–66 require LED-02 completion before ADJ-01 and
  SET-01 can lead to REC-01 and SET-05. Yet [AC-LED-02](../roadmap/implementation-backlog.md#led-02--implement-returns-and-exact-conversion-checks)
  line 362 requires settlement blocking pending reconciliation.
  GameStore.cs:159–163 rejects ending any game with financial entries.
  It cannot distinguish a reconciled game from one with a 200-point surplus.
  This leaves no scheduled path to verify that criterion. Seek approval to
  allow the reviewed LED-02 component as the input to ADJ-01 and SET-01,
  retaining the other prerequisites and final LED-02 settlement evidence.
  Verify the same game is blocked before reconciliation and can proceed
  after reconciliation with all other conditions satisfied.

### Evidence

- ReturnTests.cs:63–140 passes both cases. Alice returns 850 against 400.
  At 200 points per unit the second participant's 4.25 units add 850.
  The API ledger and persisted returns total 1,700 against 1,500 issued.
  The separate 2,550 case remains covered. No defect found in the test change.
- `dotnet test backend\Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~BuyIn|FullyQualifiedName~Return|FullyQualifiedName~Reversal|FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~ReversedPurchase|FullyQualifiedName~ReversesPurchase'`
  passed 71/71 with zero skipped, including exact conversion, limits, explicit
  zero, atomic rejection, concurrency, T10 replay and T14 component checks.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 124/124.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
- PR #29 checks cover the earlier revision. The new test remains uncommitted
  and has no verified hosted CI result.

**Not ready for task closure.** The numeric case is independently verified
locally. Settlement behavior and hosted CI for this revision remain open.

## 2026-12-30 — Approved LED02-R04 dependency correction

The user explicitly approved changing the ADJ-01 and SET-01 LED-02
prerequisites to the independently reviewed component-ready gate. Their other
prerequisites and LED-02's reconciliation/settlement acceptance are unchanged.
The backlog and dependency register now reflect those direct edges.

**LED02-R04 — Partially addressed, pending independent revalidation.** REC-01
still requires completed LED-03 and EXP-02, whose documented integrated
scenarios include downstream reconciliation or settlement evidence. This
correction alone does not establish a complete path to REC-01. Those task
gates have not been changed or independently assessed in this correction.
LED-02 remains In progress; no downstream task is authorized by this edit.

## 2026-12-30 — Independent LED02-R04 revalidation

**LED02-R04 resolved for the approved dependency correction.** The backlog
and dependency register agree on both prerequisites. ADJ-01 can use the
reviewed LED-02 and PART-01 components. SET-01 can use the LED-02 component
and still requires LED-01, EXP-02 and ADJ-01. Neither path now requires
LED-02 completion before reconciliation can be implemented. The progress
entry preserves the settlement criterion. No new finding in this change.

Compared both cards and register rows with the baseline at 9f96406 and
checked the LED-02 component gate, integration rules and REC-01 card.
`python tools/check_docs.py` passed for 102 files and `git diff --check`
passed. This documentation review did not rerun application tests.

**Ready with caveats for the dependency correction.** REC-01 still requires
completed LED-03 and EXP-02. Those separate blockers remain unchanged.
LED-02 remains in progress pending reconciliation-based settlement evidence
and hosted CI for the exact excess-return test. No further edits authorized.
