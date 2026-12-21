# AUTH-02 independent validation

## 2026-12-21 · Codex

### Scope

Working tree against `e990dcb`, including untracked authorization code,
migration, tests and notes. DB-01, API-01 and AUTH-01 are recorded complete.
Reviewed the [task card](../roadmap/implementation-backlog.md#auth-02--implement-group-membership-and-authorization),
D048, D126, D133 and D135 against membership operations and their contracts.
Ownership recovery and transfer remain with AUTH-04.

### Findings

**AUTH02-R01 · P2 · Open — Delegated permissions disagree with the update command.**
`backend/src/Poker.Infrastructure/Persistence/GroupMembershipStore.cs:85–115`
always requires ManageMembers, even for a permissions-only update.
`backend/src/Poker.Domain/Authorization/GroupAuthorizationPolicy.cs:217–219`
and the access response treat ManageOrganizerPermissions as independent.
An organizer granted only that permission sees the operation as allowed
but receives Forbidden when changing another organizer's override.
Conversely, demoting an organizer clears the override at lines 125–127
without counting it as a permission change. Align the policy, access response
and command requirements for role-only, permission-only and combined edits.
Test the individual grants and their combination against the actual command.
This finding follows from code inspection.

**AUTH02-R02 · P2 · Open — Cross-group write coverage is incomplete.**
`backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationApiTests.cs:213–217,237–315`
uses the foreign group only for the access read. The DELETE requests exercise
self-leave, not the member-revocation route. The policy matrix alone cannot
verify route binding, group scoping and persistence together. Add synthetic
HTTP tests for the foreign-group update, revoke and leave cases, including
an account present in both groups with different roles. Verify unchanged
memberships and no successful mutation audit on denial, plus an authorized
revocation and immediate loss of access. No cross-group data leak was observed.

### Acceptance

- **AC-AUTH-02 partly verified.** Actor resolution, scoped reads, default role
  checks, self-entry modes and revocation passed locally. R01 remains open.
  Clarify the D133/D135 boundary before claiming all archived writes are
  frozen. The policy at `backend/src/Poker.Domain/Authorization/GroupAuthorizationPolicy.cs:144–158`
  explicitly permits non-owner self-leave before the archive check. The
  archived policy test at `backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationPolicyTests.cs:119–138`
  expects this. Confirm whether self-leave is an exception and document or
  reconcile the behavior. No new lifecycle rule was assumed.
- **TC-AUTH-02 partly verified.** Role mapping, JWT middleware with synthetic
  keys, migration upgrade, archived reads, concurrent leave/revoke and audit
  checks passed. R02 remains outstanding.

### Validation

From the repository root, using the local Compose service and disposable test databases:

- `docker compose --env-file .env.local up -d --wait postgres` reported healthy.
- `dotnet build backend/Poker.slnx --configuration Release` passed with zero warnings and errors.
- `dotnet test backend/Poker.slnx -c Release --no-build --filter FullyQualifiedName~GroupAuthorization` passed 7/7.
- `dotnet test backend/Poker.slnx -c Release --no-build` passed 43/43, including the focused tests.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure/Poker.Infrastructure.csproj --startup-project backend/src/Poker.Api/Poker.Api.csproj --configuration Release --no-build` found no pending model changes.
- `npm.cmd --prefix contracts/typescript run check` and `git diff --check` passed.
- `dotnet format backend/Poker.slnx --verify-no-changes --no-restore` failed with exit 2. All ENDOFLINE diagnostics were in 12 unchanged files with CRLF line endings.

Hosted CI and live identity provider metadata and signing-key retrieval were not verified.

### Decision

**Not ready.** Resolve and retest R01 and R02 and clarify the archived
self-leave rule. No implementation fixes or task closure authorized.

## 2026-12-21 · Codex independent revalidation

### Scope and follow-up

Retested the working tree against `e990dcb`, including untracked authorization
code and tests. DB-01, API-01 and AUTH-01 remain complete.

- **AUTH02-R01 · P2 · Still open.** Code inspection confirms that
  `backend/src/Poker.Infrastructure/Persistence/GroupMembershipStore.cs:85–115`
  still requires ManageMembers unconditionally, including when the target
  stays an organizer and only the override changes. The policy at
  `backend/src/Poker.Domain/Authorization/GroupAuthorizationPolicy.cs:188–195,217–219`
  grants ManageOrganizerPermissions independently. Align advertised and
  enforced permissions, including override removal on demotion. Test the
  actual command with each individual grant and both together.
- **AUTH02-R02 · P2 · Verified fixed.** The new HTTP regression at
  `backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationApiTests.cs:350–458`
  verifies group-specific roles, denied foreign update, revocation and
  nonmember leave, unchanged state and audit counts, and authorized
  revocation with one audit event and immediate loss of access.
- **Archived self-leave clarified.** `docs/api-design.md:44–46` now
  distinguishes member departure from frozen group-data edits. The
  archived policy test agrees. This is policy-level evidence.

### Validation

Reran the exact root commands listed in the initial validation above.
Compose PostgreSQL was healthy. Release build passed with zero warnings
and errors. Focused tests passed 8/8 and the full suite passed 44/44.
EF reported no pending model changes. TypeScript contract and Git whitespace
checks passed. The solution format check still exited 2 for CRLF line
endings in the same 12 unchanged files. Hosted CI and live provider
metadata and key retrieval were not verified.

### Acceptance and decision

**Not ready.** AC-AUTH-02 and TC-AUTH-02 remain partially verified pending
R01 alignment and command-level regression coverage. No new findings.
Revalidation only. No code fixes or task status changes were made.

## 2026-12-21 · Codex follow-up on delegated permissions

### Scope and findings

Reviewed the current AUTH-02 working tree against `e990dcb`, including
untracked authorization code and regression tests.

- **AUTH02-R01 · P2 · Verified fixed.** In
  `backend/src/Poker.Infrastructure/Persistence/GroupMembershipStore.cs:85–148`,
  role changes require ManageMembers, permission edits require
  ManageOrganizerPermissions, and changes affecting both require both
  grants. The HTTP regression in
  `backend/tests/Poker.Api.IntegrationTests/GroupAuthorizationApiTests.cs:460–733`
  checks advertised operations, individual and combined grants, denied
  changes, permission removal, demotion, persisted state and audit events.
- **AUTH02-R02 · P2 · Remains verified fixed.** Cross-group mutation
  denials and immediate revocation passed again. Archived self-leave
  remains consistent with the documented exception. No new findings.

### Validation

Reran the initial root commands, using
`dotnet test backend/Poker.slnx -c Release --no-build --filter "FullyQualifiedName~GroupAuthorization|FullyQualifiedName~Delegated"`
for focused coverage. PostgreSQL was healthy, the Release build had zero
warnings and errors, focused tests passed 9/9 and the full suite passed
45/45 including concurrency and migration coverage. EF reported no pending
model changes. TypeScript contract and Git whitespace checks passed.
Solution-wide formatting exited 2 on the same 12 unchanged CRLF files.
`dotnet format backend/Poker.slnx --verify-no-changes --no-restore --include $files`
passed for all 16 modified or new backend C# files.

### Acceptance and decision

**AC-AUTH-02 and TC-AUTH-02 passed locally. Ready with caveats.**
The solution-wide formatting issue remains. Hosted CI and live provider
metadata and signing-key retrieval were not verified. No task closure
or implementation changes were authorized.
