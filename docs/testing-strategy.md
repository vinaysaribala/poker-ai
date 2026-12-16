# Testing strategy

## Quality principles

Test approved behavior, especially financial invariants and authorization. Keep calculations testable without UI, database, network, or AI dependencies. Use synthetic data only. AI/CV quality needs evaluated datasets and measurable release gates, not just endpoint tests.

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

Before implementing, convert owner-approved examples into a table of inputs, expected balances, transfer list, precision, and explanation. Include zero-balance players, exact match, multiple winners/losers, custom/manual payments, expense eligibility, host participation, fractional returns, maximum values, and invalid inputs.

Candidate invariants (confirm precision policy first):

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
| T03 | FR-07–FR-09 | Exercise all modes, fully custom and zero-transfer games, stale proposals, preserved manual transfers and replay. Compare count with small exhaustively solved examples under Q06. |
| T04 | FR-10–FR-13 | Reopen with reason, supersede, archive, deny deletion after reversal, test all D040–D041 metrics and filters. Repeated reads never accumulate. Verify consent and manual share boundaries. |
| T05 | FR-01–FR-03, FR-22 | Exercise three login methods, optional registration, claim and invite approval, transfer acceptance, role changes, entry modes and cross-group denial. |
| T06 | FR-09, FR-12 | Race two child inserts at the same game version. Check one committed effect per command, matching audit and resync after dropped events. Revoke access during a live session. |
| T07 | FR-14–FR-16, later | Test both voice modes, text fallback, duplicate names, batch confirmation, denied voice corrections and zero unconfirmed writes. |
| T08 | FR-17–FR-18, later | Check mandatory review, standalone isolation, unknown stacks, consent withdrawal and correction deletion. |
| T09 | FR-23–FR-24, later | Verify offline replay, conflict review, no offline confirmation, authorized delivery retries and scheduled invitation isolation. |

Run the online MVP with synthetic data and no legacy imports. Record browser, accessibility, cost, restore and rollback evidence per milestone. Thresholds remain open under Q13, Q16 and Q17.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
