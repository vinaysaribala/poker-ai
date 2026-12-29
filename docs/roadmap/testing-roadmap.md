# Testing roadmap

## Testing goals

Protect approved financial behavior, group isolation, privacy and settlement confirmation with deterministic evidence. Test calculations independently of React, PostgreSQL, network and AI. Use synthetic data only. No tests have yet run against the future application; this roadmap specifies planned coverage.

The approved source cases are [Game 01](../game-01.md), [Games 02–05](../games-02-05.md), and T10–T18 in the [approved testing strategy](../testing-strategy.md). Preserve their values and expected outcomes as regression fixtures; do not rewrite them to match implementation. The earlier T01–T09 cases are also retained for the distinct cross-cutting and later-release scenarios described in the testing strategy.

## Test layers and ownership

| Layer | What it proves | Primary task groups | Required evidence |
|---|---|---|---|
| Pure domain unit | Financial invariants, precision, allocation, deterministic algorithms and state transitions | LED, EXP, PART, ADJ, SET, REP | Named test case, boundary tests, properties, deterministic seed. |
| Application/use-case unit | Authorization decisions, version checks, idempotency, confirmation and error paths | AUTH, GAME, SET, PRV, AI | Actor/role, request, expected mutation/no-mutation and audit assertion. |
| Persistence integration | PostgreSQL constraints, transaction atomicity, EF migrations, concurrency, indexes and retention behavior | DB, API, ledger, PRV | Disposable PostgreSQL, migration-from-empty and supported-upgrade evidence. |
| API/contract | REST/OpenAPI compatibility, validation/error formats, SignalR authorization and reconnect | API, REAL, all vertical slices | Generated client contract check, auth matrix, API problem response and event schema. |
| Web component | Responsive state, accessible input, errors, confirmation and stale state | UX, GAME, LED, SET, REP, SHR | Component tests plus keyboard/focus checks. |
| Native component/device | Platform permissions, secure storage, foreground/background and API parity | MOB, OFF, CV | Android then iOS device/simulator evidence and permission inventory. |
| End-to-end | User journey across auth, group, game, ledger, settlement and reports | AUTH, GAME, SET, HIST, REP | Playwright browser journey; native E2E for later clients. |
| Security/privacy | Cross-group access, role enforcement, token/invitation abuse, prompt injection, consent, deletion/retention | AUTH, REAL, SHR, PRV, AI, CV, PROD | Threat-to-control test mapping, sanitized run evidence and remediation disposition. |
| Operational | Build/release, alert, backup/restore, rollback, recovery and budget controls | FND, CI, AZ, PROD | Reproducible pipeline, isolated restore, cleanup and alert/rollback exercise. |
| AI/ML evaluation | Grounding, ambiguity, tool authorization, confirmation, model accuracy, confidence, latency and drift | AI, CV, ML | Versioned sanitized evaluation set, metric report, thresholds approved before release. |

## Approved financial regression mapping

| Source case | Roadmap tests | Feature coverage | Required proof |
|---|---|---|---|
| Game 01 | TC-TST-01, TC-LED-01/02/03, TC-EXP-01/02, TC-PART-01, TC-SET-01–05, TC-REP-01 | Full synthetic ledger through two settlement versions and statistics | Match the approved inputs, intermediate balances, transfers and reports exactly; zero unexplained discrepancy. |
| Games 02–05 | TC-TST-01, TC-LED-03, TC-EXP-02, TC-PART-01, TC-SET-01–05 | Shortages, selective expense splits, repeated rejoin/removal and hybrid optimization | Preserve the approved reversal, payer, instruction reset, balance and warning behavior. |
| T10 | TC-LED-01/02/03 | Buy-in increments, caps, reversal capacity, exact return and numeric safety | Accept/reject each boundary and prove no partial write on invalid/overflow input. |
| T11 | TC-EXP-01/02, TC-PART-01 | Expense payer included once, cents remainder, defaults, overrides and removal | Exact cents in approved order, overrides preserved, removal reversals/reallocation correct. |
| T12 | TC-PART-01, TC-LED-03, TC-ADJ-03 | Rejoin, linked return adjustment, unrelated adjustment preservation, instruction reset, settings locks | Every approved state transition is covered independently; replay is safe. |
| T13 | TC-ADJ-01/02/03, TC-SET-05 | Manual/automatic adjustments, signs, break-even caps, stale confirmation | Expected deductions/credits and explicit Auto Adjust confirmation; stale input cannot finalize. |
| T14 | TC-EXP-02, TC-LED-01, TC-TST-01 | Exact minor-unit balance, floor and deterministic remainder tie | Zero-sum/exact units and joining-order result; no display rounding enters computation. |
| T15 | TC-SET-02/03/04/05, TC-TST-02 | Exact solver boundary, 13+ heuristic, D145 tie-break, custom and automatic origins | Compare exact solver to independent oracle; validate large-group determinism and consolidation preference. |
| T16 | TC-REP-01/02, TC-HIST-01, TC-PRV-01 | Win/loss/draw, revisions, archive, time zones, per-currency ROI, corrected/original and CSV | All documented aggregates, basis switching, ordering and CSV values match. |
| T17 | TC-AUTH-02/03, TC-REAL-01, TC-SHR-01, TC-GAME-01 | Consent, sharing, optional host, group matrix, invitations/claims, archive/restore | Unauthorized details never appear in API, realtime, report or share preview. |
| T18 | M3 TC-PRV-01–04 locally, M9 TC-PRV-05, TC-AZ-03, TC-PROD-01 hosted | Group leave, account deletion, accountless requests, restore deletion and retention | Deletion remains effective after isolated restore; every retention boundary is exercised. |
| Optimizer exhaustive baseline | TC-SET-02, TC-TST-02 | Approved 14,641 four-player result vectors | Run reproducibly against independent exact oracle; preserve output and code/version evidence. |

