# MNY-01 validation

## 2026-12-23 — Codex independent review

Working tree based on `b460035`. DB-01 and API-01 have recorded completion
evidence. Reviewed SettlementMoney, the changed transaction tests, the
calculation tests and learning notes against FR-06, NFR-02, D005, D085–D090
and the task test matrix.

### Acceptance

- **AC-MNY-01 passed locally.** T14 produces −1, 0, +1 cents in original
  join order despite shuffled inputs. Signed floors, repeating ratios,
  ordering by remainder before join order, independent point and expense
  reconciliation, final range checks and transactional rollback passed.
  PostgreSQL preserved both signed storage limits.
- **TC-MNY-01 unverified.** No REC-01 preview comparison was run. Synthetic
  .NET serialization passed for both currency labels.

### Open findings

1. **MNY01-R01 · P2 — Required preview evidence has a circular dependency.**
   `docs/roadmap/implementation-backlog.md:279–284` requires known-total USD
   and INR previews in REC-01 for completion. `docs/roadmap/task-dependencies.md:62`
   requires MNY-01 before REC-01. The current tests cannot satisfy both gates.
   Obtain an explicit roadmap decision separating a reproducible, known-total
   USD/INR component check from the composed REC-01 preview comparison.
   Preserve the latter as mandatory and outstanding. No waiver assumed.
2. **MNY01-R02 · P2 — Synthetic DTO loses precision in JavaScript.**
   `backend/tests/Poker.Api.IntegrationTests/SettlementMoneyTests.cs:157–171`
   serializes a long as a JSON number and reads it back only with .NET.
   JavaScript parsed ±9,999,999,999,999,999 as ±10,000,000,000,000,000.
   The test therefore cannot establish exact web transport. Use an invariant
   integer string in a synthetic wire contract per `docs/api-design.md:10`
   and verify both boundaries through a JavaScript round trip. This affects
   test evidence. No production money DTO or endpoint was introduced.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~FinancialCommandTransactionTests'` passed 39/39.
- `dotnet test .\backend\Poker.slnx -c Release --no-build` passed 95/95
  including the focused tests. Disposable PostgreSQL 16 was removed.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  passed for all three changed or new C# files.
- `node -e "for(const n of ['9999999999999999','-9999999999999999'])console.log(n,JSON.stringify(JSON.parse(n)))"`
  reproduced the precision loss. `git diff --check` passed for tracked changes.
  Hosted CI was not verified.

**Not ready for closure.** R01 and R02 remain open. No implementation,
roadmap or status changes were authorized.

## 2026-12-23 — Codex independent revalidation

Working tree based on `b460035`. AC-MNY-01 and the component-ready
prerequisite passed independent review. No new findings.

- **MNY01-R01 resolved.** PLANS.md, the backlog, dependencies and testing
  roadmap agree that component readiness permits dependent work. The
  known-total tests split 1,000 cents into 334, 333, 333 and 10,000 paise
  into 3,334, 3,333, 3,333. Each balances the matching debit exactly.
  T14, discrepancy rejection, PostgreSQL storage and atomic overflow rollback
  passed. REC-01 still owns the required integrated comparison.
- **MNY01-R02 resolved for the synthetic DTO.** Invariant integer strings
  preserved both ±9,999,999,999,999,999 boundaries for USD and INR through
  .NET serialization, Node.js JSON and BigInt validation, and .NET readback.
  No production browser contract was tested.

### Checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~FinancialCommandTransactionTests'` passed 43/43.
- `dotnet test .\backend\Poker.slnx -c Release --no-build` passed 99/99,
  including the focused tests. Disposable PostgreSQL 16 was removed.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  passed for the four changed or new C# files. `git diff --check` passed
  for tracked changes. Hosted CI was not verified.

**Ready for dependent work. Not ready for final task closure.** TC-MNY-01
requires actual REC-01 USD and INR previews against known totals. This
remains unverified. No implementation or task status changes.

## 2026-12-23 — Codex follow-up revalidation

Working tree based on `b460035`. R01 and R02 remain resolved. No new
findings. AC-MNY-01 passed again, including T14, original join order,
unreconciled point rejection and atomic overflow rollback. Known USD and
INR totals, exact PostgreSQL storage and synthetic JavaScript string
round trips at both signed boundaries passed.

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~FinancialCommandTransactionTests'` passed 43/43.
- `dotnet test .\backend\Poker.slnx -c Release --no-build` passed 99/99
  including the focused tests. The disposable PostgreSQL 16 container was removed.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  passed for all four changed or new C# files. `git diff --check` passed
  for tracked changes. Hosted CI was not verified.

**Ready for dependent work.** Progress and backlog now record the passed
component gate. Final closure still requires TC-MNY-01 against actual
REC-01 USD and INR previews. No implementation or status changes.

## 2026-12-24 — Codex final revalidation

### Scope and acceptance

Revalidated the current working tree based on `b460035`, including the MNY-01
allocation, exact-storage and synthetic DTO tests, roadmap gate, and related
learning notes. **AC-MNY-01 and the independently reviewed component-ready
gate remain passed locally.** TC-MNY-01 remains unverified: no actual REC-01
USD/INR preview comparison has been run.

### Prior findings

- **MNY01-R01 and MNY01-R02 remain resolved** for their approved scope.
- No new MNY-01 findings.

### Validation

- Full backend suite: `dotnet test .\backend\Poker.slnx -c Release --no-restore`
  passed 113/113 against disposable PostgreSQL 16; the container was removed.
- The MNY-01 synthetic DTO tests cover both signed storage boundaries for USD
  and INR through .NET JSON, Node.js JSON/BigInt validation and .NET readback.
- `npm.cmd --prefix .\web run test -- --maxWorkers=3` passed 76/76;
  typecheck, lint, production build, contract check, docs check (85 files),
  and `git diff --check` passed. Lint retains the existing Fast Refresh
  warning; build retains the large-chunk advisory.
- Scoped C# formatting passed for 24 changed C# files. Hosted CI and the
  REC-01 preview comparison were not verified.

### Decision

**Ready with caveats for dependent work; not ready for task closure.**
Component readiness remains independently verified. Preserve TC-MNY-01's
REC-01 USD/INR preview evidence and hosted CI as outstanding.
