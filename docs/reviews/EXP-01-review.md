# EXP-01 independent validation

## 2026-12-25 — Codex

### Scope

Reviewed the working tree on feat/exp-01-expenses against feefd27, including
untracked expense files, domain, API, persistence, migration, transaction
guards, contracts, editor, tests and task notes. TXN-01, MNY-01 component
readiness and UX-03 satisfy the prerequisites. Distribution and participant
lifecycle implementation are outside this review.

### Acceptance

- **Passed locally** — AC-EXP-01 payer normalization under D093, including
  a payer omitted from the submitted list. TC-EXP-01 covered precision,
  authorization, transaction rollback, retry, concurrency and contributor
  isolation. The T11 sample stores 100 cents and three unique contributors.
- **Failed** — preserving the intended contributor selection on refresh
  (FR-20, D015/D019). Unsupported text handling also needs correction.
- **Not verified** — T11 allocation of 34/33/33, defaults, overrides and
  removal, integrated T14 balances and hosted CI. EXP-02 and PART-01
  currently depend on EXP-01. The sequencing issue remains open.

### Findings

1. **EXP01-R01 — P1 — Open. A roster refresh silently changes the split.**
   web/src/pages/ExpensesPanel.tsx:209-222 filters missing contributors
   from the draft and sends the latest version. The panel remains mounted
   at web/src/pages/ImmediateGame.tsx:463. In a Chromium probe adapted
   in memory from web/e2e/exp-01.spec.ts, select Alex as payer and Blair
   as contributor for INR 60.00 at version 1. Remove Blair and trigger the
   realtime refresh callback at version 2. Record expense stays available.
   The captured POST contained an empty contributor array and version 2.
   Payer normalization leaves Alex alone. The server cannot detect the
   changed intent from this payload. Invalidate affected drafts and require
   explicit review before sending. Test removal while editing and confirm
   no POST until the organizer accepts a revised selection.

2. **EXP01-R02 — P2 — Open. Unsupported text reaches persistence.**
   backend/src/Poker.Domain/Financial/ExpenseRules.cs:52-61,128-136
   validates trimmed lengths but accepts an embedded U+0000 in description,
   category or note. PostgreSQL character columns cannot store that value.
   The validation filter at backend/src/Poker.Api/Games/ExpenseEndpoints.cs:20
   only handles ExpenseValidationException. A storage error can therefore
   leave the client retrying an unsavable command. This is a static finding.
   The HTTP failure was not exercised. Reject embedded NUL before persistence
   and test HTTP 400 with unchanged version and no command or ledger effects.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 132/132
  against an isolated PostgreSQL 16 container, subsequently removed.
- `npm.cmd --prefix web run test -- --maxWorkers=3` had two expense
  timeouts. Rerunning with `--maxWorkers=1` passed 80/80.
- In web, `node node_modules/@playwright/test/cli.js test exp-01.spec.ts --workers=1`
  passed 2/2 with a temporary Vite server after a CLI server lock.
  The browser tests and additional roster probe used synthetic mocked APIs.
- `npm.cmd --prefix web run typecheck`,
  `npm.cmd --prefix contracts/typescript run check` and `git diff --check` passed.

### Decision

**Not ready.** R01 blocks readiness. Both findings await separate fix
approval and retest. No task closure or publication authorized.

## 2026-12-26 — Codex independent revalidation

### Scope and follow-up

Retested the two approved fixes in the working tree based on feefd27.
No additional actionable findings in the reviewed changes.

- **EXP01-R01 (P1) — Resolved.** In web/src/pages/ExpensesPanel.tsx:209-246,
  the editor checks the original draft version before submitting. Repeated
  the earlier Chromium scenario using an in-memory adaptation of the
  synthetic EXP-01 fixture. Removing Blair during the INR 60.00 draft
  disabled recording. A forced form submit sent no POST. Reviewing the
  revised list also sent none. Explicit recording then sent one version-2
  request with Alex as payer and no additional contributors. Unit tests
  also cover replacing a removed payer.
- **EXP01-R02 (P2) — Resolved.** ExpenseRules.cs:52-55,130-135 rejects
  embedded NUL. ExpenseTests.cs:228-255 exercised description, category
  and note separately via HTTP. All returned 400 with version 1 unchanged
  and no entries, contributors, commands, audit events or outbox rows.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 135/135
  on disposable PostgreSQL 16. The container was removed.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 82/82.
- In web, `node node_modules/@playwright/test/cli.js test exp-01.spec.ts --workers=1`
  passed desktop and phone (2/2) on temporary Vite. Browser cases used
  mocked APIs. The separate roster probe passed.
- `npm.cmd --prefix web run typecheck`,
  `npm.cmd --prefix contracts/typescript run check` and `git diff --check` passed.

### Acceptance and decision

**Ready with caveats** for the local expense recording component. AC-EXP-01
and local TC-EXP-01 payer, precision, validation and authorization cases
passed. Full task closure remains unverified. T11 allocation, default changes,
overrides and removal, integrated T14 balances and hosted CI remain outstanding.
PART-01 and EXP-02 still require EXP-01 under the current roadmap. This review
does not change that prerequisite, close the task or authorize publication.
