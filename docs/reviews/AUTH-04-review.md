# AUTH-04 recovery and ownership controls

## 2026-12-30 validation

**Scope.** Codex reviewed the local working tree against 9d93728, including
the new transfer store, endpoint, realtime coordination, group settings and
focused tests. Dependencies are AUTH-02, GRP-01 and AUTH-06. No hosted CI,
provider tenant, application database migration or multi-instance validation.

**Acceptance.** AC-AUTH-04 passed locally for competing recipients and replay
with one owner and one accepted audit event. The reviewed flow requires an
explicit decision and has no inactivity trigger. Expiry leaves roles unchanged.
TC-AUTH-04 passed locally for decline, acceptance and effective roles.
Recovery remains **not verified** under FR-03, FR-22, D076, D127 and D147.

**Findings**

- AUTH04-R01 · P1 · Open for full acceptance. docs/security-design.md:22
  and docs/progress.md:500 identify missing recovery controls. A synthetic
  transfer cannot demonstrate that a recovered account invalidates existing
  sessions and pending requests. Verify Q10 provider events, revocation,
  safe notifications, auditing, rate limits, fresh sign-in and both sides
  of the 24-hour link/unlink hold before closing TC-AUTH-04.
- AUTH04-R02 · P2 · Fixed locally. web/src/pages/OwnershipTransfers.tsx:60
  and web/src/pages/Invitations.test.tsx:79 previously had no browser fixture
  for a transfer. The grp-01 Playwright fixture now covers a two-session
  request, recipient decline, repeated request, acceptance and refreshed
  former-owner/recipient roles on desktop and phone.

**Validation**

- `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~GroupAuthorizationApiTests|FullyQualifiedName~RealtimeApiTests|FullyQualifiedName~Auth04Downgrade'` passed 26/26. Initial runs hit unavailable
  PostgreSQL and Windows Event Log restrictions. Started Docker Desktop and
  ran `docker compose --env-file .env.local up -d --wait --wait-timeout 120 postgres`,
  then reran outside the sandbox.
- In web, `npm.cmd run typecheck` produced no diagnostics and
  `npm.cmd run test -- GroupSettings Invitations` passed 17/17.
  `npm.cmd run test:e2e -- grp-01.spec.ts auth-03.spec.ts` passed 4/4
  on rerun after the initial process lingered during teardown.
- Follow-up `npm.cmd --prefix web run test:e2e -- grp-01.spec.ts` passed
  4/4, including the two-session ownership decline/acceptance fixture on
  desktop and phone. `npm.cmd --prefix web run typecheck` passed.
- `git diff --check` passed with line-ending warnings.

**Decision.** Not ready for full acceptance. Local transfer checks passed
and AUTH04-R02 is fixed by the two-session Playwright fixture. AUTH04-R01
remains open because provider recovery-event, revocation and 24-hour hold
evidence has not been provided or approved.

## 2026-12-30 independent revalidation

Codex rechecked the working tree against 9d93728 for AUTH04-R01 and
AUTH04-R02. Dependencies remain AUTH-02, GRP-01 and AUTH-06.

- **AUTH04-R01 (P1) remains open.** No new evidence for D147 recovery
  under Q10 (docs/security-design.md:22). Verify provider recovery events,
  application session and pending request revocation, safe notifications,
  audit, rate limiting, fresh sign-in and the 24-hour link/unlink hold.
- **AUTH04-R02 (P2) verified for local UI coverage.** Desktop and phone
  passed request, decline, repeat request, acceptance and role checks after
  reload. web/e2e/grp-01.spec.ts:83–109 uses two pages sharing one browser
  context and mocks identity, realtime and API calls. Lines 163–172 assign
  the roles in the fixture. A live transfer with two independently
  authenticated sessions and automatic revocation remains unverified.

**Validation.** All 49 selected tests passed.

- `dotnet test backend\tests\Poker.Api.IntegrationTests\Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~GroupAuthorizationApiTests|FullyQualifiedName~RealtimeApiTests|FullyQualifiedName~Auth04Downgrade'` passed 26/26.
- `npm.cmd --prefix web run test -- GroupSettings Invitations` passed 17/17.
- `npm.cmd --prefix web run test:e2e -- grp-01.spec.ts auth-03.spec.ts` passed 6/6.
- `npm.cmd --prefix web run typecheck` and `git diff --check` passed.

**Not ready for full acceptance.** AC-AUTH-04 passed locally for explicit
acceptance, no inactivity-based transfer, competing requests, a single owner
and one audited transition. TC-AUTH-04 passed for decline, acceptance and
effective roles. Recovery remains unverified. No hosted CI or production
checks ran. No fixes or closure authorized.