## New implementation test IDs

Each backlog card identifies its acceptance ID (AC-*) and task-level test ID (TC-*). The following cross-cutting suites provide shared fixtures and release gates:

| Test suite | Scope | Pass criteria |
|---|---|---|
| TC-FND-01–04 | Repo docs/structure, clean setup, checks, plan-only IaC | Reproducible local path; quality gates fail closed; IaC validation cannot silently apply. |
| TC-UX-01–03 | Responsive UI, accessibility, financial input precision | Supported browsers; keyboard/focus; errors are actionable; client never becomes authority. |
| TC-DB-01 / TC-API-01 | Schema, migrations, constraints and API contract | Empty DB migration succeeds; invalid values fail atomically; generated contract stays aligned. |
| TC-AUTH-01–05 / TC-REAL-01 | OIDC, role matrix, IDOR, invitation tokens, realtime | Only authorized actor sees/mutates group data; revocation and reconnect converge safely. |
| TC-AUTH-07 | Synthetic contact proof, owner claims, participating-game access and realtime | Matching proof and Owner approval are both required; all implemented game reads are scoped, Player writes are denied, upgrades preserve history and revocation converges safely. |
| TC-GRP-01 / TC-GAME-01 | Settings and immediate game state transitions | Valid settings/defaults; invalid lifecycle actions rejected; history stable after edits. |
| TC-LED-01–03 / TC-EXP-01–02 / TC-PART-01 | Financial ledger, exact conversions, expense rules, reversals | Exact totals, correct payer/remainder semantics, idempotent audited reversals. |
| TC-ADJ-01–03 / TC-SET-01–05 | Corrections and all settlement modes | Server-calculated, authorized, reconciled, version-bound and explicitly confirmed. |
| TC-HIST-01 / TC-REP-01–02 / TC-SHR-01 | Lifecycle, original/corrected stats, privacy-aware sharing | Revised data supersedes without double-counting; expense/report basis and consent correct. |
| TC-PRV-01–05 | Export, deletion, accountless requests, retention/restore | Export is scoped; verification required; no deleted identity returns after restore. |
| TC-TST-01–03 | Simulation, optimizer oracle, security/accessibility/E2E | Every accepted simulation passes; unresolved critical/high findings block release unless explicitly risk-accepted. |
| TC-AZ-01–03 / TC-CI-01 | Cost gates, deployment, budget/monitoring/recovery, OIDC | Estimate reproducible, budget alerts verified, deploy rollback and restore safe. |
| TC-MOB-01–03 / TC-OFF-01–02 | Native online parity and approved offline sync | Android before iOS; safe storage; replay/conflict tests; offline cannot finalize stale settlement. |
| TC-AI-01–05 | Prompt injection, evaluation, typed tools, cancellation, speech and realtime | Authorized grounding; ambiguous requests abstain/clarify; financial actions need explicit approved confirmation; spend/latency limits pass. |
| TC-CV-01/02 / TC-ML-01/02 | Consent, image validation, inference, dataset lineage and model operations | Low confidence safely falls back; data consent/deletion traceable; model promotion and rollback reproducible. |
| TC-MSG-01 / TC-FUT-01 | Deferred provider and scope gates | No feature implementation before Q15/Q18 approval; provider lifecycle/cost and threat boundary reviewed. |
| TC-PROD-01–03 | Security/privacy, performance/recovery and release readiness | NFR target evidence, operational runbook, complete in-scope trace coverage and explicit release approval. |

