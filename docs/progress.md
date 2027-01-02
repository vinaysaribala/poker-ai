# Project progress

## Current status

**Stage:** M0 exit evidence remains. FND-01–04, API-01, DB-01, UX-01–03, AUTH-01 and AUTH-02 task evidence is recorded complete. UX-04 is complete locally after independent revalidation. AUTH-02 passed local acceptance, independent revalidation with caveats and hosted PR checks; live provider metadata/JWKS remain unverified. AUTH-03 has an approved local-only invitation/profile-claim slice; production delivery and sign-in-method linking remain gated.

- GRP-01 is complete locally: automated checks, independent revalidation and
  the user-attested live organizer-to-player journey are recorded. Hosted CI
  and production behavior remain unverified.
- GAME-01 and REAL-01 are complete locally. Hosted CI, production,
  multi-instance scale-out and performance targets remain unverified.
- TXN-01 is complete locally for the transaction foundation. LED-01 is complete
  after T10 reversal/replay and hosted PR checks. LED-02 remains component-ready
  but In progress: the exact excess-return case passed independent local review,
  while hosted CI for that test and actual settlement blocking pending
  reconciliation remain outstanding. SET-05 preview behavior remains unverified.
- EXP-01 is component-ready for PART-01 and EXP-02, subject to their other
  prerequisites. EXP-02 now provides local T11 allocation/default/override and
  T14 expense-rounding evidence. EXP-01 remains in progress pending participant
  removal application at REC-01 and hosted CI. EXP-02 is component-ready and
  remains in progress pending its remaining acceptance evidence and hosted CI.
  PART-01 is also component-ready, subject to the limitations below.
- ADJ-01 has local manual-adjustment and Auto Adjust confirmation slices. It
  remains in progress; both slices have independent local review evidence,
  including resolution of ADJ01-R08, while integrated reporting and full
  acceptance are not yet verified. ADJ-02 remains in progress; both reviewed
  adjustment component gates are available for ADJ-03 with caveats. ADJ-03
  is accepted at the component level with caveats but remains in progress.
- Approved decisions: D001–D148.
- Business simulations: financial, expense distribution, rejoining/reversals, statistical reporting and payment optimization have been approved; outstanding simulation discrepancies: **0**.
- Roadmap revised under the approved review package. CR-01–03, HR-01–08, MR-01–07 and LR-01–03 are addressed in planning. Implementation evidence is outstanding.
- Existing application: remains read-only; no legacy application files changed.
- The new repository contains the approved API, web foundation, PostgreSQL persistence and current AUTH-02 local implementation. FND-01 added repository documentation and `.editorconfig`; FND-02 added PostgreSQL Compose configuration, local-only environment guidance and setup documentation.
- FND-01 was committed locally as `88def29`. The independent review and corrections created no commit, push, GitHub issue or Azure resource.

## Milestone status

| Milestone | Status | Exit evidence still required |
|---|---|---|
| M0 Local development foundation | In progress — FND-01–04, API-01 and DB-01 task evidence complete | M0 exit evidence and remaining [M0 checks](roadmap/milestones.md) are pending. |
| M1 Responsive React UI prototype | Planned | Synthetic walkthrough at responsive breakpoints with accessibility checks. |
| M2 Functional online core | In progress | Identity proof, role/cross-group matrix, group/game flow and realtime resync. |
| M3 Financial and settlement validation | Planned | Both statistical bases, local recovery, security, sharing, financial fixtures and optimizer oracle pass. |
| M4 First Azure deployment | Gated | AZ-01 region/provider/tier/budget approval, explicit provisioning authorization, isolated deployment and rollback evidence. |
| M9 Production-ready release | Required after M4 before real use | Hosted T18, PRV-05, AZ-03, security/privacy, availability/performance/recovery and signed release gates. |
| M5 AI-enabled application | Deferred | Q16 detail and separate streaming approval, model/privacy/cost gates and evaluation evidence. |
| M6 Native mobile application | Deferred | Web core stable; Android parity before iOS. |
| M7 Computer-vision integration | Deferred | Approved capture/consent/threshold policy and safe fallback. |
| M8 Custom ML model deployment | Deferred | Approved consented data, reproducible evaluation, gated promotion/rollback. |

## FND-01 evidence

- **Status:** Complete; documentation and repository configuration only.
- **Artifacts:** [repository/solution structure](solution-structure.md), [ADR index](adr/README.md), root `.editorconfig`, [FND-01 learning notes](learning/FND-01-foundation-notes.md), and updated root navigation/guidance.
- **AC-FND-01:** Current tree and target logical layout are clearly distinguished; no runnable application components are claimed; API/domain/UI/vision ownership boundaries match the approved design.
- **Clean checkout.** Verified that the index matched `88def29`, then exported all 34 tracked files with `git checkout-index --all` into an empty temporary directory. Followed the README through the solution map, contributor guidance, plan, backlog, decisions, requirements, ADR index and learning notes. The only non-Markdown file was `.editorconfig`.
- **Independent review.** The original commit had an extra blank line at the end of the learning notes. The follow-up corrects that and the evidence record, labels Expo and FastAPI as candidates and explains editor versus Git line endings. No Git conversion policy changed.
- **TC-FND-01.** The corrected tree passes relative link, Markdown fence, EditorConfig and whitespace checks. Compare the full task with `git diff --check fe1f72b`. The boundary walkthrough confirms D142 ownership and no client or model authority over financial operations.
- **Scope.** No application project exists to build or test. M0 remains in progress.

## FND-03 evidence

The [quality-gate guide](quality-gates.md) and repository workflow define matching
local and CI checks for documentation, checker tests and Compose configuration.
All three local commands passed; the GitHub workflow passed on the feature branch.
An approved broken-link probe failed the hosted `Repository quality` check, and
GitHub marked the PR `BLOCKED`. The active `Require Repository quality on main`
ruleset requires that check with strict status checks and no bypass actors. After
repair, the hosted check passed and the PR became merge-eligible (`CLEAN`). The
temporary probe was removed; see the dated [review revalidation](reviews/FND-03-review.md)
for run IDs and final-tree evidence. FND-03 acceptance criteria are verified; the
PR remains unmerged.

## FND-04 evidence

- **Status:** Complete. The local plan-only fixture and guardrail corrections pass,
  and merged PR #2 hosted CI evidence passed.
- **Artifacts:** [Infrastructure runbook](infrastructure-runbook.md), the
  [Terraform boundary](../infra/terraform/README.md), the providerless
  [Terraform fixture](../infra/terraform/versions.tf), the
  [plan-only workflow](../.github/workflows/infrastructure.yml), and the
  [FND-04 learning notes](learning/FND-04-foundation-notes.md).
- **Local static evidence:** `python tools/check_iac.py` passed.
- **Tests:** `python -m unittest discover -s tools/tests -p "test_*.py"` passed
  16 tests, including apply/destroy and providerless-fixture regressions.
- **Terraform:** `hashicorp/terraform:1.13.5` ran format-check, init,
  validate and plan successfully against the providerless fixture. Init and plan
  reported no Azure provider or resource changes.
- **Scope:** No Azure credentials, state, resources, apply or destroy operation
  was used.
