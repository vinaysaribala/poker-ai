# UX-03 financial entry patterns

## 2026-12-18 · Codex independent validation

### Scope

Working tree against `ef531f1`, including untracked financial patterns,
precision utilities, tests and learning notes. UX-01 is complete and UX-02
is locally complete. Reviewed the synthetic UI against the
[task card](../roadmap/implementation-backlog.md#ux-03--create-validated-financial-entry-patterns),
[requirements](../requirements.md) and [decisions](../decision-register.md).
No financial writes or payment credentials were introduced.

### Acceptance

- **AC-UX-03 failed.** Multiple invalid drafts pass validation and a valid
  zero return is blocked. The prototype leaves financial authority on the server.
- **TC-UX-03 failed for coverage.** Existing tests pass but endorse an invalid
  purchase and miss the limits, mode transitions and post-confirmation edits below.
  The viewport loop checks the initial tab only. Add regression tests for each
  finding, including browser coverage of expenses and adjustments.

### Findings

1. **UX03-R01 · P1 · Fixed locally — Purchase increments.**
   `web/src/utils/financialPrecision.ts:15–34` and
   `web/src/pages/FinancialPatterns.tsx:54`. Chromium accepts 1.25 purchases
   at 200 points. The tests and helper also endorse 1.185. D003 and D081
   require half-unit purchase steps. Check that twice the purchase quantity
   is integral. Move the 1.185 → 237 example to returns and test both paths.
2. **UX03-R02 · P1 · Fixed locally — Numeric limits.**
   `web/src/utils/financialPrecision.ts:15,37,48`. A purchase of 1000.5,
   a return of 100000000001 points and an expense of 1000000.01 pass.
   Apply D085 inclusive limits of 1000 purchases in buy-in units,
   100000000000 returned points and 1000000 currency units per expense.
   Test each maximum and the next valid increment, including converted returns.
3. **UX03-R03 · P1 · Fixed locally — Return conversion loses input.**
   `web/src/pages/FinancialPatterns.tsx:87–112` and
   `web/src/utils/financialPrecision.ts:44–45`. Switching 600 points at
   300 points per buy-in to units replaces the draft with 0.3333 instead
   of 2. Explicit 0 units is rejected by the positive purchase rule.
   Preserve exact whole points across mode changes, derive display values,
   distinguish approximate displays from manual input and accept explicit
   zero in both modes. Test 100 and 600 point round trips (D004–D006, D082).
4. **UX03-R04 · P2 · Fixed locally — Stale validation and confirmation.**
   `web/src/pages/FinancialPatterns.tsx:56,114,157,183,221,248–267`.
   Confirm settlement at 0 then enter 5. Review is disabled but the screen
   still reports “Valid input” and “Synthetic settlement preview confirmed.”
   Cached outcomes override current validation even when panels remount.
   Clear prior outcomes on draft changes and reset, or bind them to the
   exact reviewed draft. Always show the current error first.
5. **UX03-R05 · P2 · Fixed locally — Adjustment review can be skipped.**
   `web/src/pages/FinancialPatterns.tsx:169–202`. Confirm is enabled on
   first render. Preview shows no allocation or resulting balance and there
   is no player or mandatory reason. Show a synthetic reviewed allocation,
   require the player and reason, and enable explicit confirmation only for
   that unchanged preview (FR-21, D110). No ledger write is needed.
6. **UX03-R06 · P2 · Fixed locally — Missing payer.**
   `web/src/pages/FinancialPatterns.tsx:145–161`. With a description and
   valid amount, clearing Payer leaves Preview expense enabled. Require
   a nonblank payer and explain missing required fields inline (FR-20).
7. **UX03-R07 · P2 · Fixed locally — Incomplete discrepancy.**
   `web/src/pages/FinancialPatterns.tsx:209`. Typing `0.` enables settlement
   review because the decimal suffix allows zero digits. Require a complete
   numeric zero and test incomplete, blank, nonzero and explicit zero inputs.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(14/14), `npm.cmd run build` (nonblocking chunk warning above 500 kB) and
`npm.cmd run test:e2e` (16/16 on the unrestricted local rerun, including
axe scans) passed. A separate `node --input-type=module` Vite and Chromium
probe at 320×720 exercised the cases above. `git diff --check` passed.
Hosted CI, physical devices and live server rejection were not verified.

### Decision

**Not ready.** Resolve UX03-R01 through UX03-R07 and retest before accepting
the local completion claim. Validation only. No fixes or status changes approved.

## 2026-12-18 · Approved finding fixes

The user explicitly approved fixes for UX03-R01 through UX03-R07. The
implementation addresses the findings locally; independent revalidation is
still required before UX-03 can be marked complete.

### Fix evidence

- **UX03-R01:** Purchases require whole/half-unit increments and exact points.
  Corrected the former test that treated 1.185 units at 200 points as a valid
  purchase; it is now tested as invalid for purchase and valid as an exact
  237-point return.
- **UX03-R02:** Enforced the D085 inclusive limits for 1,000 purchase units,
  1,000,000 points per buy-in, 100,000,000,000 returned points and 1,000,000
  currency units per expense, including converted returns.
- **UX03-R03:** Returns preserve authoritative whole points across mode changes,
  show repeating unit equivalents as approximate, allow explicit zero in both
  modes, and reject inexact manually entered units.
- **UX03-R04:** Validation feedback is derived from the current draft. Editing
  clears preview feedback and changing tabs remounts forms without restoring
  stale confirmations.
- **UX03-R05:** Adjustment preview now requires a selected synthetic player,
  positive whole-point quantity and reason. It shows the allocation and
  resulting synthetic balance; confirmation is available only while that
  reviewed draft is unchanged.
- **UX03-R06:** Expense preview requires description, amount and nonblank payer;
  inline feedback explains required fields.
- **UX03-R07:** Settlement accepts only complete zero forms, not blank, `0.`,
  or nonzero discrepancy values.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(22/22), `npm.cmd run build` and `npm.cmd run test:e2e` (16/16) passed.
Playwright covers all five financial tabs at 320, 768 and 1280 pixel widths,
keyboard interactions and axe scans. The build has a nonblocking bundle-size
warning above 500 kB. Hosted CI and live server rejection were not verified.
`git diff --check` passed.

### Disposition

**Fixed locally; pending independent revalidation.** This implementation
record does not replace the independent reviewer’s acceptance decision.

## 2026-12-18 · Codex independent revalidation

### Scope and acceptance

Retested the UX-03 working tree against `ef531f1`, including untracked web
files. UX-01 and UX-02 have local completion evidence. **AC-UX-03 failed**
on the two cases below. **TC-UX-03 passed for the existing suite** with
additional boundary and transition coverage needed. The prototype does
not write financial data.

### Original findings

| ID | Status | Retest evidence |
| --- | --- | --- |
| UX03-R01 | Verified fixed | Half-step purchases and exact decimal returns use different rules. |
| UX03-R02 | Verified fixed | Inclusive purchase, ratio, return and expense boundaries passed. |
| UX03-R03 | Verified fixed | Valid 100 and 600 point round trips and explicit zero passed. |
| UX03-R04 | Verified fixed | Editing the settlement draft clears confirmation feedback. |
| UX03-R05 | Verified fixed | Player, reason and an unchanged preview are required for confirmation. |
| UX03-R06 | Verified fixed | Blank payer disables preview with feedback. |
| UX03-R07 | Verified fixed | Incomplete zero is blocked and explicit zero enables review. |

### New findings

- **UX03-R08 · P1 · Fixed locally — Adjustment exceeds the remaining discrepancy.**
  `web/src/pages/FinancialPatterns.tsx:289–294,336`. Select Jordan and
  provide a reason. Against the displayed 5-point shortage, 6 and 100
  both enable preview. Confirming 6 reports success and changes the preview
  from −100 to −94. The loss cap alone permits over-allocation (D102).
  Include the remaining shortage in draft validation and derive the helper
  from the same fixture. Test 5 accepted and 6 blocked before preview.
- **UX03-R09 · P2 · Fixed locally — Invalid return edits silently revert.**
  `web/src/pages/FinancialPatterns.tsx:117–127`. Start at 100 points with
  a 300-point ratio. Enter 0.3334 units. Validation correctly blocks this
  inexact amount. Switching to Whole points silently restores 100 and
  enables validation. The user can validate an earlier quantity unintentionally.
  Preserve the invalid draft with an explanation or require an explicit
  reset before reusing the previous value. Cover blank and inexact unit
  edits while retaining the valid approximate round trip (D006, D082).

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(22/22), `npm.cmd run build` (nonblocking chunk warning above 500 kB) and
`npm.cmd run test:e2e` (16/16 including axe and responsive checks) passed.
An independent `node --input-type=module` Vite preview and Chromium probe
at 320×720 reproduced R08 and R09 on the production build.
`git diff --check` passed. Hosted CI, physical devices and live API rejection
were not verified.

### Decision

**Not ready.** Retest R08 and R09 after separately approved corrections.
No implementation or task status changes were made.

## 2026-12-18 · Approved R08/R09 fixes

The user explicitly approved fixes for UX03-R08 and UX03-R09. Both are
implemented locally with regression tests. Independent revalidation remains
required; the earlier independent “Not ready” decision is not superseded.

### Fix evidence

- **UX03-R08:** The synthetic 5-point shortage is now one fixture value used by
  both the helper and validation. Adjustment preview rejects quantities above
  the remaining shortage, in addition to the selected player's remaining loss.
  Five points remain previewable; six are blocked.
- **UX03-R09:** Blank and inexact manual unit drafts remain visible when a
  switch to points is attempted. The user must correct the input or explicitly
  discard it to restore the prior exact point draft. Valid 100- and 600-point
  approximate/exact round trips continue to work.
- The seven earlier fixes remain covered: whole/half purchases and corrected
  1.185 return case, D085 limits, exact returns and zero, current-draft
  validation, adjustment reason/preview, required expense payer and complete
  zero settlement.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(24/24), `npm.cmd run build` and `npm.cmd run test:e2e` (16/16) passed.
Playwright covers all five financial forms across 320, 768 and 1280 pixel
widths with axe scans. The build retains its nonblocking bundle-size warning
above 500 kB. Hosted CI and live server rejection were not verified.
`git diff --check` passed.

### Disposition

**R08/R09 fixed locally; pending independent revalidation.** This remediation
record does not change task status or replace independent acceptance evidence.

## 2026-12-18 · Codex independent revalidation of R08 and R09

### Scope and acceptance

Retested the UX-03 working tree against `ef531f1`, including untracked
prototype and test files. UX-01 and UX-02 have local completion evidence.
**AC-UX-03 passed locally** for client validation and feedback in the
synthetic prototype. **TC-UX-03 passed** for boundary, precision and form
regressions. No server writes were involved.

### Follow-up findings

- **UX03-R08 · P1 · Verified fixed.** With Jordan selected and a reason
  supplied, 1 and 5 points enabled preview against the 5-point shortage.
  Changing the reviewed 5 to 6 removed confirmation and blocked preview.
  The form also blocked 100, 0, −1 and 1.5 (D102).
- **UX03-R09 · P2 · Verified fixed.** At 300 points per buy-in, blank,
  0.3334 and manually re-entered 0.3333 stayed visible and invalid on a
  switch attempt. Explicit discard restored 100 points. Correcting the
  draft to 2 units converted to 600 points (D082).
- **UX03-R01 through UX03-R07 remain verified fixed.** No new findings.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(24/24), `npm.cmd run build` (nonblocking chunk warning above 500 kB)
and `npm.cmd run test:e2e` (16/16 including axe scans) passed.
An independent `node --input-type=module` Vite preview and Chromium probe
repeated both scenarios against the production build at 320, 768 and
1280 px. `git diff --check` passed.

### Decision

**Ready for local completion.** Hosted CI, physical devices and live API
rejection were not verified. Revalidation only. No implementation or task
status changes were authorized or performed.

## 2026-12-18 · Codex repeat validation after local completion

### Scope and acceptance

Reviewed the UX-03 working tree against `ef531f1`, including untracked
prototype and test files. UX-01 and UX-02 have local completion evidence.
**AC-UX-03 passed locally** for synthetic input validation and feedback.
**TC-UX-03 passed** for precision boundaries and responsive form tests.

### Follow-up and validation

**UX03-R01 through UX03-R09 remain verified fixed.** No new findings.
An independent `node --input-type=module` probe used Vite preview and
Chromium at 320, 768 and 1280 px to exercise all five production-build tabs.

- Purchases respected half-unit steps and the 1,000-unit limit.
- Returns enforced the point limit, preserved an inexact draft and converted
  a corrected 2 units to 600 points.
- Expenses rejected blank payers, excess precision and amounts above the cap.
- Adjustments required a reason. Changing a reviewed 5 to 6 blocked preview
  and removed confirmation for the 5-point shortage.
- Settlement rejected incomplete zero and cleared confirmation after edits.

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(24/24), `npm.cmd run build` (nonblocking chunk warning above 500 kB) and
`npm.cmd run test:e2e` (16/16 including axe scans) passed.
`git diff --check` passed.

### Decision

**Ready locally.** Existing local completion status is supported.
Hosted CI, physical devices and live API rejection remain unverified.
Only the review record was updated.
