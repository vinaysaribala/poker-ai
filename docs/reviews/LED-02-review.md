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
