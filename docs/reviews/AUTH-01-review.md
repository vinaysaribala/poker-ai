# AUTH-01 independent validation

## 2026-12-18 · Codex

### Scope

Working tree against `2a2ca20`, including the untracked identity route,
MSAL integration, configuration, tests and notes. API-01 is complete.
The approved slice covers local email-code and Google redirect plumbing.
The [full card](../roadmap/implementation-backlog.md#auth-01--validate-identity-provider-and-sign-in-options)
also requires Microsoft compatibility and lifecycle evidence under Q10.
Application authorization belongs to AUTH-02.

### Findings

**AUTH01-R01 · P2 · Open — A failed logout can leave stale status after navigation.**
`web/src/auth/authClient.ts:54–64,69–90` caches a resolved session with a
fixed signed-in flag for the lifetime of the page. At
`web/src/pages/IdentitySpike.tsx:49–53` a logout rejection changes only
component state. If logout clears local state before failing, navigating to
Overview and back through the SPA reuses the old signed-in result without
checking the cache. This is a UI status issue. No API access was observed.
Keep redirect handling single-use, but invalidate or refresh the session
snapshot after failed logout. Extend the mocked logout test to clear the
account, reject logout, navigate away and return without a document reload.
Found by code inspection, not reproduced with a live tenant.

### Acceptance

- **AC-AUTH-01 · Not verified.** D043 and D073 require email code, Google
  and Microsoft. No live journeys or duplicate-account/linking proof were
  available. Microsoft, linking, unlinking and recovery remain outside the
  approved slice. Claims mapping, provider comparison, cost and rollback
  evidence remain outstanding.
- **TC-AUTH-01 · Not verified in full.** Local configuration, mocked SDK,
  redaction, callback cleanup and accessibility checks passed. The browser
  test at `web/e2e/auth-01.spec.ts:4–24` is gated by the origin check at
  `web/src/auth/authConfig.ts:29`. It cannot demonstrate provider response
  validation. Live issuer, audience, state, nonce, recovery, linking and
  abuse-test evidence remains outstanding.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(41/41 across six files), `npm.cmd run build` (nonblocking chunk warning
above 500 kB) and `npm.cmd run test:e2e` (18/18 across the web suite) passed.
An independent `node --input-type=module` Vite and Chromium check used
synthetic identifiers on localhost port 5173 with external requests blocked.
Sign-in, a bare callback and a synthetic denial all stayed signed out.
The callback query was cleared. No external requests were attempted.
`git diff --check` passed. Only the example environment file was present
in web. No live credentials, external identity operations or hosted CI used.

### Decision

**Not ready for AUTH-01 completion.** Keep the task in progress. Resolve
R01 and retest the local slice, then obtain the outstanding provider and
lifecycle evidence under the applicable approvals. Review only. No fixes,
scope expansion or task closure authorized.

## 2026-12-18 - Approved AUTH01-R01 fix

- **Approval:** The user explicitly approved fixing AUTH01-R01 with focused
  regression tests and evidence updates. No other findings or provider work
  were authorized.
- **Outcome:** AUTH01-R01 fixed locally. A rejected logout now invalidates the
  cached session snapshot until document reload. Returning through SPA
  navigation shows the redacted setup error and reload action, not the stale
  signed-in status. Redirect processing is not repeated.
- **Regression:** The real wrapper with a mocked MSAL client clears its cached
  accounts before rejecting logout, then the test navigates away and back.
  The new test failed on the original code and passed after the fix.
- **Validation:** From `web`, `npm.cmd run test -- src\auth\authClient.test.ts
  src\pages\IdentitySpike.test.tsx` passed 15/15 tests. `npm.cmd run typecheck`
  and `npm.cmd run lint` passed.
- **Boundary:** Implementation evidence, not an independent re-review or live
  provider result. AC-AUTH-01 and full TC-AUTH-01 remain unverified. AUTH-01
  remains In progress; no commit, push or deployment.

## 2026-12-18 · Codex independent revalidation

### Scope and findings

Working tree against `2a2ca20`, including untracked identity code and tests.
API-01 is complete. The approved scope remains the local email-code and
Google redirect prototype.

**AUTH01-R01 · P2 · Verified fixed.** The wrapper invalidates the session
after logout rejects and checks that flag before returning the shared
startup result (`web/src/auth/authClient.ts:63–83`). The regression uses
the real wrapper and a mocked MSAL client that clears its accounts before
rejecting logout. Navigating away and back shows the reload action and
does not restore signed-in status or process the redirect again.
No new findings in the reviewed slice.

### Validation

From `web/`, `npm.cmd run test -- src/auth/authClient.test.ts src/pages/IdentitySpike.test.tsx`
passed 15/15. `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(42/42) and `npm.cmd run build` passed with a nonblocking chunk warning
above 500 kB. `git diff --check` passed.

`npm.cmd run test:e2e` could not start the dev server due to a Vite lock.
The reported server was unreachable on follow-up. No process was stopped
or lock bypassed. With Vite preview serving the build at 127.0.0.1:4173,
`node node_modules/@playwright/test/cli.js test` passed 18/18. That origin
exercises configuration rejection. Separately, a Chromium check against
Vite preview at localhost:5173 with external requests blocked showed
“Not signed in” and the sign-in control on both the configured sign-in
page and bare callback. No external requests were attempted.

### Acceptance and decision

**Ready for the local slice. Full AUTH-01 remains in progress.**
The [progress record](../progress.md#auth-01-partial-evidence) includes
user-reported live email OTP, Google and sign-out journeys. These were
not independently repeated. **AC-AUTH-01 and TC-AUTH-01 remain partially
verified.** Microsoft compatibility, safe linking and unlinking, duplicate
prevention, recovery, live protocol and abuse tests, provider comparison,
claims mapping, cost and rollback evidence remain outstanding under Q10.
No implementation, task status or provider changes were authorized here.

## 2026-12-18 · Codex follow-up on the Vite lock

After the user stopped the existing instance, `npm.cmd run test:e2e` from
`web/` started its own Vite development server and passed 18/18 in 20.8 s
on the working tree against `2a2ca20`. Both desktop and phone AUTH-01
origin-gate and callback tests passed. The startup blocker is resolved.
AUTH01-R01 remains verified fixed. Live provider coverage is unchanged,
so full AUTH-01 remains in progress.

## 2026-12-18 - Completion assessment

### Scope

User requested completion of AUTH-01. Assessed the current working tree against
`2a2ca20`, the backlog card, dependency register, testing roadmap, security
design, Q10, progress and prior independent revalidation. API-01 is complete.
No application code, provider configuration or task scope was changed.

### Acceptance

- **Prerequisite - Passed:** API-01 is recorded complete.
- **AC-AUTH-01 - Partially verified, not met:** Email OTP and Google returning
  a browser identity session, sign-out surviving reload, abandoned sign-in and
  a bare callback have explicitly labeled user-reported evidence in the
  [progress record](../progress.md#auth-01-partial-evidence), using Edge
  159.0.4402.55 (64-bit). Microsoft personal and work/school compatibility,
  duplicate-account prevention and safe linking remain unverified. The
  successful email/Google journeys do not establish these missing conditions.
- **TC-AUTH-01 - Partially verified, not met:** Local configuration, mocked
  SDK orchestration, callback rejection/cleanup, failed-logout regression,
  responsive layout and accessibility pass. Approved-tenant link/unlink/
  recovery integration, live protocol rejection and abuse tests remain
  outstanding. Browser Back tested abandonment, not a provider cancellation
  response. The automated browser test rejects the origin before provider
  processing, so it cannot prove issuer/audience/state/nonce validation.
- **Deliverables/DoD - Outstanding:** Provider comparison and decision, claims
  mapping, current cost/feature eligibility and processing-location evidence,
  and complete recovery/migration/rollback evidence are not established.
  Q10 provider compatibility and detailed recovery remain open.

### Validation

From `web`, reran:

- `npm.cmd run test -- src\auth\authConfig.test.ts src\auth\authClient.test.ts src\pages\IdentitySpike.test.tsx`
  - 18/18 tests across three files passed.
- `npm.cmd run typecheck` - passed.
- `npm.cmd run lint` - passed.
- `npm.cmd run test:e2e -- auth-01.spec.ts` - 2/2 desktop/phone tests passed.

These are focused revalidation results, not a new full-suite/build run or
live-provider execution. AUTH01-R01 remains independently verified fixed by the
prior entry and its focused regression still passes. No new hosted AUTH-01 CI
result is claimed for the uncommitted working tree.

### Decision

**Not ready for full AUTH-01 completion.** Retain In progress in backlog and
progress; the local email/Google slice is ready, not the whole task. Completion
requires the outstanding acceptance and provider/lifecycle evidence above.
Do not silently remove Microsoft, linking or recovery from the approved card.
No implementation, commit, push, deployment or next task was started.

## 2026-12-18 - Codex revalidation after D146

**Scope.** Reviewed the AUTH-01 working tree against `07391b2`, including
FR-03, D146, security guidance, traceability, user evidence, page wording
and tests. API-01 passed per the backlog. D146 defers work/school federation.

**Findings.** No new findings. AUTH01-R01 (P2) remains verified fixed.
The failed-logout regression passed and the page still distinguishes a
browser session from group access.

**Validation.** From `web`, `npm.cmd run test` passed 43/43 across six files.
`npm.cmd run lint`, `npm.cmd run typecheck` and `npm.cmd run build` passed
with the existing build chunk-size warning. The initial `npm.cmd run test:e2e`
stalled without a summary and was interrupted after successful reruns.
`npm.cmd run test:e2e -- auth-01.spec.ts --output=test-results/auth-recheck`
passed 2/2 and `npm.cmd run test:e2e -- --workers=2 --output=test-results/regression-recheck`
passed 18/18. Root `git diff --check` passed.

**AC-AUTH-01 - Not verified.** Email OTP, Google and personal Microsoft
sign-in have user-reported evidence. Independent live confirmation,
duplicate prevention and safe linking remain outstanding.

**TC-AUTH-01 - Not verified.** Local origin rejection, callback cleanup,
accessibility and mocked session handling passed. No live issuer, audience,
nonce, state, link/unlink, recovery or abuse tests ran. No hosted CI verified.

**Not ready.** Q10 remains open. Provider comparison, claims mapping,
cost and processing locations, migration and rollback evidence also remain
outstanding. Approval covered revalidation only. No implementation, tenant
or task status changes were made.

## 2026-12-18 - Codex revalidation of provider evidence

**Scope.** AUTH-01 working tree against `07391b2`, including the untracked
[provider evaluation](../learning/AUTH-01-provider-validation.md), D146,
FR-03, Q10, traceability, callback handling and expanded rejection tests.
API-01 passed per the backlog. Work/school federation is deferred.

**Findings.** No new actionable defects. AUTH01-R01 (P2) remains verified
fixed. Mocked state, nonce, invalid grant and denial errors fail closed
despite a cached account. The page test verifies callback URL cleanup.

**Validation.** From `web`, `npm.cmd run test` passed 46/46 in six files.
`npm.cmd run lint`, `npm.cmd run typecheck` and `npm.cmd run build` passed
with the existing build chunk-size warning. `npm.cmd run test:e2e -- --workers=2`
stalled before a summary and was interrupted. The rerun with
`npm.cmd run test:e2e -- --workers=1 --output=test-results/auth01-serial`
passed 18/18. Root `git diff --check` passed. From web,
`npm.cmd ls @azure/msal-common @azure/msal-browser` confirmed common
16.18.1 and browser 5.32.0. Source inspection confirmed state and nonce
comparison paths. No live provider or hosted CI run.

**AC-AUTH-01 - Not verified.** All three sign-ins remain user-reported.
Cross-provider duplicate prevention and safe linking lack live evidence.
Provider comparisons, proposed claim mapping and rollback steps are now
documented. The [Azure pricing page](https://azure.microsoft.com/en-us/pricing/details/microsoft-entra-external-id/)
confirmed the free allowance but did not display the paid rate in this
review. Actual eligibility, processing locations and rollback remain unverified.

**TC-AUTH-01 - Not verified.** Local tests cover wrapper behavior and
origin rejection. Live protocol checks, link/unlink, recovery and abuse
scenarios remain unexecuted. Q10 recovery and provider decisions remain open.

**Not ready.** Approval covered revalidation only. No changes to
implementation, tenant configuration or task status.

## 2026-12-18 - Codex revalidation after D147

**Scope.** AUTH-01 working tree against `07391b2`, including the untracked
provider evaluation, FR-03, Q10, D146–D147, test plan and web changes.
API-01 is complete. D147 resolves linking and recovery policy, including
the 24-hour hold. Provider compatibility and enforcement remain open.

**AUTH01-R02 · P2 · Open — Unlink tests omit recent authentication.**
`docs/decision-register.md:718–719` requires recent authentication and
another verified usable method. `docs/security-design.md:18` and
`docs/learning/AUTH-01-provider-validation.md:81–83` mention recency only
for linking. The scenarios at `docs/roadmap/testing-roadmap.md:64–70`
and `docs/learning/AUTH-01-provider-validation.md:122–129` could pass even
if an old session could remove a method. State both conditions and test
that, outside any hold with two usable methods, stale authentication denies
unlinking without changing either method. Repeat after fresh authentication
and verify otherwise eligible removal succeeds.

**AUTH01-R01 · P2 · Verified fixed.** Failed logout regression still passes.

**Validation.** From web, `npm.cmd run test` passed 46/46 across six files.
`npm.cmd run lint`, `npm.cmd run typecheck` and `npm.cmd run build` passed
with the existing chunk-size warning. `npm.cmd run test:e2e -- --workers=1`
stalled before a summary and was interrupted after the successful rerun.
`npm.cmd run test:e2e -- --workers=2 --output=test-results/d147-recheck --global-timeout=90000`
passed 18/18. Root `git diff --check` passed.

**AC-AUTH-01 - Not verified.** All three journeys remain user-reported.
Duplicate prevention and safe cross-provider linking lack live evidence.

**TC-AUTH-01 - Not verified.** Mocks and origin rejection passed. Live
protocol and abuse checks, link/unlink, recovery detection, revocation,
notifications and the 24-hour boundary remain unverified. No hosted CI
or tenant tests ran. Cost eligibility, processing locations and rollback
remain unverified.

**Not ready.** Revalidation only. No approval to fix R02, change tenant
settings or close AUTH-01.

## 2026-12-19 - Approved AUTH01-R02 fix

**Scope.** Aligned the AUTH-01 security design, provider validation matrix and
testing roadmap with D147. The correction explicitly requires fresh account
authentication and another verified usable sign-in method for unlinking.
Outside any recovery hold, stale authentication must deny unlinking without
changing either method; the same scenario with fresh authentication must allow
the otherwise eligible removal. No implementation, provider configuration,
tenant change or AUTH-01 status change was made.

**Finding.**

- **AUTH01-R02 · P2 · Fixed — Unlink documentation adds recent authentication
  and stale/fresh scenarios.** The security design now states both unlink
  gates. The provider validation matrix now requires stale authentication to
  deny unlinking and preserve both methods, then requires fresh authentication
  to allow the eligible removal. The testing roadmap now gives the matching
  controlled-time regression scenario. R01 remains verified fixed.

**Validation.** Documentation-only diff; no live provider or tenant evidence
was added. `git diff --check` passed. The three D147 documents were searched
for consistent stale/fresh unlink and usable-method wording. From `web`,
`npm.cmd run test` passed 46/46, `npm.cmd run lint` passed, and
`npm.cmd run typecheck` passed. AUTH-01 remains in progress.

## 2026-12-19 - Codex independent revalidation of AUTH01-R02

**Scope.** Reviewed the documentation diff against `2100456` and reran local
web regressions. API-01 is complete. No tenant changes or hosted CI runs.

**AUTH01-R02 (P2) verified fixed.** D147 (decision register lines 718-719)
matches the security design line 18, provider validation lines 83-85 and
129-132, and testing roadmap lines 64-70. Outside the recovery hold with
two usable verified methods, stale authentication must preserve both methods.
Fresh authentication permits otherwise eligible removal. This verifies the
test specification only. **AUTH01-R01 (P2) remains verified fixed** by the
failed logout navigation regression. No new findings.

**Validation.** Root `git diff --check` passed. From `web`, `npm.cmd test`
passed 46/46. `npm.cmd run lint`, `npm.cmd run typecheck` and
`npm.cmd run build` passed with the existing build chunk-size warning.
`npm.cmd run test:e2e -- --workers=2 --global-timeout=90000` passed all
18 cases but timed out in teardown. The rerun
`npm.cmd run test:e2e -- --workers=2 --output=test-results/r02-recheck --global-timeout=90000`
passed 18/18 and exited successfully.

**AC-AUTH-01 — Not verified.** Email OTP, Google and personal Microsoft
remain user-reported. Duplicate prevention and safe linking lack live proof.

**TC-AUTH-01 — Not verified.** Local mocks and browser checks do not prove
provider protocol and abuse handling, link/unlink, recovery detection,
revocation, notifications or enforcement of the 24-hour hold.

**Not ready.** Q10 provider compatibility, cost eligibility, processing
locations and migration/rollback remain open. Revalidation only. No approval
for further fixes, tenant changes or task closure.
