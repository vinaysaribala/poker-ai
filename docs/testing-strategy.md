# Testing strategy

## Quality principles

Test approved behavior, especially financial invariants and authorization. Keep calculations testable without UI, database, network, or AI dependencies. Use synthetic data only. AI/CV quality needs evaluated datasets and measurable release gates, not just endpoint tests.

## MVP regression cases

Start with [Game 01 — five-player settlement](game-01.md) for a complete synthetic ledger, a rejoin, a discrepancy, two settlement versions and expected statistics.

[Games 02–05](games-02-05.md) cover shortages, selective splits, repeated rejoining and hybrid optimization. Game 05 supplies the approved D145 tie-break fixture for T15.

TECH-08 uses xUnit for domain rules, PostgreSQL integration tests for transactional effects, Vitest for web behavior and Playwright for browser journeys. These synthetic fixtures specify expected outcomes for review. No tests have run against an application.

| Case | Input and expected result | Coverage |
|---|---|---|
| T10 | At 9.5 of 10 purchases accept +0.5 and reject +1. Reverse once and replay. Capacity returns once. Test each D085 maximum and one increment above. Reject 0.333 returns at 200 points per unit. | FR-04–06, D081–D087 |
| T11 | Split 100 cents among three including payer. Expect 34, 33, 33 by join order. Change defaults and verify overrides survive. Remove payer and reverse all shares. Remove a nonpayer instead and expect 50 each. | FR-20, D090–D096 |
| T12 | Rejoin after returning 350 with a linked −10 adjustment. Restore 350, reverse both records and retain unrelated adjustments. Clear even third-party drafts on rejoin or removal. Verify every D100 lock condition independently. | FR-09, FR-19, D097–D100 |
| T13 | Original results +80, +40, −100 points. Manually deduct 5 from the first. Preview remaining deductions 10 and 5. Confirm separately. Reverse signs and expect equivalent credits. Reject crossing zero and stale confirmation. | FR-21, D101–D111 |
| T14 | Exact minor balances −1.5, +0.5, +1 in join order floor to −2, 0, 1. Award the tied unit to the first player for −1, 0, 1. | FR-06, D088–D089 |
| T15 | Compare 12 nonzero residuals with an exact oracle and 13 with deterministic greedy results. In Game 05 require A → D $10 and B → C $15 with $5 custom and $10 automatic preserved. Without a custom line and with all four residual magnitudes equal, expect A → C and B → D by join order. Verify same-pair consolidation, blocked excess and revised warnings. | FR-07–10, D112–D116, D145 |
| T16 | Win, loss, draw give 1/3 wins and no current streak. Reopen, archive and reconfirm without duplicate counting or reordering. Test Sunday/Monday across zone changes and separate USD/INR ROI. Verify +$5 with a −$5 adjustment shows $0 corrected and one original win. Reversing it restores +$5 corrected. For two $10 games with +$3 and +$5, adjust the second by −$5. Expect corrected ROI 15%, wins 50%, no active streak and biggest win $3. Switch to original for 40%, 100%, two consecutive wins and $5. Check CSV parity and exclude expenses. | FR-11, FR-25, D117–D122, D142–D144 |
| T17 | Withhold one consent. A permitted group announcement contains no identities or amounts. Missing channels warn without blocking. Exercise D126 matrix, invite/request expiry, disputed claim revocation, optional host, empty roster, two-player minimum and restore. | FR-03, FR-10–13, FR-22, D123–D132 |
| T18 | Leave one group during live updates. Verify isolation, scoped CSV, accountless requests, support expiry and owner deletion with unfinished games. Restore a backup and verify erased identifiers stay removed. Test each retention boundary including review at three years. | FR-25–26, D133–D141 |

Run the [NFR workload](requirements.md) with 10 games × 30 players. Record P95 reads and writes against 300 and 500 ms, settlement against one second and event delivery against two seconds. Track 99.5% monthly availability separately. Exercise recovery and budget alerts under the [deployment plan](azure-deployment.md). Record failures and retest before claiming targets.

## Test layers

