# Implementation backlog

This backlog is a planning artifact, not authorization to start implementation. The approved baseline remains [requirements](../requirements.md), [decisions D001–D145](../decision-register.md), [business rules](../low-level-design.md), [simulations](../game-01.md) and [Games 02–05](../games-02-05.md), [open questions](../open-questions.md), and [testing strategy](../testing-strategy.md). Decisions are not restated as new requirements here. Resolve an applicable open question before implementing the gated behavior.

## Conventions

- **Hours** cover each full MVP card including build, review and normal tests. Use 2–4 hour sessions for individual rules, integration and proof. See [effort assumptions](implementation-roadmap.md#effort-and-calibration).
- **Complexity:** S = bounded, M = cross-component, L = algorithm/security/operations-sensitive.
- **AC** and **TC** identifiers are stable roadmap acceptance/test references, not new product decisions. Financial regression cases use approved `Game 01`, `G02–G05`, and `T10–T18`; see [testing roadmap](testing-roadmap.md).
- The [task-level test matrix](#task-level-unit-integration-and-end-to-end-test-requirements) specifies unit, integration and end-to-end checks for every card, including research/documentation cards where a conventional unit test is not applicable.
- **Files/components** describe intended areas, not pre-created source files; use established repository structure and avoid scaffolding before its phase.
- Every task's **DoD** is: its acceptance criteria pass; required unit/integration/E2E checks pass; API, data, security and user documentation affected by the change are updated; reviewer can reproduce the result; no unapproved behavior, secrets, or personal data are introduced.
- Complete component checks on each slice. Record downstream integration evidence at the owning gate. M1 uses synthetic contracts, M2 validates live access, REC-01 owns composed ledger transitions and M3 owns full local regression. No gate may waive outstanding evidence. Future cards require the scope approvals in [milestones](milestones.md) even when prerequisites are met.
- Issue titles and branch names are optional examples. Branch naming pattern is `feat/<task-id-lowercase>-<short-slug>`; GitHub issue title is `[<ID>] <task title>`. Issue creation is not authorized by this roadmap.

## Phase A — Local foundation and UI prototype

### FND-01 — Establish repository and solution boundaries
- **Status:** Complete — documentation and repository configuration only.
- **Feature / requirements / decisions:** Foundation; NFR-01–NFR-06; D065–D070, D142.
- **Description / deliverables:** Define the agreed modular-monolith, web, native, API, ML and infrastructure boundaries; establish naming, ownership, local contribution and ADR conventions.
- **Components:** root guidance, solution/project map, `.editorconfig`, architecture decision index.
- **Dependencies:** none.
- **Acceptance / tests:** AC-FND-01: clean checkout has a documented path to run each available component; no domain rules leak into UI/ML boundaries. TC-FND-01: documentation/link check; reviewer walks the boundary diagram.
- **Effort / complexity:** 3–5 h / M.
- **Security:** prohibit secrets and real player/financial data in examples; document trust boundaries.
- **Learning:** modular monolith, Clean Architecture trade-offs, ADRs.
- **Azure:** $0.
- **Issue / branch:** `[FND-01] Establish repository and solution boundaries`; `feat/fnd-01-solution-boundaries`.
- **DoD:** common DoD plus architecture map and contributor path reviewed.

### FND-02 — Define reproducible local development
- **Status:** Complete — PostgreSQL startup, health, persistence, reset and cleanup passed on a [fresh Ubuntu VM](../progress.md#clean-machine-validation).
- **Feature / requirements / decisions:** Foundation; NFR-01; D067, D068.
- **Description / deliverables:** Specify Docker Compose local dependencies and repeatable commands for PostgreSQL, API and web; document environment-variable setup without storing secrets.
- **Components:** Compose topology, local setup guide, health checks, sample non-sensitive config.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-FND-02: fresh developer can start/stop local dependencies and reset disposable data. TC-FND-02: clean-machine smoke test; service health and persistence checks.
- **Effort / complexity:** 5–9 h / M.
- **Security:** local-only credentials, no committed secrets, non-production data.
- **Learning:** containers, ports, volumes, health checks, configuration.
- **Azure:** $0; local compute/storage only.
- **Issue / branch:** `[FND-02] Define reproducible local development`; `feat/fnd-02-local-dev`.
- **DoD:** common DoD plus verified setup guide.

### FND-03 — Define automated repository quality gates
- **Status:** Complete — local and hosted checks passed; the required `Repository quality` check blocked a PR with an intentional broken link, then passed after repair.
- **Feature / requirements / decisions:** Foundation; NFR-01, NFR-05; D067–D068.
- **Description / deliverables:** Specify format/lint/type/build/unit-test and documentation checks by project; keep CI fast and deterministic.
- **Components:** workflow design, test commands, quality-gate documentation.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-FND-03: each project has a documented local check mirrored by CI; failures block merge. TC-FND-03: intentional lint/test failures demonstrate gate behavior.
- **Effort / complexity:** 4–7 h / M.
- **Security:** pin/review third-party actions; least-privilege tokens.
- **Learning:** CI stages, caching trade-offs, reproducible builds.
- **Azure:** $0 Azure; GitHub Actions usage may consume plan minutes.
- **Issue / branch:** `[FND-03] Define automated repository quality gates`; `feat/fnd-03-quality-gates`.
- **DoD:** common DoD plus sample CI evidence.

### FND-04 — Prepare infrastructure-as-code and release guardrails
- **Status:** Complete — plan-only workflow, guardrail corrections and merged PR hosted CI evidence passed.
- **Feature / requirements / decisions:** Foundation; NFR-06; D067–D068, D140–D142.
- **Description / deliverables:** Define Terraform module/environment conventions, state security, approval gates, drift handling and destroy/cleanup procedure; do not apply or provision.
- **Components:** infrastructure plan, environment separation, state and release runbook.
- **Dependencies:** FND-01, FND-03.
- **Acceptance / tests:** AC-FND-04: plan-only workflow is reviewable and no default apply can run from an untrusted branch. TC-FND-04: static Terraform validation and policy/security scan design review.
- **Effort / complexity:** 4–7 h / M.
- **Security:** remote state encryption/access, OIDC, protected environments, no long-lived cloud credentials.
- **Learning:** Terraform state, plan/apply, modules, OIDC.
- **Azure:** $0 until provisioned; state storage incurs later variable storage/transactions.
- **Issue / branch:** `[FND-04] Prepare IaC and release guardrails`; `feat/fnd-04-iac-guardrails`.
- **DoD:** common DoD plus documented non-provisioning validation.

### UX-01 — Define accessible design tokens and component library
- **Status:** Complete — React/MUI tokens, accessible primitives, viewport/E2E and hosted PR evidence passed.
- **Feature / requirements / decisions:** UI; FR-01–FR-13, NFR-03; D065–D066, D078.
- **Description / deliverables:** Establish MUI theme, responsive breakpoints, semantic typography/color/spacing and reusable accessible component conventions.
- **Components:** design tokens, MUI theme, buttons, fields, dialogs, tables and status components.
- **Dependencies:** FND-01.
- **Acceptance / tests:** AC-UX-01: keyboard, focus, contrast and narrow-screen behavior meet the approved accessibility baseline. TC-UX-01: component accessibility checks and viewport snapshots.
- **Effort / complexity:** 8–12 h / M.
- **Security:** prevent sensitive values from appearing in screenshots, logs or browser storage.
- **Learning:** MUI theming, ARIA, Angular Material-to-MUI comparison.
- **Azure:** $0.
- **Issue / branch:** `[UX-01] Define accessible design system`; `feat/ux-01-design-system`.
- **DoD:** common DoD plus component usage notes.

### UX-02 — Build responsive application shell and prototype
- **Status:** Complete locally — responsive routes, application shell, synthetic immediate-game flow and loading/empty/error states passed component, build and Playwright revalidation. Hosted CI and physical-device evidence remain outstanding.
- **Feature / requirements / decisions:** UI; FR-01, FR-03, FR-04, FR-11–FR-12; D065–D066, D077–D080.
- **Description / deliverables:** Build navigation, loading/error/empty states, group context and a clickable prototype of the approved immediate-game path using synthetic data.
- **Components:** React routing, application shell, group switcher, page layouts, prototype fixtures.
- **Dependencies:** UX-01.
- **Acceptance / tests:** AC-UX-02: the key web flow is usable at phone/tablet/desktop sizes and has explicit loading/empty/error states. TC-UX-02: responsive E2E smoke and keyboard navigation.
- **Effort / complexity:** 8–14 h / M.
- **Security:** no real identities; group context must not imply authorization.
- **Learning:** React component composition/hooks, routing, Angular component/service comparison.
- **Azure:** $0.
- **Issue / branch:** `[UX-02] Build responsive app shell prototype`; `feat/ux-02-app-shell`.
- **DoD:** common DoD plus prototype walkthrough notes.

### UX-03 — Create validated financial entry patterns
- **Status:** Complete — independent revalidation, local acceptance checks and hosted PR CI passed; the synthetic prototype has no financial API endpoint to exercise.
- **Feature / requirements / decisions:** UI; FR-05–FR-08, FR-19–FR-21; D003–D008, D018–D025, D029–D031, D081–D082, D085, D110.
- **Description / deliverables:** Prototype typed amount/point fields, precision messaging, explicit confirmation dialogs and accessible error presentation; no financial authority in the client.
- **Components:** buy-in, return, expense, adjustment and settlement form patterns with decimal/currency handling.
- **Dependencies:** UX-01, UX-02.
- **Acceptance / tests:** AC-UX-03: client blocks malformed/inexact inputs with actionable feedback and server remains authoritative. TC-UX-03: boundary/precision UI tests and form E2E.
- **Effort / complexity:** 8–14 h / M.
- **Security:** never trust client-calculated balances or authorization; no payment credentials.
- **Learning:** controlled React forms, schema validation, Angular reactive-form comparison.
- **Azure:** $0.
- **Issue / branch:** `[UX-03] Create validated financial entry patterns`; `feat/ux-03-financial-forms`.
- **DoD:** common DoD plus interaction and validation states reviewed.

## Phase B — Data, API, identity and online core

### DB-01 — Create relational model and migration baseline
- **Status:** Complete — EF Core/PostgreSQL baseline, migration, disposable database tests and hosted CI evidence passed.
- **Feature / requirements / decisions:** Data; FR-01–FR-13, FR-19–FR-22, FR-25–FR-26; D001–D010, D042–D053, D065–D080, D081–D100, D126–D142.
- **Description / deliverables:** Map approved entities, ownership, tenant/group boundaries, currencies, point precision, lifecycle, audit/versioning and retention to PostgreSQL/EF Core constraints and migrations.
- **Components:** conceptual/logical schema, EF Core model, initial migrations, migration test plan.
- **Dependencies:** FND-02.
- **Acceptance / tests:** AC-DB-01: schema enforces foreign keys, precision, uniqueness and group ownership invariants; migration upgrade/rollback path documented. TC-DB-01: migration tests, constraints, concurrent write and query isolation tests.
- **Effort / complexity:** 18–26 h / L.
- **Security:** group scoping, least-privilege DB role, PII minimization, encryption/retention mapping.
- **Learning:** relational modeling, EF Core migrations, transactions and indexing.
- **Azure:** $0 local; Azure PostgreSQL cost begins only at deployment.
- **Issue / branch:** `[DB-01] Create approved data model baseline`; `feat/db-01-data-model`.
- **DoD:** common DoD plus ERD and migration review.

### API-01 — Establish .NET API, OpenAPI and generated client contract
- **Status:** Complete — stable OpenAPI contract, typed client approach, consistent problems and hosted CI evidence passed.
- **Feature / requirements / decisions:** API; FR-09, FR-12, NFR-01–02, NFR-08; D051, D142 TECH-01/05.
- **Description / deliverables:** Establish ASP.NET Core modular monolith boundaries, REST conventions, validation/error format, OpenAPI generation/versioning and generated TypeScript client approach.
- **Components:** API host, application/domain/infrastructure boundaries, OpenAPI pipeline, contract checks.
- **Dependencies:** FND-01, FND-03.
- **Acceptance / tests:** AC-API-01: sample vertical slice has stable OpenAPI contract, typed client and consistent errors. TC-API-01: API contract snapshot, validation, serialization and health checks.
- **Effort / complexity:** 14–22 h / M.
- **Security:** no domain trust in client, safe errors, request limits, security headers and API version policy.
- **Learning:** ASP.NET Core DI/middleware, modular monolith, REST/OpenAPI, generated SDKs.
- **Azure:** $0 local; deployment costs AZ-02.
- **Issue / branch:** `[API-01] Establish .NET API contracts`; `feat/api-01-openapi`.
- **DoD:** common DoD plus architecture and contract examples.

### AUTH-01 — Validate identity provider and sign-in options
- **Status:** Complete — on 2026-12-21, the user confirmed manually testing and successfully verifying all outstanding AUTH-01 acceptance and test cases. The confirmation is recorded as user-verified evidence, not agent-observed provider output. Work/school federation is deferred.
- **Feature / requirements / decisions:** Identity; FR-02–FR-03, FR-22; D043, D073, D126–D129, D140, D146–D147; gate Q10.
- **Description / deliverables:** Prove approved email-code, Google and personal Microsoft sign-in/linking flows with Entra External ID; document limitations, costs, recovery and migration/rollback. Work/school federation is outside MVP.
- **Evidence / gates:** [Provider validation](../learning/AUTH-01-provider-validation.md) records the user's confirmation of all manual acceptance/test cases, automated local checks, public-source findings and limitations. Actual subscription eligibility, end-to-end processing locations and migration/rollback rehearsal remain operational gates for [AZ-01](#az-01--finalize-azure-region-provider-cost-and-budget-gates) and later deployment work; they are not production approvals. No hosted CI result is claimed.
- **Components:** provider spike, callback flow, identity claims map, provider comparison.
- **Dependencies:** API-01.
- **Acceptance / tests:** AC-AUTH-01: all approved sign-in methods are demonstrated without duplicate-account or unsafe-link behavior; unresolved provider gaps are escalated before implementation. TC-AUTH-01: sign-in/link/unlink/recovery integration and abuse tests.
- **Effort / complexity:** 8–12 h / M.
- **Security:** validated issuer/audience/nonce/state, account takeover and linking review; do not log tokens.
- **Learning:** OIDC, OAuth authorization code/PKCE, identity federation.
- **Azure:** External ID published free tier is up to 50,000 MAUs; confirm current plan/feature eligibility and region before production.
- **Issue / branch:** `[AUTH-01] Validate identity provider flows`; `feat/auth-01-provider-validation`.
- **DoD:** common DoD plus provider decision record based on evidence, not assumed behavior.

### AUTH-02 — Implement group membership and authorization
- **Status:** Complete — AC-AUTH-02 and TC-AUTH-02 passed locally, the latest [independent revalidation](../reviews/AUTH-02-review.md) is Ready with caveats, and [PR #10](https://github.com/vinaysaribala/poker-ai/pull/10) hosted checks passed. Live provider metadata/JWKS remain unverified; solution-wide formatting reported CRLF findings in 12 untouched files.
- **Feature / requirements / decisions:** Identity; FR-03, FR-22, FR-25; D042, D046–D051, D073–D076, D126–D129, D133–D141.
- **Description / deliverables:** Implement membership, D126 roles, self-entry modes and group-scoped authorization. AUTH-04 owns recovery and accepted ownership transfer.
- **Components:** authorization policies, membership service, group-scoped repositories, access audit events.
- **Dependencies:** DB-01, API-01, AUTH-01.
- **Acceptance / tests:** AC-AUTH-02: every operation enforces role, membership and lifecycle. Preserve authorized ownerless reads and deny frozen group-data writes; non-owner self-leave revokes only that member under D133. TC-AUTH-02: cross-group IDOR matrix, role matrix, concurrent revocation and E2E.
- **Effort / complexity:** 10–16 h / L.
- **Security:** deny by default, object-level authorization, no client-only role checks, audit privileged changes.
- **Learning:** authorization policy design, claims, tenant isolation, OWASP API risks.
- **Azure:** $0 local; identity MAU cost per AZ-01 assumptions.
- **Issue / branch:** `[AUTH-02] Implement group authorization`; `feat/auth-02-group-authorization`.
- **DoD:** common DoD plus tested access matrix.

### AUTH-03 — Implement invitations and account/profile linking
- **Feature / requirements / decisions:** Identity; FR-02, FR-03, FR-22; D044, D049–D050, D075, D126–D129, D147; email provider gate.
- **Description / deliverables:** Implement invite/claim and safe identity linking with expiry, revocation and accepted group membership; invitation email provider selection remains subject to Q10 and lifecycle review.
- **Components:** invitation API/UI, claim token lifecycle, provider adapter, invite audit.
- **Dependencies:** AUTH-01, AUTH-02, GRP-01.
- **Acceptance / tests:** AC-AUTH-03: expired/revoked/claimed invitations cannot be replayed; invited account joins only after approved acceptance. TC-AUTH-03: token replay, enumeration, delivery failure, abuse and E2E.
- **Effort / complexity:** 10–16 h / M.
- **Security:** high-entropy single-use tokens, short expiry, rate limits, email enumeration resistance, no sensitive data in email. Apply D147 to sign-in methods; profile claims remain governed by D128.
- **Learning:** secure invitation design, transactional outbox, provider abstractions.
- **Azure:** provider-dependent; do not onboard Azure Communication Services Email for a new production dependency without reassessing its retirement notice (see cost roadmap).
- **Issue / branch:** `[AUTH-03] Implement secure invitations`; `feat/auth-03-invitations`.
- **DoD:** common DoD plus end-to-end invite/claim proof and provider fallback.
- **Implementation status:** In progress. The explicitly approved local-only slice
  provides synthetic captured-email and link invitations, account-bound email proof,
  membership approval and explicitly verified accountless-profile claims.
  The [local full-stack test](../local-development.md#auth-03-isolated-browser-test)
  verifies membership and profile approval separately against PostgreSQL. See
  [AUTH-03 evidence](../progress.md#auth-03-local-only-implementation-evidence).
  Production provider selection/delivery/fallback, D147 sign-in-method linking,
  QR presentation, retention enforcement and live provider end-to-end evidence remain
  outstanding; this is not AUTH-03 completion.

### AUTH-06 — Simplify account onboarding, profile claiming and group access

- **Status:** Complete for design. [Independent revalidation](../reviews/AUTH-06-review.md) resolved all three findings. AC-AUTH-06 and all 14 TC-AUTH-06 design cases passed.
- **Feature / requirements / decisions:** FR-01, FR-03, FR-22, D126–D129, D147–D148.
- **Dependencies:** AUTH-02, GRP-01. Review the merged AUTH-03 local flow as evidence.
- **Deliverables:** Map sign-in, matching by either verified email or verified mobile number, request, owner approval or rejection and access. Specify the Owner, Organizer and Player permission matrix for UI, API and realtime. Identify which AUTH-03 invitation steps can be retired, how to migrate self-entry settings and pending requests, and what remains for AUTH-04 recovery and AUTH-05 disputes.
- **Acceptance / tests:** AC-AUTH-06 requires a reviewed flow and permission matrix covering every D148 game section. TC-AUTH-06 walks through two accounts and two groups, including email-only and mobile-only claims, profiles without contacts, incorrect or unverified contacts, one request when both match, manual review of conflicting matches, changed or reassigned numbers, stale or competing approvals, denial, history preservation, denied writes, unrelated games and live revocation. Record follow-up implementation and regression tasks before resuming AUTH-04.
- **Security:** Prevent email and mobile number enumeration. Document acceptable email proof and single-use SMS verification codes, expiry, retry limits and provider costs. Defer mobile sign-in and live SMS until separately approved. Keep account recovery separate from profile access.
- **Learning:** Distinguish identity proof, group membership and game authorization.
- **Azure:** Documentation only. No provider changes.
- **Design and follow-up:** [Claim flow, permission matrix, migration and walkthrough](../auth-06-account-access-design.md) and [learning notes](../learning/AUTH-06-account-access-notes.md). Runtime implementation and regression testing remain separate.

### AUTH-07 — Implement owner-approved claims and participating-game access

- **Status:** Complete locally. [AC-AUTH-07 and TC-AUTH-07 passed](../progress.md#auth-07-local-runtime). [Independent review and manual acceptance](../reviews/AUTH-07-review.md) recorded. Live providers remain gated.
- **Feature / requirements / decisions:** FR-01, FR-03, FR-22; D126–D129, D147–D148; [AUTH-06 design](../auth-06-account-access-design.md).
- **Dependencies:** AUTH-02, GRP-01, GAME-01, REAL-01 and AUTH-06. Integrate with the existing AUTH-03 local-only invitation slice without claiming its completion.
- **Deliverables:** Add protected optional profile contacts, account- and group-bound contact proof, owner-only claim decisions and audited history-preserving links. Apply game-scoped full participating-Player reads and deny Player game writes across the currently implemented API, web and realtime paths. Migrate legacy entry settings and pending claim requests safely; preserve D129 membership invitations and existing Owner/Organizer permissions. Keep AUTH-04 recovery and AUTH-05 contested reassignment separate.
- **AC-AUTH-07:** In local synthetic scenarios, either verified matching contact plus the current Owner's approval links at most one available profile per account and group; no proof, group link or membership alone grants profile access. A Player can read all participants' data in an implemented game section only when participating, but cannot create or change game data or approve, finalize or share settlements. Existing independently authorized access, membership-only invitations and history are preserved. Realtime and cached access are revoked when authorization changes.
- **TC-AUTH-07:** Test two accounts and groups; email-only and mobile-only synthetic proofs, missing/mismatched/unverified and shared contacts, duplicate/replayed/stale proofs and decisions, competing approvals, denial and contact edits; legacy data and entry-mode upgrades; direct and stale-client write denials; all currently implemented D148 read sections; other-game and cross-group denials; and realtime revocation/reconnect races. Include domain, PostgreSQL, API/contract, web and realtime checks and the relevant existing AUTH-02/03, GRP-01 and game/ledger regressions.
- **Security and gates:** Prevent contact enumeration; protect contacts and proofs and audit without secrets. Synthetic proof adapters are local/test only and must fail closed elsewhere. Live SMS, mobile sign-in, provider selection and delivery, production rollout, unimplemented future game sections and their acceptance require separate work and approval. Do not invent provider prices or policy thresholds.
- **Learning:** Distinguish account authentication, current contact control, group membership and game-specific authorization.
- **Azure:** No provider changes, provisioning or paid resources.
- **Branch:** `feat/auth-07-profile-access`.

### AUTH-04 — Prove recovery and ownership controls

- **Status:** In progress. Local synthetic transfer implemented and tested;
  recovery/provider evidence and acceptance remain outstanding. See
  [progress](../progress.md#auth-04-local-ownership-transfer).

- **Feature / requirements / decisions:** FR-03, FR-22, D076, D127, D147.
- **Description / deliverables:** Verify recovery under approved Q10 procedures. Complete voluntary transfer only on registered recipient acceptance.
- **Components:** Eligibility matrix, concurrent acceptance in postgresql.
- **Dependencies:** AUTH-02, GRP-01, AUTH-06.
- **Acceptance / tests:** AC-AUTH-04: Inactivity never transfers ownership. A concurrent second acceptance fails and leaves one owner and one audited transition. TC-AUTH-04: Recover, decline, accept and check effective roles.
- **Effort / complexity:** 6–10 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Eligibility matrix.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **DoD:** Common checks plus reproducible evidence for concurrent acceptance in postgresql and the end-to-end case below.

### GRP-01 — Implement profile, group and approved settings
- **Status:** Complete locally — acceptance checks and independent revalidation passed, including a user-attested live organizer-to-player journey. Hosted CI and production behavior remain unverified; see [progress](../progress.md#grp-01-implementation-evidence) and [review](../reviews/GRP-01-review.md).
- **Feature / requirements / decisions:** Group setup; FR-01, FR-03, FR-04, FR-22; D001–D002, D042–D050, D077–D080, D130–D131.
- **Description / deliverables:** Implement profile/group administration, currencies, time zone and approved game defaults; keep scheduled games/templates outside MVP.
- **Components:** group/profile endpoints, settings screens, validation and defaults.
- **Dependencies:** DB-01, API-01, AUTH-02, UX-02.
- **Acceptance / tests:** AC-GRP-01: settings validate currencies/time zones and are consistently applied; only authorized group roles can change them. TC-GRP-01: validation, role, time-zone boundary and E2E.
- **Effort / complexity:** 10–16 h / M.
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
- **Effort / complexity:** 10–16 h / M.
- **Security:** group-scoped resource IDs, immutable audit/history of financial context.
- **Learning:** aggregate boundaries, state machines, CQRS/read models.
- **Azure:** $0 local.
- **Issue / branch:** `[GAME-01] Implement immediate game lifecycle`; `feat/game-01-immediate-games`.
- **DoD:** common DoD plus lifecycle diagram and synthetic walkthrough.

### REAL-01 — Add authorized real-time synchronization
- **Status:** Complete locally — see [acceptance evidence](../progress.md#real-01-implementation-evidence); hosted CI and production remain unverified.
- **Feature / requirements / decisions:** Realtime; FR-12; D051, D067–D068, D142.
- **Description / deliverables:** Implement application-hosted SignalR updates, authorized group/game rooms, reconnect and server resync semantics; never treat events as the source of truth.
- **Components:** SignalR hub, event/outbox publication, client cache invalidation/resync.
- **Dependencies:** API-01, AUTH-02, DB-01, GAME-01.
- **Acceptance / tests:** AC-REAL-01: authorized clients converge to server state after reconnect; revoke live subscriptions on permission loss and deliver zero subsequent protected events, including after reconnect. TC-REAL-01: reconnect, missed-event resync, concurrent update and cross-group tests.
- **Effort / complexity:** 12–20 h / L.
- **Security:** hub authorization on connect and each group subscription; event payload minimization.
- **Learning:** SignalR, consistency, outbox, retry and cache invalidation.
- **Azure:** no separate SignalR SKU planned; API compute/network and logs are variable.
- **Issue / branch:** `[REAL-01] Add secure realtime synchronization`; `feat/real-01-realtime`.
- **DoD:** common DoD plus reconnect and authorization evidence.

### AUTH-05 — Resolve disputed profile claims

- **Feature / requirements / decisions:** FR-01, FR-22, D044, D128–D129.
- **Description / deliverables:** Separate membership from historical access. Notify owner, verify identity, require explicit approval and reason, then notify both accounts.
- **Components:** Claim state transitions, audit and live revocation.
- **Dependencies:** AUTH-03, GRP-01, REAL-01.
- **Acceptance / tests:** AC-AUTH-05: Reassignment preserves history and immediately removes old profile access, including subscriptions. Membership alone never links history. TC-AUTH-05: Contest a claim, reject, then approve with verified evidence.
- **Effort / complexity:** 6–10 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Claim state transitions.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **DoD:** Common checks plus reproducible evidence for audit and live revocation and the end-to-end case below.

## Phase C — Financial workflows and reporting

### UX-04 — Organize the immediate game into accessible tabs
- **Status:** Complete locally on 2026-12-27. [Independent revalidation](../reviews/UX-04-review.md) verified AC-UX-04 and TC-UX-04 and closed all four findings. Hosted CI and physical devices were outside this local verification.
- **Feature / requirements / decisions:** Web UI for FR-04–FR-06, FR-10 and FR-20. Follow the [responsive layout and accessibility guidance](../ui-ux-design.md).
- **Description / deliverables:** Keep the selected group, game, status and game-level actions visible above one active panel. Open on Players (participant list and participation planning). Offer Buy-ins, Returns, Expenses and Reversals according to existing access and game state. Keep reversal history with Reversals.
- **Components:** ImmediateGame, Material UI tabs and existing panels. On narrow screens use a compact labeled section selector if the tabs would overflow.
- **Dependencies:** UX-02, UX-03, GAME-01, REAL-01. Reuse the available ledger panels without changing their acceptance gates.
- **Acceptance / tests:** AC-UX-04: users can reach every permitted section directly without scrolling past other forms. Only the selected panel is visible and keyboard-reachable. Switching sections preserves unsaved input, validation and pending retries in the same game, sends no writes and shows current data on return. Changing account, group or game never exposes another context's drafts or data.
- **Verification:** TC-UX-04: test labeled tabs, arrow keys, visible focus, selected state and fallback when a section becomes unavailable. Run Playwright at 360, 768 and 1280 CSS pixels with no page-level horizontal overflow. Switch away from a draft and validation message and back; preserve pending retries through a same-game 404, hide Expenses from both navigation layouts, return to Players with focus and retain the retry in the mounted panel. Reverse an expense and verify its removal on return, then switch games. Retain existing financial smoke assertions. The full local web E2E suite passed 32/32 after these regressions were added.
- **Effort / complexity:** Proposed estimate 6–10 h / M.
- **Security:** Preserve API authorization, confirmation steps, financial rules and retry keys.
- **Learning:** Accessible navigation, React component lifetime and draft isolation.
- **Azure:** $0 local.
- **Issue / branch:** `[UX-04] Organize the immediate game into accessible tabs`; `feat/ux-04-game-tabs`.
- **DoD:** Common DoD plus responsive screenshots and keyboard walkthrough evidence.

### TXN-01 — Establish the financial command transaction

- **Status:** Complete locally — transaction foundation and synthetic end-to-end lost-response acceptance revalidated; hosted CI remains unverified.
- **Feature / requirements / decisions:** FR-09, FR-12, NFR-02, NFR-08, D009, D031, D051, D142 TECH-03/04/07.
- **Description / deliverables:** Use one PostgreSQL transaction for conditional game version advance, ledger, audit, invalidation, scoped idempotency key, request fingerprint, result and outbox. Reauthorize retries. Publish committed events only.
- **Components:** Fingerprint, scope and version checks, race child inserts and inject failures at each write.
- **Dependencies:** DB-01, API-01, GAME-01, REAL-01, AUTH-02.
- **Acceptance / tests:** AC-TXN-01: Two different writes on one version commit at most once. Identical retries return the stored outcome. Changed payload conflicts. Failure between ledger and audit leaves all tables and version unchanged. TC-TXN-01: Retry after lost response and check one effect and one logical event.
- **Effort / complexity:** 10–16 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Fingerprint, scope and version checks.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **Downstream integration verification:** The TXN-01 test-only endpoint does not implement a product financial command. LED-01 verified product delivery, lost-response retry, persistence and SignalR synchronization locally (see [progress](../progress.md#led-01-implementation-evidence)). SET-05 must verify preview invalidation after financial changes, stale confirmation rejection and preview regeneration. SET-05 remains outstanding.
- **DoD:** Common checks plus reproducible evidence for race child inserts and inject failures at each write and the end-to-end case below.

### MNY-01 — Allocate exact balances in minor units

- **Status:** In progress — component-ready gate passed [independent revalidation](../reviews/MNY-01-review.md); final completion awaits TC-MNY-01 USD/INR preview evidence during REC-01.
- **Feature / requirements / decisions:** FR-06, NFR-02, D005, D085–D090.
- **Description / deliverables:** Share checked conversion and signed largest-remainder logic across settlement calculations. Keep expense and proportional point allocation policies distinct.
- **Components:** Negative floors, ties and repeating ratios, exact storage and dto round trips.
- **Dependencies:** DB-01, API-01.
- **Component-ready prerequisite gate:** AC-MNY-01 and component checks, including independent known-total USD/INR calculations, exact storage and synthetic JavaScript DTO round trips, must pass and be independently reviewed. This gate permits dependent work but does not complete MNY-01 or waive TC-MNY-01.
- **Acceptance / tests:** AC-MNY-01: T14 yields −1, 0, +1 cents. Ties follow original join order. Reject overflow atomically. Never round a point discrepancy away. TC-MNY-01: Compare USD and INR previews with known totals in REC-01.
- **Effort / complexity:** 5–8 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Negative floors, ties and repeating ratios.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **DoD:** Common checks plus reproducible evidence for exact storage and dto round trips and the end-to-end case below.

### LED-01 — Implement buy-ins and point-ratio validation
- **Feature / requirements / decisions:** Ledger; FR-05–FR-06; D001–D003, D081, D083, D085–D089.
- **Description / deliverables:** Implement purchase records, whole-point authority, positive even ratio, permitted increment and configured caps/validation.
- **Components:** ledger commands, point/currency value types, buy-in UI and audit record.
- **Dependencies:** TXN-01, MNY-01 component-ready, UX-03.
- **Component-ready prerequisite gate:** AC-LED-01 purchase rules and local component checks for boundaries, exact storage, concurrency/idempotency, authorization, lost-response recovery and realtime refresh must pass independent review. This gate permits LED-02 and LED-03 to proceed; it does not complete LED-01 or verify T10 reversal/replay.
- **Acceptance / tests:** AC-LED-01: only permitted purchases are accepted; no binary floating-point or silently rounded financial values. TC-LED-01: unit boundaries, DB precision, duplicate/concurrency and `T10`, `T14`. Final acceptance requires T10 reversal/replay and hosted CI evidence.
- **Effort / complexity:** 5–8 h / L.
- **Security:** authorization, idempotency, append-only audit, server-side validation.
- **Learning:** money/value objects, decimal arithmetic, transaction design.
- **Azure:** $0 local.
- **Status:** Complete — local acceptance, T10 reversal/replay and hosted PR checks passed; see [completion revalidation](../reviews/LED-01-review.md). LED01-R01 through LED01-R05 are resolved for the reported cases.
- **TC-TXN-01 integration:** The product buy-in retry produced one durable effect and one logical event with a matching SignalR refresh. See [local evidence](../progress.md#led-01-implementation-evidence) and [learning notes](../learning/LED-01-buy-ins.md).
- **Issue / branch:** `[LED-01] Implement buy-ins and point validation`; `feat/led-01-buyins`.
- **DoD:** common DoD plus approved fixtures passing.

### LED-02 — Implement returns and exact conversion checks
- **Feature / requirements / decisions:** Ledger; FR-06; D004–D006, D081–D082, D084–D089.
- **Description / deliverables:** Implement return entries using whole points, exact ratio conversion, D085 safety limits and explicit zero. Never cap a return at individual purchases or group issuance.
- **Components:** return command, conversion/result types, UI precision feedback.
- **Dependencies:** LED-01 component-ready.
- **Component-ready prerequisite gate:** LED-02's return-entry criteria and local checks for exact/inexact conversion, missing versus explicit zero, D085 limits and excess-return scenarios, atomic validation, authorization, idempotency/concurrency and UI draft isolation must pass independent review. This gate permits PART-01, LED-03, ADJ-01 and SET-01 to proceed when their other prerequisites pass; it does not complete LED-02 or waive T10 or reconciliation-based settlement verification.
- **Acceptance / tests:** AC-LED-02: accept 850 returned against 400 issued to Alice and 1,700 against 1,500 game-wide. Block settlement pending reconciliation. Reject negative, inexact, fractional or over-limit points atomically. TC-LED-02: exact/inexact ratio cases, duplicate/concurrent requests and `T10`, `T14`. Final acceptance requires T10 reversal/replay.
- **Effort / complexity:** 4–7 h / L.
- **Security:** no client balance authority; idempotency and audit.
- **Learning:** exact arithmetic, invariant-based unit testing.
- **Azure:** $0 local.
- **Status:** In progress — component-ready gate passed [independent revalidation](../reviews/LED-02-review.md). T10 reversal/replay and earlier hosted PR checks passed. The exact 1,700 returned against 1,500 issued case passed independent local validation; hosted CI for that test and actual settlement blocking pending reconciliation remain unverified.
- **Schema:** The existing `Return` financial-entry type supports this task; no database migration is required.
- **Issue / branch:** `[LED-02] Implement exact returns`; `feat/led-02-returns`.
- **DoD:** common DoD plus rounding/rejection cases reviewed.

### LED-03 — Implement transaction reversals and immutable history
- **Feature / requirements / decisions:** Ledger; FR-06, FR-10; D003–D014, D036–D038, D081–D085, D094–D100.
- **Description / deliverables:** Implement compensating reversals for financial and participant changes, with authoritative recalculation and historical audit.
- **Components:** reversal service, event/history records, authorized correction flow.
- **Dependencies:** LED-01 component-ready, LED-02 component-ready, PART-01 component-ready.
- **Acceptance / tests:** AC-LED-03: reversal is atomic, reasoned, repeat-safe and preserves original history. TC-LED-03: rollback/compensation, concurrency and `G02–G05`, `T11–T13`.
- **Effort / complexity:** 5–8 h / L.
- **Security:** privileged action authorization, reason capture, tamper-resistant audit.
- **Learning:** event history vs event sourcing, compensating transactions.
- **Azure:** $0 local.
- **Status:** In progress. [Local review and tests](../reviews/LED-03-review.md)
  cover buy-ins, returns, adjustments, expenses, D100 unlock, history,
  concurrency, replay and rollback. Organizer browser checks passed including
  the R08 retest. [Local acceptance](../progress.md#led-03-local-reversal-acceptance)
  covers linked-player browser authorization and selected simulation cases.
  Full integrated scenarios and hosted CI remain outstanding.
- **Issue / branch:** `[LED-03] Implement financial reversals`; `feat/led-03-reversals`.
- **DoD:** common DoD plus reversal/replay proof.

### EXP-01 — Implement expense recording and payer rules
- **Feature / requirements / decisions:** Expenses; FR-20; D015–D019, D087, D090–D093.
- **Description / deliverables:** Record currency/amount/category/note/payer/participants under approved validation and payer inclusion semantics.
- **Components:** expense API and editor, expense ledger record, audit.
- **Dependencies:** TXN-01, MNY-01 component-ready, UX-03.
- **Component-ready prerequisite gate:** AC-EXP-01 and local checks for payer inclusion, currency precision, unsupported values, authorization, atomicity, retry, concurrency, contributor isolation and draft review must pass independent review. This gate permits PART-01 and EXP-02 to use the component; their other prerequisites still apply. It does not complete EXP-01 or waive T11/T14.
- **Acceptance / tests:** AC-EXP-01: payer is represented exactly once in the expense allocation input; unsupported values are rejected. TC-EXP-01: payer included/excluded, currency precision and authorization; `T11`, `T14`.
- **Effort / complexity:** 4–7 h / M.
- **Security:** sensitive note minimization and authorized read/write.
- **Learning:** domain modeling, validation pipelines, decimal storage.
- **Azure:** $0 local.
- **Status:** In progress — component-ready gate supported by [independent revalidation](../reviews/EXP-01-review.md); EXP01-R01 and EXP01-R02 are resolved. Final acceptance still requires T11 allocation, defaults, overrides and removal, integrated T14 expense balances and hosted CI. No acceptance criterion is waived.
- **Issue / branch:** `[EXP-01] Implement expense recording`; `feat/exp-01-expenses`.
- **DoD:** common DoD plus sample expense scenario.

### EXP-02 — Implement expense distribution and override rules
- **Feature / requirements / decisions:** Expenses; FR-20; D020–D022, D087–D093.
- **Description / deliverables:** Implement default and custom participant allocation with original joining-order remainder distribution and deterministic audit.
- **Components:** expense allocation domain service, split editor, persisted allocation snapshot.
- **Dependencies:** EXP-01 component-ready, PART-01 component-ready.
- **Acceptance / tests:** AC-EXP-02: shares sum exactly to expense; payer counted once; remainder assignment follows approved joining order. TC-EXP-02: property and boundary tests, reversal/rejoin, `G02–G05`, `T11`, `T14`.
- **EXP-01 final evidence:** EXP-02 locally verifies T11 allocation and default/override behavior plus an integrated expense-share T14 rounding path. T11 participant removal/rejoin application still requires REC-01; hosted CI also remains outstanding.
- **Effort / complexity:** 6–10 h / L.
- **Security:** do not permit client-supplied allocation to bypass server recalculation/validation.
- **Learning:** deterministic allocation, integer remainder handling, property-based tests.
- **Azure:** $0 local.
- **Issue / branch:** `[EXP-02] Implement expense allocation rules`; `feat/exp-02-expense-allocation`.
- **Status:** Component-ready, in progress. [Independent revalidation](../reviews/EXP-02-review.md) closed all four findings. [Local evidence](../progress.md#exp-02-implementation-evidence) covers allocation, defaults, overrides and rounding. Final acceptance requires G02–G05 comparisons, integrated participant removal and rejoin at REC-01, and hosted CI.
- **DoD:** common DoD plus simulation comparisons.

### PART-01 — Implement removal, late join, rejoin and reversal behavior
- **Feature / requirements / decisions:** Participant lifecycle; FR-19–FR-20; D011–D014, D084, D094–D100.
- **Description / deliverables:** Define join, absence, rejoin and removal transitions and their reversal plan. REC-01 executes the complete operation after expense and adjustment logic exists.
- **Components:** participation domain service, joining-order history, UI state/reason flow.
- **Dependencies:** GAME-01, LED-02 component-ready, EXP-01 component-ready. LED-02's T10 reversal/replay final-acceptance evidence remains required before LED-02 itself is complete.
- **Component-ready prerequisite gate:** The transition plan must identify affected entries and draft cancellations for applicable join, absence, rejoin and removal cases. Local transition, payer/nonpayer removal planning, authorization and regression checks must pass independent review. This gate permits EXP-02, LED-03, ADJ-01 and REC-01 to proceed subject to their other prerequisites; it does not complete PART-01 or waive atomic application at REC-01 and the remaining TC-PART-01 evidence. The gate passed [independent follow-up](../reviews/PART-01-review.md) with caveats.
- **Acceptance / tests:** AC-PART-01: transition plan identifies all affected entries and draft cancellations. Verify atomic application at REC-01. TC-PART-01: late/early join, remove/rejoin, payer and `G02–G05`, `T12–T13`.
- **EXP-01 final evidence:** Include T11 payer and nonpayer removal in the transition plan; verify actual reversal and reallocation at REC-01 against TC-EXP-01. This evidence is not yet verified.
- **Effort / complexity:** 5–8 h / L.
- **Security:** role checks, audit reason, concurrent state protection.
- **Learning:** lifecycle modeling, event history and invariants.
- **Status:** In progress — component-ready following independent review;
  version-bound planning has fail-closed limitations. Final acceptance remains
  unverified; see [progress](../progress.md#part-01-planning-evidence).
- **Azure:** $0 local.
- **Issue / branch:** `[PART-01] Implement participant lifecycle`; `feat/part-01-lifecycle`.
- **DoD:** common DoD plus every transition has a regression case.

### ADJ-01 — Implement manual discrepancy adjustment
- **Feature / requirements / decisions:** Reconciliation; FR-21; D023–D025, D101–D102, D107–D109, D143–D144.
- **Description / deliverables:** Implement signed active adjustment entries and separate original/corrected results. Bind Auto Adjust confirmation to reason, actor and preview version, recheck caps and reject stale previews before any write.
- **Components:** adjustment command, audit/version model, review UI.
- **Dependencies:** LED-02 component-ready, PART-01 component-ready.
- **Manual component-ready prerequisite gate:** The manual component must preserve original and corrected results, enforce signed adjustment and break-even/nonnegative-return limits, require reason and explicit provenance, and retain audit and applicable reversal history. Local authorization, game-scoped Player reads, draft isolation, stale-version, idempotency, concurrency and regression checks must pass independent review, with no unresolved findings blocking the manual component. This gate permits ADJ-02 to proceed when LED-01 also passes; it does not complete ADJ-01 or waive Auto Adjust confirmation, reporting or remaining acceptance. The gate passed [independent revalidation](../reviews/ADJ-01-review.md) with caveats.
- **Adjustment component-ready prerequisite gate for ADJ-03:** The manual gate above and the local Auto Adjust confirmation component must pass independent review without unresolved blocking findings. Confirmation must bind the reviewed preview to actor, group, game and version; require reason and explicit per-participant provenance; recheck authorization, allocation and limits; and commit entries, audit and outbox atomically with safe retry and concurrency behavior. The [manual and confirmation reviews](../reviews/ADJ-01-review.md) support this gate with caveats, including the independent R05 revalidation. It permits ADJ-03 when ADJ-02's component gate also passes; it does not complete ADJ-01 or waive integrated reporting, T12–T13, hosted CI or remaining acceptance.
- **Acceptance / tests:** AC-ADJ-01: adjustments do not overwrite original result and are included/excluded only as approved. TC-ADJ-01: sign, reversal, reporting basis and `T12–T13`.
- **Effort / complexity:** 3–5 h / M.
- **Security:** reason/author audit and group-scoped access.
- **Learning:** ledger adjustments, reporting projections.
- **Status:** In progress — manual adjustments and Auto Adjust confirmation
  have independent local review evidence; integrated reporting, remaining
  T12–T13, hosted CI and full acceptance remain outstanding. See
  [progress](../progress.md#adj-01-manual-slice-evidence).
- **Azure:** $0 local.
- **Issue / branch:** `[ADJ-01] Implement manual adjustments`; `feat/adj-01-manual-adjustments`.
- **DoD:** common DoD plus audit/reporting evidence.

### ADJ-02 — Implement proportional Auto Adjust preview
- **Feature / requirements / decisions:** Reconciliation; FR-21; D103–D110.
- **Description / deliverables:** Implement approved proportional, bounded-at-break-even, whole-point adjustment computation as a preview; user confirmation remains explicit.
- **Components:** pure calculator, preview DTO and explanatory UI.
- **Dependencies:** ADJ-01 manual component-ready, LED-01.
- **Preview component-ready prerequisite gate for ADJ-03:** The read-only server preview must use corrected poker results excluding expenses, deterministic whole-point allocation and join-order ties, enforce eligibility and break-even bounds, require explicit returns and authorization, and make no financial writes before confirmation. Local boundary, no-write, permission and stale-preview checks must pass independent review without unresolved blocking findings. The [preview review](../reviews/ADJ-02-review.md), together with the subsequent [ADJ01-R05 review](../reviews/ADJ-01-review.md) of the revised preview proof, supports this gate with caveats. It permits ADJ-03 when ADJ-01's adjustment component gate also passes; it does not complete ADJ-02 or waive integrated T12–T13, hosted CI or remaining acceptance.
- **Acceptance / tests:** AC-ADJ-02: calculator never crosses break-even or produces invalid whole-point outcomes; no mutation until confirmation. TC-ADJ-02: boundary/properties and `T12–T13`.
- **Effort / complexity:** 5–8 h / L.
- **Security:** computation is server-side and preview cannot be mistaken for finalized result.
- **Learning:** financial algorithms, numerical boundaries, explainable calculations.
- **Status:** In progress — preview passed independent review with caveats.
  Integrated T12–T13, hosted CI and full acceptance remain outstanding; see
  [progress](../progress.md#adj-02-preview-evidence).
- **Azure:** $0 local.
- **Issue / branch:** `[ADJ-02] Implement Auto Adjust preview`; `feat/adj-02-auto-adjust`.
- **DoD:** common DoD plus reviewed formula examples.

### ADJ-03 — Implement adjustment reversal and downstream invalidation
- **Feature / requirements / decisions:** Reconciliation; FR-09, FR-10, FR-21; D111, D036–D038, D143–D144.
- **Description / deliverables:** Reverse adjustments with reason and permissions. Invalidate the source version and emit committed changes. REC-01, SET-05 and REP-01 verify downstream effects.
- **Components:** reversal command, invalidation/version service, audit view.
- **Dependencies:** ADJ-01 adjustment component-ready, ADJ-02 preview component-ready.
- **Component-ready prerequisite gate for REC-01 and REP-01:** The adjustment
  reversal component must enforce entry-specific authorization and reason,
  preserve original and reversal history, advance the game version once, and
  atomically record audit and committed changes. Local checks for concurrency,
  safe retry, finalized-game rejection, draft invalidation and stale previews
  must pass independent review without unresolved blocking findings. The
  [independent revalidation](../reviews/ADJ-03-review.md#revalidation--2026-12-31)
  and user acceptance support this gate with caveats. It does not complete
  ADJ-03 or waive integrated T12–T13, settlement, reporting or hosted CI.
- **Acceptance / tests:** AC-ADJ-03: reversal requires permission and reason, retains history and advances the version once. TC-ADJ-03: T12–T13, with stale settlement and reporting evidence at M3.
- **Effort / complexity:** 3–5 h / L.
- **Security:** authorized correction with reason; immutable audit.
- **Learning:** dependency invalidation, optimistic concurrency.
- **Status:** In progress — the user accepted the independently revalidated
  reversal component with caveats; ADJ03-R01–R04 are resolved locally.
  Hosted PR checks passed for the implementation commit. Integrated T12–T13,
  settlement and reporting evidence and full acceptance remain outstanding.
  Only REC-01 and REP-01 may use the approved component-ready gate in place
  of completed ADJ-03. See
  [progress](../progress.md#adj-03-local-reversal-evidence).
- **Azure:** $0 local.
- **Issue / branch:** `[ADJ-03] Implement adjustment reversals`; `feat/adj-03-reversals`.
- **DoD:** common DoD plus stale downstream data cannot be finalized.

### SET-01 — Implement custom settlement instructions
- **Feature / requirements / decisions:** Settlement; FR-07; D026–D031, D112–D116.
- **Description / deliverables:** Implement custom payer/payee allocations and validation of balances, constraints, duplicate/conflicting instructions and instruction origin.
- **Components:** custom instruction model/editor, validator and audit metadata.
- **Dependencies:** LED-01, LED-02 component-ready, EXP-02, ADJ-01.
- **Acceptance / tests:** AC-SET-01: valid custom allocations are preserved and invalid totals/conflicts are rejected with no silent rewrite. TC-SET-01: custom edge cases and Game 01, Game 05 and T15.
- **Effort / complexity:** 4–6 h / L.
- **Security:** all instructions are group-authorized and never auto-delivered.
- **Learning:** graph balances, validation, provenance.
- **Azure:** $0 local.
- **Issue / branch:** `[SET-01] Implement custom settlement instructions`; `feat/set-01-custom`.
- **DoD:** common DoD plus traceable instruction origin.

### SET-02 — Implement exact minimum-transfer optimizer
- **Feature / requirements / decisions:** Settlement; FR-07; D112–D115, D145.
- **Description / deliverables:** Implement deterministic exact minimum additional transfers up to the approved 12 nonzero-participant boundary, respecting valid custom allocations.
- **Components:** pure optimizer, complexity guard, result explanation.
- **Dependencies:** SET-01, EXP-02, ADJ-01.
- **Acceptance / tests:** AC-SET-02: minimize added allocations through 12 residuals, then distinct consolidated pairs including custom lines, then join order. Game 05 shows two instructions; custom transfers remain valid. TC-SET-02: exhaustive comparison to oracle and 14,641-vector baseline; `Game 01`, `G02–G05`.
- **Effort / complexity:** 7–11 h / L.
- **Security:** bounded CPU/memory, validate inputs before optimization.
- **Learning:** combinatorial optimization, brute-force oracles, performance bounds.
- **Azure:** $0 local; runtime included in API compute.
- **Issue / branch:** `[SET-02] Implement exact settlement optimizer`; `feat/set-02-exact-optimizer`.
- **DoD:** common DoD plus exhaustive and benchmark evidence.

### SET-03 — Implement deterministic large-group heuristic and tie-breaks
- **Feature / requirements / decisions:** Settlement; FR-07; D113–D115, D145.
- **Description / deliverables:** Implement approved deterministic greedy behavior for 13+ nonzero participants, with consolidated payer/payee preference for tied allocations then joining-order tie-break.
- **Components:** large-group matcher, deterministic ordering, output explanation.
- **Dependencies:** SET-01, GAME-01.
- **Acceptance / tests:** AC-SET-03: 13+ behavior is deterministic and makes no global-minimum claim; approved tie-break order is followed. TC-SET-03: 13/14/large boundary, tie fixtures, property and repeatability tests.
- **Effort / complexity:** 3–5 h / L.
- **Security:** bounded input size and runtime; no unbounded search.
- **Learning:** heuristics, deterministic tie-breaking, complexity analysis.
- **Azure:** $0 incremental assumption; benchmark before production sizing.
- **Issue / branch:** `[SET-03] Implement large-group settlement heuristic`; `feat/set-03-greedy`.
- **DoD:** common DoD plus 13+ participant evidence.

### SET-04 — Implement automatic/custom/hybrid orchestration
- **Feature / requirements / decisions:** Settlement; FR-07; D026–D031, D112–D115, D145.
- **Description / deliverables:** Combine custom instructions and computed remainder according to selected approved mode; retain each underlying custom or automatic allocation even when one instruction combines both.
- **Components:** settlement orchestration service, modes UI and origin audit.
- **Dependencies:** SET-01, SET-02, SET-03.
- **Acceptance / tests:** AC-SET-04: preserve all origins. Game 05 returns A → D $10 and B → C $15 with separate custom and automatic components. TC-SET-04: mode matrix, mixed custom/automatic fixtures and simulations.
- **Effort / complexity:** 4–6 h / L.
- **Security:** server validates all resulting transfers; no auto-delivery.
- **Learning:** orchestration vs domain algorithms, composition and provenance.
- **Azure:** $0 local.
- **Issue / branch:** `[SET-04] Orchestrate settlement modes`; `feat/set-04-settlement-modes`.
- **DoD:** common DoD plus mode matrix reviewed.

### REC-01 — Integrate participation, reversals and reconciliation

- **Feature / requirements / decisions:** FR-06, FR-09, FR-19–21, D090–D111, D131.
- **Description / deliverables:** Compose participation transitions with reversals and preview invalidation. Apply D094–D099 atomically. Recheck permissions, version, participant minimum, returns, adjustments and final balances before confirmation.
- **Components:** Reset versus revalidation rules, rollback a removal midway through expense redistribution.
- **Dependencies:** LED-03, EXP-02, ADJ-03 component-ready, PART-01 component-ready, SET-04, MNY-01 component-ready.
- **Acceptance / tests:** AC-REC-01: Game 04 restores 640 including the new purchase. T12 retains unrelated adjustments. T13 rejects stale Auto Adjust. Missing returns, fewer than two players or nonzero discrepancy block settlement. TC-REC-01: Replay Games 01–04 through a fresh preview and separate adjustment confirmation. TC-MNY-01: Compare USD and INR previews with known totals in REC-01.
- **EXP-01 final evidence:** Apply and verify T11 payer and nonpayer removal, including reversal and expense reallocation, against TC-EXP-01. This remains unverified.
- **Effort / complexity:** 6–10 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Reset versus revalidation rules.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **DoD:** Common checks plus reproducible evidence for rollback a removal midway through expense redistribution and the end-to-end case below.

### SET-05 — Implement review, confirmation, versioning and sharing warning
- **Feature / requirements / decisions:** Settlement finalization; FR-08–FR-09, FR-13; D030–D037, D072, D115–D116, D123–D125.
- **Description / deliverables:** Implement preview/review and explicit version-bound final confirmation, idempotent finalization, stale-state invalidation and manual-share warnings.
- **Components:** settlement review/confirm workflow, version token, audit event and share affordance.
- **Dependencies:** SET-04, REAL-01, AUTH-02, REC-01.
- **Acceptance / tests:** AC-SET-05: mutation after preview blocks stale confirmation; finalization is repeat-safe; no transfer is delivered automatically. TC-SET-05: stale versions, retries, concurrent confirms, share warning and E2E.
- **Effort / complexity:** 5–8 h / L.
- **Security:** strong authorization, audit, confirmation binding and privacy review.
- **Learning:** optimistic concurrency, idempotency, human-in-the-loop financial control.
- **Azure:** $0 local.
- **Outstanding integration verification:** After a financial change, verify settlement-preview invalidation, rejection of stale confirmation and regeneration of the preview. This verification has not passed.
- **Issue / branch:** `[SET-05] Add reviewed settlement finalization`; `feat/set-05-confirmation`.
- **DoD:** common DoD plus concurrent/stale confirmation proof.

### HIST-01 — Implement game close, reopen, archive and restore
- **Feature / requirements / decisions:** History; FR-10, FR-25–FR-26; D036–D038, D100, D117–D118, D132, D136, D141.
- **Description / deliverables:** Implement approved historical lifecycle, revision/reset consequences, archive/restore and retention-compatible deletion semantics.
- **Components:** lifecycle commands, historical snapshots, audit history and review UI.
- **Dependencies:** GAME-01, LED-03, SET-05.
- **Acceptance / tests:** AC-HIST-01: historical records retain original/revised context; restored data cannot bypass deletion/retention policy. TC-HIST-01: lifecycle, rollback/reopen, restore, idempotency and E2E.
- **Effort / complexity:** 8–14 h / L.
- **Security:** group-role authorization, immutable audit and re-applied deletion requests on restore.
- **Learning:** data lifecycle, soft-delete tradeoffs, recovery testing.
- **Azure:** backup/restore and retention have variable service costs.
- **Issue / branch:** `[HIST-01] Implement game history lifecycle`; `feat/hist-01-lifecycle`.
- **DoD:** common DoD plus lifecycle and restore runbook.

### REP-01 — Implement original and corrected result reporting
- **Feature / requirements / decisions:** Reporting; FR-11, FR-21; D039–D041, D117–D122, D143–D144.
- **Description / deliverables:** Report original poker result, active signed adjustments and corrected result; expenses remain excluded; corrected basis is default with original selectable.
- **Components:** reporting projections/API, result cards and basis selector.
- **Dependencies:** ADJ-01, ADJ-02, ADJ-03 component-ready, HIST-01.
- **Acceptance / tests:** AC-REP-01: sums and displayed basis match approved definitions and never conflate expenses with poker result. TC-REP-01: basis/break-even/sign/reversal and `T15–T18`.
- **Effort / complexity:** 6–10 h / M.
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
- **Effort / complexity:** 10–16 h / M.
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
- **Effort / complexity:** 8–12 h / M.
- **Security:** data minimization, consent, no secrets/recipient data in logs.
- **Learning:** privacy-by-design, browser share APIs and fallback UX.
- **Azure:** $0 local; no messaging provider required for manual sharing.
- **Issue / branch:** `[SHR-01] Implement manual settlement sharing`; `feat/shr-01-manual-sharing`.
- **DoD:** common DoD plus privacy-reviewed sample output.

### PRV-03 — Delete accounts and archive ownerless groups

- **Feature / requirements / decisions:** FR-25, D133–D136.
- **Description / deliverables:** Distinguish leaving from global deletion. List owned groups, unfinished games and pending successors. Require explicit confirmation, remove login associations and contacts and minimize identifiers.
- **Components:** Scope and succession cases, revoke live access and preserve ledger references.
- **Dependencies:** AUTH-04, AUTH-05, REAL-01, GAME-01.
- **Acceptance / tests:** AC-PRV-03: Leaving revokes only that membership. Without accepted succession freeze games and preserve existing authorized reads. No auto-promotion. Session, event and future-selection checks pass. TC-PRV-03: Delete owner with active and reopened games in T18.
- **Effort / complexity:** 6–10 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Scope and succession cases.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **DoD:** Common checks plus reproducible evidence for revoke live access and preserve ledger references and the end-to-end case below.

### PRV-01 — Implement personal data export and accountless requests
- **Feature / requirements / decisions:** Privacy; FR-25; D133–D140.
- **Description / deliverables:** Handle verified accountless requests and personal CSV export with date, currency and both reporting bases. Integrate deletion through PRV-03.
- **Components:** request intake/verification, export generator, deletion service, status/audit.
- **Dependencies:** AUTH-02, REP-02, PRV-03.
- **Acceptance / tests:** AC-PRV-01: verified request returns only the subject's data; deletion handles identity and linked data per approved policy. TC-PRV-01: authorization, enumeration, export completeness, deletion idempotency and audit.
- **Effort / complexity:** 5–8 h / L.
- **Security:** identity verification, least data, encrypted export, expiring access, no content in logs.
- **Learning:** privacy engineering, data-subject workflows, secure export.
- **Azure:** storage/egress may apply; short-lived exports must be cleaned up.
- **Issue / branch:** `[PRV-01] Implement privacy request workflows`; `feat/prv-01-data-requests`.
- **DoD:** common DoD plus verified export/deletion runbook.

### PRV-04 — Limit exceptional support access

- **Feature / requirements / decisions:** FR-25, NFR-01, D138–D139.
- **Description / deliverables:** Keep routine platform access aggregate-only. Exercise verified privacy assistance for an unavailable owner with limited scope, reason, expiry and audit.
- **Components:** Scope and expiry, enforce read-only grant with audit.
- **Dependencies:** AUTH-02, PRV-01.
- **Acceptance / tests:** AC-PRV-04: Deny private access by default and after expiry. Support cannot change results or grant ownership. TC-PRV-04: Handle an ownerless request and verify expiry.
- **Effort / complexity:** 4–7 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Scope and expiry.
- **Azure:** Local synthetic checks first. Provider use remains gated.
- **DoD:** Common checks plus reproducible evidence for enforce read-only grant with audit and the end-to-end case below.

### PRV-02 — Implement local retention, backup restore and deletion replay
- **Feature / requirements / decisions:** Privacy/operations; FR-26, FR-25; D062, D134–D141.
- **Description / deliverables:** Implement D141 cleanup and isolated local PostgreSQL restore with deletion replay. PRV-05 owns hosted verification.
- **Components:** retention jobs, deletion tombstones/manifest, restore procedure and evidence.
- **Dependencies:** PRV-01, DB-01, PRV-04.
- **Acceptance / tests:** AC-PRV-02: expiry and restore do not resurrect deleted subject data; control evidence is auditable. TC-PRV-02: restore-to-isolated-environment deletion replay, expiry and failure/retry cases.
- **Effort / complexity:** 5–8 h / L.
- **Security:** backup access separation, retention lock policy, audit and data minimization.
- **Learning:** backup lifecycle, disaster recovery, privacy/retention conflict resolution.
- **Azure:** backup retention/storage incurs variable monthly charges.
- **Issue / branch:** `[PRV-02] Enforce retention and restore deletion`; `feat/prv-02-retention`.
- **DoD:** common DoD plus witnessed restore/deletion test evidence.

## Phase D — Validation, cloud foundation and first deployment

### TST-01 — Port approved financial simulations to automated regressions
- **Feature / requirements / decisions:** Validation; FR-05–FR-11, FR-19–FR-21; D001–D041, D081–D125, D143–D145.
- **Description / deliverables:** Encode approved Game 01, Games 02–05 and T10–T18 as sanitized deterministic local fixtures (hosted T18 belongs to PRV-05); assert intermediate and final balances, expense shares, adjustments, settlement and reports.
- **Components:** synthetic fixtures, golden result assertions and test documentation.
- **Dependencies:** LED-01, LED-02, LED-03, EXP-01, EXP-02, PART-01, ADJ-01, ADJ-02, ADJ-03, SET-01, SET-02, SET-03, SET-04, SET-05, REP-01, REP-02, SHR-01, PRV-02, AUTH-05.
- **Acceptance / tests:** AC-TST-01: every approved example is reproducible and has zero unexplained discrepancy. TC-TST-01: all named simulations and focused negative cases run in CI.
- **Effort / complexity:** 8–13 h / L.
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
- **Effort / complexity:** 6–10 h / L.
- **Security:** adversarial input-size/CPU caps.
- **Learning:** differential/property testing, algorithm complexity.
- **Azure:** $0 local; API runtime is measured separately.
- **Issue / branch:** `[TST-02] Verify settlement optimizer`; `test/tst-02-optimizer-oracle`.
- **DoD:** common DoD plus reproducible seed/output.

### TST-03 — Complete security, privacy, accessibility and E2E matrices
- **Feature / requirements / decisions:** Quality; NFR-01–NFR-06, NFR-08; D043–D051, D073–D076, D123–D129, D133–D142.
- **Description / deliverables:** Add cross-group/role/API abuse, auth lifecycle, consent/privacy, accessible navigation and representative end-to-end checks.
- **Components:** threat-driven test matrix, E2E journeys, dependency/security scanning and defect triage.
- **Dependencies:** AUTH-02, AUTH-03, SHR-01, PRV-01, SET-05, UX-01, PRV-02, AUTH-05, REAL-01.
- **Acceptance / tests:** AC-TST-03: block release on unresolved critical or high issues without explicit risk acceptance; critical user paths pass across supported browsers and roles. TC-TST-03: OWASP API/IDOR, keyboard/screen-reader smoke, E2E, dependency scan.
- **Effort / complexity:** 8–13 h / L.
- **Security:** use safe test environment/accounts; never attack third-party targets.
- **Learning:** threat-led testing, accessibility and CI security controls.
- **Azure:** CI runner/log cost only before deployment.
- **Issue / branch:** `[TST-03] Complete security and E2E validation`; `test/tst-03-release-matrix`.
- **DoD:** common DoD plus signed risk disposition.

### AZ-01 — Finalize Azure region, provider, cost and budget gates
- **Feature / requirements / decisions:** Cloud readiness; NFR-06; D067–D068, D075, D140–D142; Q10–Q13 and provider/region gates.
- **Description / deliverables:** Compare approved region candidates, identity/email provider, tiers, budget thresholds, recovery and data residency; confirm assumptions from current Microsoft calculator/pricing pages before any apply.
- **Components:** decision memo, calculator export, budget/cleanup checklist and open-question updates.
- **Dependencies:** none.
- **Acceptance / tests:** AC-AZ-01: region/provider selections and monthly ceilings are explicitly approved; estimates are separated from quotes. TC-AZ-01: independent reviewer reproduces pricing formulas and confirms lifecycle/availability.
- **Effort / complexity:** 5–8 h / M.
- **Security:** data residency, provider DPA, managed identity, least privilege and recovery.
- **Learning:** cloud regions, pricing meters, shared responsibility.
- **Azure:** no resources; cost calculators only.
- **Issue / branch:** `[AZ-01] Finalize Azure cost and region gates`; `docs/az-01-cost-gates`.
- **DoD:** common DoD plus documented approval and no provisioning.

### AZ-02 — Provision first approved Azure environment through Terraform
- **Feature / requirements / decisions:** Deployment; NFR-06; D067–D068, D140–D142.
- **Description / deliverables:** After AZ-01 approval, deploy the minimum approved static web/API/PostgreSQL environment using Terraform and protected GitHub OIDC workflow.
- **Components:** Terraform environment, Azure resources, secretless deploy workflow and rollback record.
- **Dependencies:** AZ-01, FND-04, CI-01, TST-03, TST-01, TST-02.
- **Acceptance / tests:** AC-AZ-02: reviewed plan/apply, health checks, rollback and destroy path verified; budget alerts active before traffic. TC-AZ-02: deployment smoke, auth, DB migration, isolation and rollback.
- **Effort / complexity:** 11–18 h / L.
- **Security:** private access where supported, TLS, managed identity, OIDC, protected approvals, no local state/secrets.
- **Learning:** Azure Container Apps, Static Web Apps, PostgreSQL, Terraform/OIDC.
- **Azure:** illustrative low-traffic anchor ~$98.53/month before exclusions; see [cost roadmap](azure-cost-roadmap.md).
- **Issue / branch:** `[AZ-02] Deploy first approved Azure environment`; `feat/az-02-first-deployment`.
- **DoD:** common DoD plus cost, security and rollback evidence; requires explicit user approval to provision.

### PRV-05 — Prove hosted deletion replay

- **Feature / requirements / decisions:** FR-26, NFR-04, D141–D142.
- **Description / deliverables:** Restore an isolated Azure backup predating a synthetic deletion. Reapply deletion records before opening reads. Record measured recovery point, recovery duration and cleanup.
- **Components:** Replay ordering, restore an older backup and retry replay.
- **Dependencies:** AZ-02, PRV-02.
- **Acceptance / tests:** AC-PRV-05: Fail closed on incomplete replay. No deleted identifiers reappear. Record 14-day policy and measured recovery evidence for AZ-03. TC-PRV-05: Verify no resurrected access or data before reopening.
- **Effort / complexity:** 4–7 h / L.
- **Security:** Enforce actor and group scope, minimize audit data and exercise denied operations.
- **Learning:** Replay ordering.
- **Azure:** Approved temporary restore capacity, storage and logging only.
- **DoD:** Common checks plus reproducible evidence for restore an older backup and retry replay and the end-to-end case below.

### AZ-03 — Add monitoring, backup and recovery controls
- **Feature / requirements / decisions:** Operations/privacy; FR-26; D067–D068, D134–D142.
- **Description / deliverables:** Configure actionable service health, structured redacted logs, alerts, DB backup/restore and recovery evidence to approved retention/region policy.
- **Components:** dashboards, alerts, runbooks, backup policy and restore test.
- **Dependencies:** AZ-02, PRV-05.
- **Acceptance / tests:** AC-AZ-03: incident can be detected and restored within approved objectives; deletion is re-applied after restore. TC-AZ-03: alert firing, backup restore, redaction and recovery exercise.
- **Effort / complexity:** 9–15 h / L.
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
- **Effort / complexity:** 7–11 h / M.
- **Security:** least privilege, pinned actions, OIDC subject restrictions, artifact scanning.
- **Learning:** Actions permissions, reusable workflows, supply-chain security.
- **Azure:** GitHub usage may incur plan limits; Azure cost only on deployments.
- **Issue / branch:** `[CI-01] Implement secure CI and deployment pipeline`; `feat/ci-01-pipelines`.
- **DoD:** common DoD plus workflow threat review and deployment audit.

## Mandatory hosted MVP release gates (before deferred features)

### PROD-01 — Complete release security and privacy assessment
- **Feature / requirements / decisions:** Hardening; NFR-01–NFR-06, NFR-08; D043–D051, D073–D076, D123–D129, D133–D142.
- **Description / deliverables:** Review threat model, authorization, privacy, dependencies, data lifecycle, restore and operational access; resolve critical/high findings.
- **Components:** threat model, security review, remediation evidence and release risk record.
- **Dependencies:** TST-03, AZ-03, PRV-01, PRV-02.
- **Acceptance / tests:** AC-PROD-01: no unresolved critical/high findings without explicit risk approval; security controls verified in deployed environment. TC-PROD-01: approved security validation plan and regression tests.
- **Effort / complexity:** 5–9 h / L.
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
- **Effort / complexity:** 6–10 h / L.
- **Security:** no stress tests against shared/third-party systems; isolate data.
- **Learning:** capacity planning, SLOs, Azure scaling and cost/performance trade-offs.
- **Azure:** consumption grows with load; size after measurement, not forecast alone.
- **Issue / branch:** `[PROD-02] Validate production capacity and recovery`; `test/prod-02-capacity`.
- **DoD:** common DoD plus reproducible performance/recovery evidence.

### PROD-03 — Complete release readiness and learning handoff
- **Feature / requirements / decisions:** Release; all in-scope FRs/NFRs; D001–D145 as applicable.
- **Description / deliverables:** Verify milestone evidence, accessibility, docs, support/incident runbooks, rollback, privacy notices and learning notes before release.
- **Components:** release checklist, demo script, known limitations and support handoff.
- **Dependencies:** PROD-01, PROD-02, TST-01, TST-02, TST-03, AZ-03, REP-02.
- **Acceptance / tests:** AC-PROD-03: all in-scope trace rows have evidence; deferred gates are explicit; release/demo can be reproduced. TC-PROD-03: full release candidate regression and role-based demo.
- **Effort / complexity:** 3–5 h / M.
- **Security:** verify no secrets/test PII, least privilege and operator access.
- **Learning:** release engineering, communication and retrospective.
- **Azure:** existing environment costs continue; cleanup any non-production resources.
- **Issue / branch:** `[PROD-03] Complete release readiness`; `docs/prod-03-release-readiness`.
- **DoD:** common DoD plus release decision and demonstration evidence.

## Phase E — Native mobile and later offline capability

### MOB-01 — Establish React Native client foundation
- **Feature / requirements / decisions:** Mobile; FR-01–FR-13; D066, D065–D068, D077–D080.
- **Description / deliverables:** Establish a separate native client, shared API contracts/design tokens where appropriate, secure auth and device build pipeline.
- **Components:** React Native shell (Expo candidate), navigation, API client, secure storage adapter, native build config.
- **Dependencies:** API-01, AUTH-01, AUTH-02, UX-01, PROD-03.
- **Acceptance / tests:** AC-MOB-01: authenticated app loads authorized group state and handles token expiry safely. TC-MOB-01: device/simulator auth, secure storage and API contract smoke.
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** platform secure storage, no tokens in logs, reviewed permission scope.
- **Learning:** Expo, React Native, native bridge, Angular/Ionic-to-React Native comparison.
- **Azure:** no additional baseline service; API traffic increases.
- **Issue / branch:** `[MOB-01] Establish native client foundation`; `feat/mob-01-expo-foundation`.
- **DoD:** common DoD plus Android/iOS build instructions.

### MOB-02 — Deliver Android online workflows
- **Feature / requirements / decisions:** Mobile; FR-04–FR-13, FR-19–FR-22; D066, D077–D080.
- **Description / deliverables:** Implement core online game, participant, financial review and realtime workflows on Android with parity to approved web behavior.
- **Components:** screens/navigation, API calls, accessibility and Android release artifacts.
- **Dependencies:** MOB-01, GAME-01, LED-01, LED-02, EXP-01, EXP-02, SET-05, REAL-01.
- **Acceptance / tests:** AC-MOB-02: Android can complete approved online flows with parity and clear server errors. TC-MOB-02: Android device E2E, rotation, reconnect and accessibility.
- **Effort / complexity:** Re-estimate after scope approval / M.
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
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** keychain usage, permission minimization, secret-free build/release.
- **Learning:** iOS lifecycle, signing, keychain and platform-specific UX.
- **Azure:** traffic/logging variable; store distribution fees are separate and region/account dependent.
- **Issue / branch:** `[MOB-03] Deliver iOS online workflows`; `feat/mob-03-ios`.
- **DoD:** common DoD plus iOS parity and release checklist.

### OFF-01 — Resolve offline scope and define conflict model
- **Feature / requirements / decisions:** Offline; FR-23; D052–D053, D071; gate Q14.
- **Description / deliverables:** Obtain explicit approval on offline scope, device trust, conflict resolution and financially sensitive operations; document architecture before coding.
- **Components:** decision memo, sync/conflict diagrams, threat model and acceptance tests.
- **Dependencies:** MOB-02.
- **Acceptance / tests:** AC-OFF-01: Q14 is resolved and financial writes remain server-confirmed; conflict policy is testable. TC-OFF-01: scenario review and model tests, not production sync.
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** device loss, stale authorization and local financial data at rest.
- **Learning:** offline-first sync, CRDT/eventual consistency trade-offs.
- **Azure:** $0 for design; later sync increases API/storage costs.
- **Issue / branch:** `[OFF-01] Approve offline conflict model`; `docs/off-01-offline-decision`.
- **DoD:** common DoD plus explicit approval; no implementation until gate passes.

### OFF-02 — Implement approved offline queue and conflict review
- **Feature / requirements / decisions:** Offline; FR-23; D052–D053, D071; Q14 approval prerequisite.
- **Description / deliverables:** Implement only the approved queued reads/actions and conflict review; settlement confirmation remains server-side and version-bound.
- **Components:** encrypted local store, sync queue, conflict UI and server reconciliation.
- **Dependencies:** OFF-01, MOB-02, MOB-03, REAL-01, SET-05.
- **Acceptance / tests:** AC-OFF-02: duplicate/reordered/replayed operations converge safely; unresolved conflict never finalizes settlement. TC-OFF-02: airplane-mode, replay, conflict, logout/device-loss and E2E.
- **Effort / complexity:** Re-estimate after scope approval / L.
- **Security:** encrypt local data, secure logout, minimal offline scope, protect replay and revocation.
- **Learning:** synchronization protocols, idempotency, conflict UX.
- **Azure:** additional sync traffic/storage variable.
- **Issue / branch:** `[OFF-02] Implement approved offline sync`; `feat/off-02-offline-sync`.
- **DoD:** common DoD plus Q14 scope evidence and adversarial sync tests.

## Phase F — AI, speech and conversational workflows

### AI-01 — Establish AI evaluation set and read-only command path
- **Feature / requirements / decisions:** AI; FR-14–FR-16; D054–D059, D070; gates Q16.
- **Description / deliverables:** Build sanitized representative utterances/evaluation rubric, model/provider boundary and read-only query path; do not enable financial writes.
- **Components:** evaluation dataset, prompt/version record, provider adapter, telemetry redaction.
- **Dependencies:** API-01, AUTH-02, REP-01, PROD-03.
- **Acceptance / tests:** AC-AI-01: response is grounded in authorized API data and abstains when ambiguous; evaluation metrics and failure cases are recorded. TC-AI-01: prompt injection, access scope, hallucination and regression set.
- **Effort / complexity:** Re-estimate after scope approval / M.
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
- **Effort / complexity:** Re-estimate after scope approval / L.
- **Security:** server-side allowlist, argument validation, no arbitrary SQL/code, separate user identity from model.
- **Learning:** function calling, tool boundary design, human-in-the-loop controls.
- **Azure:** model tokens and telemetry; per-call caps and budget alerts required.
- **Issue / branch:** `[AI-02] Add safe AI function calling`; `feat/ai-02-function-calling`.
- **DoD:** common DoD plus adversarial evaluation and confirmation evidence.

### AI-03 — Add bounded agent orchestration and multi-action review
- **Feature / requirements / decisions:** AI; FR-14–FR-16; D054–D059; gates Q16.
- **Description / deliverables:** Implement approved bounded multi-step intent handling, cancellation, tool limits and consolidated preview; no autonomous settlement/financial execution.
- **Components:** orchestrator, state/timeout limits, tool trace review, cancellation.
- **Dependencies:** AI-02, SET-05, REAL-01.
- **Acceptance / tests:** AC-AI-03: orchestration terminates within bounds, cancellation stops pending work and the user confirms each consequential write. TC-AI-03: timeout, loop, partial failure, cancellation and authorization regression.
- **Effort / complexity:** Re-estimate after scope approval / L.
- **Security:** least privilege, bounded calls, secure traces, no unattended side effects.
- **Learning:** agent workflows, state machines, reliability/evaluation.
- **Azure:** model/token consumption is variable and can dominate; hard caps and alerts required.
- **Issue / branch:** `[AI-03] Add bounded agent orchestration`; `feat/ai-03-orchestration`.
- **DoD:** common DoD plus failure-mode and spend-limit evidence.

### AI-04 — Add speech recognition and voice command interface
- **Feature / requirements / decisions:** Voice; FR-14–FR-16; D055–D059; gates Q16.
- **Description / deliverables:** Integrate an approved speech provider (Azure Speech candidate) for user-approved transcription/speech interaction with visible transcript, correction and confirmation; no speech-triggered financial writes without review.
- **Components:** speech adapter, microphone permission UX, transcript editing and fallback.
- **Dependencies:** AI-01, AI-02, UX-03, AUTH-02.
- **Acceptance / tests:** AC-AI-04: user can review/correct transcript and operate without voice; provider failure falls back safely. TC-AI-04: noisy/ambiguous inputs, consent, permissions, retry and confirmation.
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** explicit mic consent, retention/region review, avoid storing raw audio by default.
- **Learning:** speech-to-text, streaming audio, accessibility and consent.
- **Azure:** F0 standard transcription includes 5 audio hours/month; paid consumption must be rechecked in calculator.
- **Issue / branch:** `[AI-04] Add speech command interface`; `feat/ai-04-speech`.
- **DoD:** common DoD plus manual fallback and consent review.

### AI-05 — Add real-time conversational AI
- **Feature / requirements / decisions:** Conversational AI; FR-14–FR-16; D055–D059; Q16 approvals.
- **Description / deliverables:** Only after separate scope and spend approval, evaluate and implement real-time streaming conversation, interruption, cancellation and tool handoff only after provider retention, latency and budget approval.
- **Components:** streaming conversation adapter, turn management, safety fallback and UX.
- **Dependencies:** AI-03, AI-04, REAL-01.
- **Acceptance / tests:** AC-AI-05: interruptions/cancel terminate generation and never leave an unreviewed mutation; latency/error behavior is measured. TC-AI-05: network loss, interruption, provider timeout, voice consent and tool authorization.
- **Effort / complexity:** Re-estimate after scope approval / L.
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
- **Dependencies:** MOB-02, MOB-03.
- **Acceptance / tests:** AC-CV-01: users can decline training use, correct recognition, and request deletion; no image retained by default beyond approved processing. TC-CV-01: consent/revocation/deletion and image-access matrix.
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** image minimization, faces/background exclusion, encryption, consent provenance and deletion.
- **Learning:** computer-vision data lifecycle, annotation quality, privacy.
- **Azure:** Blob/storage/transfer costs depend on approved volume; $0 until capture service is deployed.
- **Issue / branch:** `[CV-01] Define consented chip capture`; `feat/cv-01-capture-policy`.
- **DoD:** common DoD plus explicit data approval and retention test plan.

### CV-02 — Define Python inference service and baseline integration
- **Feature / requirements / decisions:** Vision; FR-17; D060–D064.
- **Description / deliverables:** Define FastAPI inference contract and implement a baseline non-authoritative recognition integration that presents confidence and requires user correction/confirmation.
- **Components:** FastAPI service contract, OpenCV preprocessing, typed client integration and fallback.
- **Dependencies:** CV-01, API-01, MOB-02, MOB-03.
- **Acceptance / tests:** AC-CV-02: low-confidence/unsupported captures are rejected or escalated; model output never writes financial state. TC-CV-02: contract, image edge cases, latency, confidence and fallback.
- **Effort / complexity:** Re-estimate after scope approval / L.
- **Security:** image size/type validation, malware-safe decoding, isolation, rate limits.
- **Learning:** FastAPI, OpenCV, model-serving contract design.
- **Azure:** CPU service costs are usage dependent; GPU not justified before measured need.
- **Issue / branch:** `[CV-02] Define chip inference service`; `feat/cv-02-inference`.
- **DoD:** common DoD plus benchmark and non-authoritative behavior proof.

### ML-01 — Build consented dataset and reproducible training pipeline
- **Feature / requirements / decisions:** ML; FR-18; D060–D064; Q17/Q18.
- **Description / deliverables:** With approved consent only, create versioned dataset/annotation manifest and reproducible YOLO/OpenCV/PyTorch training/evaluation pipeline.
- **Components:** dataset cards, annotation QA, training scripts/config, model evaluation report.
- **Dependencies:** CV-01, CV-02.
- **Acceptance / tests:** AC-ML-01: every image is traceable to permitted consent and evaluation split; training is reproducible and benchmark includes failure slices. TC-ML-01: leakage, deletion propagation, reproducibility and metric regression.
- **Effort / complexity:** Re-estimate after scope approval / L.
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
- **Effort / complexity:** Re-estimate after scope approval / L.
- **Security:** model artifact provenance, access controls, supply-chain scans and protected endpoints.
- **Learning:** MLOps, model registry, canary deployment and drift.
- **Azure:** training/inference GPU can be the largest variable cost; scale-to-zero/batch where approved.
- **Issue / branch:** `[ML-02] Add model promotion and rollback`; `feat/ml-02-model-ops`.
- **DoD:** common DoD plus rollback and drift evidence.

### MSG-01 — Decide future messaging and scheduling provider
- **Feature / requirements / decisions:** Deferred messaging; FR-24; D075, D072, D124–D125; gate Q15.
- **Description / deliverables:** Resolve scheduled games, automated notifications and delivery opt-ins; compare providers and document manual fallback before implementation. Treat invitation email separately.
- **Components:** provider/lifecycle memo, consent/data-flow diagram, cost comparison and updated decision record.
- **Dependencies:** AZ-01, PROD-03.
- **Acceptance / tests:** AC-MSG-01: Q15 is explicitly approved and provider lifecycle/cost/data retention validated; no automated delivery is added prematurely. TC-MSG-01: provider sandbox deliverability, opt-out and failure simulation after approval.
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** recipient consent, unsubscribe, data processor review and secrets.
- **Learning:** messaging queues, consent and provider lifecycle.
- **Azure:** provider-dependent; avoid onboarding Azure Communication Services Email as a new long-term workload without current lifecycle validation.
- **Issue / branch:** `[MSG-01] Decide deferred messaging provider`; `docs/msg-01-provider-gate`.
- **DoD:** common DoD plus Q15/provider approval; implementation remains separately estimated.

### FUT-01 — Resolve public-use, scheduled-game and template scope
- **Feature / requirements / decisions:** Future expansion; FR-04, FR-22, FR-24; D069–D080; gate Q18.
- **Description / deliverables:** Revisit only when preparing post-MVP scope; specify public-use controls, scheduled games/templates and release ordering without changing the private MVP.
- **Components:** approved scope memo, threat/abuse review, updated task/traceability records.
- **Dependencies:** PROD-03.
- **Acceptance / tests:** AC-FUT-01: scope is explicitly accepted and migration/authorization implications documented before new work enters a release. TC-FUT-01: scenario and access-control review.
- **Effort / complexity:** Re-estimate after scope approval / M.
- **Security:** abuse, privacy, public discovery and invitation boundaries.
- **Learning:** product discovery, release planning and threat modeling.
- **Azure:** usage-dependent; no resources until approved.
- **Issue / branch:** `[FUT-01] Decide post-MVP expansion scope`; `docs/fut-01-expansion-gate`.
- **DoD:** common DoD plus signed scope decision; no code before approval.

## Task-level unit, integration and end-to-end test requirements

For code tasks, “unit” means isolated rule/component tests, “integration” means a real contract/persistence/provider boundary with controlled dependencies, and “E2E” means a user, operator or deployment journey. Research/design-only tasks use reviewable assertions at those same levels; they do not justify provisioning or external delivery.

| Task | Unit | Integration | End-to-end |
|---|---|---|---|
| FND-01 | Docs schema/link/structure check | Boundary/ownership review | Clean-checkout contributor walkthrough |
| FND-02 | Compose/config static validation | Database health and persistence, API health at M0 | Fresh start, use, stop and disposable reset |
| FND-03 | Workflow syntax and command check | CI job with intentional failure | Required check blocks a simulated merge |
| FND-04 | Terraform format/validate and policy checks | Plan-only environment/state review | Apply is gated; destroy/cleanup path walkthrough |
| UX-01 | Token/component rendering and accessibility rules | MUI component behavior at breakpoints | Keyboard/focus/contrast walkthrough |
| UX-02 | Route and state rendering | Synthetic API/client state integration | Playwright responsive group/game prototype journey |
| UX-03 | Input schema, precision and boundary tests | Synthetic contract at M1, live API rejection at M3 | User enters invalid then valid financial values |
| UX-04 | Selection, focus and hidden panel behavior | Draft isolation, retries and refreshed ledger data | Navigate sections on phone, tablet and desktop without losing input |
| DB-01 | Domain constraints/value mapping tests | PostgreSQL migration, constraints and concurrency | Apply and roll back a disposable schema, exercise group creation at M2 |
| API-01 | Validation/error/serialization tests | OpenAPI and generated-client contract | Health and representative API smoke journey |
| AUTH-01 | Claim/nonce/state mapping tests | Approved identity-provider test tenant | Email-code, Google and personal Microsoft sign-in/link/recovery walkthrough |
| AUTH-02 | Role/policy decision matrix | PostgreSQL group-scoped query and write tests | Cross-group/role access denial and accepted ownership journey |
| AUTH-03 | Expiry, replay and claim-state tests | Provider delivery and token persistence sandbox | Invitation delivery, accept/revoke/expire and identity claim |
| GRP-01 | Currency/time-zone/default validation | Group settings authorization and persistence | Authorized organizer changes setting; player sees correct default |
| GAME-01 | Lifecycle and invalid-transition tests | API/repository transaction tests | Create/start/end game and roster with authorized roles |
| REAL-01 | Membership and version checks | Remove live subscriptions on revoke and deny stale reconnect | Revoke mid-session and verify zero subsequent protected events |
| LED-01 | Ratio, increment, caps and precision tests | Atomic transaction, concurrency and DB bounds | Record valid buy-in; reject invalid/overflow request |
| LED-02 | Exact/inexact conversion and D085 and excess-return tests | Competing return and transaction rollback | Return points, reject inexact input without changed balance |
| LED-03 | Reversal/idempotency/reason tests | Transactional compensation and audit persistence | Reverse/retry/replay operation; original history remains |
| EXP-01 | Amount/currency/payer validation | Expense API and DB persistence | Record payer/participants and view authorized expense |
| EXP-02 | Integer-cent remainder/property tests | Defaults, override and participant lifecycle integration | Change defaults, remove participant and compare allocations |
| PART-01 | Allowed state transitions/property tests | Check transition plan against stored participants | Verify rejoin/removal resets at REC-01 |
| ADJ-01 | Sign/reason and original-result preservation tests | Persist/retrieve signed active adjustment | Review adjustment and compare original/corrected result |
| ADJ-02 | Proportional, whole-point, break-even bounds | Server preview does not mutate state | User reviews and separately confirms preview |
| ADJ-03 | Reversal and version invalidation tests | Persist reversal and version atomically | Verify stale preview rejection at M3 |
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
| AUTH-04 | Eligibility matrix | Concurrent acceptance in PostgreSQL | Recover, decline, accept and check effective roles |
| AUTH-06 | Claim and permission matrix review | API and realtime access design | Walk through email and mobile claims, owner approval and full-game Player reads with denied writes |
| AUTH-07 | Claim proof, role and game authorization rules | PostgreSQL upgrade/concurrency, API contracts and realtime revocation | Synthetic email/mobile claim, owner decision, participating-game reads and denied writes |
| AUTH-05 | Claim state transitions | Audit and live revocation | Contest a claim, reject, then approve with verified evidence |
| TXN-01 | Fingerprint, scope and version checks | Race child inserts and inject failures at each write | Retry after lost response and check one effect and one logical event |
| MNY-01 | Negative floors, ties, repeating ratios and independent known-total USD/INR components | Exact storage and synthetic JavaScript DTO round trips | Compare USD and INR previews with known totals in REC-01 |
| REC-01 | Reset versus revalidation rules | Rollback a removal midway through expense redistribution | Replay Games 01–04 through a fresh preview and separate adjustment confirmation |
| PRV-03 | Scope and succession cases | Revoke live access and preserve ledger references | Delete owner with active and reopened games in T18 |
| PRV-04 | Scope and expiry | Enforce read-only grant with audit | Handle an ownerless request and verify expiry |
| PRV-05 | Replay ordering | Restore an older backup and retry replay | Verify no resurrected access or data before reopening |

