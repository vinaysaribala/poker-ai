# Implementation backlog

This backlog is a planning artifact, not authorization to start implementation. The approved baseline remains [requirements](../requirements.md), [decisions D001–D145](../decision-register.md), [business rules](../low-level-design.md), [simulations](../game-01.md) and [Games 02–05](../games-02-05.md), [open questions](../open-questions.md), and [testing strategy](../testing-strategy.md). Decisions are not restated as new requirements here. Resolve an applicable open question before implementing the gated behavior.

## Conventions

- **Hours** are focused implementation effort, not elapsed time; planning accuracy is low until the task is refined against the actual repository. Keep work reviewable in 2–4 hour slices; split a card further if discovery expands its scope.
- **Complexity:** S = bounded, M = cross-component, L = algorithm/security/operations-sensitive.
- **AC** and **TC** identifiers are stable roadmap acceptance/test references, not new product decisions. Financial regression cases use approved `Game 01`, `G02–G05`, and `T10–T18`; see [testing roadmap](testing-roadmap.md).
- The [task-level test matrix](#task-level-unit-integration-and-end-to-end-test-requirements) specifies unit, integration and end-to-end checks for every card, including research/documentation cards where a conventional unit test is not applicable.
- **Files/components** describe intended areas, not pre-created source files; use established repository structure and avoid scaffolding before its phase.
- Every task's **DoD** is: its acceptance criteria pass; required unit/integration/E2E checks pass; API, data, security and user documentation affected by the change are updated; reviewer can reproduce the result; no unapproved behavior, secrets, or personal data are introduced.
- Branch naming pattern is `feat/<task-id-lowercase>-<short-slug>`; GitHub issue title is `[<ID>] <task title>`. Issue creation is not authorized by this roadmap.

## Phase A — Local foundation and UI prototype

### FND-01 — Establish repository and solution boundaries
- **Feature / requirements / decisions:** Foundation; NFR-01–NFR-06; D065–D070, D142.
- **Description / deliverables:** Define the agreed modular-monolith, web, native, API, ML and infrastructure boundaries; establish naming, ownership, local contribution and ADR conventions.
- **Components:** root guidance, solution/project map, `.editorconfig`, architecture decision index.
- **Dependencies:** none.
- **Acceptance / tests:** AC-FND-01: clean checkout has a documented path to run each available component; no domain rules leak into UI/ML boundaries. TC-FND-01: documentation/link check; reviewer walks the boundary diagram.
- **Effort / complexity:** 2–4 h / M.
- **Security:** prohibit secrets and real player/financial data in examples; document trust boundaries.
- **Learning:** modular monolith, Clean Architecture trade-offs, ADRs.
- **Azure:** $0.
- **Issue / branch:** `[FND-01] Establish repository and solution boundaries`; `feat/fnd-01-solution-boundaries`.
- **DoD:** common DoD plus architecture map and contributor path reviewed.

### FND-02 — Define reproducible local development
- **Feature / requirements / decisions:** Foundation; NFR-01; D067, D068.
- **Description / deliverables:** Specify Docker Compose local dependencies and repeatable commands for PostgreSQL, API and web; document environment-variable setup without storing secrets.
- **Components:** Compose topology, local setup guide, health checks, sample non-sensitive config.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-FND-02: fresh developer can start/stop local dependencies and reset disposable data. TC-FND-02: clean-machine smoke test; service health and persistence checks.
- **Effort / complexity:** 2–4 h / M.
- **Security:** local-only credentials, no committed secrets, non-production data.
- **Learning:** containers, ports, volumes, health checks, configuration.
- **Azure:** $0; local compute/storage only.
- **Issue / branch:** `[FND-02] Define reproducible local development`; `feat/fnd-02-local-dev`.
- **DoD:** common DoD plus verified setup guide.

### FND-03 — Define automated repository quality gates
- **Feature / requirements / decisions:** Foundation; NFR-01, NFR-05; D067–D068.
- **Description / deliverables:** Specify format/lint/type/build/unit-test and documentation checks by project; keep CI fast and deterministic.
- **Components:** workflow design, test commands, quality-gate documentation.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-FND-03: each project has a documented local check mirrored by CI; failures block merge. TC-FND-03: intentional lint/test failures demonstrate gate behavior.
- **Effort / complexity:** 2–4 h / M.
- **Security:** pin/review third-party actions; least-privilege tokens.
- **Learning:** CI stages, caching trade-offs, reproducible builds.
- **Azure:** $0 Azure; GitHub Actions usage may consume plan minutes.
- **Issue / branch:** `[FND-03] Define automated repository quality gates`; `feat/fnd-03-quality-gates`.
- **DoD:** common DoD plus sample CI evidence.

### FND-04 — Prepare infrastructure-as-code and release guardrails
- **Feature / requirements / decisions:** Foundation; NFR-06; D067–D068, D140–D142.
- **Description / deliverables:** Define Terraform module/environment conventions, state security, approval gates, drift handling and destroy/cleanup procedure; do not apply or provision.
- **Components:** infrastructure plan, environment separation, state and release runbook.
- **Dependencies:** FND-01, FND-03.
- **Acceptance / tests:** AC-FND-04: plan-only workflow is reviewable and no default apply can run from an untrusted branch. TC-FND-04: static Terraform validation and policy/security scan design review.
- **Effort / complexity:** 2–4 h / M.
- **Security:** remote state encryption/access, OIDC, protected environments, no long-lived cloud credentials.
- **Learning:** Terraform state, plan/apply, modules, OIDC.
- **Azure:** $0 until provisioned; state storage incurs later variable storage/transactions.
- **Issue / branch:** `[FND-04] Prepare IaC and release guardrails`; `feat/fnd-04-iac-guardrails`.
- **DoD:** common DoD plus documented non-provisioning validation.

### UX-01 — Define accessible design tokens and component library
- **Feature / requirements / decisions:** UI; FR-01–FR-13, NFR-03; D065–D066, D078.
- **Description / deliverables:** Establish MUI theme, responsive breakpoints, semantic typography/color/spacing and reusable accessible component conventions.
- **Components:** design tokens, MUI theme, buttons, fields, dialogs, tables and status components.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-UX-01: keyboard, focus, contrast and narrow-screen behavior meet the approved accessibility baseline. TC-UX-01: component accessibility checks and viewport snapshots.
- **Effort / complexity:** 2–4 h / M.
- **Security:** prevent sensitive values from appearing in screenshots, logs or browser storage.
- **Learning:** MUI theming, ARIA, Angular Material-to-MUI comparison.
- **Azure:** $0.
- **Issue / branch:** `[UX-01] Define accessible design system`; `feat/ux-01-design-system`.
- **DoD:** common DoD plus component usage notes.

### UX-02 — Build responsive application shell and prototype
- **Feature / requirements / decisions:** UI; FR-01, FR-03, FR-04, FR-11–FR-12; D065–D066, D077–D080.
- **Description / deliverables:** Build navigation, loading/error/empty states, group context and a clickable prototype of the approved immediate-game path using synthetic data.
- **Components:** React routing, application shell, group switcher, page layouts, prototype fixtures.
- **Dependencies:** UX-01, FND-01.
- **Acceptance / tests:** AC-UX-02: the key web flow is usable at phone/tablet/desktop sizes and has explicit loading/empty/error states. TC-UX-02: responsive E2E smoke and keyboard navigation.
- **Effort / complexity:** 2–4 h / M.
- **Security:** no real identities; group context must not imply authorization.
- **Learning:** React component composition/hooks, routing, Angular component/service comparison.
- **Azure:** $0.
- **Issue / branch:** `[UX-02] Build responsive app shell prototype`; `feat/ux-02-app-shell`.
- **DoD:** common DoD plus prototype walkthrough notes.

### UX-03 — Create validated financial entry patterns
- **Feature / requirements / decisions:** UI; FR-05–FR-08, FR-19–FR-21; D003–D031, D081–D115.
- **Description / deliverables:** Prototype typed amount/point fields, precision messaging, explicit confirmation dialogs and accessible error presentation; no financial authority in the client.
- **Components:** buy-in, return, expense, adjustment and settlement form patterns with decimal/currency handling.
- **Dependencies:** UX-01, UX-02.
- **Acceptance / tests:** AC-UX-03: client blocks malformed/inexact inputs with actionable feedback and server remains authoritative. TC-UX-03: boundary/precision UI tests and form E2E.
- **Effort / complexity:** 2–4 h / M.
- **Security:** never trust client-calculated balances or authorization; no payment credentials.
- **Learning:** controlled React forms, schema validation, Angular reactive-form comparison.
- **Azure:** $0.
- **Issue / branch:** `[UX-03] Create validated financial entry patterns`; `feat/ux-03-financial-forms`.
- **DoD:** common DoD plus interaction and validation states reviewed.

## Phase B — Data, API, identity and online core

### DB-01 — Create relational model and migration baseline
- **Feature / requirements / decisions:** Data; FR-01–FR-13, FR-19–FR-22, FR-25–FR-26; D001–D010, D042–D053, D065–D080, D081–D100, D126–D142.
- **Description / deliverables:** Map approved entities, ownership, tenant/group boundaries, currencies, point precision, lifecycle, audit/versioning and retention to PostgreSQL/EF Core constraints and migrations.
- **Components:** conceptual/logical schema, EF Core model, initial migrations, migration test plan.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-DB-01: schema enforces foreign keys, precision, uniqueness and group ownership invariants; migration upgrade/rollback path documented. TC-DB-01: migration tests, constraints, concurrent write and query isolation tests.
- **Effort / complexity:** 2–4 h per entity slice; split into separate reviewed migrations / L.
- **Security:** group scoping, least-privilege DB role, PII minimization, encryption/retention mapping.
- **Learning:** relational modeling, EF Core migrations, transactions and indexing.
- **Azure:** $0 local; Azure PostgreSQL cost begins only at deployment.
- **Issue / branch:** `[DB-01] Create approved data model baseline`; `feat/db-01-data-model`.
- **DoD:** common DoD plus ERD and migration review.

### API-01 — Establish .NET API, OpenAPI and generated client contract
- **Feature / requirements / decisions:** API; FR-01–FR-26; D065–D068, D081–D142.
- **Description / deliverables:** Establish ASP.NET Core modular monolith boundaries, REST conventions, validation/error format, OpenAPI generation/versioning and generated TypeScript client approach.
- **Components:** API host, application/domain/infrastructure boundaries, OpenAPI pipeline, contract checks.
- **Dependencies:** FND-01, FND-03.
- **Acceptance / tests:** AC-API-01: sample vertical slice has stable OpenAPI contract, typed client and consistent errors. TC-API-01: API contract snapshot, validation, serialization and health checks.
- **Effort / complexity:** 2–4 h foundation slice; further endpoints are separate cards / M.
- **Security:** no domain trust in client, safe errors, request limits, security headers and API version policy.
- **Learning:** ASP.NET Core DI/middleware, modular monolith, REST/OpenAPI, generated SDKs.
- **Azure:** $0 local; deployment costs AZ-02.
- **Issue / branch:** `[API-01] Establish .NET API contracts`; `feat/api-01-openapi`.
- **DoD:** common DoD plus architecture and contract examples.

### AUTH-01 — Validate identity provider and sign-in options
- **Feature / requirements / decisions:** Identity; FR-02–FR-03, FR-22; D043, D073, D126–D129, D140; gate Q10.
- **Description / deliverables:** Prove approved email-code, Google and Microsoft sign-in/linking flows with Entra External ID; document limitations, costs, recovery and migration/rollback.
- **Components:** provider spike, callback flow, identity claims map, provider comparison.
- **Dependencies:** API-01.
- **Acceptance / tests:** AC-AUTH-01: all approved sign-in methods are demonstrated without duplicate-account or unsafe-link behavior; unresolved provider gaps are escalated before implementation. TC-AUTH-01: sign-in/link/unlink/recovery integration and abuse tests.
- **Effort / complexity:** 2–4 h per flow spike / M.
- **Security:** validated issuer/audience/nonce/state, account takeover and linking review; do not log tokens.
- **Learning:** OIDC, OAuth authorization code/PKCE, identity federation.
- **Azure:** External ID published free tier is up to 50,000 MAUs; confirm current plan/feature eligibility and region before production.
- **Issue / branch:** `[AUTH-01] Validate identity provider flows`; `feat/auth-01-provider-validation`.
- **DoD:** common DoD plus provider decision record based on evidence, not assumed behavior.

### AUTH-02 — Implement group membership and authorization
- **Feature / requirements / decisions:** Identity; FR-03, FR-22, FR-25; D042, D046–D051, D073–D076, D126–D129, D133–D141.
- **Description / deliverables:** Implement group membership, roles, accepted ownership transfer, server-side authorization and group-scoped query/write rules.
- **Components:** authorization policies, membership service, group-scoped repositories, access audit events.
- **Dependencies:** DB-01, API-01, AUTH-01.
- **Acceptance / tests:** AC-AUTH-02: every read/write enforces membership/role and active group; ownership transfer requires accepted flow. TC-AUTH-02: cross-group IDOR matrix, role matrix, concurrent revocation and E2E.
- **Effort / complexity:** 2–4 h per vertical slice / L.
- **Security:** deny by default, object-level authorization, no client-only role checks, audit privileged changes.
- **Learning:** authorization policy design, claims, tenant isolation, OWASP API risks.
- **Azure:** $0 local; identity MAU cost per AZ-01 assumptions.
- **Issue / branch:** `[AUTH-02] Implement group authorization`; `feat/auth-02-group-authorization`.
- **DoD:** common DoD plus tested access matrix.

### AUTH-03 — Implement invitations and account/profile linking
- **Feature / requirements / decisions:** Identity; FR-02, FR-03, FR-22; D044, D049–D050, D075, D126–D129; email provider gate.
- **Description / deliverables:** Implement invite/claim and safe identity linking with expiry, revocation and accepted group membership; invitation email provider selection remains subject to Q10 and lifecycle review.
- **Components:** invitation API/UI, claim token lifecycle, provider adapter, invite audit.
- **Dependencies:** AUTH-01, AUTH-02, API-01.
- **Acceptance / tests:** AC-AUTH-03: expired/revoked/claimed invitations cannot be replayed; invited account joins only after approved acceptance. TC-AUTH-03: token replay, enumeration, delivery failure, abuse and E2E.
- **Effort / complexity:** 2–4 h per invitation slice / M.
- **Security:** high-entropy single-use tokens, short expiry, rate limits, email enumeration resistance, no sensitive data in email.
- **Learning:** secure invitation design, transactional outbox, provider abstractions.
- **Azure:** provider-dependent; do not onboard Azure Communication Services Email for a new production dependency without reassessing its retirement notice (see cost roadmap).
- **Issue / branch:** `[AUTH-03] Implement secure invitations`; `feat/auth-03-invitations`.
- **DoD:** common DoD plus end-to-end invite/claim proof and provider fallback.

### GRP-01 — Implement profile, group and approved settings
- **Feature / requirements / decisions:** Group setup; FR-01, FR-03, FR-04, FR-22; D001–D002, D042–D050, D077–D080, D130–D131.
- **Description / deliverables:** Implement profile/group administration, currencies, time zone and approved game defaults; keep scheduled games/templates outside MVP.
- **Components:** group/profile endpoints, settings screens, validation and defaults.
- **Dependencies:** DB-01, API-01, AUTH-02, UX-02.
- **Acceptance / tests:** AC-GRP-01: settings validate currencies/time zones and are consistently applied; only authorized group roles can change them. TC-GRP-01: validation, role, time-zone boundary and E2E.
- **Effort / complexity:** 2–4 h per endpoint/UI slice / M.
- **Security:** group-level authorization and PII minimization.
- **Learning:** React data fetching, API DTOs, time zones and localization.
- **Azure:** $0 local.
- **Issue / branch:** `[GRP-01] Implement profile and group settings`; `feat/grp-01-settings`.
- **DoD:** common DoD plus documented defaults and policy tests.

### GAME-01 — Implement immediate games and participant roster
- **Feature / requirements / decisions:** Game management; FR-04, FR-05, FR-19; D007–D014, D077–D080, D130–D132.
- **Description / deliverables:** Implement create/start/end, roster and immediate-game lifecycle with group scoping and snapshots of applicable settings.
- **Components:** game commands/queries, game screens, participant state transitions.
- **Dependencies:** DB-01, API-01, AUTH-02, GRP-01.
- **Acceptance / tests:** AC-GAME-01: only valid game state transitions occur; historical game settings remain reproducible. TC-GAME-01: lifecycle, invalid transitions, role and E2E.
- **Effort / complexity:** 2–4 h per vertical slice / M.
- **Security:** group-scoped resource IDs, immutable audit/history of financial context.
- **Learning:** aggregate boundaries, state machines, CQRS/read models.
- **Azure:** $0 local.
- **Issue / branch:** `[GAME-01] Implement immediate game lifecycle`; `feat/game-01-immediate-games`.
- **DoD:** common DoD plus lifecycle diagram and synthetic walkthrough.

### REAL-01 — Add authorized real-time synchronization
- **Feature / requirements / decisions:** Realtime; FR-12; D051, D067–D068, D142.
- **Description / deliverables:** Implement application-hosted SignalR updates, authorized group/game rooms, reconnect and server resync semantics; never treat events as the source of truth.
- **Components:** SignalR hub, event/outbox publication, client cache invalidation/resync.
- **Dependencies:** API-01, AUTH-02, DB-01, GAME-01.
- **Acceptance / tests:** AC-REAL-01: authorized clients converge to server state after reconnect; unauthorized groups receive no event. TC-REAL-01: reconnect, missed-event resync, concurrent update and cross-group tests.
- **Effort / complexity:** 2–4 h per vertical slice / L.
- **Security:** hub authorization on connect and each group subscription; event payload minimization.
- **Learning:** SignalR, consistency, outbox, retry and cache invalidation.
- **Azure:** no separate SignalR SKU planned; API compute/network and logs are variable.
- **Issue / branch:** `[REAL-01] Add secure realtime synchronization`; `feat/real-01-realtime`.
- **DoD:** common DoD plus reconnect and authorization evidence.

## Phase C — Financial workflows and reporting

### LED-01 — Implement buy-ins and point-ratio validation
- **Feature / requirements / decisions:** Ledger; FR-05–FR-06; D001–D003, D081, D083, D085–D089.
- **Description / deliverables:** Implement purchase records, whole-point authority, positive even ratio, permitted increment and configured caps/validation.
- **Components:** ledger commands, point/currency value types, buy-in UI and audit record.
- **Dependencies:** DB-01, API-01, AUTH-02, GAME-01.
- **Acceptance / tests:** AC-LED-01: only permitted purchases are accepted; no binary floating-point or silently rounded financial values. TC-LED-01: unit boundaries, DB precision, duplicate/concurrency and `T10`, `T14`.
- **Effort / complexity:** 2–4 h / L.
- **Security:** authorization, idempotency, append-only audit, server-side validation.
- **Learning:** money/value objects, decimal arithmetic, transaction design.
- **Azure:** $0 local.
- **Issue / branch:** `[LED-01] Implement buy-ins and point validation`; `feat/led-01-buyins`.
- **DoD:** common DoD plus approved fixtures passing.

### LED-02 — Implement returns and exact conversion checks
- **Feature / requirements / decisions:** Ledger; FR-06; D004–D006, D081–D082, D084–D089.
- **Description / deliverables:** Implement return entries using whole points, exact ratio conversion, available-balance checks and transaction-level return limits.
- **Components:** return command, conversion/result types, UI precision feedback.
- **Dependencies:** LED-01.
- **Acceptance / tests:** AC-LED-02: inexact conversion, excess return and fractional points are rejected without mutation. TC-LED-02: exact/inexact ratio cases, competing requests and `T10`, `T14`.
- **Effort / complexity:** 2–4 h / L.
- **Security:** no client balance authority; idempotency and audit.
- **Learning:** exact arithmetic, invariant-based unit testing.
- **Azure:** $0 local.
- **Issue / branch:** `[LED-02] Implement exact returns`; `feat/led-02-returns`.
- **DoD:** common DoD plus rounding/rejection cases reviewed.

### LED-03 — Implement transaction reversals and immutable history
- **Feature / requirements / decisions:** Ledger; FR-06, FR-10; D003–D014, D036–D038, D081–D085, D094–D100.
- **Description / deliverables:** Implement compensating reversals for financial and participant changes, with authoritative recalculation and historical audit.
- **Components:** reversal service, event/history records, authorized correction flow.
- **Dependencies:** LED-01, LED-02, PART-01 (core lifecycle slice can be developed in parallel; integrate before release).
- **Acceptance / tests:** AC-LED-03: reversal is atomic, reasoned, repeat-safe and preserves original history. TC-LED-03: rollback/compensation, concurrency and `G02–G05`, `T11–T13`.
- **Effort / complexity:** 2–4 h per reversible transaction class / L.
- **Security:** privileged action authorization, reason capture, tamper-resistant audit.
- **Learning:** event history vs event sourcing, compensating transactions.
- **Azure:** $0 local.
- **Issue / branch:** `[LED-03] Implement financial reversals`; `feat/led-03-reversals`.
- **DoD:** common DoD plus reversal/replay proof.

### EXP-01 — Implement expense recording and payer rules
- **Feature / requirements / decisions:** Expenses; FR-20; D015–D019, D087, D090–D093.
- **Description / deliverables:** Record currency/amount/category/note/payer/participants under approved validation and payer inclusion semantics.
- **Components:** expense API and editor, expense ledger record, audit.
- **Dependencies:** DB-01, API-01, AUTH-02, GAME-01.
- **Acceptance / tests:** AC-EXP-01: payer is represented exactly once in the expense allocation input; unsupported values are rejected. TC-EXP-01: payer included/excluded, currency precision and authorization; `T11`, `T14`.
- **Effort / complexity:** 2–4 h / M.
- **Security:** sensitive note minimization and authorized read/write.
- **Learning:** domain modeling, validation pipelines, decimal storage.
- **Azure:** $0 local.
- **Issue / branch:** `[EXP-01] Implement expense recording`; `feat/exp-01-expenses`.
- **DoD:** common DoD plus sample expense scenario.

### EXP-02 — Implement expense distribution and override rules
- **Feature / requirements / decisions:** Expenses; FR-20; D020–D022, D087–D093.
- **Description / deliverables:** Implement default and custom participant allocation with original joining-order remainder distribution and deterministic audit.
- **Components:** expense allocation domain service, split editor, persisted allocation snapshot.
- **Dependencies:** EXP-01, PART-01.
- **Acceptance / tests:** AC-EXP-02: shares sum exactly to expense; payer counted once; remainder assignment follows approved joining order. TC-EXP-02: property and boundary tests, reversal/rejoin, `G02–G05`, `T11`, `T14`.
- **Effort / complexity:** 2–4 h / L.
- **Security:** do not permit client-supplied allocation to bypass server recalculation/validation.
- **Learning:** deterministic allocation, integer remainder handling, property-based tests.
- **Azure:** $0 local.
- **Issue / branch:** `[EXP-02] Implement expense allocation rules`; `feat/exp-02-expense-allocation`.
- **DoD:** common DoD plus simulation comparisons.

### PART-01 — Implement removal, late join, rejoin and reversal behavior
- **Feature / requirements / decisions:** Participant lifecycle; FR-19–FR-20; D011–D014, D084, D094–D100.
- **Description / deliverables:** Implement allowed participant state transitions and precisely reverse affected purchases, expenses and active calculations on removal/rejoin.
- **Components:** participation domain service, joining-order history, UI state/reason flow.
- **Dependencies:** GAME-01, LED-01, EXP-01.
- **Acceptance / tests:** AC-PART-01: rejoin/removal behavior is deterministic and prior entries remain auditable; settlement instructions reset where approved. TC-PART-01: late/early join, remove/rejoin, payer and `G02–G05`, `T12–T13`.
- **Effort / complexity:** 2–4 h per transition slice / L.
- **Security:** role checks, audit reason, concurrent state protection.
- **Learning:** lifecycle modeling, event history and invariants.
- **Azure:** $0 local.
- **Issue / branch:** `[PART-01] Implement participant lifecycle`; `feat/part-01-lifecycle`.
- **DoD:** common DoD plus every transition has a regression case.

### ADJ-01 — Implement manual discrepancy adjustment
- **Feature / requirements / decisions:** Reconciliation; FR-21; D023–D025, D101–D102, D107–D109, D143–D144.
- **Description / deliverables:** Implement signed active adjustment entries and separate reviewable original/corrected results.
- **Components:** adjustment command, audit/version model, review UI.
- **Dependencies:** GAME-01, LED-01, PART-01.
- **Acceptance / tests:** AC-ADJ-01: adjustments do not overwrite original result and are included/excluded only as approved. TC-ADJ-01: sign, reversal, reporting basis and `T15–T18`.
- **Effort / complexity:** 2–4 h / M.
- **Security:** reason/author audit and group-scoped access.
- **Learning:** ledger adjustments, reporting projections.
- **Azure:** $0 local.
- **Issue / branch:** `[ADJ-01] Implement manual adjustments`; `feat/adj-01-manual-adjustments`.
- **DoD:** common DoD plus audit/reporting evidence.

### ADJ-02 — Implement proportional Auto Adjust preview
- **Feature / requirements / decisions:** Reconciliation; FR-21; D103–D110.
- **Description / deliverables:** Implement approved proportional, bounded-at-break-even, whole-point adjustment computation as a preview; user confirmation remains explicit.
- **Components:** pure calculator, preview DTO and explanatory UI.
- **Dependencies:** ADJ-01, LED-01.
- **Acceptance / tests:** AC-ADJ-02: calculator never crosses break-even or produces invalid whole-point outcomes; no mutation until confirmation. TC-ADJ-02: boundary/properties and `T15–T18`.
- **Effort / complexity:** 2–4 h / L.
- **Security:** computation is server-side and preview cannot be mistaken for finalized result.
- **Learning:** financial algorithms, numerical boundaries, explainable calculations.
- **Azure:** $0 local.
- **Issue / branch:** `[ADJ-02] Implement Auto Adjust preview`; `feat/adj-02-auto-adjust`.
- **DoD:** common DoD plus reviewed formula examples.

### ADJ-03 — Implement adjustment reversal and downstream invalidation
- **Feature / requirements / decisions:** Reconciliation; FR-09, FR-10, FR-21; D111, D036–D038, D143–D144.
- **Description / deliverables:** Implement approved reversal behavior and recalculate dependent balances/reports/settlement versions without deleting history.
- **Components:** reversal command, invalidation/version service, audit view.
- **Dependencies:** ADJ-01, ADJ-02, SET-05 (can start model design earlier).
- **Acceptance / tests:** AC-ADJ-03: reversed adjustment remains visible historically and stale settlement is blocked. TC-ADJ-03: replay, report and stale-version tests; `T15–T18`.
- **Effort / complexity:** 2–4 h / L.
- **Security:** authorized correction with reason; immutable audit.
- **Learning:** dependency invalidation, optimistic concurrency.
- **Azure:** $0 local.
- **Issue / branch:** `[ADJ-03] Implement adjustment reversals`; `feat/adj-03-reversals`.
- **DoD:** common DoD plus stale downstream data cannot be finalized.

### SET-01 — Implement custom settlement instructions
- **Feature / requirements / decisions:** Settlement; FR-07; D026–D031, D112–D116.
- **Description / deliverables:** Implement custom payer/payee allocations and validation of balances, constraints, duplicate/conflicting instructions and instruction origin.
- **Components:** custom instruction model/editor, validator and audit metadata.
- **Dependencies:** LED-01, LED-02, EXP-02, ADJ-01.
- **Acceptance / tests:** AC-SET-01: valid custom allocations are preserved and invalid totals/conflicts are rejected with no silent rewrite. TC-SET-01: custom edge cases and `Game 01`, `G02–G05`, `T10–T18`.
- **Effort / complexity:** 2–4 h per instruction slice / L.
- **Security:** all instructions are group-authorized and never auto-delivered.
- **Learning:** graph balances, validation, provenance.
- **Azure:** $0 local.
- **Issue / branch:** `[SET-01] Implement custom settlement instructions`; `feat/set-01-custom`.
- **DoD:** common DoD plus traceable instruction origin.

### SET-02 — Implement exact minimum-transfer optimizer
- **Feature / requirements / decisions:** Settlement; FR-07; D112, D114–D115.
- **Description / deliverables:** Implement deterministic exact minimum additional transfers up to the approved 12 nonzero-participant boundary, respecting valid custom allocations.
- **Components:** pure optimizer, complexity guard, result explanation.
- **Dependencies:** SET-01, ADJ-01, EXP-02.
- **Acceptance / tests:** AC-SET-02: solution minimizes added transfer count within boundary and is deterministic; custom transfers remain valid. TC-SET-02: exhaustive comparison to oracle and 14,641-vector baseline; `Game 01`, `G02–G05`.
- **Effort / complexity:** 2–4 h per algorithm slice / L.
- **Security:** bounded CPU/memory, validate inputs before optimization.
- **Learning:** combinatorial optimization, brute-force oracles, performance bounds.
- **Azure:** $0 local; runtime included in API compute.
- **Issue / branch:** `[SET-02] Implement exact settlement optimizer`; `feat/set-02-exact-optimizer`.
- **DoD:** common DoD plus exhaustive and benchmark evidence.

### SET-03 — Implement deterministic large-group heuristic and tie-breaks
- **Feature / requirements / decisions:** Settlement; FR-07; D113–D115, D145.
- **Description / deliverables:** Implement approved deterministic greedy behavior for 13+ nonzero participants, with consolidated payer/payee preference for tied allocations then joining-order tie-break.
- **Components:** large-group matcher, deterministic ordering, output explanation.
- **Dependencies:** SET-02, GAME-01.
- **Acceptance / tests:** AC-SET-03: 13+ behavior is deterministic and makes no global-minimum claim; approved tie-break order is followed. TC-SET-03: 13/14/large boundary, tie fixtures, property and repeatability tests.
- **Effort / complexity:** 2–4 h / L.
- **Security:** bounded input size and runtime; no unbounded search.
- **Learning:** heuristics, deterministic tie-breaking, complexity analysis.
- **Azure:** $0 incremental assumption; benchmark before production sizing.
- **Issue / branch:** `[SET-03] Implement large-group settlement heuristic`; `feat/set-03-greedy`.
- **DoD:** common DoD plus 13+ participant evidence.

### SET-04 — Implement automatic/custom/hybrid orchestration
- **Feature / requirements / decisions:** Settlement; FR-07; D026–D031, D112–D115, D145.
- **Description / deliverables:** Combine custom instructions and computed remainder according to selected approved mode; persist whether each instruction is custom or automatic.
- **Components:** settlement orchestration service, modes UI and origin audit.
- **Dependencies:** SET-01, SET-02, SET-03.
- **Acceptance / tests:** AC-SET-04: all modes preserve their origin and respect approved custom-first behavior. TC-SET-04: mode matrix, mixed custom/automatic fixtures and simulations.
- **Effort / complexity:** 2–4 h / L.
- **Security:** server validates all resulting transfers; no auto-delivery.
- **Learning:** orchestration vs domain algorithms, composition and provenance.
- **Azure:** $0 local.
- **Issue / branch:** `[SET-04] Orchestrate settlement modes`; `feat/set-04-settlement-modes`.
- **DoD:** common DoD plus mode matrix reviewed.

### SET-05 — Implement review, confirmation, versioning and sharing warning
- **Feature / requirements / decisions:** Settlement finalization; FR-08–FR-09, FR-13; D030–D037, D072, D115–D116, D123–D125.
- **Description / deliverables:** Implement preview/review and explicit version-bound final confirmation, idempotent finalization, stale-state invalidation and manual-share warnings.
- **Components:** settlement review/confirm workflow, version token, audit event and share affordance.
- **Dependencies:** SET-04, REAL-01, AUTH-02.
- **Acceptance / tests:** AC-SET-05: mutation after preview blocks stale confirmation; finalization is repeat-safe; no transfer is delivered automatically. TC-SET-05: stale versions, retries, concurrent confirms, share warning and E2E.
- **Effort / complexity:** 2–4 h / L.
- **Security:** strong authorization, audit, confirmation binding and privacy review.
- **Learning:** optimistic concurrency, idempotency, human-in-the-loop financial control.
- **Azure:** $0 local.
- **Issue / branch:** `[SET-05] Add reviewed settlement finalization`; `feat/set-05-confirmation`.
- **DoD:** common DoD plus concurrent/stale confirmation proof.

### HIST-01 — Implement game close, reopen, archive and restore
- **Feature / requirements / decisions:** History; FR-10, FR-25–FR-26; D036–D038, D100, D117–D118, D132, D136, D141.
- **Description / deliverables:** Implement approved historical lifecycle, revision/reset consequences, archive/restore and retention-compatible deletion semantics.
- **Components:** lifecycle commands, historical snapshots, audit history and review UI.
- **Dependencies:** GAME-01, LED-03, SET-05, PRV-01.
- **Acceptance / tests:** AC-HIST-01: historical records retain original/revised context; restored data cannot bypass deletion/retention policy. TC-HIST-01: lifecycle, rollback/reopen, restore, idempotency and E2E.
- **Effort / complexity:** 2–4 h per lifecycle slice / L.
- **Security:** group-role authorization, immutable audit and re-applied deletion requests on restore.
- **Learning:** data lifecycle, soft-delete tradeoffs, recovery testing.
- **Azure:** backup/restore and retention have variable service costs.
- **Issue / branch:** `[HIST-01] Implement game history lifecycle`; `feat/hist-01-lifecycle`.
- **DoD:** common DoD plus lifecycle and restore runbook.

### REP-01 — Implement original and corrected result reporting
- **Feature / requirements / decisions:** Reporting; FR-11, FR-21; D039–D041, D117–D122, D143–D144.
- **Description / deliverables:** Report original poker result, active signed adjustments and corrected result; expenses remain excluded; corrected basis is default with original selectable.
- **Components:** reporting projections/API, result cards and basis selector.
- **Dependencies:** ADJ-01, ADJ-02, ADJ-03, HIST-01.
- **Acceptance / tests:** AC-REP-01: sums and displayed basis match approved definitions and never conflate expenses with poker result. TC-REP-01: basis/break-even/sign/reversal and `T15–T18`.
- **Effort / complexity:** 2–4 h / M.
- **Security:** group-scoped results and safe aggregate filters.
- **Learning:** projections, aggregation correctness, financial explainability.
- **Azure:** query/log cost varies with traffic.
- **Issue / branch:** `[REP-01] Report original and corrected results`; `feat/rep-01-results`.
- **DoD:** common DoD plus all simulation outputs match.

### REP-02 — Implement historical statistics and filters
- **Feature / requirements / decisions:** Reporting; FR-11; D039–D041, D117–D122, D143–D144.
- **Description / deliverables:** Implement approved break-even, streak, group time-zone, currency-separated, ROI and filtering semantics; preserve original/corrected basis.
- **Components:** statistics query/read model, filter controls, explanatory definitions.
- **Dependencies:** REP-01, HIST-01, GRP-01.
- **Acceptance / tests:** AC-REP-02: statistics are stable across filters, currencies and time zones and follow the selected result basis. TC-REP-02: known-answer histories, daylight-saving boundaries and aggregation performance.
- **Effort / complexity:** 2–4 h per statistic slice / M.
- **Security:** restrict participant-level history to authorized group context.
- **Learning:** analytical queries, time zones, indexing and product metrics.
- **Azure:** variable database/query/log cost.
- **Issue / branch:** `[REP-02] Implement historical statistics`; `feat/rep-02-statistics`.
- **DoD:** common DoD plus documented metric definitions and known-answer tests.

### SHR-01 — Implement consent-based manual settlement sharing
- **Feature / requirements / decisions:** Sharing; FR-13, FR-25; D032–D035, D037, D072, D123–D125.
- **Description / deliverables:** Produce an explicitly reviewed, privacy-aware manual summary; sharing is user initiated and distinct from invitation email.
- **Components:** summary view/export, consent controls, sharing audit where approved.
- **Dependencies:** SET-05, AUTH-02, REP-01.
- **Acceptance / tests:** AC-SHR-01: sensitive fields are excluded unless approved and user explicitly confirms share; no settlement delivery is automated. TC-SHR-01: consent, field minimization, authorization and browser share fallback.
- **Effort / complexity:** 2–4 h / M.
- **Security:** data minimization, consent, no secrets/recipient data in logs.
- **Learning:** privacy-by-design, browser share APIs and fallback UX.
- **Azure:** $0 local; no messaging provider required for manual sharing.
- **Issue / branch:** `[SHR-01] Implement manual settlement sharing`; `feat/shr-01-manual-sharing`.
- **DoD:** common DoD plus privacy-reviewed sample output.

### PRV-01 — Implement personal data export and account deletion
- **Feature / requirements / decisions:** Privacy; FR-25; D133–D140.
- **Description / deliverables:** Implement approved accountless/data-subject request handling, personal CSV export, deletion workflow, and accepted ownership handling.
- **Components:** request intake/verification, export generator, deletion service, status/audit.
- **Dependencies:** AUTH-02; provider/account decision gates resolved as applicable.
- **Acceptance / tests:** AC-PRV-01: verified request returns only the subject's data; deletion handles identity and linked data per approved policy. TC-PRV-01: authorization, enumeration, export completeness, deletion idempotency and audit.
- **Effort / complexity:** 2–4 h per request type / L.
- **Security:** identity verification, least data, encrypted export, expiring access, no content in logs.
- **Learning:** privacy engineering, data-subject workflows, secure export.
- **Azure:** storage/egress may apply; short-lived exports must be cleaned up.
- **Issue / branch:** `[PRV-01] Implement privacy request workflows`; `feat/prv-01-data-requests`.
- **DoD:** common DoD plus verified export/deletion runbook.

### PRV-02 — Implement retention, backup restore and deletion replay
- **Feature / requirements / decisions:** Privacy/operations; FR-26, FR-25; D062, D134–D141.
- **Description / deliverables:** Implement approved retention controls and prove deletion requests remain effective after backup restoration; document ownerless account handling.
- **Components:** retention jobs, deletion tombstones/manifest, restore procedure and evidence.
- **Dependencies:** DB-01, PRV-01, AZ-02.
- **Acceptance / tests:** AC-PRV-02: expiry and restore do not resurrect deleted subject data; control evidence is auditable. TC-PRV-02: restore-to-isolated-environment deletion replay, expiry and failure/retry cases.
- **Effort / complexity:** 2–4 h per control slice / L.
- **Security:** backup access separation, retention lock policy, audit and data minimization.
- **Learning:** backup lifecycle, disaster recovery, privacy/retention conflict resolution.
- **Azure:** backup retention/storage incurs variable monthly charges.
- **Issue / branch:** `[PRV-02] Enforce retention and restore deletion`; `feat/prv-02-retention`.
- **DoD:** common DoD plus witnessed restore/deletion test evidence.

## Phase D — Validation, cloud foundation and first deployment

### TST-01 — Port approved financial simulations to automated regressions
- **Feature / requirements / decisions:** Validation; FR-05–FR-11, FR-19–FR-21; D001–D041, D081–D125, D143–D145.
- **Description / deliverables:** Encode approved Game 01, Games 02–05 and T10–T18 as sanitized deterministic fixtures; assert intermediate and final balances, expense shares, adjustments, settlement and reports.
- **Components:** synthetic fixtures, golden result assertions and test documentation.
- **Dependencies:** LED-01, LED-02, LED-03, EXP-01, EXP-02, PART-01, ADJ-01, ADJ-02, ADJ-03, SET-01, SET-02, SET-03, SET-04, SET-05, REP-01.
- **Acceptance / tests:** AC-TST-01: every approved example is reproducible and has zero unexplained discrepancy. TC-TST-01: all named simulations and focused negative cases run in CI.
- **Effort / complexity:** 2–4 h per simulation group / L.
- **Security:** sanitize names and all personal data; no financial account identifiers.
- **Learning:** golden-master/regression testing, test data design.
- **Azure:** $0 locally; CI runner usage only.
- **Issue / branch:** `[TST-01] Automate approved financial simulations`; `test/tst-01-simulation-regressions`.
- **DoD:** common DoD plus approved output comparison report.

### TST-02 — Verify settlement optimizer against exhaustive oracle
- **Feature / requirements / decisions:** Settlement validation; FR-07; D112–D115, D145.
- **Description / deliverables:** Preserve the approved 14,641-vector evidence, add reproducible oracle comparisons for exact boundary and deterministic heuristic/tie-break cases.
- **Components:** independent test oracle, generated inputs, benchmark guard.
- **Dependencies:** SET-02, SET-03.
- **Acceptance / tests:** AC-TST-02: all bounded exact cases meet the agreed optimum; heuristic cases satisfy invariants and repeatability. TC-TST-02: exhaustive four-player vectors, max boundary, 13+ and time budget.
- **Effort / complexity:** 2–4 h / L.
- **Security:** adversarial input-size/CPU caps.
- **Learning:** differential/property testing, algorithm complexity.
- **Azure:** $0 local; API runtime is measured separately.
- **Issue / branch:** `[TST-02] Verify settlement optimizer`; `test/tst-02-optimizer-oracle`.
- **DoD:** common DoD plus reproducible seed/output.

### TST-03 — Complete security, privacy, accessibility and E2E matrices
- **Feature / requirements / decisions:** Quality; NFR-02–NFR-06; D042–D076, D123–D142.
- **Description / deliverables:** Add cross-group/role/API abuse, auth lifecycle, consent/privacy, accessible navigation and representative end-to-end checks.
- **Components:** threat-driven test matrix, E2E journeys, dependency/security scanning and defect triage.
- **Dependencies:** AUTH-02, AUTH-03, SHR-01, PRV-01, SET-05, UX-01.
- **Acceptance / tests:** AC-TST-03: no critical/high open issue blocks release; critical user paths pass across supported browsers and roles. TC-TST-03: OWASP API/IDOR, keyboard/screen-reader smoke, E2E, dependency scan.
- **Effort / complexity:** 2–4 h per risk slice / L.
- **Security:** use safe test environment/accounts; never attack third-party targets.
- **Learning:** threat-led testing, accessibility and CI security controls.
- **Azure:** CI runner/log cost only before deployment.
- **Issue / branch:** `[TST-03] Complete security and E2E validation`; `test/tst-03-release-matrix`.
- **DoD:** common DoD plus signed risk disposition.

### AZ-01 — Finalize Azure region, provider, cost and budget gates
- **Feature / requirements / decisions:** Cloud readiness; NFR-06; D067–D068, D075, D140–D142; Q10–Q13 and provider/region gates.
- **Description / deliverables:** Compare approved region candidates, identity/email provider, tiers, budget thresholds, recovery and data residency; confirm assumptions from current Microsoft calculator/pricing pages before any apply.
- **Components:** decision memo, calculator export, budget/cleanup checklist and open-question updates.
- **Dependencies:** none; independent of core feature implementation.
- **Acceptance / tests:** AC-AZ-01: region/provider selections and monthly ceilings are explicitly approved; estimates are separated from quotes. TC-AZ-01: independent reviewer reproduces pricing formulas and confirms lifecycle/availability.
- **Effort / complexity:** 2–4 h / M.
- **Security:** data residency, provider DPA, managed identity, least privilege and recovery.
- **Learning:** cloud regions, pricing meters, shared responsibility.
- **Azure:** no resources; cost calculators only.
- **Issue / branch:** `[AZ-01] Finalize Azure cost and region gates`; `docs/az-01-cost-gates`.
- **DoD:** common DoD plus documented approval and no provisioning.

### AZ-02 — Provision first approved Azure environment through Terraform
- **Feature / requirements / decisions:** Deployment; NFR-06; D067–D068, D140–D142.
- **Description / deliverables:** After AZ-01 approval, deploy the minimum approved static web/API/PostgreSQL environment using Terraform and protected GitHub OIDC workflow.
- **Components:** Terraform environment, Azure resources, secretless deploy workflow and rollback record.
- **Dependencies:** AZ-01, FND-04, CI-01, TST-03.
- **Acceptance / tests:** AC-AZ-02: reviewed plan/apply, health checks, rollback and destroy path verified; budget alerts active before traffic. TC-AZ-02: deployment smoke, auth, DB migration, isolation and rollback.
- **Effort / complexity:** 2–4 h per resource/workflow slice / L.
- **Security:** private access where supported, TLS, managed identity, OIDC, protected approvals, no local state/secrets.
- **Learning:** Azure Container Apps, Static Web Apps, PostgreSQL, Terraform/OIDC.
- **Azure:** illustrative low-traffic anchor ~$98.53/month before exclusions; see [cost roadmap](azure-cost-roadmap.md).
- **Issue / branch:** `[AZ-02] Deploy first approved Azure environment`; `feat/az-02-first-deployment`.
- **DoD:** common DoD plus cost, security and rollback evidence; requires explicit user approval to provision.

### AZ-03 — Add monitoring, backup and recovery controls
- **Feature / requirements / decisions:** Operations/privacy; FR-26; D067–D068, D134–D142.
- **Description / deliverables:** Configure actionable service health, structured redacted logs, alerts, DB backup/restore and recovery evidence to approved retention/region policy.
- **Components:** dashboards, alerts, runbooks, backup policy and restore test.
- **Dependencies:** AZ-02, PRV-02.
- **Acceptance / tests:** AC-AZ-03: incident can be detected and restored within approved objectives; deletion is re-applied after restore. TC-AZ-03: alert firing, backup restore, redaction and recovery exercise.
- **Effort / complexity:** 2–4 h per operational control / L.
- **Security:** prevent PII/token leakage, restrict logs and backups, audit admin access.
- **Learning:** SRE basics, observability, recovery objectives and incident response.
- **Azure:** Monitor first 5 GB/month may be included per billing account; backup, retention and excess logs are variable.
- **Issue / branch:** `[AZ-03] Add monitoring and recovery`; `feat/az-03-operations`.
- **DoD:** common DoD plus restore evidence and runbooks.

### CI-01 — Implement protected GitHub Actions CI/CD
- **Feature / requirements / decisions:** Delivery; NFR-01, NFR-06; D067–D068, D140–D142.
- **Description / deliverables:** Implement quality/test/build/scanning pipelines, artifact provenance, environment approvals and OIDC deployment; keep untrusted PRs away from secrets.
- **Components:** GitHub workflows, environment protections, artifact and release conventions.
- **Dependencies:** FND-03, API-01.
- **Acceptance / tests:** AC-CI-01: PR checks are required; deployment is gated, traceable and secretless. TC-CI-01: fork PR, failed check, approval and rollback workflow tests.
- **Effort / complexity:** 2–4 h per workflow / M.
- **Security:** least privilege, pinned actions, OIDC subject restrictions, artifact scanning.
- **Learning:** Actions permissions, reusable workflows, supply-chain security.
- **Azure:** GitHub usage may incur plan limits; Azure cost only on deployments.
- **Issue / branch:** `[CI-01] Implement secure CI and deployment pipeline`; `feat/ci-01-pipelines`.
- **DoD:** common DoD plus workflow threat review and deployment audit.

## Phase E — Native mobile and later offline capability

### MOB-01 — Establish Expo/React Native client foundation
- **Feature / requirements / decisions:** Mobile; FR-01–FR-13; D066, D065–D068, D077–D080.
- **Description / deliverables:** Establish a separate native client, shared API contracts/design tokens where appropriate, secure auth and device build pipeline.
- **Components:** Expo app shell, navigation, API client, secure storage adapter, native build config.
- **Dependencies:** API-01, AUTH-01, AUTH-02, UX-01; defer until responsive web core is stable.
- **Acceptance / tests:** AC-MOB-01: authenticated app loads authorized group state and handles token expiry safely. TC-MOB-01: device/simulator auth, secure storage and API contract smoke.
- **Effort / complexity:** 2–4 h per platform-neutral slice / M.
- **Security:** platform secure storage, no tokens in logs, reviewed permission scope.
- **Learning:** Expo, React Native, native bridge, Angular/Ionic-to-React Native comparison.
- **Azure:** no additional baseline service; API traffic increases.
- **Issue / branch:** `[MOB-01] Establish Expo client foundation`; `feat/mob-01-expo-foundation`.
- **DoD:** common DoD plus Android/iOS build instructions.

### MOB-02 — Deliver Android online workflows
- **Feature / requirements / decisions:** Mobile; FR-04–FR-13, FR-19–FR-22; D066, D077–D080.
- **Description / deliverables:** Implement core online game, participant, financial review and realtime workflows on Android with parity to approved web behavior.
- **Components:** screens/navigation, API calls, accessibility and Android release artifacts.
- **Dependencies:** MOB-01, GAME-01, LED-01, LED-02, EXP-01, EXP-02, SET-05, REAL-01.
- **Acceptance / tests:** AC-MOB-02: Android can complete approved online flows with parity and clear server errors. TC-MOB-02: Android device E2E, rotation, reconnect and accessibility.
- **Effort / complexity:** 2–4 h per workflow slice / M.
- **Security:** secure storage, no offline financial writes, screenshot/privacy behavior reviewed.
- **Learning:** Android lifecycle, device testing, responsive-to-native adaptation.
- **Azure:** traffic/logging variable.
- **Issue / branch:** `[MOB-02] Deliver Android online workflows`; `feat/mob-02-android`.
- **DoD:** common DoD plus parity matrix and demo.

### MOB-03 — Deliver iOS online workflows
- **Feature / requirements / decisions:** Mobile; FR-04–FR-13, FR-19–FR-22; D066, D077–D080.
- **Description / deliverables:** Implement and validate the approved online workflows for iOS after Android experience stabilizes.
- **Components:** iOS-specific configuration, secure storage, screens and release artifacts.
- **Dependencies:** MOB-01, MOB-02.
- **Acceptance / tests:** AC-MOB-03: approved iOS flows reach web parity; permissions and lifecycle are correct. TC-MOB-03: simulator/device E2E, background/foreground, reconnect and accessibility.
- **Effort / complexity:** 2–4 h per workflow slice / M.
- **Security:** keychain usage, permission minimization, secret-free build/release.
- **Learning:** iOS lifecycle, signing, keychain and platform-specific UX.
- **Azure:** traffic/logging variable; store distribution fees are separate and region/account dependent.
- **Issue / branch:** `[MOB-03] Deliver iOS online workflows`; `feat/mob-03-ios`.
- **DoD:** common DoD plus iOS parity and release checklist.

### OFF-01 — Resolve offline scope and define conflict model
- **Feature / requirements / decisions:** Offline; FR-23; D052–D053, D071; gate Q14.
- **Description / deliverables:** Obtain explicit approval on offline scope, device trust, conflict resolution and financially sensitive operations; document architecture before coding.
- **Components:** decision memo, sync/conflict diagrams, threat model and acceptance tests.
- **Dependencies:** MOB-02; may research in parallel after MVP web behavior is clear.
- **Acceptance / tests:** AC-OFF-01: Q14 is resolved and financial writes remain server-confirmed; conflict policy is testable. TC-OFF-01: scenario review and model tests, not production sync.
- **Effort / complexity:** 2–4 h / M.
- **Security:** device loss, stale authorization and local financial data at rest.
- **Learning:** offline-first sync, CRDT/eventual consistency trade-offs.
- **Azure:** $0 for design; later sync increases API/storage costs.
- **Issue / branch:** `[OFF-01] Approve offline conflict model`; `docs/off-01-offline-decision`.
- **DoD:** common DoD plus explicit approval; no implementation until gate passes.

### OFF-02 — Implement approved offline queue and conflict review
- **Feature / requirements / decisions:** Offline; FR-23; D052–D053, D071; Q14 approval prerequisite.
- **Description / deliverables:** Implement only the approved queued reads/actions and conflict review; settlement confirmation remains server-side and version-bound.
- **Components:** encrypted local store, sync queue, conflict UI and server reconciliation.
- **Dependencies:** OFF-01 approval, MOB-02, MOB-03, REAL-01, SET-05.
- **Acceptance / tests:** AC-OFF-02: duplicate/reordered/replayed operations converge safely; unresolved conflict never finalizes settlement. TC-OFF-02: airplane-mode, replay, conflict, logout/device-loss and E2E.
- **Effort / complexity:** 2–4 h per operation class / L.
- **Security:** encrypt local data, secure logout, minimal offline scope, protect replay and revocation.
- **Learning:** synchronization protocols, idempotency, conflict UX.
- **Azure:** additional sync traffic/storage variable.
- **Issue / branch:** `[OFF-02] Implement approved offline sync`; `feat/off-02-offline-sync`.
- **DoD:** common DoD plus Q14 scope evidence and adversarial sync tests.

## Phase F — AI, speech and conversational workflows

### AI-01 — Establish AI evaluation set and read-only command path
- **Feature / requirements / decisions:** AI; FR-14–FR-16; D054–D059, D070; gates Q16–Q17.
- **Description / deliverables:** Build sanitized representative utterances/evaluation rubric, model/provider boundary and read-only query path; do not enable financial writes.
- **Components:** evaluation dataset, prompt/version record, provider adapter, telemetry redaction.
- **Dependencies:** API-01, AUTH-02, REP-01; after core semantics stabilize.
- **Acceptance / tests:** AC-AI-01: response is grounded in authorized API data and abstains when ambiguous; evaluation metrics and failure cases are recorded. TC-AI-01: prompt injection, access scope, hallucination and regression set.
- **Effort / complexity:** 2–4 h per capability slice / M.
- **Security:** no PII in evaluation corpus, prompt-injection isolation, model provider data-retention validation.
- **Learning:** RAG vs tool calls, evaluation design, prompt/version management.
- **Azure:** token usage; estimate scenarios in cost roadmap; no production endpoint before budget gate.
- **Issue / branch:** `[AI-01] Build AI evaluation and read-only commands`; `feat/ai-01-readonly`.
- **DoD:** common DoD plus evaluation evidence and provider privacy review.

### AI-02 — Add typed function calling with preview and confirmation
- **Feature / requirements / decisions:** AI; FR-14–FR-16; D054–D059, D070; Q16 gate.
- **Description / deliverables:** Add schema-validated tool calls to existing domain commands; financial mutations produce preview and require explicit approved user confirmation.
- **Components:** tool schemas, allowlist, authorization bridge, preview/confirmation UI.
- **Dependencies:** AI-01, SET-05, AUTH-02, API-01.
- **Acceptance / tests:** AC-AI-02: model cannot bypass authorization, domain validation, version checks or confirmation. TC-AI-02: malformed tool args, injection, replay, unauthorized call and financial confirmation.
- **Effort / complexity:** 2–4 h per tool family / L.
- **Security:** server-side allowlist, argument validation, no arbitrary SQL/code, separate user identity from model.
- **Learning:** function calling, tool boundary design, human-in-the-loop controls.
- **Azure:** model tokens and telemetry; per-call caps and budget alerts required.
- **Issue / branch:** `[AI-02] Add safe AI function calling`; `feat/ai-02-function-calling`.
- **DoD:** common DoD plus adversarial evaluation and confirmation evidence.

### AI-03 — Add bounded agent orchestration and multi-action review
- **Feature / requirements / decisions:** AI; FR-14–FR-16; D054–D059; gates Q16–Q17.
- **Description / deliverables:** Implement approved bounded multi-step intent handling, cancellation, tool limits and consolidated preview; no autonomous settlement/financial execution.
- **Components:** orchestrator, state/timeout limits, tool trace review, cancellation.
- **Dependencies:** AI-02, SET-05, REAL-01.
- **Acceptance / tests:** AC-AI-03: orchestration terminates within bounds, cancellation stops pending work and the user confirms each consequential write. TC-AI-03: timeout, loop, partial failure, cancellation and authorization regression.
- **Effort / complexity:** 2–4 h per orchestration scenario / L.
- **Security:** least privilege, bounded calls, secure traces, no unattended side effects.
- **Learning:** agent workflows, state machines, reliability/evaluation.
- **Azure:** model/token consumption is variable and can dominate; hard caps and alerts required.
- **Issue / branch:** `[AI-03] Add bounded agent orchestration`; `feat/ai-03-orchestration`.
- **DoD:** common DoD plus failure-mode and spend-limit evidence.

### AI-04 — Add speech recognition and voice command interface
- **Feature / requirements / decisions:** Voice; FR-14–FR-16; D055–D059; gates Q16–Q17.
- **Description / deliverables:** Integrate Azure Speech for user-approved transcription/speech interaction with visible transcript, correction and confirmation; no speech-triggered financial writes without review.
- **Components:** speech adapter, microphone permission UX, transcript editing and fallback.
- **Dependencies:** AI-01, AI-02, UX-03, AUTH-02.
- **Acceptance / tests:** AC-AI-04: user can review/correct transcript and operate without voice; provider failure falls back safely. TC-AI-04: noisy/ambiguous inputs, consent, permissions, retry and confirmation.
- **Effort / complexity:** 2–4 h per speech flow / M.
- **Security:** explicit mic consent, retention/region review, avoid storing raw audio by default.
- **Learning:** speech-to-text, streaming audio, accessibility and consent.
- **Azure:** F0 standard transcription includes 5 audio hours/month; paid consumption must be rechecked in calculator.
- **Issue / branch:** `[AI-04] Add speech command interface`; `feat/ai-04-speech`.
- **DoD:** common DoD plus manual fallback and consent review.

### AI-05 — Add real-time conversational AI
- **Feature / requirements / decisions:** Conversational AI; FR-14–FR-16; D055–D059; Q16–Q17 approvals.
- **Description / deliverables:** Evaluate and implement real-time streaming conversation, interruption, cancellation and tool handoff only after provider retention, latency and budget approval.
- **Components:** streaming conversation adapter, turn management, safety fallback and UX.
- **Dependencies:** AI-03, AI-04, REAL-01; explicit Q16/Q17 approval.
- **Acceptance / tests:** AC-AI-05: interruptions/cancel terminate generation and never leave an unreviewed mutation; latency/error behavior is measured. TC-AI-05: network loss, interruption, provider timeout, voice consent and tool authorization.
- **Effort / complexity:** 2–4 h per verified interaction slice / L.
- **Security:** audio and prompt data residency/retention, tool permission separation, spend caps.
- **Learning:** streaming protocols, real-time UX, latency budgets and AI safety.
- **Azure:** potentially higher real-time/audio inference rates; obtain model-specific estimate before release.
- **Issue / branch:** `[AI-05] Add real-time conversational AI`; `feat/ai-05-realtime`.
- **DoD:** common DoD plus provider/privacy/cost gate evidence.

## Phase G — Computer vision, MLOps and controlled expansion

### CV-01 — Design consented capture and annotation workflow
- **Feature / requirements / decisions:** Vision; FR-17–FR-18; D060–D064; gates Q17–Q18.
- **Description / deliverables:** Define supported camera setup, user correction, image retention/deletion and training-consent flow before collecting any images.
- **Components:** capture UX prototype, consent records, annotation taxonomy and dataset policy.
- **Dependencies:** MOB-02, MOB-03; explicit vision threshold/scope approval.
- **Acceptance / tests:** AC-CV-01: users can decline training use, correct recognition, and request deletion; no image retained by default beyond approved processing. TC-CV-01: consent/revocation/deletion and image-access matrix.
- **Effort / complexity:** 2–4 h / M.
- **Security:** image minimization, faces/background exclusion, encryption, consent provenance and deletion.
- **Learning:** computer-vision data lifecycle, annotation quality, privacy.
- **Azure:** Blob/storage/transfer costs depend on approved volume; $0 until capture service is deployed.
- **Issue / branch:** `[CV-01] Define consented chip capture`; `feat/cv-01-capture-policy`.
- **DoD:** common DoD plus explicit data approval and retention test plan.

### CV-02 — Define Python inference service and baseline integration
- **Feature / requirements / decisions:** Vision; FR-17; D060–D064.
- **Description / deliverables:** Define FastAPI inference contract and implement a baseline non-authoritative recognition integration that presents confidence and requires user correction/confirmation.
- **Components:** FastAPI service contract, OpenCV preprocessing, typed client integration and fallback.
- **Dependencies:** CV-01, API-01, MOB-02, MOB-03; Q17 threshold approval.
- **Acceptance / tests:** AC-CV-02: low-confidence/unsupported captures are rejected or escalated; model output never writes financial state. TC-CV-02: contract, image edge cases, latency, confidence and fallback.
- **Effort / complexity:** 2–4 h per vertical slice / L.
- **Security:** image size/type validation, malware-safe decoding, isolation, rate limits.
- **Learning:** FastAPI, OpenCV, model-serving contract design.
- **Azure:** CPU service costs are usage dependent; GPU not justified before measured need.
- **Issue / branch:** `[CV-02] Define chip inference service`; `feat/cv-02-inference`.
- **DoD:** common DoD plus benchmark and non-authoritative behavior proof.

### ML-01 — Build consented dataset and reproducible training pipeline
- **Feature / requirements / decisions:** ML; FR-18; D060–D064; Q17/Q18.
- **Description / deliverables:** With approved consent only, create versioned dataset/annotation manifest and reproducible YOLO/OpenCV/PyTorch training/evaluation pipeline.
- **Components:** dataset cards, annotation QA, training scripts/config, model evaluation report.
- **Dependencies:** CV-01, CV-02; explicit dataset and accuracy threshold approval.
- **Acceptance / tests:** AC-ML-01: every image is traceable to permitted consent and evaluation split; training is reproducible and benchmark includes failure slices. TC-ML-01: leakage, deletion propagation, reproducibility and metric regression.
- **Effort / complexity:** 2–4 h per pipeline slice / L.
- **Security:** access control, consent deletion, dataset encryption and no personal images in public artifacts.
- **Learning:** PyTorch/YOLO, dataset splits, evaluation and reproducibility.
- **Azure:** local/small CPU first; GPU training is consumption-based; see cost scenarios.
- **Issue / branch:** `[ML-01] Build consented training pipeline`; `feat/ml-01-training`.
- **DoD:** common DoD plus model card, lineage and evaluation review.

### ML-02 — Deploy versioned models with MLOps controls
- **Feature / requirements / decisions:** ML operations; FR-18; D060–D064, D067–D068.
- **Description / deliverables:** Add registry/versioning, gated model promotion, canary/rollback, drift monitoring and deletion propagation; keep a safe fallback model.
- **Components:** model registry, deployment workflow, inference monitoring and rollback runbook.
- **Dependencies:** ML-01, CV-02, AZ-02, AZ-03.
- **Acceptance / tests:** AC-ML-02: only approved metrics/data lineage promote a model; rollback restores prior version and output never bypasses user confirmation. TC-ML-02: promotion, rollback, drift alert, provider outage and model/data compatibility.
- **Effort / complexity:** 2–4 h per release-control slice / L.
- **Security:** model artifact provenance, access controls, supply-chain scans and protected endpoints.
- **Learning:** MLOps, model registry, canary deployment and drift.
- **Azure:** training/inference GPU can be the largest variable cost; scale-to-zero/batch where approved.
- **Issue / branch:** `[ML-02] Add model promotion and rollback`; `feat/ml-02-model-ops`.
- **DoD:** common DoD plus rollback and drift evidence.

### MSG-01 — Decide future messaging and scheduling provider
- **Feature / requirements / decisions:** Deferred messaging; FR-24; D075, D072, D124–D125; gate Q15.
- **Description / deliverables:** Resolve scheduled games, automated notifications and delivery opt-ins; compare providers and document manual fallback before implementation. Treat invitation email separately.
- **Components:** provider/lifecycle memo, consent/data-flow diagram, cost comparison and updated decision record.
- **Dependencies:** AZ-01; Q15 approval; does not block MVP.
- **Acceptance / tests:** AC-MSG-01: Q15 is explicitly approved and provider lifecycle/cost/data retention validated; no automated delivery is added prematurely. TC-MSG-01: provider sandbox deliverability, opt-out and failure simulation after approval.
- **Effort / complexity:** 2–4 h research/design / M.
- **Security:** recipient consent, unsubscribe, data processor review and secrets.
- **Learning:** messaging queues, consent and provider lifecycle.
- **Azure:** provider-dependent; avoid onboarding Azure Communication Services Email as a new long-term workload without current lifecycle validation.
- **Issue / branch:** `[MSG-01] Decide deferred messaging provider`; `docs/msg-01-provider-gate`.
- **DoD:** common DoD plus Q15/provider approval; implementation remains separately estimated.

### FUT-01 — Resolve public-use, scheduled-game and template scope
- **Feature / requirements / decisions:** Future expansion; FR-04, FR-22, FR-24; D069–D080; gate Q18.
- **Description / deliverables:** Revisit only when preparing post-MVP scope; specify public-use controls, scheduled games/templates and release ordering without changing the private MVP.
- **Components:** approved scope memo, threat/abuse review, updated task/traceability records.
- **Dependencies:** MVP milestone; Q18 approval.
- **Acceptance / tests:** AC-FUT-01: scope is explicitly accepted and migration/authorization implications documented before new work enters a release. TC-FUT-01: scenario and access-control review.
- **Effort / complexity:** 2–4 h discovery / M.
- **Security:** abuse, privacy, public discovery and invitation boundaries.
- **Learning:** product discovery, release planning and threat modeling.
- **Azure:** usage-dependent; no resources until approved.
- **Issue / branch:** `[FUT-01] Decide post-MVP expansion scope`; `docs/fut-01-expansion-gate`.
- **DoD:** common DoD plus signed scope decision; no code before approval.

## Production hardening

### PROD-01 — Complete release security and privacy assessment
- **Feature / requirements / decisions:** Hardening; NFR-02–NFR-06; D042–D076, D123–D142.
- **Description / deliverables:** Review threat model, authorization, privacy, dependencies, data lifecycle, restore and operational access; resolve critical/high findings.
- **Components:** threat model, security review, remediation evidence and release risk record.
- **Dependencies:** TST-03, AZ-03, PRV-01, PRV-02.
- **Acceptance / tests:** AC-PROD-01: no unresolved critical/high findings without explicit risk approval; security controls verified in deployed environment. TC-PROD-01: approved security validation plan and regression tests.
- **Effort / complexity:** 2–4 h per threat area / L.
- **Security:** authorized testing only; protect test data and findings.
- **Learning:** threat modeling, incident response, secure SDLC.
- **Azure:** security logging/scanning may incur variable service usage.
- **Issue / branch:** `[PROD-01] Complete security and privacy gate`; `test/prod-01-security-gate`.
- **DoD:** common DoD plus reviewed findings and dispositions.

### PROD-02 — Validate performance, availability and recovery objectives
- **Feature / requirements / decisions:** Hardening; NFR-04–NFR-06; D067–D068, D140–D142.
- **Description / deliverables:** Measure approved workload and SLOs; verify load, database capacity, realtime fanout, recovery, cost alerts and rollback.
- **Components:** load profile, dashboards, capacity notes, restore/rollback drill.
- **Dependencies:** AZ-02, AZ-03, TST-01, TST-03, REAL-01.
- **Acceptance / tests:** AC-PROD-02: measured performance meets approved targets and scale/cost thresholds have an action plan. TC-PROD-02: load, failure injection in owned environment, restore and budget-alert checks.
- **Effort / complexity:** 2–4 h per workload/recovery slice / L.
- **Security:** no stress tests against shared/third-party systems; isolate data.
- **Learning:** capacity planning, SLOs, Azure scaling and cost/performance trade-offs.
- **Azure:** consumption grows with load; size after measurement, not forecast alone.
- **Issue / branch:** `[PROD-02] Validate production capacity and recovery`; `test/prod-02-capacity`.
- **DoD:** common DoD plus reproducible performance/recovery evidence.

### PROD-03 — Complete release readiness and learning handoff
- **Feature / requirements / decisions:** Release; all in-scope FRs/NFRs; D001–D145 as applicable.
- **Description / deliverables:** Verify milestone evidence, accessibility, docs, support/incident runbooks, rollback, privacy notices and learning notes before release.
- **Components:** release checklist, demo script, known limitations and support handoff.
- **Dependencies:** PROD-01, PROD-02, TST-01, TST-02, TST-03, AZ-03.
- **Acceptance / tests:** AC-PROD-03: all in-scope trace rows have evidence; deferred gates are explicit; release/demo can be reproduced. TC-PROD-03: full release candidate regression and role-based demo.
- **Effort / complexity:** 2–4 h / M.
- **Security:** verify no secrets/test PII, least privilege and operator access.
- **Learning:** release engineering, communication and retrospective.
- **Azure:** existing environment costs continue; cleanup any non-production resources.
- **Issue / branch:** `[PROD-03] Complete release readiness`; `docs/prod-03-release-readiness`.
- **DoD:** common DoD plus release decision and demonstration evidence.

## Task-level unit, integration and end-to-end test requirements

For code tasks, “unit” means isolated rule/component tests, “integration” means a real contract/persistence/provider boundary with controlled dependencies, and “E2E” means a user, operator or deployment journey. Research/design-only tasks use reviewable assertions at those same levels; they do not justify provisioning or external delivery.

| Task | Unit | Integration | End-to-end |
|---|---|---|---|
| FND-01 | Docs schema/link/structure check | Boundary/ownership review | Clean-checkout contributor walkthrough |
| FND-02 | Compose/config static validation | Database/API health and persistence | Fresh start, use, stop and disposable reset |
| FND-03 | Workflow syntax and command check | CI job with intentional failure | Required check blocks a simulated merge |
| FND-04 | Terraform format/validate and policy checks | Plan-only environment/state review | Apply is gated; destroy/cleanup path walkthrough |
| UX-01 | Token/component rendering and accessibility rules | MUI component behavior at breakpoints | Keyboard/focus/contrast walkthrough |
| UX-02 | Route and state rendering | Synthetic API/client state integration | Playwright responsive group/game prototype journey |
| UX-03 | Input schema, precision and boundary tests | API rejects invalid/inexact submissions | User enters invalid then valid financial values |
| DB-01 | Domain constraints/value mapping tests | PostgreSQL migration, constraints and concurrency | Fresh database creates group/game and persists invariant state |
| API-01 | Validation/error/serialization tests | OpenAPI and generated-client contract | Health and representative API smoke journey |
| AUTH-01 | Claim/nonce/state mapping tests | Approved identity-provider test tenant | Email-code, Google and Microsoft sign-in/link/recovery walkthrough |
| AUTH-02 | Role/policy decision matrix | PostgreSQL group-scoped query and write tests | Cross-group/role access denial and accepted ownership journey |
| AUTH-03 | Expiry, replay and claim-state tests | Provider delivery and token persistence sandbox | Invitation delivery, accept/revoke/expire and identity claim |
| GRP-01 | Currency/time-zone/default validation | Group settings authorization and persistence | Authorized organizer changes setting; player sees correct default |
| GAME-01 | Lifecycle and invalid-transition tests | API/repository transaction tests | Create/start/end game and roster with authorized roles |
| REAL-01 | Event authorization/resync logic | SignalR + persistence/outbox integration | Drop connection, reconnect/resync; unauthorized client denied |
| LED-01 | Ratio, increment, caps and precision tests | Atomic transaction, concurrency and DB bounds | Record valid buy-in; reject invalid/overflow request |
| LED-02 | Exact/inexact conversion and available balance tests | Competing return and transaction rollback | Return points, reject inexact input without changed balance |
| LED-03 | Reversal/idempotency/reason tests | Transactional compensation and audit persistence | Reverse/retry/replay operation; original history remains |
| EXP-01 | Amount/currency/payer validation | Expense API and DB persistence | Record payer/participants and view authorized expense |
| EXP-02 | Integer-cent remainder/property tests | Defaults, override and participant lifecycle integration | Change defaults, remove participant and compare allocations |
| PART-01 | Allowed state transitions/property tests | Ledger/expense reversal transaction integration | Late join, early return, rejoin/remove and settlement reset |
| ADJ-01 | Sign/reason and original-result preservation tests | Persist/retrieve signed active adjustment | Review adjustment and compare original/corrected result |
| ADJ-02 | Proportional, whole-point, break-even bounds | Server preview does not mutate state | User reviews and separately confirms preview |
| ADJ-03 | Reversal and version invalidation tests | Adjustment, settlement and report transaction integration | Reverse adjustment; stale settlement blocked; history retained |
| SET-01 | Custom instruction constraints | Persisted instruction origin and balance validation | Enter valid/invalid custom lines and resolve conflict |
| SET-02 | Exact solver vs oracle, deterministic unit tests | Domain input/result integration and bounded resource use | Generate/preview exact settlement at 12 participant boundary |
| SET-03 | Heuristic/tie-break repeatability | 13+ participant result/persistence integration | Preview large-group result and explain no global-optimum claim |
| SET-04 | Mode-composition and origin tests | Custom/automatic/hybrid end-to-end service integration | Switch modes and preserve valid instructions/provenance |
| SET-05 | Version/idempotency/confirmation tests | Concurrent transaction and realtime invalidation tests | Review, mutate, reject stale confirm, reconfirm once, share warning |
| HIST-01 | State-transition and immutable-history tests | Restore, retention and deletion-service integration | Reopen/reconfirm/archive/restore without duplicate report count |
| REP-01 | Original/corrected/expense-exclusion aggregate tests | API/read-model and adjustment-history integration | View original/corrected game history and verify totals |
| REP-02 | Metric/filter known-answer tests | Query performance, currency and group-time-zone integration | Filter history and verify stats/ROI/streaks/charts |
| SHR-01 | Consent and allowed-field tests | Share provider/browser adapter and permission integration | Explicitly generate/share manual summary; no automatic delivery |
| PRV-01 | Request verification/export/deletion unit tests | Account/group data export and deletion persistence | Verify request, download scoped export, revoke/delete account |
| PRV-02 | Retention manifest, expiry and replay tests | Restore to isolated PostgreSQL/storage and reapply deletion | Restore backup, prove deleted identifiers remain erased |
| TST-01 | Fixture expected-value/assertion tests | Test runner against application API/database | Run full approved simulation set and produce evidence report |
| TST-02 | Oracle/property/exhaustive algorithm tests | Optimizer boundary and benchmark integration | Re-run 14,641 vector baseline and 13+ deterministic case |
| TST-03 | Auth/privacy/accessibility test helpers | API, browser and dependency/security checks | Role-based browser journey and accessibility/security smoke |
| AZ-01 | Independently recompute published-rate formulas | Region/provider/tier and calculator peer review | Approver reviews cost/budget/region gate; no resource created |
| AZ-02 | Terraform static policy/secret checks | Protected OIDC deploy, DB migration and health checks | Approved deployment, smoke, rollback and cleanup walkthrough |
| AZ-03 | Alert/redaction/retention rule tests | Monitor, backup and isolated restore integration | Alert drill, restore/deletion replay and incident runbook exercise |
| CI-01 | Workflow lint and permission checks | Test/scanning/artifact pipeline | Protected environment approval, OIDC deployment and rollback |
| MOB-01 | Navigation/auth-state/secure-store adapter tests | API contract and token-expiry integration | Authenticate on device/simulator and resume safely |
| MOB-02 | Android screen/form/accessibility tests | Android API/realtime integration | Complete online game/financial review and reconnect |
| MOB-03 | iOS screen/form/accessibility tests | iOS API/keychain integration | Complete parity journey across foreground/background |
| OFF-01 | Conflict policy consistency checks | Architecture/threat-model review | Stakeholder approves scenario matrix; no sync is deployed |
| OFF-02 | Queue ordering/idempotency/conflict tests | Server sync/revocation/realtime integration | Airplane-mode queue, reconnect/conflict and safe settlement block |
| AI-01 | Intent/grounding/abstention evaluation tests | Provider mock/API authorization integration | Read-only query, ambiguity abstention and injected prompt test |
| AI-02 | Tool schema/allowlist/confirmation tests | Domain command, auth and version integration | Proposed financial change needs explicit human confirmation |
| AI-03 | Step/time/tool limit and cancellation tests | Partial provider/tool failure integration | Multi-step flow cancels, times out and leaves no unconfirmed write |
| AI-04 | Transcript correction/consent/fallback tests | Speech provider sandbox and authorization | Noisy/ambiguous voice input reviewed; keyboard fallback works |
| AI-05 | Stream interruption/cancel tests | Realtime model/tool handoff under provider faults | Network loss/interruption stops generation and pending mutation |
| CV-01 | Consent state, image type/size and retention tests | Capture/correction/deletion data-flow review | Decline/revoke consent and verify image cleanup |
| CV-02 | Preprocessing/contract/confidence tests | FastAPI client, upload validation and fallback integration | Recognize, correct low confidence, reject unsupported capture |
| ML-01 | Reproducible config, split/leakage and metric tests | Dataset lineage, consent and training-job integration | Reproduce training/evaluation from versioned approved manifest |
| ML-02 | Promotion-policy and compatibility tests | Registry, endpoint, monitoring and rollback integration | Promote candidate, trigger rollback and observe drift signal |
| MSG-01 | Provider lifecycle/cost comparison assertions | Approved sandbox deliverability/opt-out/failure checks | Owner resolves Q15/provider; no production messages without approval |
| FUT-01 | Scope/decision completeness checklist | Threat/access implication review | Owner resolves Q18 and demonstrates approved scope boundary |
| PROD-01 | Threat/control regression and scanner results | Deployed configuration/identity/privacy review | Authorized security assessment and explicit risk disposition |
| PROD-02 | Load-profile and SLO calculation tests | Isolated load, failure, restore and cost telemetry | Recovery/rollback exercise meets approved objectives |
| PROD-03 | Release checklist/trace coverage validation | Candidate regression and deployment readiness review | Reproducible release demonstration and signed release decision |

