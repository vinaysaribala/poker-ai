# EXP-02 — Expense distribution and overrides

## 2026-12-27 — Independent validation by Codex

Reviewed the working tree on `feat/exp-02-expense-allocation` against
`a0510c1`, including the new domain service, persistence entity, migration,
API contracts, tests, editor and learning notes. EXP-01 and PART-01 passed
their component gates. See the [task card](../roadmap/implementation-backlog.md#exp-02--implement-expense-distribution-and-override-rules)
and [testing roadmap](../roadmap/testing-roadmap.md).

### Open findings

1. **EXP02-R01 · P1 · Default mode can block the next expense or display
   the wrong split.** In `web/src/pages/ExpensesPanel.tsx:270–275,357–368`,
   saving empty defaults when no expense depends on them sets useDefaults
   to true, then disables the mode selector and contributor checkboxes.
   Recording submits empty defaults and the server rejects it (D092).
   After a successful default expense, line 201 clears contributors while
   default mode stays active. The next form can show only the payer checked
   even though the server also charges the defaults. Derive checked members
   from current defaults plus payer in default mode, preserve the custom
   draft separately and exit default mode when defaults are cleared.
   Test clearing, a second expense, payer changes and switching back to custom.
   Found by code inspection.
2. **EXP02-R02 · P1 · Default-only participant removal violates a foreign key.**
   In `backend/src/Poker.Infrastructure/Persistence/GameStore.cs:302–321`,
   a participant selected as a default before any financial activity passes
   both removal guards. The new restricted foreign key in
   `Migrations/20261227170210_Exp02ExpenseAllocation.cs:98–104` prevents
   that delete at SaveChanges. Handle the default reference explicitly
   before deletion, returning a controlled conflict if it must be cleared
   first. Test the API response and atomic state with PostgreSQL. Found by
   inspection of the existing direct removal path, independent of REC-01.
3. **EXP02-R03 · P1 · Four browser regressions reproduced.**
   `web/e2e/exp-01.spec.ts:67–72,99–101` and
   `web/e2e/ux-04.spec.ts:139–149` still supply the old ledger shape.
   The editor reads defaultContributorParticipantIds and renders
   allocations.map (`ExpensesPanel.tsx:131–132,339,358`). The run logged an
   undefined map error and both journeys failed on desktop and phone.
   Supply current ledger and allocation fields and assert useGameDefaults
   in the custom request. Retain recovery and navigation assertions and
   exercise default edits against a custom split in the browser.
4. **EXP02-R04 · P1 · CI formatter rejects the migration.**
   `backend/src/Poker.Infrastructure/Persistence/Migrations/20261227170210_Exp02ExpenseAllocation.cs:1`
   has a UTF-8 byte order mark. The solution formatter reported CHARSET
   even with LF line endings. Save as UTF-8 without BOM and rerun the
   solution formatter without changing migration SQL.

### Acceptance and checks

- **AC-EXP-02 passed for server calculations.** Property, boundary and API
  tests verify exact sums, payer inclusion once and original join order.
  T11 recalculation produced 34/33/33 while preserving a 50/50 override.
  The editor still needs R01 verification.
- **TC-EXP-02 incomplete.** Browser regressions failed. The signed T14
  example passed. Full G02–G05 comparisons and integrated removal,
  reversal/rejoin and allocation comparisons remain unverified. REC-01
  owns atomic transition application. Keep EXP-01 final acceptance open.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 169/169
  including the migration backfill and API checks.
- `npm.cmd --prefix web run test -- --maxWorkers=2` passed 97/98 during
  concurrent checks (GroupSettings.test.tsx:70). The unchanged standalone
  `npm.cmd --prefix web run test` passed 98/98. Cause undetermined.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix web run lint`
  and `npm.cmd --prefix contracts/typescript run check` passed. Lint
  retained the two existing warnings in ReversalsPanel and ImmediateGame.
- In an isolated web copy, `npm.cmd ci --prefer-offline --no-audit --no-fund`
  and `npm.cmd run build` passed with a bundle-size advisory.
  `npm.cmd run test:e2e -- --workers=4 --reporter=list` failed 4/32.
- `git diff --check` passed. Local whitespace verification flagged
  Windows line endings and encoding. In a temporary LF copy preserving
  encoding, `dotnet format backend/Poker.slnx --verify-no-changes`
  failed with R04. Hosted CI and live browser/API integration unverified.

### Decision

**Not ready.** R01–R04 remain open. Recheck the affected paths, full
browser suite and formatter after approved fixes. Validation only.
No implementation, status change, commit or push authorized.

## 2026-12-27 — Independent revalidation by Codex

Reviewed the current uncommitted EXP-02 working tree against `a0510c1`.
This entry supersedes the original dispositions for R01–R04.

### Findings

- **EXP02-R01 · P1 · Partially resolved, open.** Local clearing, switching
  modes, changing payer and consecutive default expenses pass. In
  `web/src/pages/ExpensesPanel.tsx:126–133`, refreshing the ledger replaces
  the default IDs but leaves `useDefaults` unchanged. Only the local save
  path at line 272 resets it on clear. Lines 356–366 then disable both
  the checked toggle and the custom contributor controls. Lines 242–244
  still request defaults, which the server rejects for an empty selection.

  Reproduced in isolated Chromium using synthetic API responses. Start with
  Blair as default and Alex as payer. Record a default expense at version 1
  and return a version 2 receipt. Refresh to version 4 with no active expenses
  and empty defaults, simulating another organizer reversing the expense
  and clearing defaults. Fill the next amount and description. The default
  toggle was checked and disabled, Blair was disabled and Record expense
  was enabled. This verifies the UI state, not a live multi-user transaction.
  On an authoritative empty ledger selection, exit default mode and allow
  custom entry. Keep pending retry payloads intact. Add a regression for
  refreshed defaults without pressing Save game defaults in this session.
- **EXP02-R02 closed.** The removal guard checks game default contributors.
  `CannotRemoveParticipantUsedOnlyByExpenseDefaults` passed with HTTP 409,
  original membership, defaults and version preserved.
- **EXP02-R03 closed.** EXP-01 and UX-04 passed on desktop and phone with
  updated ledger fixtures. EXP-01 verified custom shares after editing defaults.
- **EXP02-R04 closed.** The migration encoding passed the solution formatter
  in a temporary LF copy preserving the working files' encoding.

### Acceptance and verification

AC-EXP-02 passed for exact shares, payer inclusion and original join order.
TC-EXP-02 remains incomplete. Local T11 allocation and the signed T14 example
passed. Full G02–G05 comparisons, integrated removal and reversal/rejoin
comparisons, live multi-user behavior and hosted CI remain unverified.

- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 170/170.
- `dotnet format backend/Poker.slnx --verify-no-changes` passed in the LF copy.
- `npm.cmd --prefix web run test -- --maxWorkers=2` had two five-second
  timeouts during concurrent checks. Unchanged standalone runs of
  `npm.cmd --prefix web run test -- ExpensesPanel` and
  `npm.cmd --prefix web run test` passed 12/12 and 100/100 respectively.
- `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix web run lint` and
  `npm.cmd --prefix contracts/typescript run check` passed with existing lint warnings.
- In the isolated web copy, `npm.cmd ci --prefer-offline --no-audit --no-fund`
  and `npm.cmd run build` passed with a bundle-size advisory.
  `npm.cmd run test:e2e -- --workers=4 --reporter=list` passed 32/32.
  A separate Playwright check via `node --input-type=module` reproduced R01.
- `git diff --check` passed with line-ending warnings.

**Not ready.** R01 still blocks acceptance. This revalidation updated only
the review record. No task completion or publication is claimed.

## 2026-12-27 — Approved EXP02-R01 refresh fix

Codex applied the approved follow-up in the working tree based on
`a0510c1`. When a refreshed ledger has no default contributors, the
editor exits default mode. The saved retry command remains separate.

- `npm.cmd --prefix web run test -- ExpensesPanel -t "remote clear"`
  reproduced both failures before the fix. Afterward,
  `npm.cmd --prefix web run test -- ExpensesPanel` passed 14/14 including
  the custom submission and unchanged retry body and key.
- `npm.cmd --prefix web run test` passed 102/102. Typecheck and lint
  passed with the two existing lint warnings.
- In the isolated web copy, the Chromium check with synthetic responses
  confirmed a custom POST with Blair selected and expected version 4
  after the defaults disappeared.
  `npm.cmd run test:e2e -- e2e/exp-01.spec.ts e2e/ux-04.spec.ts --workers=2 --reporter=list`
  passed 4/4 across desktop and phone.

**R01 fixed locally, pending independent revalidation.** No change to
the outstanding integrated simulation evidence or task status.

## 2026-12-27 — Browser follow-up and revalidation by Codex

Working tree on `feat/exp-02-expense-allocation` against `a0510c1`.
The expense editor and both game store files matched the tested snapshot.

- **EXP02-R01 closed.** The organizer confirmed that clearing defaults in
  a second tab restored custom entry in the first without reloading.
  The next custom split allocated 3.00 each to two contributors and
  preserved the earlier 5.00/5.00 split. The screenshot showed an unchecked,
  disabled defaults toggle and enabled individual controls.
  `npm.cmd --prefix web run test -- ExpensesPanel -t "remote clear"`
  passed 2/2 including unchanged retry payload and key.
- **EXP02-R02 remains closed.** The organizer reported that removal was
  blocked while a participant belonged only to defaults and succeeded
  after clearing defaults. Both custom expenses retained their allocations.
  The earlier API test verifies HTTP 409.
- **EXP02-R03 and R04 remain closed.** Prior browser and formatter evidence stands.

**AC-EXP-02 passed for the exercised paths.** The organizer also confirmed
default persistence, automatic payer inclusion, 0.34/0.33/0.33 in join order,
recalculation to 0.50/0.50 without changing the override, rejection of
empty defaults while in use and successful clearing after reversal.

**Ready with caveats for the local component.** All four findings are
closed. TC-EXP-02 still needs G02–G05 comparisons and integrated removal
and rejoin evidence for participants with financial activity. Hosted CI
remains unverified. The task stays in progress.