D147 requires AUTH-01/03/04 tests for independent proof on linking, rejection
of collisions and replay/concurrent attempts, no email-only merge, and refusal
to unlink the last verified usable method. For unlinking with two verified
usable methods outside any recovery hold, stale authentication must deny
removal and leave both methods unchanged; repeat after fresh authentication
and verify the otherwise eligible removal succeeds. Exercise recovery through
an existing or restored method, denial of a manual override, revocation of app
sessions and pending requests, safe notifications and fresh sign-in after
verified recovery or compromise. Using controlled time, test link/unlink
denial just before the 24-hour boundary and allow otherwise eligible operations
at the boundary. On 2026-12-21, the user confirmed all outstanding AUTH-01
acceptance/test cases were manually tested and passed. This is recorded as
user-verified evidence, not an independently observed protocol run; upstream
session revocation is not assumed. Project-specific subscription eligibility,
processing locations and migration/rollback remain separate operational gates.

## Non-functional validation

Use the approved NFR-04/06 workload: 10 concurrent games × 30 players. Record actual test environment and P50/P95/P99, error rate and cost for:

- Reads P95 <300 ms; writes P95 <500 ms.
- Settlement <1 second within defined supported input limits.
- Authorized live update <2 seconds, with eventual resync after dropped events.
- Monthly availability target 99.5%; recovery point 15 minutes; recovery time four hours; backups retained 14 days, subject to the approved operating design.
- Web target WCAG 2.2 AA and native accessible semantics; test latest two major versions of Chrome, Edge, Safari and Firefox.
- Containerized API/ML and repeatable Terraform plans without unnecessary cloud coupling.
- Audit includes actor, operation, target, time and correlation/version while excluding secrets and unnecessary personal content.

Performance is not proven by a microbenchmark alone; exercise full API/database/realtime paths in an isolated environment, then record cost and resource limits.

## Release evidence checklist

Before each milestone demo:

1. Link the task, requirement and decision to AC/TC evidence in [traceability](requirements-traceability.md).
2. Record code revision, environment, tool versions, test data version and results.
3. Run unit and integration checks for the changed domain, all relevant approved simulation cases, and critical E2E/security checks.
4. Review migration/rollback and failure paths; verify logging is redacted and no secrets/test PII appear.
5. Update defect/risk disposition and learning notes. Keep unresolved behavior linked to its open question, not an undocumented assumption.
6. For cloud or provider changes, record cost estimate/actuals, budget controls, provider terms and cleanup proof.

## Reproducible regression contract

- **TST-02, fixture version 1.** Enumerate ordered A–D raw points from −5 through +5 inclusive, lexicographically, D fastest. No expenses, manual adjustments or custom lines. Allocate the discrepancy using D101–D110 in joining order. Convert corrected points at five cents each. For every vector require zero sum, valid signs and caps and zero final residuals. On nonzero balances compare the minimum transfer count against participant count less the maximum number of disjoint zero-sum groups covering the participants. Implement the partition oracle independently of the solver. Save input specification, versions, result digest, mismatch cases and expected 14,641 rows with zero failures. The original run is historical evidence until reproduced.
- **T15.** Separately test custom cases. Rank exact candidates by added allocations, then consolidated pair count including custom lines, then joining order. Game 05 requires A to D $10 and B to C $15, preserving $5 custom and $10 automatic. Repeat without custom lines for the equal-balance tie. Check 12 residuals exactly, 13 deterministically and 13 reduced to 12 after custom allocation. Verify D145 for tied greedy steps.
- **TXN-01 and MNY-01.** Race different writes on one version, retry a lost response, change the payload under the same key and interrupt between ledger and audit. Expect one committed effect for a retry, conflicts on changed payload and complete rollback on failure. Check T14 negative floors, tied remainders and exact conversion. LED-02 accepts Game 01 excess returns while REC-01 blocks unresolved settlement.
- **MNY-01 component and integration gates.** Independently compare USD and INR component calculations with known minor-unit totals and verify exact synthetic DTO round trips through JavaScript. These component checks do not replace TC-MNY-01: REC-01 must still compare actual USD and INR previews with known totals.
- **T12–T13 and REC-01.** Check every linked reversal, unrelated entry and full instruction reset. Reject stale Auto Adjust, permission loss after preview and stale settlement confirmation. For T16 confirm that an original winner corrected to zero resets the corrected streak only.
- **T17–T18.** Exercise AUTH-04/05, REAL-01 and PRV-03/04. Revoke while connected via permission change, leaving, deletion and reassignment. Assert no subsequent protected events, stale cached views or reconnect access. Verify ownerless read boundaries, verified requests and expired support grants. Restore locally at M3 and repeat on Azure at M9 with PRV-05. Deny access if deletion replay fails.

