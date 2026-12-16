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

## Open decisions

Supported test frameworks; numerical tolerances; exact acceptance thresholds; target browsers/devices; load/latency budgets; model benchmark dataset; evaluation privacy process; required coverage standards; and release-blocking security findings.