| Layer | Scope | Examples |
|---|---|---|
| Domain unit | Deterministic policies | Buy-in/return accounting, expense rules, precision, settlement proposal, corrections |
| Application unit | Use cases and authorization decisions | Confirmation, stale version, idempotent retries, provider failure isolation |
| Persistence integration | PostgreSQL/EF Core | Constraints, transactions, migrations, optimistic concurrency, audit writes |
| API/contract | HTTP and SignalR | DTO compatibility, problem details, auth, pagination, event versioning |
| Client component | Web/native behavior | Accessible forms, errors, proposals, cancellation, stale state |
| End-to-end | Critical user journeys | Create game through confirmed settlement and history |
| Security/privacy | Threat controls | Cross-user access, prompt injection, upload validation, retention/deletion |
| AI evaluation | Model behavior | Intent/slot accuracy, grounded answers, ambiguity/refusal, unsafe tool-call blocks |
| ML evaluation | Model quality | Per-class precision/recall, count error, calibration, latency, drift |
| Operational | Resilience | Restore, rollback, provider outage, reconnect/resync, alert/runbook behavior |

## Financial tests and invariants

Before implementing, convert owner-approved examples into a table of inputs, expected balances, transfer list, precision, and explanation. Include zero-balance players, exact match, multiple winners/losers, custom instructions, expense eligibility, host participation, fractional returns, maximum values, and invalid inputs.

Required financial invariants under D081–D115

- Entries and transfers use explicit units/currency and cannot be NaN/infinite or silently overflow.
- A valid settlement proposal reconciles the complete game balance; sums reconcile under the approved rounding policy.
- Every transfer has distinct valid participants, a positive amount, and is bounded by the approved residual balance.
- Repeating an idempotent command does not create duplicate financial entries.
- A stale confirmation does not commit against a changed game version.
- Derived statistics match the documented inclusion/exclusion rules.

Use property-based tests for conservation and randomized participant distributions after core examples are approved. Do not make a test pass by copying an unapproved legacy formula.

## AI and vision evaluation

- Maintain versioned synthetic command cases and expected intent/slots/tool authorization outcomes.
- Score ambiguity handling, refusal, grounding, correct game/player binding, confirmation requirement, and provider errors.
- Keep user-provided prompt/voice content out of test fixtures unless explicitly sanitized and consented.
- Evaluate vision on physically distinct held-out settings; report per-denomination precision/recall, count error, confidence calibration, and low-confidence behavior.
- Gate deployment on owner-approved thresholds and a human-reviewed error set.

## CI quality gates

- Format, lint, type-check, unit tests, API contract tests, and dependency/security scans on change.
- Integration tests use disposable PostgreSQL; migrations must apply from an empty database and supported prior versions.
- Browser/device end-to-end tests cover critical journeys and accessibility checks.
- Build and scan immutable container artifacts before publishing.
- Production changes require release approval, migration review, smoke tests, and rollback readiness.

## Proposed traceability and release checks

| Test | Scope | Expected evidence |
|---|---|---|
| T01 | FR-04–FR-06, FR-19 | Run the exact conversion and rejoin examples in requirements. Test half increments, locking, zero vs missing, reversal and removal history. |
| T02 | FR-20–FR-21 | Verify contributor overrides, host inclusion/exclusion, two payers, remainder order, separate adjustments and unresolved discrepancies blocking settlement. |
| T03 | FR-07–FR-09 | Exercise all modes, fully custom and zero-transfer games, stale proposals, preserved manual transfers and replay. Compare count with small exhaustively solved examples under D112–D115. |
| T04 | FR-10–FR-13 | Reopen with reason, supersede, archive, deny deletion after reversal, test all D040–D041 metrics and filters. Repeated reads never accumulate. Verify consent and manual share boundaries. |
| T05 | FR-01–FR-03, FR-22 | Exercise three login methods, optional registration, claim and invite approval, transfer acceptance, role changes, entry modes and cross-group denial. |
| T06 | FR-09, FR-12 | Race two child inserts at the same game version. Check one committed effect per command, matching audit and resync after dropped events. Revoke access during a live session. |
| T07 | FR-14–FR-16, later | Test both voice modes, text fallback, duplicate names, batch confirmation, denied voice corrections and zero unconfirmed writes. |
| T08 | FR-17–FR-18, later | Check mandatory review, standalone isolation, unknown stacks, consent withdrawal and correction deletion. |
| T09 | FR-23–FR-24, later | Verify offline replay, conflict review, no offline confirmation, authorized delivery retries and scheduled invitation isolation. |

Run the online MVP with synthetic data and no legacy imports. Record browser, accessibility, cost, restore and rollback evidence per milestone. Use D142 targets below. Future evaluation thresholds remain open under Q16 and Q17.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
