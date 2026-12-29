# Requirements and decision traceability

## Status and method

This is the traceability baseline for [approved requirements](../requirements.md), [D001–D147](../decision-register.md), and the approved [simulation/test baseline](../testing-strategy.md). It maps requirements and every approved decision to backlog tasks, stable acceptance IDs (AC-*), and test evidence IDs (TC-* or approved scenarios). Implementation status is recorded separately below; planned coverage is not evidence that all application tests have passed.

**Decision coverage:** D001–D147 are all represented below as non-overlapping ranges or individual IDs. Coverage check: 147 approved decisions; 147 mapped; 0 known gaps. Ranges are inclusive. Tasks that document a constraint, hold an approval gate or implement a later release count as coverage; they do not imply that deferred behavior is in MVP.

**Open-question rule:** Q10–Q18 and remaining provider, region, tier, retention and recovery details are explicit gates. Any missing approval is marked as a gate, not treated as an uncovered decision or silently resolved. See [open questions](../open-questions.md) and [progress](../progress.md).

## Implemented task evidence

### FND-01 — Repository and solution boundaries

- **Status:** Complete; documentation and repository configuration only.
- **Trace:** NFR-01–NFR-06 and D065–D070/D142 remain the unchanged authority. The D065–D070 and D142 rows below include FND-01. NFR-01–NFR-06 are constraints considered by its boundary map; FND-01 documents but does not implement runtime controls.
- **Evidence:** [solution structure](../solution-structure.md), [ADR conventions/index](../adr/README.md), root `.editorconfig`, [root guidance](../../AGENTS.md), and [FND-01 learning notes](../learning/FND-01-foundation-notes.md).
- **AC-FND-01 / TC-FND-01.** The [independent walkthrough](../progress.md#fnd-01-evidence) verified the contributor path in a clean checkout of `88def29`. The corrected working tree distinguishes planned projects from existing files and passes documentation and configuration checks. The boundary diagram preserves server authority under D142.
- **Limit.** Runtime NFRs require implementation and test evidence in later tasks. FND-01 has no runnable application components.

### AUTH-01 — Identity provider validation (complete)

- **Trace:** FR-03, D043, D073, D127 and D146–D147; Q10 provider compatibility remains open.
- **Evidence:** [Provider validation and gates](../learning/AUTH-01-provider-validation.md)
  records the user's confirmation that all manual acceptance/test cases passed,
  separately from automated local checks and operational provider/deployment gates.
- **AC-AUTH-01 / TC-AUTH-01:** User-verified on 2026-12-21 by explicit
  confirmation that all outstanding manual cases passed. Scenario-level artifacts
  were not provided and no independent live-provider execution is claimed.
  Project-specific eligibility, processing-location and migration/rollback gates
  remain assigned to AZ-01 and later deployment work.

### FND-02 — Reproducible local development

- D067, D068, TECH-02 and TECH-10 cover local PostgreSQL with [Compose](../../compose.yaml) before cloud deployment.
- NFR-01 covers loopback publication, a required local password, the [disposable template](../../.env.example) and [Git exclusions](../../.gitignore). Application authorization remains with later tasks.
- AC-FND-02 and TC-FND-02 passed. The [local setup guide](../local-development.md) was verified on [Windows and a fresh Ubuntu VM](../progress.md#fnd-02-evidence) for PostgreSQL startup, health, persistence, disposable reset and cleanup.

### REAL-01 — Authorized real-time synchronization

- **Status:** Complete locally; hosted CI, production and performance evidence remain outstanding.
- **Trace:** FR-03, FR-09 and FR-12; D050–D051, D067–D068 and D142; AC-REAL-01 / TC-REAL-01.
- **Evidence:** The [API hub and subscription coordinator](../../backend/src/Poker.Api/Realtime), [transactional outbox and migration](../../backend/src/Poker.Infrastructure/Persistence/Migrations/20261222181230_Real01Realtime.cs), [web realtime client](../../web/src/realtime/realtimeClient.ts), and [integration tests](../../backend/tests/Poker.Api.IntegrationTests/RealtimeApiTests.cs).
- **AC-REAL-01 / TC-REAL-01:** Local PostgreSQL-backed SignalR tests verify authenticated group/game scope, cross-group denial, update delivery, missed-update/reconnect resynchronization, live permission revocation, stale reconnect denial and concurrent-write handling. Focused tests cover ordered refreshes, stale writes and scope callbacks, and eviction despite transport cleanup failures. The [independent review](../reviews/REAL-01-review.md) closed all findings; the user confirmed the live revocation journey passed, as recorded in [progress](../progress.md#real-01-implementation-evidence).
- **Limits:** SignalR notifications are invalidation/version hints; REST remains authoritative. Outbox delivery can duplicate after a send-before-delete crash. Multi-instance coordination, hosted operation and NFR performance/load measurements are not established by these local tests.

## Requirement → decision → task → acceptance → test

| Requirement | Approved decision(s) | Implementation task(s) | Acceptance evidence | Test evidence |
|---|---|---|---|---|
| FR-01 Profile and secure linking | D042, D044, D128 | AUTH-02, AUTH-03, GRP-01, PRV-01 | AC-AUTH-02/03, AC-GRP-01, AC-PRV-01 | TC-AUTH-02/03, TC-GRP-01, TC-PRV-01, T17–T18 |
| FR-02 Consent/preferences and contact minimization | D032–D034 | SHR-01, AUTH-03, AI-04, CV-01 | AC-SHR-01, AC-AUTH-03, AC-AI-04, AC-CV-01 | TC-SHR-01, TC-AUTH-03, TC-AI-04, TC-CV-01, T17 |
| FR-03 Authentication, groups and permissions | D042–D050, D073–D076, D126–D129, D146–D147 | AUTH-01–04, GRP-01, REAL-01, MSG-01 | AC-AUTH-01–04, AC-GRP-01, AC-REAL-01, AC-MSG-01 | TC-AUTH-01–04, TC-REAL-01, TC-GRP-01, T05–T06, T17 |
| FR-04 Immediate games and defaults | D001–D002, D007–D010, D077–D080, D086, D130–D131 | DB-01, GRP-01, GAME-01, FUT-01 | AC-DB-01, AC-GRP-01, AC-GAME-01, AC-FUT-01 | TC-DB-01, TC-GRP-01, TC-GAME-01, T10, T17 |
| FR-05 Buy-ins | D003, D007–D009, D081, D083–D085, D087 | LED-01, LED-03, GAME-01 | AC-LED-01/03, AC-GAME-01 | TC-LED-01/03, TC-GAME-01, T10, Game 01 |
| FR-06 Authoritative results and reconciliation | D004–D006, D020–D025, D081–D089, D101–D111 | LED-01–03, EXP-02, ADJ-01–03, SET-05 | AC-LED-01–03, AC-EXP-02, AC-ADJ-01–03, AC-SET-05 | TC-LED-01–03, TC-EXP-02, TC-ADJ-01–03, T10–T14, Game 01, G02–G05 |
| FR-07 Automatic/custom/hybrid settlement | D026–D029, D098–D099, D112–D115, D145 | SET-01–04, PART-01 | AC-SET-01–04, AC-PART-01 | TC-SET-01–04, TC-SET-02/03, TC-TST-02, T15, Game 01, G02–G05 |
| FR-08 Review and explicit confirmation | D028–D030, D035, D110, D115–D116 | SET-05, ADJ-02, AI-02/03 | AC-SET-05, AC-ADJ-02, AC-AI-02/03 | TC-SET-05, TC-ADJ-02, TC-AI-02/03, T13, T15 |
| FR-09 Stale preview, revisions and idempotency | D031, D051, D098–D100, D111 | SET-05, REAL-01, LED-03, PART-01, ADJ-03 | AC-SET-05, AC-REAL-01, AC-LED-03, AC-PART-01, AC-ADJ-03 | TC-SET-05, TC-REAL-01, TC-LED-03, TC-PART-01, TC-ADJ-03, T06, T12–T13 |
| FR-10 Reopen/archive/revision | D036–D038, D100, D116–D118, D132, D136 | HIST-01, SET-05, REP-01, PRV-01 | AC-HIST-01, AC-SET-05, AC-REP-01, AC-PRV-01 | TC-HIST-01, TC-SET-05, TC-REP-01, TC-PRV-01, T04, T16–T18 |
| FR-11 Historical statistics | D039–D041, D117–D122, D142–D144 | REP-01/02, HIST-01 | AC-REP-01/02, AC-HIST-01 | TC-REP-01/02, TC-HIST-01, T16 |
| FR-12 Real-time updates | D050–D051, D067–D068, D142 | REAL-01, GAME-01, MOB-02 | AC-REAL-01, AC-GAME-01, AC-MOB-02 | TC-REAL-01, TC-GAME-01, TC-MOB-02, T06 |
| FR-13 Manual settlement sharing | D032–D037, D072, D123–D125 | SHR-01, SET-05, REP-01, MSG-01 | AC-SHR-01, AC-SET-05, AC-REP-01, AC-MSG-01 | TC-SHR-01, TC-SET-05, TC-REP-01, TC-MSG-01, T04, T17 |
| FR-14 AI text/voice commands | D054–D056, D059, D070 | AI-01–05, AUTH-02 | AC-AI-01–05, AC-AUTH-02 | TC-AI-01–05, TC-AUTH-02, T07 |
| FR-15 AI function calling/clarification | D054, D058–D059 | AI-01–03 | AC-AI-01–03 | TC-AI-01–03, T07 |
| FR-16 AI financial confirmation | D057–D058 | AI-02–05, SET-05 | AC-AI-02–05, AC-SET-05 | TC-AI-02–05, TC-SET-05, T07 |
| FR-17 Photo/live chip recognition | D060–D061, D064 | CV-01/02, MOB-02/03 | AC-CV-01/02, AC-MOB-02/03 | TC-CV-01/02, TC-MOB-02/03, T08 |
| FR-18 Custom model training and deletion | D061–D064 | CV-01/02, ML-01/02, PRV-02 | AC-CV-01/02, AC-ML-01/02, AC-PRV-02 | TC-CV-01/02, TC-ML-01/02, TC-PRV-02, T08/T18 |
| FR-19 Late join/early return/rejoin/removal | D011–D014, D097–D100 | PART-01, LED-03, HIST-01 | AC-PART-01, AC-LED-03, AC-HIST-01 | TC-PART-01, TC-LED-03, TC-HIST-01, T12, G02–G05 |
| FR-20 Expenses | D015–D022, D087, D090–D096 | EXP-01/02, PART-01, LED-03 | AC-EXP-01/02, AC-PART-01, AC-LED-03 | TC-EXP-01/02, TC-PART-01, TC-LED-03, T11, T14, G02–G05 |
| FR-21 Discrepancy adjustments | D021–D025, D101–D111, D143–D144 | ADJ-01–03, REP-01 | AC-ADJ-01–03, AC-REP-01 | TC-ADJ-01–03, TC-REP-01, T13, T16 |
| FR-22 Multiple groups and invitations | D042–D050, D075–D076, D126–D129, D148 | AUTH-01–03, AUTH-06, GRP-01, MSG-01 | AC-AUTH-01–03, AC-AUTH-06, AC-GRP-01, AC-MSG-01 | TC-AUTH-01–03, TC-AUTH-06, TC-GRP-01, TC-MSG-01, T05, T17 |
| FR-23 Offline queue/conflict handling (later) | D052–D053, D071 | OFF-01/02 | AC-OFF-01/02 | TC-OFF-01/02, T09 |
| FR-24 Messaging/scheduling/templates (deferred) | D032–D035, D049, D072, D075, D079–D080 | MSG-01, FUT-01, AUTH-03 | AC-MSG-01, AC-FUT-01, AC-AUTH-03 | TC-MSG-01, TC-FUT-01, TC-AUTH-03, T09 |
| FR-25 Leaving/deletion/export/accountless requests | D032–D038, D123–D141 | SHR-01, PRV-01/02, HIST-01, AUTH-02 | AC-SHR-01, AC-PRV-01/02, AC-HIST-01 | TC-SHR-01, TC-PRV-01/02, TC-HIST-01, T18 |
| FR-26 Category retention and recovery | D062, D134–D142 | PRV-02, AZ-03, CV-01, ML-01/02 | AC-PRV-02, AC-AZ-03, AC-CV-01, AC-ML-01/02 | TC-PRV-02, TC-AZ-03, TC-CV-01, TC-ML-01/02, T18 |

## Approved decision coverage ledger

This ordered ledger is intentionally non-overlapping. Every integer from 001 to 147 is covered once. Task, acceptance and test references may repeat because decisions can share implementation and regression evidence.

| Decision ID(s) | Requirement(s) / constraint | Task(s) | Acceptance evidence | Test evidence |
|---|---|---|---|---|
| D001–D002 | FR-04 | DB-01, GRP-01, GAME-01 | AC-DB-01, AC-GRP-01, AC-GAME-01 | TC-DB-01, TC-GRP-01, TC-GAME-01 |
| D003 | FR-05 | LED-01, LED-03 | AC-LED-01/03 | TC-LED-01/03, T10 |
| D004–D006 | FR-05–FR-06 | LED-02, LED-03 | AC-LED-02/03 | TC-LED-02/03, T10 |
| D007–D010 | FR-04–FR-05 | GAME-01, LED-01, DB-01 | AC-GAME-01, AC-LED-01, AC-DB-01 | TC-GAME-01, TC-LED-01, T10 |
| D011–D014 | FR-19 | PART-01, LED-03 | AC-PART-01, AC-LED-03 | TC-PART-01, TC-LED-03, T12, G02–G05 |
| D015–D019 | FR-20 | EXP-01 | AC-EXP-01 | TC-EXP-01, T11 |
| D020–D022 | FR-06, FR-20–FR-21 | EXP-02, ADJ-01 | AC-EXP-02, AC-ADJ-01 | TC-EXP-02, TC-ADJ-01, T11, T14 |
| D023–D025 | FR-06, FR-21 | ADJ-01, REP-01 | AC-ADJ-01, AC-REP-01 | TC-ADJ-01, TC-REP-01, T13, T16 |
| D026–D031 | FR-07–FR-09 | SET-01, SET-04, SET-05 | AC-SET-01/04/05 | TC-SET-01/04/05, T15 |
| D032–D034 | FR-02, FR-13, FR-25 | SHR-01, AUTH-03 | AC-SHR-01, AC-AUTH-03 | TC-SHR-01, TC-AUTH-03, T17–T18 |
| D035 | FR-08, FR-24 scope constraint | SET-05, MSG-01 | AC-SET-05, AC-MSG-01 | TC-SET-05, TC-MSG-01 |
| D036–D038 | FR-10, FR-13, FR-25 | HIST-01, SHR-01 | AC-HIST-01, AC-SHR-01 | TC-HIST-01, TC-SHR-01, T16–T18 |
| D039–D041 | FR-11 | REP-01/02 | AC-REP-01/02 | TC-REP-01/02, T16 |
| D042–D050 | FR-01, FR-03, FR-12, FR-22 | AUTH-01–03, GRP-01, REAL-01 | AC-AUTH-01–03, AC-GRP-01, AC-REAL-01 | TC-AUTH-01–03, TC-GRP-01, TC-REAL-01, T05–T06, T17 |
| D051 | FR-09, FR-12 | REAL-01, SET-05 | AC-REAL-01, AC-SET-05 | TC-REAL-01, TC-SET-05, T06 |
| D052–D053 | FR-23 later | OFF-01/02 | AC-OFF-01/02 | TC-OFF-01/02, T09 |
| D054–D059 | FR-14–FR-16 | AI-01–05 | AC-AI-01–05 | TC-AI-01–05, T07 |
| D060–D064 | FR-17–FR-18, FR-26 | CV-01/02, ML-01/02, PRV-02 | AC-CV-01/02, AC-ML-01/02, AC-PRV-02 | TC-CV-01/02, TC-ML-01/02, TC-PRV-02, T08/T18 |
| D065–D068 | Product scope, NFR-01–NFR-08 | FND-01–04, CI-01, AZ-01–03, PROD-01–03 | AC-FND-01–04, AC-CI-01, AC-AZ-01–03, AC-PROD-01–03 | TC-FND-01–04, TC-CI-01, TC-AZ-01–03, TC-PROD-01–03 |
| D069 | Fresh-start/no legacy import | FND-01, PROD-03 | AC-FND-01, AC-PROD-03 | TC-FND-01, TC-PROD-03 |
| D070 | MVP boundary; AI remains later | FND-01, AI-01, PROD-03 | AC-FND-01, AC-AI-01, AC-PROD-03 | TC-FND-01, TC-AI-01, TC-PROD-03 |
| D071 | FR-23 later | OFF-01/02 | AC-OFF-01/02 | TC-OFF-01/02, T09 |
| D072 | FR-13 manual vs automated delivery | SHR-01, SET-05, MSG-01 | AC-SHR-01, AC-SET-05, AC-MSG-01 | TC-SHR-01, TC-SET-05, TC-MSG-01 |
| D073 | FR-03 authentication | AUTH-01/02 | AC-AUTH-01/02 | TC-AUTH-01/02, T05 |
| D074 | FR-03 roles | AUTH-02 | AC-AUTH-02 | TC-AUTH-02, T05, T17 |
| D075 | FR-22 invitations; provider gate | AUTH-03, MSG-01 | AC-AUTH-03, AC-MSG-01 | TC-AUTH-03, TC-MSG-01, T05/T17 |
| D076 | FR-22 accepted ownership transfer | AUTH-02/03 | AC-AUTH-02/03 | TC-AUTH-02/03, T05, T17 |
| D077–D078 | FR-04 defaults/currency | GRP-01, DB-01, GAME-01 | AC-GRP-01, AC-DB-01, AC-GAME-01 | TC-GRP-01, TC-DB-01, TC-GAME-01, T10 |
| D079–D080 | FR-24 deferred scheduling/templates; Q18 | FUT-01, MSG-01 | AC-FUT-01, AC-MSG-01 | TC-FUT-01, TC-MSG-01, T09 |
| D081–D085 | FR-05–FR-06 numeric limits/returns/caps | LED-01–03 | AC-LED-01–03 | TC-LED-01–03, T10 |
| D086–D089 | FR-04–FR-06 currency/rounding | GRP-01, DB-01, LED-01/02, EXP-02 | AC-GRP-01, AC-DB-01, AC-LED-01/02, AC-EXP-02 | TC-GRP-01, TC-DB-01, TC-LED-01/02, TC-EXP-02, T10/T14 |
| D090 | FR-20 expense remainder | EXP-02 | AC-EXP-02 | TC-EXP-02, T11/T14 |
| D091–D093 | FR-20 defaults/contributors/payer | EXP-01/02 | AC-EXP-01/02 | TC-EXP-01/02, T11 |
| D094–D100 | FR-09, FR-19–FR-20 participation/rejoin/locks | PART-01, LED-03, EXP-02, GAME-01 | AC-PART-01, AC-LED-03, AC-EXP-02, AC-GAME-01 | TC-PART-01, TC-LED-03, TC-EXP-02, T12, G02–G05 |
| D101–D102 | FR-21 manual corrections | ADJ-01 | AC-ADJ-01 | TC-ADJ-01, T13 |
| D103–D110 | FR-21 Auto Adjust | ADJ-02 | AC-ADJ-02 | TC-ADJ-02, T13 |
| D111 | FR-21 adjustment reversal | ADJ-03 | AC-ADJ-03 | TC-ADJ-03, T13 |
| D112 | FR-07 exact optimization | SET-02, TST-02 | AC-SET-02, AC-TST-02 | TC-SET-02, TC-TST-02, T15, 14,641-vector baseline |
| D113–D115 | FR-07 custom/greedy/conflicts | SET-01–04 | AC-SET-01–04 | TC-SET-01–04, T15, Game 01, G02–G05 |
| D116 | FR-08/FR-10/FR-13 revised warnings | SET-05, HIST-01, SHR-01 | AC-SET-05, AC-HIST-01, AC-SHR-01 | TC-SET-05, TC-HIST-01, TC-SHR-01, T15–T16 |
| D117–D122 | FR-11 reporting/statistics | REP-01/02, HIST-01 | AC-REP-01/02, AC-HIST-01 | TC-REP-01/02, TC-HIST-01, T16 |
| D123–D125 | FR-02, FR-13 consent/sharing | SHR-01, SET-05 | AC-SHR-01, AC-SET-05 | TC-SHR-01, TC-SET-05, T17 |
| D126–D129 | FR-01/03/22 roles, recovery, claims, invitations | AUTH-01–03, PRV-01 | AC-AUTH-01–03, AC-PRV-01 | TC-AUTH-01–03, TC-PRV-01, T05, T17–T18 |
| D130–D132 | FR-04/FR-10 game host, min participants, archive | GAME-01, HIST-01 | AC-GAME-01, AC-HIST-01 | TC-GAME-01, TC-HIST-01, T17 |
| D133–D139 | FR-25 deletion, export, support and access | PRV-01, AUTH-02, HIST-01 | AC-PRV-01, AC-AUTH-02, AC-HIST-01 | TC-PRV-01, TC-AUTH-02, TC-HIST-01, T18 |
| D140 | Region/hosting decision and Q12/Q13 gate | AZ-01/02, FND-04 | AC-AZ-01/02, AC-FND-04 | TC-AZ-01/02, TC-FND-04 |
| D141 | FR-26 retention | PRV-02, AZ-03 | AC-PRV-02, AC-AZ-03 | TC-PRV-02, TC-AZ-03, T18 |
| D142 | Technical architecture package and measurable NFRs | FND-01–04, API-01, AZ-01–03, TST-03, PROD-01–03 | AC-FND-01–04, AC-API-01, AC-AZ-01–03, AC-PROD-01–03 | TC-FND-01–04, TC-API-01, TC-AZ-01–03, TC-PROD-01–03 |
| D143–D144 | FR-11 original/corrected reporting basis | ADJ-01, REP-01/02 | AC-ADJ-01, AC-REP-01/02 | TC-ADJ-01, TC-REP-01/02, T16 |
| D145 | FR-07 consolidated instruction tie-break | SET-02, SET-03, SET-04, TST-02 | AC-SET-02/03/04, AC-TST-02 | TC-SET-02/03/04, TC-TST-02, T15 |
| D146 | FR-03 personal Microsoft sign-in; work/school federation deferred | AUTH-01 | AC-AUTH-01 | TC-AUTH-01 |
| D147 | FR-03 sign-in linking, recovery and incident controls | AUTH-01, AUTH-03, AUTH-04 | AC-AUTH-01/03/04 | TC-AUTH-01/03/04 |

## Non-functional traceability

| NFR | Implementation tasks | Acceptance / test evidence |
|---|---|---|
| NFR-01 Security | FND-02, AUTH-01–03, REAL-01, TST-03, AZ-02/03, PROD-01 | AC-FND-02, AC-AUTH-01–03, AC-REAL-01, AC-TST-03, AC-AZ-02/03, AC-PROD-01; TC-FND-02, TC-AUTH, TC-REAL, TC-TST-03, TC-AZ, TC-PROD-01 |
| NFR-02 Correctness | DB-01, API-01, LED/EXP/PART/ADJ/SET, TST-01/02 | AC-DB-01, AC-API-01, domain ACs, AC-TST-01/02; TC-DB/API, TC-LED/EXP/PART/ADJ/SET, approved simulations |
| NFR-03 Privacy | UX-01, SHR-01, PRV-01/02, CV-01, AI-01/04, TST-03 | AC-UX-01, AC-SHR-01, AC-PRV-01/02, AC-CV-01, AC-AI-01/04; TC-UX-01, TC-SHR, TC-PRV, TC-CV, TC-AI, T18 |
| NFR-04 Reliability | REAL-01, SET-05, AZ-02/03, PRV-02, PROD-02 | AC-REAL-01, AC-SET-05, AC-AZ-02/03, AC-PRV-02, AC-PROD-02; TC reconnect/idempotency/restore/load |
| NFR-05 Accessibility | UX-01–03, MOB-01–03, TST-03, PROD-03 | AC-UX-01–03, AC-MOB-01–03, AC-TST-03, AC-PROD-03; TC-UX, TC-MOB, TC-TST-03, browser/device checks |
| NFR-06 Performance | API-01, REAL-01, DB-01, TST-03, AZ-02/03, PROD-02 | AC-API-01, AC-REAL-01, AC-DB-01, AC-PROD-02; TC-API/REAL/DB, workload 10 × 30 and published P95 thresholds |
| NFR-07 Portability | FND-01/02/04, API-01, CV-02, ML-01/02, CI-01 | AC-FND-01/02/04, AC-API-01, AC-CV-02, AC-ML-01/02, AC-CI-01; Docker, Terraform plan and reproducible pipeline tests |
| NFR-08 Auditability | DB-01, AUTH-02, LED-03, ADJ-03, SET-05, PRV-01/02, AZ-03 | AC-DB-01, AC-AUTH-02, AC-LED-03, AC-ADJ-03, AC-SET-05, AC-PRV-01/02, AC-AZ-03; transactional audit, redaction, deletion/restore and access tests |

## Coverage gaps and explicit deferrals

- **Approved requirements/decisions with no implementation task:** none identified. Some architectural decisions map to design constraints rather than a standalone code feature; the ledger names the enforcing foundation, test or release task.
- **Not covered by MVP (intentionally):** FR-14–FR-18, FR-23–FR-24; payment tracking and automated settlement delivery; native clients. These are represented by later/deferred tasks and gates, not omitted.
- **Outstanding approval gates:** Q10 provider compatibility and operational implementation, Q12 detailed ownerless/retention/provider matters, Q13 final region/tier/budget, Q14 offline behavior, Q15 messaging, Q16 AI/speech failure/retention details, Q17 vision thresholds/data terms, and Q18 later release/public scope.
- **Potential blocker:** ACS Email lifecycle may not support a new long-lived provider dependency. AUTH-03 must validate an invitation provider. MSG-01 is separate deferred research; see [Azure cost roadmap](azure-cost-roadmap.md).
- **Estimate/acceptance gaps:** rates, regions and exact future AI/CV quality thresholds cannot be verified as fixed until providers, region and owner-approved workload/metrics are selected. The roadmap adds discovery/approval tasks; implementation remains blocked until then.

## Cross-cutting controls and evidence

These controls supplement the feature rows. Use the matching test matrix and milestone evidence before closure.

| Task | Coverage | Acceptance | Test |
|---|---|---|---|
| AUTH-04 | FR-03, FR-22, D076, D127 | AC-AUTH-04 | TC-AUTH-04 |
| AUTH-06 | FR-01, FR-03, FR-22, D148 | AC-AUTH-06 | TC-AUTH-06 |
| AUTH-07 | FR-01, FR-03, FR-22, D126–D129, D147–D148 | AC-AUTH-07 | TC-AUTH-07 |
| AUTH-05 | FR-01, FR-22, D044, D128–D129 | AC-AUTH-05 | TC-AUTH-05 |
| TXN-01 | FR-09, FR-12, NFR-02, NFR-08, D009, D031, D051, D142 TECH-03/04/07 | AC-TXN-01 | TC-TXN-01 |
| MNY-01 | FR-06, NFR-02, D005, D085–D090 | AC-MNY-01 | TC-MNY-01 |
| REC-01 | FR-06, FR-09, FR-19–21, D090–D111, D131 | AC-REC-01 | TC-REC-01 |
| PRV-03 | FR-25, D133–D136 | AC-PRV-03 | TC-PRV-03 |
| PRV-04 | FR-25, NFR-01, D138–D139 | AC-PRV-04 | TC-PRV-04 |
| PRV-05 | FR-26, NFR-04, D141–D142 | AC-PRV-05 | TC-PRV-05 |

SET-02, SET-03 and SET-04 all enforce D145. TST-02 verifies both allocation count and distinct instruction count. REP-02 and TST-01 verify D144 before M3. PRV-02 owns local T18. PRV-05 and AZ-03 own hosted recovery before M9.

