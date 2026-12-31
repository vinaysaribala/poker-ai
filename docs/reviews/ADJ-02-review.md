# ADJ-02 independent review

## 2026-12-30 — Codex review of the read-only Auto Adjust preview

Reviewed the working tree against main at 9f96406. The preview shares
uncommitted files with ADJ-01. Scope included the calculator, ledger input,
preview builder, route, contracts, UI, tests and evidence. Unrelated LED
changes and the separate manual command were outside this review. LED-01
is recorded complete and the [ADJ-01 manual prerequisite](ADJ-01-review.md)
passed independent revalidation.

### Findings

No actionable findings in the reviewed preview. Under FR-21 and D103–D110,
the ledger supplies corrected poker points in original join order, excluding
expenses and reversed entries. AutoAdjustment.Calculate uses exact integer
division and ranks fractional remainders before applying the sign. The
discrepancy magnitude cannot exceed the eligible total, so each exact share
is at most that participant's integer balance magnitude. Rounding up a share
with a nonzero remainder therefore cannot cross break-even.

### Acceptance

- **AC-ADJ-02 passed locally for preview.** The active-game permission check
  and explicit returns precede calculation. The no-store GET left the game
  version and adjustment, command, audit and outbox counts unchanged. The UI
  distinguishes current, proposed and projected points and offers no automatic
  confirmation action.
- **TC-ADJ-02 partially verified.** Tests covered 14,641 small vectors for
  conservation, direction and bounds, plus specific remainder ties, wide
  arithmetic and mirrored T13 cases. After a manual deduction of 5 from
  +80, the preview allocated the remaining 15 as deductions of 10 and 5.
  Tests also covered missing returns, denied access and late responses.
  Integrated T12–T13, including preview after rejoin and rejection of stale
  confirmations, remain unverified. Confirmation belongs to ADJ-01.

### Validation

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 60/60 with no skips.
- `npm.cmd --prefix web run test -- --maxWorkers=3` passed 133/133.
  `npm.cmd --prefix web run typecheck` and
  `npm.cmd --prefix contracts/typescript run check` passed.
- An in-memory Vite and Chromium probe via `node --input-type=module` in web
  passed with synthetic API responses. It showed the unrecorded label and
  a +20 result projected to zero, removed the proposal on a version change
  and observed no POST. This was a component check.
- `python tools/check_docs.py` and `git diff --check` passed.

### Decision

**Ready with caveats for the read-only preview.** Keep ADJ-02 in progress
pending integrated acceptance and hosted CI. Review only was requested.
No fixes, completion or downstream implementation were authorized.

## 2026-12-30 — Merge-readiness review

Reviewed the current ADJ-02 preview and its shared ADJ-01 implementation
against main `9f96406`, including contracts, tests, documentation and approved
dependency changes. The ADJ-01 manual component and LED-01 prerequisites
retain their previously reviewed local evidence.

### Findings and acceptance

No new finding in the preview calculation. The separate
[ADJ01-R06 and ADJ01-R07](ADJ-01-review.md#2026-12-30--merge-readiness-review)
findings affect the shared confirmation and browser regression and block the
combined merge. R06 also prevents relying on the ADJ-01 safe-retry gate for
ADJ-03 until independent revalidation.

- **AC-ADJ-02 — Passed locally for the reviewed preview.** Exact allocation,
  bounds, join-order ties, explicit returns, authorization and no writes
  before confirmation have focused component coverage.
- **TC-ADJ-02 — Not fully verified.** Local boundary/property cases and the
  component T13 calculation passed; integrated T12–T13, including rejoin and
  downstream settlement journeys, and hosted CI remain outstanding.

### Validation

- `dotnet test backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~Adjustment|FullyQualifiedName~AutoPreview|FullyQualifiedName~AutoConfirmation|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 103/103 with no skips.
- The full backend run with `POKER_INVITATION_BROWSER=1` failed 30/283 during
  setup: one PostgreSQL connection timed out and 29 attempts reported port 5000
  in use. The focused run passed; full-suite success is not claimed.
- Web unit tests passed 137/137; typecheck, build, lint and generated contract
  checks passed, with build and lint warnings. The responsive game-section
  browser regression failed 2/2 as documented in ADJ01-R07.
- Documentation and `git diff --check` passed. No application database
  migration was applied.

### Decision

**Ready with caveats for the preview component; not ready for the combined
merge.** Keep ADJ-02 in progress. Resolve and independently revalidate the
shared findings, rerun failed checks, and retain all integrated and hosted
acceptance requirements. No fixes, task closure, commit or push were authorized.

## 2026-12-31 — Codex combined revalidation with ADJ-01

Reviewed the working tree against 9f96406. LED-01 and the ADJ-01 manual
prerequisite were previously verified. No new preview-specific finding.
AC-ADJ-02 passed locally for read-only allocation, including both signs,
corrected weights, joining-order ties, break-even bounds and no mutation.
TC-ADJ-02 retains local property and T13 coverage. Full T12–T13, downstream
settlement and hosted CI remain unverified.

The [companion review](ADJ-01-review.md#2026-12-31--codex-combined-revalidation-with-adj-02)
records R06 and R07 resolved and R08 open. A stale saved confirmation can
prevent requesting a new preview. The synthetic Chromium probe reproduced
this when the first attempt was uncertain and repeated retries conflicted.

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 284/284, zero skipped.
- `npm.cmd --prefix web run test -- --maxWorkers=2` passed 141/141.
  `npm.cmd --prefix web run test:e2e -- --workers=1` passed 36/36.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
  `npm.cmd --prefix web run lint` passed with two existing warnings.

**Ready with caveats for preview.** The combined merge remains blocked by
ADJ01-R08. Revalidation only was authorized. No task closure or fixes.

## 2026-12-31 — Independent R08 revalidation

Codex reviewed the shared retry changes against 9f96406. LED-01 and the
ADJ-01 manual prerequisite remain satisfied. [ADJ01-R08 is resolved](ADJ-01-review.md#2026-12-31--independent-r08-revalidation).
The preview becomes available again after a definitively stale saved
request and successful refresh, including across reloads. Ambiguous
conflicts retain recovery state. No new actionable findings.

- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 289/289, zero skipped, including allocation and no-write checks.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 145/145.
  `npm.cmd --prefix web run test:e2e -- adj-01.spec.ts ux-04.spec.ts --workers=1`
  passed 6/6 with synthetic desktop and phone API fixtures.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix contracts/typescript run check`,
  `python tools/check_docs.py` and `git diff --check` passed.
  `npm.cmd --prefix web run lint` passed with two existing warnings.

**Ready with caveats.** AC-ADJ-02 passes locally for preview and both
ADJ-03 component prerequisites are satisfied. Integrated T12–T13 and
downstream settlement evidence for TC-ADJ-02 and hosted CI remain open.
Revalidation only was authorized. No task closure or implementation edits.