- **Hosted CI:** [PR #2](https://github.com/vinaysaribala/poker-ai/pull/2) passed
  both `Repository quality` and `Terraform static plan-only validation`.

## API-01 evidence

- **Status:** Complete. Local implementation, independent revalidation and hosted CI evidence passed.
- **Artifacts:** `backend/Poker.slnx`, the four modular-monomolith .NET projects under
  [backend/src](../backend/src), the integration tests under [backend/tests](../backend/tests), the live
  [OpenAPI snapshot](../contracts/openapi/poker-api-v1.json), the
  [TypeScript generation setup](../contracts/typescript/README.md), the API
  Compose service and [API-01 learning notes](learning/API-01-foundation-notes.md).
- **Build:** `dotnet restore Poker.slnx`, `dotnet format Poker.slnx --verify-no-changes`,
  and `dotnet build Poker.slnx --configuration Release --no-restore` passed with zero
  warnings and zero errors.
- **Tests:** `dotnet test Poker.slnx --configuration Release --no-build` passed 8
  integration tests covering live health, status, correlation/security headers,
  validation problem details, malformed JSON in Development/Production,
  unknown routes, typed response schemas and live/snapshot OpenAPI parity.
- **Contract:** `openapi-typescript 7.10.1` generated
  [poker-api-v1.ts](../contracts/generated/poker-api-v1.ts) from the exported
  OpenAPI 3.1.1 snapshot.
- **Compose:** `docker compose --env-file .env.example config --quiet` passed.
  A disposable build started PostgreSQL and API; both reported healthy, live
  `/health/live` returned 200 and `/api/v1/status` returned the synthetic
  `Poker.Api` 1.0.0 status. The API container was removed afterward; PostgreSQL
  remained running.
- **Scope:** No database schema, migrations, identity, authorization,
  financial calculations, realtime events, cloud resources or deployment were
  added.
- **Hosted CI:** [PR #3](https://github.com/vinaysaribala/poker-ai/pull/3) merged.
  `Repository quality` and `Terraform static plan-only validation` passed in
  hosted GitHub Actions.
- **Live smoke:** A final loopback host returned `Healthy` at `/health/live`,
  `Poker.Api` 1.0.0 at `/api/v1/status`, and `/api/v1/status` plus
  `/api/v1/echo` in the live OpenAPI document.

## DB-01 evidence

- **Status:** Complete. Local migration/constraint evidence and hosted CI evidence pass.
- **Artifacts:** `PokerDbContext`, baseline entity/configuration classes under
  [backend/src/Poker.Infrastructure/Persistence](../backend/src/Poker.Infrastructure/Persistence),
  [initial EF migration](../backend/src/Poker.Infrastructure/Persistence/Migrations),
  [DB-01 learning notes](learning/DB-01-foundation-notes.md), and the
  [database design](database-design.md).
- **Migration:** EF Core 10.0.13 and Npgsql provider 10.0.0 generated the
  `Db01InitialBaseline` migration and idempotent SQL script. Migration was applied
  to and rolled back from disposable PostgreSQL databases.
- **Tests:** 31 tests passed, including 8 API contract tests and 23 PostgreSQL
  DB-01 tests. DB-01 coverage verifies from-empty migration/rollback,
  active-owner constraints, cross-group and cross-game references, exact
  currency/point precision, stale-version conflicts, unique membership/
  participants, direct SQL precision rejection, USD/INR limits and exact
  PostgreSQL 23505 idempotency conflicts. R07 coverage keeps both ownership
  transactions open, establishes explicit Repeatable Read and Read Committed
  snapshots, exercises move/unarchive in both commit orders and verifies the
  final state with a fresh connection.
- **OwnerVersion:** EF reloads tracked source/destination groups after membership
  changes, consecutive owner moves refresh the shared version, and stale contexts
  reject subsequent group writes through optimistic concurrency.
- **Migration replay:** A disposable PostgreSQL 16 container applied the migration,
  migrated to zero, re-applied, replayed the idempotent SQL twice and confirmed
  one membership and one group owner trigger. The disposable container was removed.
- **Line endings:** A narrowly scoped `.gitattributes` policy keeps generated
  TypeScript and OpenAPI JSON LF in Git and the working tree.
- **Host:** PostgreSQL 16 with a synthetic disposable database per test. No real
  player, financial or identity data was used.
- **Scope:** No identity provider, API use cases, game/ledger behavior, migration
  deployment or cloud resource was added.
- **Hosted CI:** [PR #4](https://github.com/vinaysaribala/poker-ai/pull/4) passed
  both `Repository quality` and `Terraform static plan-only validation` checks.
  The commit was `68dc43c10a92301cb04ddc3bbd3243850839c0eb`.

## UX-01 evidence

- **Status:** Complete — local implementation, R01–R07 corrections, viewport/
  accessibility smoke and hosted PR CI passed.
- **Artifacts:** [web](../web) React/TypeScript/Vite app, MUI theme and the
  AppShell, status alert and confirmation dialog primitives.
- **Build:** `npm run typecheck`, `npm run lint`, `npm run test` and
  `npm run build` pass locally.
- **Accessibility:** `npm run test:e2e` passed 2 Playwright projects
  (desktop and phone) with axe violations at zero.
- **Findings:** UX01-R01 through R05 passed local retest. Focus contrast/ring,
  reduced motion, narrow/tablet/desktop viewport checks, dialog focus cycle/
  restoration and transient Playwright artifacts are covered.
- **Hosted CI:** [PR #5](https://github.com/vinaysaribala/poker-ai/pull/5) passed
  both `Repository quality` and `Terraform static plan-only validation`.
  Commit `6a998b69518f2466a3889b53fe005b2777b1df12`.
- **Scope:** Synthetic data only. No API, auth, financial authority,
  persistence or cloud resource was added.

## UX-02 evidence

- **Status:** Complete locally. UX02-R01 through UX02-R03 are verified fixed.
  React routing, responsive shell and synthetic group/game prototype passed
  component, build and browser evidence.
- **Artifacts:** [web application](../web), React route pages, responsive
  AppShell navigation, synthetic prototype state page and
  [UX-02 learning notes](learning/UX-02-app-shell-notes.md).
- **Build:** `npm run typecheck`, `npm run lint`, `npm run test` and
  `npm run build` pass locally.
- **Accessibility:** `npm run test:e2e` passed 8 Playwright checks across
  desktop and phone projects at 320, 768 and 1280 pixel widths; axe violations
  were zero after navigation list semantics were corrected.
- **Hosted CI:** Not verified in this revalidation. No PR or hosted status
  was claimed. Physical devices were not verified.
- **Scope:** Synthetic data only. No API, auth, persistence, financial calculation,
  authorization or cloud resource was added.

## UX-03 evidence

- **Status:** Complete. Independent revalidation verified AC-UX-03, TC-UX-03
  and fixes UX03-R01 through UX03-R09. Server-authoritative financial use cases
  remain outside this task.
- **Artifacts:** [web financial patterns](../web/src/pages/FinancialPatterns.tsx),
  [precision utility](../web/src/utils/financialPrecision.ts),
  [UX-03 E2E coverage](../web/e2e/ux-03.spec.ts), and
  [UX-03 learning notes](learning/UX-03-financial-patterns-notes.md).
- **Build:** `npm run typecheck`, `npm run lint`, `npm run test` and
  `npm run build` pass locally.
- **Completion recheck (2026-12-18):** From `web/`, `npm.cmd run lint`,
  `npm.cmd run typecheck`, `npm.cmd run test` (24/24 across 3 files),
  `npm.cmd run build` and `npm.cmd run test:e2e` (16/16) all passed.
- **Precision:** `npm run test` passed 24 checks across 3 files; tests cover
  half-buy-in steps, D085 inclusive limits, exact/approximate return conversions,
  expense cents, adjustment discrepancy caps, invalid-draft retention, payer,
  adjustment review and complete-zero settlement gating.
- **Accessibility/E2E:** `npm run test:e2e` passed 16 Playwright checks across
  desktop and phone projects. All five financial patterns were checked at 320,
  768 and 1280 pixel widths; axe violations were zero.
- **Build note:** Production build passed with a nonblocking bundle-size warning
  above 500 kB. Hosted PR #8 passed `Repository quality`
  ([run 50367130989](https://github.com/vinaysaribala/poker-ai/actions/runs/50367130989))
  and `Terraform static plan-only validation`
  ([run 50367131111](https://github.com/vinaysaribala/poker-ai/actions/runs/50367131111))
  on implementation commit `1b57258`. The API currently exposes only health,
  status and echo routes ([Program.cs](../backend/src/Poker.Api/Program.cs));
  there is no financial endpoint against which to verify server-side financial
  rejection.
- **Scope:** Synthetic data only. No backend authority, persistence, payment
  credentials or live financial mutation was added.

## UX-04 implementation evidence

- **Status:** Complete locally on 2026-12-27. [Independent revalidation](reviews/UX-04-review.md)
  verified AC-UX-04 and TC-UX-04 and closed UX04-R01 through UX04-R04.
  Hosted CI and physical devices were outside this local verification.
- **Artifacts:** [ImmediateGame sections](../web/src/pages/ImmediateGame.tsx),
  [focused component coverage](../web/src/pages/ImmediateGame.test.tsx),
  [responsive browser acceptance](../web/e2e/ux-04.spec.ts), and
  [UX-04 learning notes](learning/UX-04-game-tabs.md).
- **Behavior:** The game summary and lifecycle actions remain visible above one
  active Players, Buy-ins, Returns, Expenses or Reversals panel. Wide layouts
  use labeled Material UI tabs with automatic arrow-key activation and visible
  focus; narrow layouts use a labeled section selector. Player host and remove
  actions use labeled icon buttons with tooltips. Hidden panels stay
  mounted to preserve same-game drafts and retries, while the section selection
  is scoped to account, group and game. Expenses is removed from both navigation
  layouts when its endpoint returns 404; the active section falls back to
  Players with focus restored, while the mounted panel retains its pending
  retry.
- **Validation:** `npm.cmd --prefix web run test` passed 96/96.
  `npm.cmd --prefix web run typecheck` passed. `npm.cmd --prefix web run lint`
  passed with existing warnings in `ReversalsPanel.tsx` and
  `ImmediateGame.tsx:115`. `npm.cmd --prefix web run build` passed with the
  nonblocking large-chunk advisory.
- **Browser acceptance:** `npm.cmd --prefix web run test:e2e -- --workers=4 --reporter=list`
  passed 32/32 across desktop and phone projects. UX-04 covers 360, 768 and
  1280 CSS pixels, keyboard focus/selection, validation feedback and draft
  retention, no navigation writes, expense removal after reversal, same-game
  404 fallback with focus restoration and retained retry, account/group/game
  isolation and page overflow. EXP-01 and LED-01 now select their panels before
  interaction and after reload; UX-02 uses exact participant-cell names.
  Responsive screenshots were emitted under the ignored `web/test-results/`
  directory.
- **Icon action follow-up:** Host and remove row actions use icon-only buttons
  with participant-specific tooltips and accessible names. The focused
  `ImmediateGame` suite passed 8/8 and typecheck/lint passed. A post-change
  browser rerun passed 2/2 using a temporary isolated Vite config because an
  existing development server on port 5173 blocked the standard webServer lock;
  that process was left untouched.
- **Limitations:** Hosted CI and physical-device behavior were not verified.
  All acceptance data was synthetic; no financial API behavior was changed.

## AUTH-01 partial evidence

- **Status:** Complete for the AUTH-01 provider-validation scope, based on the
  user's 2026-12-21 confirmation of manual acceptance/test cases and the local
  checks below. This does not implement backend token validation,
  application-managed identity linking/recovery or authorization.
  API-01 is complete; no AUTH-02 authorization work was started.
- **Artifacts:** [local spike setup and manual checklist](../web/README.md#auth-01-local-identity-spike-partial),
  [identity page](../web/src/pages/IdentitySpike.tsx),
  [MSAL integration](../web/src/auth/authClient.ts) and
  [learning notes](learning/AUTH-01-identity-spike-notes.md).
  [Provider validation](learning/AUTH-01-provider-validation.md) documents the
  remaining decisions, proposed tests, public cost sources and rollback limits.
- **User-reported setup:** Isolated customer tenant and SPA registration with
  localhost callback; email OTP and Google associated with the flow. Google
  credentials were entered by the user directly into Entra, not the repository.
  These reports are configuration evidence only, not a live sign-in result.
- **User-reported manual checks (2026-12-18):** Microsoft Edge
  159.0.4402.55 (Official build, 64-bit), using the local spike. Email OTP and
  Google each returned "Browser identity session available". The user reported
  signing out after each method and confirmed "Not signed in" after reloading
  and opening `/sign-in`. Abandoning sign-in with browser Back and refreshing
  did not create a session; no hosted Cancel action was available, so this is
  not provider-cancellation-response evidence. Opening `/auth/callback`
  directly while signed out showed "Not signed in" and "No completed sign-in
  response is available". The user also confirmed the exact localhost SPA
  redirect and both implicit-grant checkboxes unchecked. These are user-observed
  outcomes, not agent-observed tests, protocol validation or account-linking proof.
  See the [manual evidence detail](learning/AUTH-01-identity-spike-notes.md#user-reported-manual-checks-2026-12-18).
- **User-reported personal Microsoft checks (2026-12-18):** After correcting a
  federation client ID mismatch, the user reported a personal Microsoft login
  returned "Browser identity session available", and sign-out persisted after
  refresh. Google and email OTP also worked on subsequent user tests. These are
  user-observed outcomes, not independent or protocol-validation evidence.
- **MVP scope clarification:** [D146](decision-register.md#d146--personal-microsoft-accounts-for-mvp-sign-in)
  retains personal Microsoft sign-in and defers work/school federation. The
  workforce test did not reach sign-in; its provider option was not visible.
  The user reported deselecting it from the user flow and successfully retesting
  personal Microsoft sign-in. The experimental provider, app and secret remain;
  no resource cleanup is claimed.
- **Identity wording fix (2026-12-18):** The page now describes personal
  Microsoft alongside email OTP and Google as tenant-dependent options, while
  retaining the no-authorization and no-linking/recovery warnings. From `web`,
  `npm.cmd run test -- src\pages\IdentitySpike.test.tsx` passed 9/9 and
  `npm.cmd run test:e2e -- auth-01.spec.ts` passed 2/2; typecheck and lint
  passed. The browser checks use the gated test origin, not live providers.
- **Local checks (2026-12-18):** From `web`, `npm.cmd run lint`,
  `npm.cmd run typecheck`, `npm.cmd run test` (41/41 across 6 files),
  `npm.cmd run build` and `npm.cmd run test:e2e` (18/18) passed. Existing
  financial regressions still pass. The production bundle warning remains.
- **Approved AUTH01-R01 fix (2026-12-18):** Failed logout now invalidates the
  cached identity snapshot across SPA navigation and requires a full reload;
  redirect handling is still single-use. The regression failed before the fix
  and passed afterward. From `web`, `npm.cmd run test --
  src\auth\authClient.test.ts src\pages\IdentitySpike.test.tsx` passed 15/15,
  followed by `npm.cmd run typecheck` and `npm.cmd run lint`. No new full-suite
  or live-provider run is claimed.
- **Cross-tab session slice (2026-12-19):** The approved local spike now uses
  a shared browser cache for one account and synchronizes sign-in and sign-out
  across same-origin tabs. From `web`, `npm.cmd run test` passed 56/56;
  `npm.cmd run test:e2e -- --workers=2 --global-timeout=90000` passed 20/20;
  lint, typecheck and build passed with the existing chunk-size warning.
  Browser tests use a synthetic SDK client, not live provider sessions.
  The user reports that an independent reviewer then verified three-tab sign-in
  and sign-out separately for all three approved methods; these outcomes were
  not observed directly. Independent code review then found AUTH01-R03; its fix
  was later independently revalidated (see dated evidence below). This does not
  implement application authorization or upstream revocation.
- **Test boundary:** SDK mocks verify application orchestration and rejection
  handling, not cryptographic/provider behavior. Browser tests verify the
  fail-closed configuration/origin gate, synthetic callback cleanup, narrow
  layout and axe without provider requests.
- **Local evidence update (2026-12-18):** Mocked state, nonce, invalid-grant
  and denial failures do not promote a cached account; callback rejection
  clears synthetic response data. From `web`, the focused tests passed 19/19,
  the full unit suite passed 46/46, and `npm.cmd run test:e2e -- --workers=2`
  passed 18/18. Typecheck, lint and build passed; the existing build chunk-size
  warning remains. No real protocol or provider integration test is implied.
- **Approved AUTH01-R03 fix (2026-12-19):** Overlapping sign-in and pending
  logout now invalidate the local session rather than restoring stale status.
  From `web`, `npm.cmd run test` passed 60/60 and
  `npm.cmd run test:e2e -- auth-01.spec.ts --workers=1 --global-timeout=120000`
  passed 4/4. Lint, typecheck and build passed with the existing chunk-size
  warning. Independent revalidation verified R03; live-provider evidence
  remains outstanding and AUTH-01 remains in progress.
- **Local revalidation (2026-12-20):** From `web`, `npm.cmd run test --
  src\auth\authClient.test.ts` passed 23/23 and
  `npm.cmd run test:e2e -- auth-01.spec.ts --workers=1
  --global-timeout=120000` passed 4/4. `npm.cmd run lint`,
  `npm.cmd run typecheck` and `npm.cmd run build` passed; the build retains
  its existing chunk-size warning. Root `git diff --check` passed. These
  checks use synthetic MSAL/browser behavior and do not verify live provider
  protocols, identity linking or recovery.
- **User-reported independent live sign-in checks (2026-12-20):** An
  independent tester used Chrome (version not recorded) and separately
  completed email OTP, Google with a separate approved test identity, and
  personal Microsoft sign-in. For each, the app displayed
  "Browser identity session available" after sign-in and reload. Sign-out
  returned the app to "Not signed in", which remained after reload. Before
  consent, the tester privately checked the Microsoft federation app and SPA
  client/reply configuration against the intended setup; the test account
  owner approved the displayed profile/email permissions. An attempt to use
  the OTP identity for Google displayed an existing-account prompt; the tester
  backed out without continuing. These are reported UI outcomes, not
  agent-observed protocol, identity-linking, duplicate-prevention, API
  authorization or upstream sign-out evidence.
- **User-verified acceptance confirmation (2026-12-21):** The user stated:
  "I confirm that I have manually tested and verified all outstanding AUTH-01
  acceptance and test cases successfully." This is recorded as user-verified
  evidence for AC-AUTH-01 and TC-AUTH-01. The confirmation did not include
  scenario-level outputs, test IDs, a tested revision or tenant artifacts, so
  it is not represented as an agent-observed or independently reproducible
  provider result.
- **Documentation validation (2026-12-21):** `python tools/check_docs.py`
  passed for 69 Markdown files; `git diff --check` passed. Current Microsoft
  External ID documentation findings are recorded in the provider-validation
  note. At that validation point the newly stated user confirmation had not
  yet been recorded.
- **Q10 policy (2026-12-18):** [D147](decision-register.md#d147--sign-in-linking-and-account-recovery-q10)
  approves sign-in linking safeguards, recovery without manual override and a
  24-hour post-recovery link/unlink hold. The user later confirmed passing the
  AUTH-01 manual acceptance/test cases; application enforcement is not
  implemented by this provider-validation task.
- **Remaining operational gates:** Confirm project-specific subscription and
  feature eligibility, end-to-end processing locations and migration/rollback
  rehearsal before cloud deployment. Route region/provider/cost/residency
  decisions through AZ-01 and retain rollback as a deployment gate. These are
  not reported as completed by the user's AUTH-01 test confirmation. No hosted
  AUTH-01 CI evidence is claimed.
- **Scope:** No backend token validation, account/profile persistence, roles,
  group access, cloud provisioning, commit, push or deployment was performed
  by this implementation.

## AUTH-02 completion evidence

- **Status:** Complete. AC-AUTH-02 and TC-AUTH-02 passed local validation, and the
  latest [independent revalidation](reviews/AUTH-02-review.md) is Ready with
  caveats. Hosted PR checks passed; external-provider metadata/JWKS validation
  remains unverified, so completion does not assert production identity readiness.
- **Artifacts:** Provider-neutral JWT bearer validation and issuer/subject actor
  resolution in [Program.cs](../backend/src/Poker.Api/Program.cs) and
  [ActorIdentityResolver.cs](../backend/src/Poker.Application/Authorization/ActorIdentityResolver.cs);
  D126 policy in [GroupAuthorizationPolicy.cs](../backend/src/Poker.Domain/Authorization/GroupAuthorizationPolicy.cs);
  membership service/store and persistence constraints in
  [GroupMembershipStore.cs](../backend/src/Poker.Infrastructure/Persistence/GroupMembershipStore.cs)
  and the AUTH-02 migration; protected API routes and OpenAPI/TypeScript contracts;
  [learning notes](learning/AUTH-02-authorization-notes.md).
- **AC-AUTH-02:** Group access is derived from the validated issuer/subject and
  an active membership in that exact group. Role and lifecycle checks are
  server-side. Ownerless archived groups retain member-authorized reads while
  group-data writes are frozen. An active non-owner may still leave, which
  revokes only their membership/access and does not alter group records.
  Membership leave/revocation is transactional, serialized against concurrent
  changes and audited. Ownership transfer, invitations, group settings, game
  data and realtime enforcement remain in their separately assigned tasks.
- **TC-AUTH-02:** Tests cover every policy operation across default roles,
  each organizer permission mapping, all player entry modes, revoked/invalid
  membership, archived read/write boundaries and archived self-leave,
  group-scoped cross-group update/revoke/leave denials including different
  roles for one account across groups, authorized revocation with immediate
  access loss, delegated single/combined permission grants, role-only and
  permission-only commands, permission removal/demotion, wrong JWT
  issuer/audience, expiry/signature validation, concurrent leave/revocation,
  audit persistence and an upgrade from DB-01 preserving legacy role values.
- **Build/tests (2026-12-21):** From the repository root,
  `dotnet build .\backend\Poker.slnx --configuration Release --no-restore`
  passed with 0 warnings and 0 errors; then
  `dotnet test .\backend\Poker.slnx --configuration Release --no-build`
  passed 45/45. The focused
  `dotnet test .\backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj --configuration Release --filter "FullyQualifiedName~GroupAuthorization"`
  passed 9/9. Tests use synthetic data and disposable PostgreSQL databases.
- **Migration check:** `dotnet tool run dotnet-ef migrations has-pending-model-changes --project .\backend\src\Poker.Infrastructure\Poker.Infrastructure.csproj --startup-project .\backend\src\Poker.Api\Poker.Api.csproj --configuration Release --no-build` reported no model changes.
- **Completion recheck (2026-12-21):** The focused
  `dotnet test .\backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~GroupAuthorization|FullyQualifiedName~Delegated"`
  passed 9/9; the full backend suite passed 45/45 using the command above.
  The migration check, `npm.cmd --prefix .\contracts\typescript run check`
  and `python .\tools\check_docs.py` also passed.
- **Hosted CI:** Both repository quality and Terraform static plan-only
  validation passed on merged [PR #10](https://github.com/vinaysaribala/poker-ai/pull/10).
  Repository quality passed on rerun after an initial unrelated web-test failure;
  no fix for that failure is claimed.
- **Contract/security checks:** `npm.cmd run check` in
  `contracts\typescript` and `python tools/check_docs.py` passed. The API
  dependency audit reported no vulnerable packages after pinning the patched
  `Microsoft.Bcl.Cryptography` dependency. The complete solution formatter
  still reports CRLF findings in untouched backend files; changed AUTH-02 C#
  files pass the targeted formatter check. `git diff --check` passed.
- **Remaining evidence:** Real provider metadata/JWKS retrieval, deployment
  configuration and production identity behavior are unverified.
  No cloud resource or deployment was made.

## AUTH-06 account management design

D148 approved full read-only access for participating Players and simplified
claims by verified email or verified mobile number with group owner approval.
**Status:** Complete for design. AUTH-02 and GRP-01 satisfied the prerequisites.
The [independent review](reviews/AUTH-06-review.md) resolved AUTH06-R01 through
R03 and verified AC-AUTH-06 for the claim flow and permission matrix.
TC-AUTH-06 passed all 14 design scenarios. The [design](auth-06-account-access-design.md)
records migration and regression follow-ups. [Learning notes](learning/AUTH-06-account-access-notes.md)
distinguish proof, membership and game authorization.

The merged [AUTH-03 local implementation](https://github.com/vinaysaribala/poker-ai/pull/23)
uses the previous access rules. AUTH-07 implements the local D148 changes.

## AUTH-04 local ownership transfer

**Status: In progress.** The opt-in Development-only synthetic transfer slice
requires an active registered member's explicit acceptance. The user approved
24-hour request expiry, cancellation by the current owner or still-authorized
initiator, and changing the previous owner to Player. PostgreSQL serializes
acceptance, rechecks current authorization and records the transition. Inactivity
does not initiate a transfer. See [local setup](local-development.md#auth-04-local-ownership-transfers)
and [learning notes](learning/AUTH-04-ownership-transfer.md).

- PostgreSQL group/realtime selection: `dotnet test
  backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release
  --no-restore --filter
  'FullyQualifiedName~GroupAuthorizationApiTests|FullyQualifiedName~RealtimeApiTests|FullyQualifiedName~Auth04Downgrade'`
  passed 26 tests. These include competing distinct recipients, same-request
  replay, decline, cancellation, the 24-hour boundary, eligibility changes,
  effective roles, fail-closed gates, realtime eviction and downgrade refusal.
  Full AC/TC and recovery are not claimed.
- In `web`, `npm run test` passed 124 tests, `npm run typecheck` passed, and
  `npm run test:e2e -- grp-01.spec.ts auth-03.spec.ts` passed four desktop/phone
  fixture tests. Follow-up `npm.cmd --prefix web run test:e2e -- grp-01.spec.ts`
  passed 4/4, including a two-session synthetic decline/acceptance journey.
  These do not prove a live identity-provider journey. `npm run
  lint` passed with two pre-existing warnings in unrelated files.
- The EF pending-model check, changed-file .NET formatter, generated contract
  check, documentation link check and `git diff --check` passed.
- [Independent revalidation](reviews/AUTH-04-review.md) passed 26 integration,
  17 component and 6 synthetic browser tests. AUTH04-R02 is verified for
  local UI coverage. AUTH04-R01 remains open for recovery.
- The application database migration has **not** been applied.
  Manual end-to-end acceptance, provider recovery-event detection,
  session revocation, safe notifications, recovery hold and multi-instance
  realtime behavior remain unverified. Hosted CI and production are unverified.

## AUTH-07 local runtime

**Status:** Complete locally on 2026-12-29. The [review record](reviews/AUTH-07-review.md)
resolves AUTH07-R01 through R07 and records the user's independent confirmation
that all manual cases passed. AC-AUTH-07 and TC-AUTH-07 passed for the local
synthetic scope. The
[runtime task](roadmap/implementation-backlog.md#auth-07--implement-owner-approved-claims-and-participating-game-access)
uses [synthetic contact verification](local-development.md#auth-07-synthetic-profile-claims).
On 2026-12-29, after verifying a local backup, applied
`20261229174958_Auth07ProfileClaims` and subsequently
`20261229213519_Auth07ClaimIssuanceKind` to the local `poker_ai` database.
Before the latter, a custom backup was restored in a disposable database and
key table counts matched. All 15 project migrations now match the local
history, and PostgreSQL confirms the claim classification column and three
protection triggers. Live delivery and hosted CI remain unverified.

- R01. Protected contacts, group codes, synthetic proofs and owner decisions
  are separate from membership invitations. Tests cover both channels, shared
  contacts, two groups, replay, denial, expiry, conflicting approvals and reads.
- R02. Realtime authorization checks participating games at delivery. Local
  tests cover access loss, reconnect and stale refreshes. A targeted removal
  invalidation and delayed-event regression were independently revalidated
  for successful delivery. R05 covers notification failure. Scale-out is unverified.
- R03. Updated the synthetic browser journeys for membership and claims. Pending
  expense retries require fresh write authorization. The pending key survives a
  transient failure and can be used again after permission returns.
- R04. The AUTH-07 downgrade now fails closed regardless of data state.
  Migration tests preserve historical upgrade and guard coverage using isolated
  databases. Independent revalidation verified the current rebuilt migration.
  Older migration binaries retain the unsafe downgrade and must not be used.
- R05. If an access-change notification fails, the server aborts the affected
  connection; if abort also fails, invalidation remains pending for outbox retry
  and protected delivery stays blocked. The web client clears protected state
  when live updates are interrupted. Independent revalidation resolved the
  reported failure. A disconnected client must reselect a group to synchronize.
- R06. Challenge issuance rows now have an immutable type; decision rows do not
  consume the six-challenge allowance. The forward migration backfills from
  request audit history and was applied to the local application database.
  Older API binaries must not be used for the corrected limit.
- R07. UX-02's signed-in browser scenarios use a connected realtime fixture,
  preserving production fail-closed behavior.
- Final checks passed. `dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 213/213 with dynamic loopback ports. Web typecheck and generated
  contract verification passed. `npm.cmd --prefix web run test -- --maxWorkers=2`
  passed 120/120 and `npm.cmd --prefix web run test:e2e -- --workers=2 --reporter=list`
  passed 34/34 with synthetic API fixtures. Earlier parallel runs had intermittent
  timeouts. Local build and lint passed with two lint warnings and a bundle size warning.
- Learning: verified contact proof, Owner approval, group membership and participation
  are separate authorization boundaries. A membership invitation or an old manager
  attestation must not substitute for contact proof. Synthetic local proof does not
  establish production delivery or provider readiness.
- Learning: removing a server subscription does not clear a browser cache.
  Revocation needs a delivered invalidation or a fail-closed disconnect; retry
  state must survive a notification failure until delivery or disconnection.
- Learning: a rate limit must count the same user action regardless of secret
  matching outcomes; counting internal decision records can reveal those outcomes.

## AUTH-03 local-only implementation evidence

- **Status:** In progress. AUTH-01, AUTH-02 and
  GRP-01 prerequisites were checked. The user explicitly approved local-only
  invitations/profile claims, synthetic captured email, no provider selection and
  disabled unverified sign-in-method linking. This does not complete AUTH-03.
- **Implemented:** Manager create/list/revoke, owner-only email approval policy,
  explicit recipient acceptance, separate account-bound email proof, membership
  approval/rejection and explicitly verified accountless-profile claims. Effective
  `ManageMembers` delegation is checked at each write. Membership alone never
  links history, and an existing profile link is never reassigned. Approval,
  membership/profile writes, audit and realtime invalidation commit together.
- **Local delivery:** Disabled by default and always disabled in Production.
  Development requires `Invitations__EnableLocalCapture=true`; only `.invalid`
  addresses are accepted. A protected database queue captures synthetic messages
  into the current OS user's local mailbox. Capture failure retains the message
  with retry metadata; UI says queued, never externally sent or delivered.
  See [local setup](local-development.md#auth-03-local-invitation-capture).
- **AC-AUTH-03, local evidence:** Expired, revoked and consumed invitation secrets,
  proof replay/wrong accounts, expired pending requests and rejected approvals
  fail closed. Shared links require approval; addressed email requires an
  independent synthetic mailbox challenge, plus manager approval if configured
  or a profile claim is requested. Returning revoked organizers rejoin only as
  players, with delegated rights cleared. All of this remains development-only.
- **TC-AUTH-03:** HTTP/PostgreSQL integration tests exercise replay,
  concurrent consumption, neutral invalid-token responses, proof/account isolation,
  profile collision atomicity, reauthorization, group/actor/challenge limits,
  disabled/Production behavior and capture failure/retry/success. Component
  tests cover explicit acceptance/proof, no fragment auto-redemption,
  account-switch isolation, manager verification and disabled delivery. The
  desktop/phone browser journey uses synthetic auth and intercepted API responses;
  it is not live provider or full-stack browser evidence.
- **Regression commands:** `dotnet test backend\Poker.slnx --no-restore --configuration Release`
  passed **185/185**. `npm.cmd --prefix web run test` passed **112/112**.
  `npm.cmd --prefix web run test:e2e -- --workers=4 --reporter=list` passed **34/34**.
  `npm.cmd --prefix web run test:e2e -- auth-03.spec.ts` passed **2/2**
  (desktop and phone). Web typecheck, lint and production build passed; lint
  retains two unrelated existing warnings and Vite retains its chunk-size warning.
  `npm.cmd --prefix contracts\typescript run check` passed against the regenerated
  [OpenAPI](../contracts/openapi/poker-api-v1.json) and TypeScript contracts.
- **Migration:** `20261227201604_Auth03LocalInvitations` adds the invitation,
  request and protected-email queue tables and email-approval policy.
  Disposable-database tests verify apply, empty rollback and refusal to discard
  invitation history.
  `dotnet tool run dotnet-ef migrations has-pending-model-changes --project .\backend\src\Poker.Infrastructure\Poker.Infrastructure.csproj --startup-project .\backend\src\Poker.Api\Poker.Api.csproj --configuration Release --no-build`
  reported no model changes. Changed C# files pass scoped
  `dotnet format backend\Poker.slnx --no-restore --verify-no-changes --include <changed C# paths>`.
  On 2026-12-27, at the user's request, the migration was applied to the local
  `poker_ai` application database; EF migration history showed no pending
  migrations afterward. No Azure database was targeted.
- **Documentation:** `python tools\check_docs.py` passed 95 files;
  `git diff --check` passed.
- **2026-12-30 local full-stack validation** on `feat/auth-03-full-stack-validation`.
  The [opt-in browser journey](local-development.md#auth-03-isolated-browser-test)
  passed with a desktop owner and mobile applicant using separate synthetic
  sessions, local Kestrel, PostgreSQL and isolated mailbox capture. The API
  denied group access before approval and rejected invitation replay.
  The game remained hidden after membership approval and contact proof.
  Owner approval of the profile then granted access.
  With `POKER_INVITATION_BROWSER=1`, `dotnet test backend/Poker.slnx -c Release --no-restore`
  passed, including 226/226 integration tests. From the repository root,
  `npm.cmd --prefix web run typecheck`,
  `npm.cmd --prefix web run test -- Invitations GroupSettings` (17/17),
  `npm.cmd --prefix web run test:e2e -- auth-03.spec.ts` (2/2 fixture tests)
  and `npm.cmd --prefix web run lint -- scripts/auth-03-browser.mjs` passed.
  No hosted CI or live provider tests were run for this change.
- **Remaining gates:** Select and validate a supported email provider, actual
  delivery/fallback and provider abuse controls; verify tenant/API identity
  capabilities and D147 recent-authentication/new-method/collision/recovery
  controls before enabling method linking. QR presentation, retention/deletion
  enforcement (including captured files) and live provider end-to-end evidence
  remain outstanding. Recovery/ownership and disputed reassignment remain
  AUTH-04/AUTH-05 scope. No tenant changes, real email or cloud provisioning.
- **Learning:** [AUTH-03 notes](learning/AUTH-03-local-invitations.md).
- **Review fixes:** The user approved AUTH03-R01, R02 and R03 and chose
  revocation/replacement rather than proof reissue. Profile approval now checks
  the reviewed ID and version, and policy writes check the group settings version.
  Recipient and manager guidance explains proof-expiry recovery.
  [Independent review](reviews/AUTH-03-review.md) closed R01–R03. The user
  verified the localhost two-account flow, the Membership only selection
  and restricted Reversals navigation. AUTH-03 remains in progress. The focused
  backend invitation/contract filter passed 24/24, including stale profile and
  policy conflicts and delayed-capture replacement. The focused
  `npm.cmd --prefix web run test -- --run src\pages\Invitations.test.tsx src\pages\GroupSettings.test.tsx`
  passed 11/11; the AUTH-03 desktop/phone browser journey passed 2/2.
  Web typecheck, lint (two existing warnings), TypeScript contract check,
  scoped C# formatting, documentation check and `git diff --check` passed.

## GRP-01 implementation evidence

- **Status:** Complete locally. AC-GRP-01 and TC-GRP-01 passed using automated
  checks, independent review and user-attested manual evidence.
- **Scope:** Server-backed group creation, membership-scoped settings reads,
  authorized settings changes and accountless profile administration, with
  generated contracts and a separate `/groups` web route. The user explicitly
  confirmed that active organizers may create and edit accountless profiles.
  Settings require `ChangeGroupSettings`; linked-profile edits, invitations,
  ownership transfer and game creation remain separate work.
- **Rules:** New groups start with USD 10 per 200 points and the submitted
  creator-device time zone. Supported currencies, amount precision and limits,
  positive even points, time-zone identifiers, archived writes and stale
  settings/profile versions are validated. A currency change requires an
  explicitly supplied amount; a synthetic existing game's currency, amount,
  time zone and UTC start remained unchanged after a settings update.
- **Automated checks:** `dotnet test .\backend\Poker.slnx -c Release --no-restore`
  passed 49/49. `npm.cmd --prefix .\web run typecheck`, `run lint`, `run test`
  and `run build` passed; web tests passed 63/63. The build reported a
  greater-than-500-kB chunk warning. The generated TypeScript contract check
  and EF pending-model check passed. New backend files passed targeted
  `dotnet format --verify-no-changes`.
- **Browser evidence:** The GRP-01 and UX-02 Playwright tests passed 10/10
  across desktop and phone projects against the existing local Vite server.
  Their GRP-01 journey uses synthetic identity and API responses; separate
  HTTP integration tests use synthetic JWTs and disposable databases.
  The user also confirmed a live authenticated browser-to-real-API journey:
  a delegated Organizer changed and reloaded a setting, and a distinct Player
  saw the updated value read-only. Memberships were seeded in disposable local
  PostgreSQL; no profile was linked. This manual result was user-attested, not
  independently observed by the reviewer.
- **DST follow-up:** The focused
  `dotnet test .\backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~PersistedGroupZoneAndUtcGameInstantsCoverDaylightSavingTransitions|FullyQualifiedName~GroupSettingsEnforceValidationPermissionsAndVersion"`
  passed 2/2. It round-trips four synthetic UTC instants and the persisted group
  zone around New York's 2026 spring and autumn transitions, and checks known
  local times and offsets using .NET `TimeZoneInfo`. It does not exercise a
  product display of game-local times; that display is not implemented yet.
- **Caveats:** The user-attested live journey is local, not production
  verification; invitations and profile linking were not tested. Game-local
  time display is not implemented, so its DST behavior remains unverified.
  Applying defaults to new games belongs to GAME-01. Hosted CI and production
  behavior have not been verified for GRP-01. See the [review](reviews/GRP-01-review.md)
  and [learning notes](learning/GRP-01-group-settings-notes.md).

## GAME-01 implementation evidence

- **Status:** Complete — local acceptance evidence verified. Hosted CI and
  production behavior were not verified and are not represented as complete.
- **Artifacts:** Immediate-game application contracts/service/store, authorized
  REST endpoints, EF lifecycle migration, OpenAPI/TypeScript contract and
  [learning notes](learning/GAME-01-immediate-game-notes.md), including the
  required lifecycle diagram and synthetic walkthrough.
- **Acceptance:** AC-GAME-01 and TC-GAME-01 passed locally. Integration tests
  cover valid and invalid transitions, role enforcement, scope isolation and
  settings snapshots. The synthetic browser journey covers create, roster,
  end and reload on desktop and phone.
- **Automated evidence:**
  - `dotnet test .\backend\Poker.slnx --configuration Release` — passed 50/50.
  - `npm run test` — passed 61/61.
  - `npm run test:e2e -- e2e/ux-02.spec.ts` — passed 12/12.
  - Web typecheck and production build passed; generated contract check passed;
    documentation checks passed for 75 files.
- **User-attested evidence:** The user confirmed the browser UI was connected to
  the local real API, used synthetic profiles, and verified roster and lifecycle
  state after refresh. This is recorded as user-attested, not independently
  observed.
- **Review:** The latest [review record](reviews/GAME-01-review.md) revalidated
  the acceptance criteria and records the user-attested real-API journey.
- **Caveats:** Hosted CI and production behavior remain unverified. All
  GAME-01-owned files now use UTF-8 without BOM and LF; the scoped formatter
  check passes. The solution-wide format check remains red on an untouched
  file, `backend/src/Poker.Api/Groups/GroupEndpoints.cs`.

## REAL-01 implementation evidence

- **Status:** Complete locally — AC-REAL-01 and TC-REAL-01 evidence is recorded
  below. The [independent review](reviews/REAL-01-review.md) closed REAL01-R01
  through REAL01-R04. Hosted CI, production behavior and NFR performance targets
  remain unverified.
- **Artifacts:** Authenticated SignalR hub and subscription coordination,
  transactional PostgreSQL outbox and migration, reconnecting web client,
  focused integration/unit tests, and [learning notes](learning/REAL-01-realtime-notes.md).
- **Acceptance:** Group/game subscriptions require active membership and
  resource scope. Minimal ID/version notifications are written with the
  corresponding database mutations; clients refetch authoritative REST state
  on changes and reconnect. Permission changes evict live subscriptions and
  deny stale reconnects. Initial REST loading does not depend on SignalR being
  available.
- **Automated evidence:**
  - `dotnet test backend\Poker.slnx --configuration Release` — passed 53/53.
    Integration coverage includes WebSocket authorization, cross-group denial,
    outbox delivery, missed-update resync, permission revocation, stale
    reconnect denial and concurrent updates.
  - `npm run test` — passed 63/63; `npm run typecheck` passed.
  - `npm run lint` passed with one existing `react(only-export-components)`
    warning in `ImmediateGame.tsx`.
  - `npm run build` passed; Vite reported a large-chunk advisory.
  - `npm run test:e2e` — passed 26/26, including the signed-in game lifecycle
    on desktop and phone. These browser tests use mocked REST/auth; the
    realtime API is not hosted by the E2E web server, so this is not live
    browser-to-API realtime evidence.
  - `contracts\typescript` `npm run check`, 22 documentation-tool tests and
    `python tools\check_docs.py` passed (76 files).
  - Scoped `dotnet format --verify-no-changes` passed for REAL-01-owned C#
    files. The solution-wide formatter check remains affected by untouched
    repository files with CRLF working-copy line endings.
- **Limits:** D142's in-process coordination is single-instance; scale-out,
  hosted operation and real-provider/browser testing remain deferred. Outbox
  delivery is at-least-once, so duplicate notifications are possible; event
  IDs/versions and REST resynchronization make them harmless to client state.
- **Approved review fixes:** Refreshes are ordered and game responses are
  merged by ID/version; stale access callbacks are scoped to their originating
  session; all affected subscriptions are removed from delivery tracking
  before transport cleanup. Cleanup failures are logged and do not interrupt
  the remaining evictions. `dotnet test backend\Poker.slnx -c Release
  --no-restore` passed 55/55; `npm --prefix web run test` passed 69/69.
  The scoped REAL-01 C# formatter check passed, including the two files
  identified in R04. `npx playwright test ux-02.spec.ts` passed 12/12 with
  mocked auth/REST and no running realtime API.
- **Completion revalidation:** From `backend\tests\Poker.Api.IntegrationTests`,
  `dotnet test -c Release --no-restore --filter
  'FullyQualifiedName~RealtimeApiTests|FullyQualifiedName~RealtimeSubscriptionCoordinatorTests'`
  passed 5/5. `npm --prefix web run test -- src/pages/ImmediateGame.test.tsx
  src/realtime/realtimeClient.test.ts` passed 8/8. Scoped `dotnet format
  --verify-no-changes --no-restore` passed for all 21 changed or new C# files.
- **User-attested live test:** On 2026-12-22, the user confirmed passing the
  synthetic-account journey: revoke a connected member, make another
  group/game change, verify zero subsequent protected events, reconnect and
  confirm access is denied. This was user-reported, not independently observed;
  no trace or scenario-level artifacts were provided.

## TXN-01 implementation evidence

- **Status:** Complete locally. The server-side transaction foundation,
  migration and synthetic end-to-end lost-response case passed completion
  revalidation. No financial product endpoint or settlement proposal is
  implemented by this task; hosted CI remains unverified.
- **Local evidence:** The synthetic PostgreSQL suite covers same-version races,
  scoped retry results and changed payloads, resource and membership
  reauthorization, player self-entry boundaries, upgrade of a legacy entry,
  and rollback on failure at each transaction write. It verifies one pending
  logical outbox record after a simulated lost response, not live delivery.
- **Checks:** `dotnet test .\backend\Poker.slnx -c Release --no-restore`
  passed 70/70; scoped C# format verification passed. `dotnet ef migrations
  has-pending-model-changes` reported none, and `python .\tools\check_docs.py`
  passed 78 files. PostgreSQL migration tests use disposable databases.
- **Local migration:** On 2026-12-22, EF applied
  `20261222202056_Txn01FinancialCommands` to the local `poker_ai` application
  database. Migration history, the command table, entry link, indexes and
  foreign key were verified. This is not production or hosted evidence.
- **Boundaries:** The game version is the future preview-invalidation token;
  later consumers must enforce it. The executor relies on trusted handlers for
  domain validation and resource reauthorization. No production migration,
  hosted CI, provider or cloud verification is claimed.
- **Approved review fixes:** TXN01-R01–R04 were addressed: new entries require
  an active game, unsupported reversals fail closed, group-version writes are
  included in failure injection, and the migration uses UTF-8 without BOM and
  LF. The targeted transaction suite passed 20/20. The combined transaction,
  game lifecycle and migration filter passed 47/47 using an isolated temporary
  PostgreSQL container; the application database was untouched. Scoped
  formatting passed for all 12 TXN-01 C# files. The
  [independent revalidation](reviews/TXN-01-review.md) resolved all four
  findings, with caveats.
- **Completion check:** `dotnet test .\backend\Poker.slnx -c Release
  --no-restore --filter 'FullyQualifiedName~FinancialCommandTransactionTests'`
  passed 20/20 against a disposable PostgreSQL database. Scoped formatting,
  EF model/migration consistency and the documentation check passed. The
  local test simulates a lost response at the executor boundary and verifies
  one pending outbox record; that check did not demonstrate the backlog's
  end-to-end case. On 2026-12-22, a further run of the same filtered command
  passed 20/20 using disposable databases on the local PostgreSQL instance.
- **Synthetic end-to-end evidence:** A test-only HTTP endpoint on loopback
  executes the real financial transaction, observes committed state from a
  separate database connection, then aborts the first response. An identical
  retry returns the stored result with one command, ledger entry, audit and
  logical outbox event. The real dispatcher delivers that event to an
  authenticated SignalR client; the production host does not expose the test
  endpoint. Against disposable PostgreSQL 16, `dotnet test .\backend\Poker.slnx
  -c Release --no-restore --filter
  'FullyQualifiedName~FinancialCommandEndToEndTests|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~RealtimeApiTests'`
  passed 24/24; an additional run of the final end-to-end test passed 1/1.
  The disposable container was removed. This is local test-harness evidence,
  not a product financial endpoint or hosted CI evidence.
- **Final completion revalidation:** `dotnet test .\backend\Poker.slnx
  -c Release --no-restore --filter
  'FullyQualifiedName~FinancialCommand|FullyQualifiedName~GameLifecycle|FullyQualifiedName~Db01MigrationTests|FullyQualifiedName~RealtimeApiTests'`
  passed 51/51 against a disposable PostgreSQL 16 container, which was
  removed. Scoped formatting passed for all 13 task C# files; EF reported no
  pending model changes; the documentation check passed 79 files. The
  [review record](reviews/TXN-01-review.md) records AC-TXN-01, TC-TXN-01 and
  the independently revalidated findings.
- **Downstream verification:** [LED-01](#led-01-implementation-evidence) passed
  the product command retry and realtime check locally. SET-05 still needs
  preview invalidation, stale confirmation rejection and preview regeneration.

## MNY-01 implementation evidence

- **Status:** In progress. The server-side exact conversion and signed
  largest-remainder calculation are implemented. TC-MNY-01's REC-01 USD/INR
  preview comparison remains mandatory and unverified. The roadmap now
  distinguishes the MNY-01 component-ready prerequisite from task completion;
  the component-ready gate passed independent revalidation.
- **Calculation:** Corrected points and expense net amounts must separately
  reconcile before conversion. Integer numerators preserve repeating ratios;
  mathematical floors and original join order determine remainder recipients.
  Final amounts are checked against the existing PostgreSQL minor-unit range.
  Expense splits and proportional point adjustments remain separate policies.
- **Checks:** `dotnet test .\backend\Poker.slnx -c Release --no-restore
  --filter 'FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~FinancialCommandTransactionTests'`
  passed 39/39 using a disposable PostgreSQL 16 container, which was removed.
  Tests include T14, repeating ratios, scales zero/two/three, overflow rollback,
  exact PostgreSQL boundary storage and synthetic .NET JSON round trips.
- **Approved R01/R02 fixes:** The same focused command passed 43/43 against
  disposable PostgreSQL 16, which was removed. Independent known-total
  component cases cover USD and INR; the test-only string DTO round-trips both
  signed storage boundaries through Node.js `BigInt` and JSON. Scoped C#
  formatting and the documentation check passed.
- **Component-ready revalidation:** The [independent review](reviews/MNY-01-review.md)
  resolved R01 and R02, passed AC-MNY-01 and the component gate, and reported
  43/43 focused and 99/99 full backend tests. A subsequent focused rerun passed
  43/43 against disposable PostgreSQL 16, which was removed. The gate can
  satisfy the MNY-01 prerequisite for dependent tasks; their other prerequisites
  still apply. Final completion remains blocked on TC-MNY-01's actual REC-01
  USD/INR preview comparisons.
- **Boundaries:** No production financial endpoint, settlement preview, audit
  consumer or production money DTO was added. The new JSON interoperability
  checks use a synthetic DTO; production browser interoperability and
  precision-safe production transport remain unverified. No hosted CI or
  production database behavior is claimed.

## LED-01 implementation evidence

2026-12-30. **Complete.** The [completion revalidation](reviews/LED-01-review.md)
confirms the independently reviewed component gate, T10 reversal/replay and
hosted PR checks. LED01-R01 through LED01-R05 are resolved for the reported
cases.
See [buy-in learning notes](learning/LED-01-buy-ins.md).

- AC-LED-01 / TC-LED-01 (T10 cap and T14 component checks) cover even ratios, exact half purchases,
  input limits, cap boundaries, authorization, settings lock, simultaneous
  writes and PostgreSQL precision including INR 0.005.
- TC-TXN-01 passed on the product endpoint. BuyInLostHttpResponseProducesOneDurableEffectAndOneRealtimeRefresh
  interrupted the HTTP response after commit, replayed the original request
  and verified a single command, ledger entry, audit and outbox event.
  An authorized SignalR client received the matching event and refreshed totals.
- `dotnet test backend/Poker.slnx -c Release --no-restore` passed 105/105 on
  disposable PostgreSQL. EF reported no pending model changes.
  `dotnet format backend/Poker.slnx --verify-no-changes --no-restore --include $files`
  passed for the 15 LED-01 C# files.
- `npm.cmd --prefix contracts/typescript run check` passed. In web,
  `npm.cmd run typecheck`, `npm.cmd run lint` and `npm.cmd run build` passed
  with Fast Refresh and bundle size warnings. One GroupSettings test failed
  on a full run. `npm.cmd run test -- --maxWorkers=3` passed 69/69.
- Against local Vite, `node node_modules/@playwright/test/cli.js test`
  passed 27/28 including both LED-01 simulated API browser cases. The
  desktop UX-03 regression failed once. Rerunning with
  `ux-03.spec.ts --project=desktop --workers=1` passed all four tests.

### Component-ready independent revalidation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~BuyIn|FullyQualifiedName~SettlementMoneyTests|FullyQualifiedName~GameLifecycleApiTests|FullyQualifiedName~GroupSubscriptionsDeliverChangesAndRevokeLiveAndReconnectAccess'`
  passed 28/28 against disposable PostgreSQL 16, removed afterward.
- From `web`, `node .\node_modules\@playwright\test\cli.js test
  led-01.spec.ts --workers=1` passed 2/2 on desktop and phone, including tab
  closure, recovery with the same idempotency key and payload, denied retry
  and eventual confirmation.
- `npm.cmd --prefix .\web run typecheck` passed;
  `npm.cmd --prefix .\web run test -- --maxWorkers=3` passed 70/70;
  `npm.cmd --prefix .\contracts\typescript run check` passed.
- `python tools\check_docs.py` passed (83 files), and `git diff --check`
  reported no whitespace errors. The complete backend suite, hosted CI and
  production behavior were not rerun.
- **Gate at that time:** Local buy-in rules, precision, persistence, authorization,
  concurrency/idempotency, retry recovery and realtime refresh are independently
  verified. LED-02 and LED-03 could use this prerequisite. T10 reversal/replay
  was then unverified, so LED-01 was not yet complete.

## LED-02 implementation evidence

- **Status:** In progress. Return commands accept exact whole points or buy-in
  units that convert to whole points. Whole points are authoritative; explicit
  zero is stored as a return entry. Returns are not limited by purchases or
  total game issuance. The D085 cumulative per-player limit is enforced. The
  return read model distinguishes no entry from an explicitly recorded zero,
  and the UI requires deliberate input rather than defaulting to zero. Drafts
  are cleared on participant changes and after successful recording.
- **API and persistence:** `GET` returns authorized participant return totals;
  each total carries `hasRecordedReturn`, so zero points do not imply an
  explicit zero entry.
  `POST` applies the current version and idempotency key through the shared
  financial command transaction. Ledger, audit, game version and realtime
  outbox changes commit atomically. The pre-existing `Return` entry type
  required no migration.
- **Verification:** `dotnet build .\backend\Poker.slnx -c Release --no-restore`
  succeeded with 0 warnings and 0 errors. `dotnet test
  .\backend\Poker.slnx -c Release --no-restore --filter
  'FullyQualifiedName~Return|FullyQualifiedName~ApiContractTests'` passed 24/24
  against disposable PostgreSQL 16, removed afterward. Coverage includes 850
  returned against 400 issued to a participant, 1,700 returned against 1,500
  issued game-wide, exact/inexact conversion, zero, numeric limits, access
  scope, duplicate replay, competing versions and finalization blocked until
  settlement.
- The `ReturnsPanel` tests verify approximate display, rejection of
  fractional-point unit input, exact unit conversion, missing-versus-zero
  display after reload, explicit zero, draft clearing in both input modes,
  participant removal and retry recovery after a remount. `npm.cmd --prefix
  .\web run typecheck` passed and all 76 web tests passed. Web lint passed with
  the existing ImmediateGame Fast Refresh warning. Contract regeneration and `npm.cmd --prefix
  .\contracts\typescript run check` passed.
- **Approved finding fixes:** LED02-R01 and LED02-R02 were explicitly
  approved. The GET contract now includes return-presence state; selection
  changes and successful saves clear draft amounts. Focused UI checks passed
  6/6 after the final edit.
- **Historical outstanding evidence:** At this point T10 reversal/replay,
  hosted CI and production behavior had not been verified.

### LED-02 component-ready gate evidence

- Independent revalidation passed the component gate for downstream LED-03
  work: exact/inexact conversions, explicit-zero presence, D085 cumulative
  limits, returns exceeding purchases/issuance, atomic persistence,
  authorization, idempotency/concurrency and UI draft isolation are covered
  by the focused and full local checks above.
- The full backend suite passed 113/113 against disposable PostgreSQL 16;
  web tests passed 76/76 and browser E2E passed 28/28. Hosted Repository
  quality and Terraform plan-only checks passed on PR #16 before this
  documentation-only sequencing update.
- LED02-R03 is resolved by the [review follow-up](reviews/LED-02-review.md).
  T10 reversal/replay and hosted checks subsequently passed. Final LED-02
  acceptance remains pending hosted CI of the new exact excess-return test and
  the actual reconciliation-based settlement gate.

### 2026-12-30 exact excess-return test

- The PostgreSQL-backed test now checks both the earlier 2,550-return case and
  the exact 1,700 returned against 1,500 issued, including Alice's 850 returned
  against 400 issued. It asserts the persisted entry totals and the return
  ledger. The focused case passed 2/2; `dotnet test backend\Poker.slnx -c Release
  --no-restore --filter 'FullyQualifiedName~Return'` passed 29/29 with no skips.
- Learning: a valid individual excess return does not prove the required
  game-wide total. Check both persisted aggregates independently.
- This is local implementation evidence for the two-player numeric case, not
  the complete Game 01 scenario or settlement verification. The
  [independent review](reviews/LED-02-review.md) verified the numeric case;
  hosted CI for the new test remains outstanding.

### 2026-12-30 LED02-R04 dependency correction

- With user approval, ADJ-01 and SET-01 now require the independently reviewed
  LED-02 component rather than LED-02 completion. Their other prerequisites
  remain unchanged. This does not waive LED-02 settlement acceptance.
- REC-01 still requires completed LED-03 and EXP-02. Their documented
  downstream integrated evidence remains a separate sequencing blocker;
  the direct LED-02 edge correction alone does not establish a complete path.

## LED-03 local reversal acceptance

### 2026-12-30 local regression

- T10 verified 9.5 of 10, rejection of +1, acceptance of +0.5, reversal,
  rejection of 0.333 returned units at 200 points per unit, and reuse of +0.5.
  Replaying the reversal then returned the original reversal ID and version.
  A further +0.5 failed with the total still at 2,000 points and version 6.
  Learning: replay after reuse tests whether a delayed retry can incorrectly
  free capacity a second time. The receipt describes the earlier operation,
  while the current ledger proves what the player holds now.
- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 237/237. After making payer order explicit and adding the exact 0.333
  case, the same command with
  `--filter 'FullyQualifiedName~Reversal|FullyQualifiedName~LinkedAdjustmentReverses|FullyQualifiedName~ReversedPurchase|FullyQualifiedName~ReversesPurchase|FullyQualifiedName~InvitationBrowser'`
  passed 26/26. Neither run skipped tests.
- `npm.cmd --prefix web run test -- ReversalsPanel ExpensesPanel ImmediateGame`
  passed 28/28 and `npm.cmd --prefix web run test` passed 124/124.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix web run lint -- scripts/auth-03-browser.mjs`,
  `node --check web/scripts/auth-03-browser.mjs` and `git diff --check` passed.
- Chromium with synthetic identities and the local API verified that an approved
  participating Player can see a historical reversal on mobile. The UI offered
  no reversal button. A direct reversal of an active replacement purchase was
  denied and the owner's complete reversal ledger stayed unchanged.
- G02 credits and T13 signed adjustments were seeded to check that reversal
  preserves original amounts. G04 returns of 320 and 220 and the T12 return of
  350 were tested separately with a linked −10 and an independent adjustment.
  G03's ninth participant paid 60.01 across ten participants. T11 split 1.00
  into 34/33/33 cents. Both expenses disappeared from active reads after reversal
  and replay. These checks exercise individual ledger operations.
- Full scenario acceptance remains open for integrated participant removal,
  rejoin, adjustment previews, draft invalidation and settlement including G05
  consolidation. Hosted CI for these changes remains outstanding. LED03-R08
  was independently revalidated and closed for the reported UI defect in the
  review record; controlled-response evidence does not establish live backend
  behavior.

### 2026-12-27 organizer checks

- On 2026-12-27 the organizer reported 10 passing browser checks, including
  reason validation, purchase reversal and repurchase, persistence, missing
  return restoration, expense reversal and a two-tab attempt. The second
  account could not access the game. Linked-player authorization remains
  unverified in the browser pending AUTH-03.
- Learning: compensation preserves the original entry but requires readers
  to exclude reversed entries. A fresh ledger can still show a stale success
  message. Check the receipt version and ledger contents separately.

- LED03-R08 (2026-12-27) — The organizer observed a stale expense after
  reversal until browser reload. The expense panel now refreshes from the
  confirmed reversal version independently of the game refresh. New expense
  entry waits for matching game data. A later game version also clears the
  stale recording confirmation. Focused web tests passed 18/18 and
  typecheck passed. The organizer confirmed in the browser that the expense
  and recording confirmation disappeared without a reload after reversal.

- Accepted with caveats: the local purchase reversal path passes compensation,
  reason capture, immutable history, same-key replay, concurrency and rollback
  guard evidence. Automated return, linked/unrelated adjustment, expense,
  T10 cap reuse and D100 settings evidence now passes locally. The full backend
  suite passed 161/161 and the web suite passed 94/94 on 2026-12-27.
- At that point full G02–G05 and T10–T13 integration, hosted CI and
  linked-player browser acceptance were outstanding.

### Approved LED-01 fixes, 2026-12-24

- LED01-R01. A two-participant game with a purchase rejects end with a
  settlement validation error. State, end time and version remain unchanged.
  `dotnet test backend/Poker.slnx -c Release --no-restore` passed 105/105
  against disposable PostgreSQL.
- LED01-R02 and LED01-R03. With mocked profiles returning 403, a direct
  player submitted a purchase, lost the response, changed games, switched
  accounts and reloaded. The original account recovered the same key and
  body even after a denied retry. Confirmation cleared the pending command.
  In web against local Vite, `node node_modules/@playwright/test/cli.js test --workers=2`
  passed 28/28. `npm.cmd run test -- --maxWorkers=3` passed 69/69.
  `npm.cmd run typecheck` and `npm.cmd run lint` passed with the existing
  ImmediateGame Fast Refresh warning.

### LED01-R04 and LED01-R05 local regression evidence

- R04. PostgreSQL-backed HTTP tests check an empty list and 404 detail
  and ledger before joining, own-only rows after joining, and both rows
  for owner and organizer. The realtime fixture now checks denial before
  joining and subscription after joining. The UI test removes stale rows
  and games on refresh. `dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 105/105 on disposable PostgreSQL.
- R05. In web, `node node_modules/@playwright/test/cli.js test --workers=2`
  passed 28/28 against local Vite. Desktop and phone simulated a lost
  response, account switch, tab closure, fresh tab, denied retry and
  eventual confirmation with identical key and body. Browser API responses
  were mocked. The separate server test verifies one persisted effect.
- `npm.cmd --prefix web run typecheck` and `npm.cmd --prefix web run lint`
  passed with the existing Fast Refresh warning. Five web tests failed
  during concurrent browser execution. Running
  `npm.cmd --prefix web run test -- --maxWorkers=3` alone passed 70/70.

## EXP-01 implementation evidence

- **Status:** In progress; component-ready for PART-01 and EXP-02. The
  [independent revalidation](reviews/EXP-01-review.md) resolved EXP01-R01
  and EXP01-R02 and found the local component ready with caveats. The PART-01
  component gate has also passed independent review. Final EXP-01 acceptance
  requires the outstanding integrated T11/T14 evidence and hosted CI.
- **Behavior:** The server uses the game currency, validates an exact positive
  amount under D085/D087, includes the payer once, and stores the contributor
  shares in original joining order. At the EXP-01 checkpoint the editor recorded
  explicit selections only; EXP-02 now adds game defaults, custom splits,
  deterministic remainder allocation and persisted shares. Editing/removing
  existing expenses and participant-transition application remain downstream.
  Optional free-text category is limited to 64 characters; description and note
  are limited to 200 and 500 characters. The UI warns against sensitive notes
  and retains retry details in browser storage until resolved.
- **Atomicity and security:** Expense writes use the existing authorization,
  game-version, idempotency, ledger, audit and realtime outbox transaction.
  The database migration protects contributor/game links and refuses a
  downgrade that would discard expense data. Participants referenced by an
  expense cannot be deleted by the earlier immediate-game removal operation.
- **Checks:** Full local backend regression passed 132/132; the focused
  expense/transaction filter passed 54/54. Full web unit tests passed 80/80;
  desktop/phone Playwright passed 30/30 before the last access-error change;
  the expense browser test then passed 2/2, with requests mocked. Typecheck, lint,
  production build, contract check, EF model check and scoped C# format
  passed. The existing Fast Refresh and bundle-size advisories remain.
  The browser run also emitted existing mocked-realtime proxy and MUI
  warnings. Tests used synthetic data and temporary databases on the existing
  local PostgreSQL service; no hosted behavior was tested.
- **Acceptance detail:** AC-EXP-01 payer inclusion and invalid input are covered
  locally, including a T11 input of 100 cents and three contributors.
  EXP-02 now verifies 34/33/33, default recalculation with custom overrides
  preserved, and an expense-share-to-T14 settlement-rounding path. Participant
  removal/rejoin application remains unverified until REC-01. The independent
  revalidation reported 135/135 backend tests, 82/82 web unit tests and 2/2
  mocked browser tests; its separate roster probe also passed. See the
  [learning note](learning/EXP-01-expense-recording.md).

## EXP-02 implementation evidence

- **Status:** Component-ready, in progress. EXP-01 and PART-01 met their
  component gates. [Independent revalidation](reviews/EXP-02-review.md)
  closed EXP02-R01 through R04. The organizer verified cross-tab clearing,
  custom splits and removal after clearing defaults. Existing downstream
  prerequisites remain unchanged.
- **Behavior:** The domain service allocates integer minor units by original
  joining order, includes the payer once, and rejects invalid identities or
  amounts. The server persists each contributor's share and whether the expense
  follows game defaults. New games start with empty defaults; an organizer may
  save defaults or record a custom split. Default changes are versioned and
  idempotent, recalculate default-linked expenses atomically, preserve custom
  snapshots, record an audit fingerprint and advance the realtime version.
  Client-supplied shares are not accepted. EXP-01 expenses are migrated as
  explicit overrides with deterministic share backfill.
- **Local checks:** The full backend suite passed 170/170 against isolated
  temporary PostgreSQL databases. The focused EXP-02/API/migration filter passed
  26/26, including the 100-cent T11 allocation, defaults-versus-override
  recalculation, legacy idempotency fingerprint replay, and backfill from an
  EXP-01 schema. The checked OpenAPI snapshot test passed 1/1. All web unit tests
  passed 102/102. The expense editor passed 14/14. Playwright passed 32/32
  before the final refresh fix and 4/4 targeted cases afterward. Web lint, typecheck,
  production build, and the TypeScript contract check passed. The build retained
  the existing large-bundle advisory. `git diff --check` passed.
- **Acceptance boundaries:** AC-EXP-02 exact reconciliation, payer-once and
  joining-order behavior are covered by property/boundary tests and API
  persistence assertions. The expense allocation is exercised through T14's
  signed rounding case. Full G02–G05 simulation parity, participant removal and
  rejoin application remain unverified; REC-01 owns atomic participant
  transitions. The local review excludes hosted CI. The new migration was exercised on
  temporary test databases, not applied to the shared local database.
- **Learning:** See [EXP-02 learning notes](learning/EXP-02-expense-allocation.md).

### PART-01 sequencing gate

The [independent follow-up](reviews/PART-01-review.md) passed the PART-01
component-ready prerequisite with caveats for EXP-02, LED-03, ADJ-01 and
REC-01, subject to their other prerequisites. Final PART-01 acceptance retains
its REC-01 atomic-application and other test evidence.

### PART-01 planning evidence

- **Status:** In progress, component-ready with caveats. The
  [independent review](reviews/PART-01-review.md) identified PART01-R01 and
  PART01-R02; the independent follow-up resolved both.
  The read-only planner identifies transition effects, payer expense reversals,
  nonpayer redistribution inputs and draft instruction cancellations. It does
  not execute them. Plans require a current game version and applicable
  permissions; REC-01 must reauthorize and revalidate before applying a plan.
- **Provenance:** New roster entries are active, new returns require an explicit
  purpose, and adjustment linkage has an explicit nullable classification.
  Historical unknowns are not inferred. Legacy return retries preserve their
  original idempotency fingerprint. An early-departure return records intent
  but does not change lifecycle state; no production transition writer currently
  changes a participant to away. Rejoin planning requires verified away state,
  return purpose and adjustment linkage. Any reversal history currently blocks
  planning until a verified LED-03 reversal contract exists.
- **Finding corrections:** A fresh return without a purpose fails inside the
  financial transaction without effects; a seeded historical receipt without
  purpose can still be retried unchanged. The game UI can request read-only
  transition previews, show reversal and cancellation impacts, and discard
  stale results. It does not apply the transition.
- **Correction checks:** `dotnet test backend\Poker.slnx -c Release --no-restore`
  passed 151/151 using temporary databases. `npm.cmd --prefix web run test --
  --maxWorkers=1` passed 89/89. Focused return/foundation tests passed 24/24;
  focused preview/game tests passed 13/13. Web typecheck, lint and build passed;
  lint retains an existing Fast Refresh warning, and build warns about bundle size.
- **Component gate recheck:** Focused transition, permission, provenance and
  foundation tests passed 14/14; preview and game integration tests passed
  13/13. The independent follow-up also reports backend 151/151, web 89/89
  and mocked Chromium checks at desktop and mobile widths.
- **Local checks:** The focused planner, provenance and foundation tests passed
  15/15; the full backend suite passed 150/150 against uniquely named temporary
  PostgreSQL databases. Web tests passed 83/83; typecheck, production build,
  contract generation/check, EF pending-model check and scoped C# format check
  passed. The repository-wide `dotnet format --verify-no-changes` failed on
  existing Windows line endings and encoding in the earlier EXP-01 and PART-01
  foundation migrations; those files were not reformatted. Web lint passed
  with an existing Fast Refresh warning; the build warned about a large bundle.
  No shared database migration was applied.
- **Acceptance boundaries:** Local tests cover representative transitions,
  expense impacts, permissions, stale versions, unknown provenance and no-write
  behavior; they do not establish full AC-PART-01 or final acceptance.
  T11 allocation/removal application, T12 replay and atomic application, T13
  adjustment confirmation, full G02–G05 simulations and hosted CI remain
  unverified. Expense defaults and overrides belong to EXP-02; reversals and
  atomic transition application belong to LED-03 and REC-01.
- **Database:** Both PART-01 migrations remain unapplied to the shared local
  database. The updated model requires them before use there; application needs
  separate approval. Downgrade guards protect classified or linked history.
- **Learning:** See [PART-01 learning notes](learning/PART-01-transition-planning.md).

## ADJ-01 manual slice evidence

- **Status:** In progress. LED-02 and PART-01 independently met their
  component-ready prerequisites. The user approved a manual-only slice and
  explicitly chose organizer-selected independent or return-linked provenance.
- **Implementation:** The server derives signed whole-point adjustments from
  the current discrepancy, enforces participant break-even and nonnegative
  return limits, requires reason, permission, explicit provenance and current
  version, and persists the adjustment, audit and outbox atomically. The
  organizer view shows original, active-adjustment and corrected poker points.
  Return-linked reversals also reverse linked adjustments; independent
  adjustments remain, with negative adjusted-return reversals rejected.
- **Local checks:** Financial, transaction, reversal and API contract tests:
  `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~FinancialCommandEndToEndTests|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~AdjustmentRulesTests|FullyQualifiedName~ApiContractTests'`
  passed 133, with one unrelated opt-in invitation browser test skipped.
  The separately added `ManualAdjustmentReasonPreventsDestructiveMigrationRollback`
  test passed 1/1 against a disposable database.
  `npm.cmd --prefix web run test -- --maxWorkers=1` passed 127; web build and
  TypeScript contract check passed. `python tools\check_docs.py` passed 103
  files. Web lint passed with existing warnings in the reversal and game panels;
  the build retained the large-chunk warning. Formatting verification passed
  for the new C# files; a wider check also reported pre-existing Windows line
  endings in existing files, which were not reformatted.
  EF pending-model verification passed after correcting the initial command's
  unsupported `-c` option to `--configuration Release`.
- **Review fixes, local evidence:** ADJ01-R01 drafts are bound to participant
  and reviewed version; participant changes, refreshed direction/version and
  409 clear unsent values, while uncertain retries retain their original
  payload and key. ADJ01-R02 uses game-participation authorization for reads
  and exposes the read-only history to participating Players.
  `npm.cmd --prefix web run test -- --maxWorkers=1 src/pages/AdjustmentsPanel.test.tsx src/pages/ImmediateGame.test.tsx`
  passed 15 tests; the full web suite passed 130, and web typecheck passed.
  The financial regression filter
  `FullyQualifiedName~FinancialCommandEndToEndTests|FullyQualifiedName~AdjustmentRulesTests|FullyQualifiedName~ReturnRulesTests`
  passed 102 with one unrelated opt-in browser test skipped. Player tests
  cover history, denied writes, other games/groups, unlink and revocation.
  Targeted web lint passed with the existing Fast Refresh warning. The fixes
  passed [independent revalidation](reviews/ADJ-01-review.md); hosted CI
  remains unverified.
- **Acceptance boundary:** AC-ADJ-01 is partially evidenced by local
  original/corrected and reversal tests, not by integrated historical
  reporting. TC-ADJ-01 has manual T13 sign/cap and linked-reversal coverage,
  but not the complete T12–T13 journeys. Downstream settlement/statistics, full-stack browser acceptance,
  full acceptance review and hosted CI remain unverified. The card's
  full preview-confirmation acceptance remains required; no acceptance requirement
  has been waived. The manual component gate passed independent revalidation
  with caveats.
- **ADJ01-R03 dependency correction:** With user approval, ADJ-02 now requires
  the independently reviewed ADJ-01 manual component rather than completed
  ADJ-01, while retaining LED-01 and all other dependency edges. The manual
  gate passed independent revalidation with caveats. ADJ-01 still requires
  independently reviewed preview confirmation and its remaining acceptance
  evidence before completion. The confirmation subsequently passed independent
  local revalidation with caveats; remaining acceptance is still outstanding.
- **ADJ01-R04 local fix:** Auto Adjust replay now stores shared receipt
  metadata once and uses dedicated overflow storage when necessary, without
  changing the response or the ordinary command-result size limit. Existing
  full-format receipts remain replayable. The migration rejects downgrades
  that would discard overflow replay data. Disposable-PostgreSQL tests covered
  30 and 201 players, a 500-character non-ASCII reason, exact retry, a
  changed-payload conflict, one audit/outbox effect and downgrade protection.
  `dotnet test backend\Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Confirm|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 92 tests. The focused adjustment web suite passed 13 tests; lint and
  typecheck passed. [Independent revalidation](reviews/ADJ-01-review.md)
  resolved R04; hosted CI and full ADJ-01 acceptance remain outstanding.
- **ADJ01-R05 local fix:** New protected preview tokens contain a fixed-size
  fingerprint of the complete ordered preview and are capped at 1,024
  characters. Confirmation recomputes the fingerprint under the financial
  transaction; actor, group, game and version remain bound. Legacy v1 tokens
  retain their original size limit and can be retried. Disposable-PostgreSQL
  HTTP tests passed for 30, 201 and 1,000 players, including 999 nonzero
  adjustments, exact retries, altered previews and invalid or wrong-scope
  tokens. `dotnet test backend\Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Confirm|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~Reversal|FullyQualifiedName~ApiContract'`
  passed 100 tests. The focused web suite passed 13 tests; typecheck, generated
  contract check and scoped formatting passed. [Independent revalidation](reviews/ADJ-01-review.md)
  resolved R05 with caveats; hosted CI and full acceptance remain outstanding.
- **ADJ01-R06 and R07 local fixes:** An authorized exact retry can replay a
  committed Auto Adjust receipt when its proof is unreadable, while new writes
  still require a valid proof. The UI preserves uncertain requests after
  subsequent rejected retries. The game-section browser fixture now returns
  an adjustment ledger. Disposable-PostgreSQL tests covered a lost response,
  unreadable proof, rollback, exact replay, changed payload, actor and revoked
  access. The adjustment/transaction/reversal/API regression filter passed
  104/104; web tests passed 141/141, typecheck passed and lint passed with
  existing warnings. The responsive game-section check passed 2/2, and
  `npm.cmd --prefix web run test:e2e -- led-01.spec.ts exp-01.spec.ts ux-02.spec.ts ux-04.spec.ts --workers=3`
  passed 18/18, including the other affected game-page fixtures. Independent
  revalidation subsequently resolved R06 and R07; the later R08 finding and
  its resolution are recorded below. These fixes do not complete ADJ-01 or
  establish hosted CI. Production C# formatting
  passed; the integration test file's formatting check reported existing
  whitespace outside the new test and was not corrected here. After the
  previously recorded setup failures, independent revalidation passed the
  full backend suite.
- **ADJ01-R08 local fix:** Authorized exact retries still replay committed
  receipts. A distinct stale-uncommitted problem is returned only after key
  checks establish that the actor's command is absent and the game version
  has advanced. The UI clears only that saved retry and blocks new work if the
  game refresh fails. Disposable-PostgreSQL tests covered lost committed and
  rolled-back responses, unreadable proofs, changed and legacy keys, revoked
  access, concurrent writes and a delayed original request. The focused
  adjustment/transaction/reversal/API filter passed 104/104. The web suite
  passed 145/145 with one worker; desktop and phone browser reload scenarios
  passed 4/4. Web typecheck, lint (two existing warnings), contract and
  documentation checks passed. Endpoint formatting passed; scoped checks on
  tracked C# files reported existing CRLF line endings against the LF
  configuration. [Independent revalidation](reviews/ADJ-01-review.md#2026-12-31--independent-r08-revalidation)
  resolved R08 and passed 289/289 backend tests; it does not complete ADJ-01
  or establish hosted CI.
- **Merge-preparation checks, 2026-12-31:** With the invitation browser test
  enabled, `dotnet test backend\Poker.slnx -c Release --no-restore` passed
  289/289. `npm.cmd --prefix web run test -- --maxWorkers=1` passed 145/145,
  and `npm.cmd --prefix web run test:e2e -- --workers=1` passed 40/40 using
  synthetic browser fixtures. The web build, lint, generated TypeScript
  contract check, live OpenAPI snapshot test and documentation checks passed.
  The build retained its large-chunk warning, lint retained two existing
  warnings, and the browser suite logged a select-value warning. EF reported
  no pending model changes; migration tests exercised downgrade protection in
  disposable databases. These checks do not establish hosted CI or complete
  the remaining acceptance criteria.
- **Auto Adjust confirmation, local evidence:** Confirmation requires an
  actor-bound protected preview, reason and explicit independent or
  return-linked provenance for every affected participant. The server
  recalculates and validates the reviewed proposal under the financial command
  transaction; all entries, audit and outbox commit together. Local tests
  cover the T13 deductions and mirrored credits, stale and altered previews,
  permission loss, retry, concurrency, failed-batch rollback and linked-return
  reversal. `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~FinancialCommandEndToEndTests|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~AdjustmentRulesTests|FullyQualifiedName~AutoAdjustmentTests|FullyQualifiedName~ApiContractTests'`
  passed 147 tests with one unrelated opt-in browser test skipped. The web
  suite passed 135 tests, including confirmation and exact retry; a subsequent
  focused run passed 21 tests, including the added stale-confirmation case.
  The final focused backend confirmation run passed six tests. Scoped .NET
  formatting, web build, typecheck and targeted lint passed. Contract
  generation/check and snapshot parity passed; documentation checks passed
  106 files. The build retained
  its large-chunk warning. Independent confirmation revalidation resolved R05
  with caveats. Hosted CI, data-protection key
  availability and multi-instance behavior remain unverified.
- **Database:** Both adjustment migrations were exercised on disposable test
  databases, not applied to the shared local database. Their downgrades reject
  loss of stored reasons or overflow replay data.
- **Learning:** See [ADJ-01 learning notes](learning/ADJ-01-manual-adjustments.md).

## ADJ-02 preview evidence

- **Status:** In progress. LED-01 is complete and the ADJ-01 manual component
  passed independent revalidation with caveats. Preview is read-only and
  version-bound; confirmation is implemented locally under ADJ-01.
- **Implementation:** The server weights corrected poker results before
  expenses, uses exact integer proportional shares, awards remaining whole
  points by fractional remainder and original joining order, and returns
  proposed and projected results. Permission and explicit returns are required.
  The web view labels the proposal unrecorded and discards stale displays.
- **Local checks:** `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~FinancialCommandEndToEndTests|FullyQualifiedName~AdjustmentRulesTests|FullyQualifiedName~AutoAdjustmentTests|FullyQualifiedName~ApiContractTests'`
  passed 116 tests with one unrelated opt-in browser test skipped. Preview
  tests include T13 deductions and credits after manual corrections, tie
  ordering, no-write checks, permissions, missing returns and 14,641 small
  four-player vectors. The web suite passed 133 tests, including stale preview
  and late-response cases; web build, targeted lint and typecheck passed.
  Contract generation/check and the live OpenAPI snapshot test passed.
  `python tools\check_docs.py` passed 105 files. The web build reported its
  existing large-chunk warning. Formatting verification passed for the three
  implementation files; the wider check also reported pre-existing formatting
  in the ADJ-01 test setup, which was left unchanged.
- **Acceptance boundary:** The preview passed [independent review](reviews/ADJ-02-review.md)
  with caveats. Integrated T12–T13 and hosted CI remain unverified; ADJ-02 is
  not complete.
- **Learning:** See [ADJ-02 learning notes](learning/ADJ-02-auto-adjust-preview.md).

## ADJ-03 dependency readiness

- **Approved dependency correction:** ADJ-03 may use the independently reviewed
  ADJ-01 adjustment and ADJ-02 preview component-ready gates rather than
  requiring both tasks to be complete. The [ADJ-01 manual and confirmation
  reviews](reviews/ADJ-01-review.md) and [ADJ-02 preview review](reviews/ADJ-02-review.md)
  support these gates with caveats; the revised preview proof was also reviewed
  in the ADJ01-R05 revalidation. The subsequent independent R08 revalidation
  restored reliance on the safe-retry gate. See the [backlog](roadmap/implementation-backlog.md#adj-03--implement-adjustment-reversal-and-downstream-invalidation)
  and [dependency register](roadmap/task-dependencies.md).
- **Boundary:** ADJ-01 and ADJ-02 remain in progress. Integrated T12–T13,
  downstream reporting and settlement evidence, hosted CI and other remaining
  acceptance are not waived. ADJ-01 and ADJ-02 completion dependencies,
  including those for SET-01 and REP-01, are unchanged. A separate downstream
  cycle remains: SET-01 requires completed ADJ-01, while ADJ-01's integrated
  reporting evidence requires REP-01, whose
  prerequisites lead through HIST-01, SET-05 and SET-04 back to SET-01. This
  correction does not change that edge. ADJ-03 implementation was subsequently
  authorized and is recorded below.

## ADJ-03 local reversal evidence

- **Status:** In progress. On 2027-01-01 the user accepted the component level
  with caveats. The [independent revalidation](reviews/ADJ-03-review.md#revalidation--2026-12-31)
  resolved ADJ03-R01–R04 locally and found AC-ADJ-03 passed locally. Full
  integrated T12–T13 with REC-01, stale settlement with SET-05, reporting
  with REP-01 at M3 and final acceptance remain outstanding. Hosted PR
  checks passed for implementation commit `b83e1c4`; later changes still
  require their own hosted checks.
  The separately approved dependency correction below does not authorize
  another task.
- **Implementation:** An organizer with adjustment permission can reverse
  another organizer's adjustment without transaction-reversal permission.
  Other transaction and linked-return permissions remain enforced. The
  original entry, reason and reversal actor remain visible; an atomic
  compensation advances the game version once, records audit and outbox, and
  cancels draft proposals without deleting their manual instructions. A
  finalized game requires reopening before a new reversal.
- **Retry safety:** The actor/group/game-scoped web retry preserves the same
  request and key after an uncertain outcome. Cross-tab attempts are
  serialized. Committed retries recover their receipt; only the explicitly
  typed stale-uncommitted outcome safely clears an uncertain request. A
  failed refresh blocks new reversal writes.
- **Local checks:** `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Reversal|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~ApiContractTests'`
  passed 94 tests, including adjustment-only authorization, another
  organizer's entry, linked-return permissions, audit/outbox, stale previews,
  finalized state, concurrent commands and delayed or lost responses. These
  focused cases do not constitute complete T12–T13 journeys.
  `npm.cmd --prefix web run test` passed 149 tests, including a cross-tab
  retry regression; `npm.cmd --prefix web run test:e2e -- adj-03.spec.ts`
  passed desktop and phone browser tests with synthetic mocked API responses.
  Web build, typecheck, lint, generated contract check and the API OpenAPI
  snapshot test passed. Web lint reported the existing reversal-effect and
  game fast-refresh warnings; the build reported its existing large-chunk
  warning. Changed C# files passed `dotnet format --verify-no-changes`; the
  full solution also passed in an LF-normalized session snapshot (164 files).
  `python tools\check_docs.py` passed 107 files.
- **Learning:** See [ADJ-03 learning notes](learning/ADJ-03-adjustment-reversals.md).

### ADJ-03 component-ready dependency correction

- With user approval, REC-01 and REP-01 require the independently revalidated
  ADJ-03 component-ready gate instead of completed ADJ-03. The gate passed
  with caveats and is defined in the [backlog](roadmap/implementation-backlog.md#adj-03--implement-adjustment-reversal-and-downstream-invalidation).
  All other dependency edges remain unchanged.
- ADJ-03 remains in progress: integrated T12–T13, stale settlement, reporting,
  hosted CI for later changes and full acceptance are not waived. REC-01 still
  requires completed LED-03 and EXP-02 and SET-04; REP-01 still requires
  completed ADJ-01, ADJ-02 and HIST-01. The correction does not itself make
  either task available.

### ADJ03-R01–R04 local fixes

- Queued reversal requests are cancelled on unmount and check the initiating
  account again after acquiring the Web Lock and after obtaining a token.
  Existing uncertain requests remain scoped to their original actor.
- A confirmed reversal version immediately invalidates older adjustment
  results and previews, including when a game refresh is delayed or fails.
  Adjustment confirmation remains blocked until current game and ledger
  versions agree. Unsent reversal reasons are cleared when the participant or
  entry changes and are bound to the reviewed version.
- The UX-04 browser fixture now uses the generated reversal-ledger type and
  supplies per-entry permission and reversal actor data.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 157 tests,
  including queued-account, token-race, unchanged retry, delayed/failed
  refresh and reversal-reason regressions. `npm.cmd --prefix web run test:e2e -- adj-03.spec.ts ux-04.spec.ts --workers=1`
  passed six synthetic, mocked-API browser cases across desktop and phone,
  including native Web Lock cancellation. The two lock cases were rerun
  after a fixture type-only change and passed. Web typecheck, lint and build
  passed; lint and build retained their previously recorded warnings.
  From the `web` directory, `.\node_modules\.bin\tsc.cmd --ignoreConfig --noEmit --target es2023 --module esnext --moduleResolution bundler --skipLibCheck e2e\ux-04.spec.ts e2e\adj-03.spec.ts`
  passed.
- These implementation and local regression results are supplemented by the
  independent revalidation above; they do not by themselves establish hosted
  CI or downstream acceptance.
- **Pre-PR regression:** With `POKER_INVITATION_BROWSER=1`,
  `dotnet test backend\Poker.slnx -c Release --no-restore --verbosity quiet`
  passed 295 tests with none skipped. `npm.cmd --prefix web run test -- --maxWorkers=1`
  passed 157 tests, and `npm.cmd --prefix web run test:e2e -- --workers=1`
  passed 44 desktop/phone browser tests with synthetic data. Web typecheck,
  lint and build, contract verification, 22 documentation-checker tests,
  documentation validation, infrastructure guardrails and Compose config
  validation passed. Existing lint and build warnings remain. These local
  results do not replace the outstanding M3 or hosted CI evidence.
- **Hosted PR checks:** Repository quality and Terraform static plan-only
  validation passed for implementation commit `b83e1c4` on
  [PR #31](https://github.com/vinaysaribala/poker-ai/pull/31). These checks
  do not verify the outstanding M3 integration evidence or later commits.

## AI-assisted workflow configuration

Shared mentor-led implementation and independent review procedures are in
`docs/workflows/`. Copilot repository instructions and task prompts are in
`.github/`; four repository-scoped Codex skills are in `.agents/skills/`. These
configuration changes do not implement FND-03, change application functionality,
or change approved product decisions. Copilot prompt discovery and Codex skill
discovery require manual verification in their respective clients; GitHub merge
protection remains a separate administrator configuration.

## Open decisions and blockers

- Q10: provider compatibility and operational implementation of D147.
- Q12: inactive owner/group, training deadline, provider retention and audit details.
- Q13: final Azure region, tier, budget and paid provisioning remain unapproved.
- Q14: offline behavior and conflict resolution.
- Q15: provider-supported destinations, delivery retry/fallback/opt-out and cost.
- Q16: AI batch/voice behavior, retention/locales and evaluation gates.
- Q17: vision thresholds, capture conditions, licensing, retention and model deletion effects.
- Q18: post-MVP ordering, scheduling/templates and public registration safeguards.
- Provider lifecycle: Microsoft recommends against onboarding new Azure Communication Services Email workloads due to its 2028 standalone-service retirement. Keep invitation/provider implementation gated pending a supported provider decision.

These are phase-specific gates; they do not prevent independent local foundation, UI prototype or core development that does not depend on them.

## Roadmap records

- [Implementation roadmap](roadmap/implementation-roadmap.md)
- [Task backlog](roadmap/implementation-backlog.md)
- [Dependency graph](roadmap/task-dependencies.md)
- [Milestones](roadmap/milestones.md)
- [Requirements/decision traceability](roadmap/requirements-traceability.md)
- [Learning roadmap](roadmap/learning-roadmap.md)
- [Azure cost roadmap](roadmap/azure-cost-roadmap.md)
- [Testing roadmap](roadmap/testing-roadmap.md)

## Progress update procedure

When implementation is authorized, update this file after each milestone with the completed task IDs, acceptance/test evidence, simulation discrepancies, open-question changes, deployment/cost evidence and demonstrated learning outcomes. Keep task status in the backlog/project tracker and do not mark a milestone complete based on documents alone.

## Approved review corrections

| Review findings | Verification point |
|---|---|
| CR-01, CR-03, MR-04 | LED-02 accepts excess counts. TXN-01 and MNY-01 establish atomicity and signed rounding before entries. |
| CR-02, HR-08, MR-01 | M0 is local foundation. M3 uses local T18. M4 staging precedes hosted replay and M9 owner release. |
| HR-01, MR-02, MR-03 | Independent SET-02/03 branches feed SET-04. TST-02 covers D145 and the versioned 14,641-vector recipe. |
| HR-02–04 | PART-01 and ADJ-03 feed REC-01 before SET-05. REP-02 is required by TST-01 and PROD-03. |
| HR-05, LR-03 | Estimate complete cards and track learning separately. Recalibrate at M0 and M1. |
| HR-06–07 | AUTH-04/05, REAL-01 and PRV-03/04 test recovery, contested claims, revocation, deletion and support. |
| MR-05 | AZ-01 compares personal usage and continuous compute before requesting approval. |
| MR-06–07 | Q16 gates AI and speech. Q17 gates vision and training. Q18 governs future ordering. |
| LR-01–02 | Scope task references to applicable decisions. Issue titles and branches are optional. |

## FND-02 evidence

On 2026-12-17, a fresh export of `26a1062` with the revised [setup guide](local-development.md)
was tested on the existing Windows host with Docker Engine 29.10.2, Compose v5.8.1 and
the cached `postgres:16-alpine` image. A separate project used a new volume, a copy of
`.env.example` as `.env.local` and loopback port 35432.

- Compose configuration passed. Startup reached healthy status and `pg_isready` accepted connections.
- The synthetic row returned ID `1` after stop and health-checked startup.
- After volume removal and recreation, the table absence check returned `t`.
- The disposable container, network and volume were removed. The main service remained healthy on port 5432.

### Clean-machine validation

AC-FND-02 and TC-FND-02 passed on 2026-12-17. The developer supplied terminal output
from a fresh Ubuntu Server 24.04.5 LTS Hyper-V VM with Docker Engine 29.1.3 and
Compose 2.40.3. The VM used an archive of the tracked files at `26a1062` with the
documentation corrections. Docker commands ran with `sudo`.

- Copying `.env.example` to `.env.local` and validating Compose succeeded. Docker pulled
  `postgres:16-alpine`, created the network and volume, and reported a healthy service
  on `127.0.0.1:5432`. The readiness probe accepted connections.
- SQL returned ID `1` from `fnd02_smoke` before and after stopping and starting PostgreSQL.
- After `down -v` and healthy startup on a new volume, the table absence query returned `t`.
- Final cleanup removed the container, network and volume. Compose and Docker listed
  no remaining project containers or volumes.

API health remains an M0 integration check under API-01.
