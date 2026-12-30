# Local development

FND-02 establishes the local PostgreSQL dependency. API-01 establishes the initial
ASP.NET Core service. The UX-02 web prototype runs locally with Vite.

## Debug in VS Code

Open the repository root. Start Docker Desktop, prepare `.env.local` as
described below, install the VS Code C# extension and run `npm ci` in
`web/` once. The launch profiles use .NET 10, Node.js and Microsoft Edge.

Choose a profile in **Run and Debug** and press **F5**.

| Profile | What starts |
| --- | --- |
| Full stack: API + UI + PostgreSQL | Both debug profiles together |
| API: ASP.NET Core | PostgreSQL and a Debug build, then the API with a [health endpoint](http://127.0.0.1:5080/health/live) |
| UI: Vite + Edge | Vite and an Edge debugger at [the web prototype](http://127.0.0.1:5173/) |

The API uses port 5080 to leave 5173 free for Vite. The API profile reads
`.env.local`. If you customize the Compose database settings, also set
`ConnectionStrings__PokerDatabase` there to match the host connection.
The prototype uses synthetic data. Starting the stack does not apply migrations.

Use **Tasks: Run Task** in the Command Palette for **Database: Start PostgreSQL**
or **Database: Stop PostgreSQL**. Stopping debugging leaves PostgreSQL running.
The stop task preserves the database volume.

## AUTH-03 local invitation capture

AUTH-03 is incomplete and its invitation routes return 503 by default. This is a
local synthetic test slice, not a production invitation provider or account-linking
feature. Production cannot enable it with a configuration setting.

Before starting the updated API, back up the intended synthetic database,
stop older processes and review migration `20261229174958_Auth07ProfileClaims`.
Apply only with explicit approval. Debugging does not upgrade the database.
The earlier AUTH-03 migration was applied locally on 2026-12-27. See the
[rollback restrictions](database-design.md#auth-07-local-upgrade).

After the schema is current, opt in only for the local Development API by setting
`Invitations__EnableLocalCapture=true` in the debugger's ignored `.env.local`
configuration, then restart the API. Do not commit that file. Keep the existing
synthetic identity/API setup; no tenant change or external mail provider is needed.
Remove the setting and restart to disable capture.

1. Sign in with an authorized synthetic manager and open Group settings.
   The owner, or an organizer explicitly delegated `ManageMembers`, can create
   and revoke invitations. Only the owner changes email-approval policy.
2. Leave email empty for a single-use shareable link, or use an address such as
   `player@example.invalid`. Real email domains are rejected. Invitations grant membership only.
3. In the recipient's signed-in session, open the link or visit `/invitations`
   and paste the secret. Opening the page never redeems it automatically.
   Link fragments are removed from browser history after capture into form memory;
   secrets are not written to local/session storage. Sign in first, then reopen
   the original link if needed; the application does not persist pending secrets
   across a sign-in redirect.
4. Captured synthetic email is a JSON file in the current OS user's
   `LocalApplicationData\PokerAi\invitation-mailbox` directory (normally
   `%LOCALAPPDATA%\PokerAi\invitation-mailbox` on Windows). Inspect it locally;
   do not paste its tokens into logs, screenshots, source or support messages.
   `purpose: invitation` carries the initial secret. Acceptance of an addressed
   invitation queues a separate `purpose: email-proof` message. Use its
   `referenceId` and token in the verification form using the same account that
   accepted. The initial invitation token is not the email proof.
5. Refresh pending membership requests as a manager. Only the owner can
   reject an old profile claim. For linking use the separate procedure below.

Invitations expire in seven days; pending requests in 14 days. The local mailbox
challenge expires in 15 minutes. There is no resend workflow: give the manager
the original invitation ID from the captured invitation message, never its secret.
The manager revokes that invitation and creates a replacement; the recipient
accepts it and uses its new proof. A revoked invitation and its old proof remain
unusable. All invitation endpoints share a
20-request-per-actor-per-minute limit; creation is additionally bounded to
20/group/hour and an addressed invitation to 20 account-bound challenges.

### AUTH-07 synthetic profile claims

Use the same Development capture switch and mailbox. No message leaves the machine.
The claim-rate fix requires the forward migration
`20261229213519_Auth07ClaimIssuanceKind`. Apply it to the application database
only with separate approval and run the updated API binary; older API binaries
do not enforce the corrected challenge limit.

1. As owner open Groups, choose the group and manage profile claims. Save an
   existing profile's synthetic email (ending in `.invalid`), mobile number
   (`+12025550100` through `+12025550199`), or both. Saving replaces both
   contacts. Leave both blank to clear. Generate a group code and share it
   privately. Rotating it invalidates outstanding challenges and decisions.
2. As a different signed-in user open Groups even without a membership.
   Choose Claim a profile, enter the group code and one matching contact.
   Read the local mailbox JSON with purpose `ProfileClaim` and matching
   reference ID. Use the token only in that account's verification form.
   A valid proof returns the same receipt even without a matching profile.
3. As owner refresh requests. Verify the applicant privately, resolve shared
   contacts by selecting the correct profile and explicitly confirm approval,
   or decline. Reopen Groups as the applicant. Verify read-only access to
   all participants in a shared game and no access to unrelated games.

The local challenge and owner decision share a ten-minute deadline. Request
a fresh challenge if it expires or a contact changes. Five failed attempts
lock a proof. Six challenges per account per ten minutes are allowed.
Keep captured files private and remove synthetic test messages after use.

The worker retries capture failures with a one-minute increasing backoff capped
at 60 minutes. A captured message is not an externally delivered email. Delete only
your own known synthetic capture files after testing; no automated retention
purge exists yet. QR rendering, real delivery/fallback, sign-in-method linking,
account recovery and disputed profile reassignment are not enabled here.

### AUTH-03 isolated browser test

With local test PostgreSQL running, web dependencies restored and Playwright
Chromium installed, run from the repository root in PowerShell.

```powershell
$env:POKER_INVITATION_BROWSER = '1'
try {
  dotnet test backend/tests/Poker.Api.IntegrationTests/Poker.Api.IntegrationTests.csproj -c Release --no-restore --filter FullyQualifiedName~InvitationBrowser
} finally {
  Remove-Item Env:POKER_INVITATION_BROWSER
}
```

The opt-in test starts Kestrel and Vite locally. It creates a disposable
database and a temporary mailbox. No application database upgrade or
invitation capture setting is needed. Two isolated Chromium contexts use
synthetic signed identities. The desktop owner approves a mobile applicant's
membership, then separately verifies a profile claim. The test checks game
access before and after approval and rejects reuse of the invitation.
The existing provider sign-in and external delivery gates still apply.

## AUTH-04 local ownership transfers

This is a synthetic Development-only slice, not verified account recovery.
Routes return 503 by default and cannot be enabled outside Development. Before
using an application database, back it up and obtain separate approval to apply
`20261230002249_Auth04OwnershipTransfers`; starting the API does not migrate it.
The migration has not been applied to the application database. Its downgrade
is disabled; use a reviewed forward recovery procedure.

After an approved schema upgrade, set `OwnershipTransfers__EnableLocalSynthetic=true`
only in ignored local Development configuration and restart the API. Use only
synthetic accounts and groups. In Group settings, an owner or organizer delegated
`TransferOwnership` may request a transfer to an active registered member.
The recipient explicitly accepts or declines. Requests expire after 24 hours;
the current owner or still-authorized initiator may cancel them. On acceptance,
the previous owner becomes a Player. Refresh access after the transition.
Disable the switch and restart when finished. No recovery, verified-account
controls, external notification or production provider integration is implied.

## Prerequisites

- Docker Desktop or Docker Engine with Docker Compose supporting `up --wait --wait-timeout` (check `docker compose up --help`).
- A repository checkout.

Docker Compose is the approved local-only topology (TECH-10). No Azure resource,
identity provider, paid service or real player data is used.

## Initial setup

From the repository root, choose one shell. Skip the copy if you already have an `.env.local` file.

```bash
cp .env.example .env.local
docker compose --env-file .env.local up -d --wait --wait-timeout 120 postgres
docker compose --env-file .env.local ps
docker compose --env-file .env.local logs --tail=50 postgres
```

On Windows PowerShell, copy the template with:

```powershell
Copy-Item .env.example .env.local
docker compose --env-file .env.local up -d --wait --wait-timeout 120 postgres
docker compose --env-file .env.local ps
docker compose --env-file .env.local logs --tail=50 postgres
```

The password in `.env.example` is deliberately local-only and disposable. Do not copy
production credentials into `.env.local`, `.env.example`, source files or documentation.
Both `.env.local` and environment-specific local variants are ignored by Git.
PostgreSQL's host port is bound to `127.0.0.1`, not other machines on the network.
PostgreSQL initializes its database, user and password only when the volume is empty;
changing those values later does not update an existing database.

## Service health

Startup waits up to 120 seconds for health. If it fails, inspect the logs before continuing.
Confirm that the `postgres` service reports `(healthy)`:

```bash
docker compose --env-file .env.local ps
```

You can verify readiness directly:

```powershell
docker compose --env-file .env.local exec postgres pg_isready -U poker_ai -d poker_ai
```

If the values in `.env.local` differ from the examples, replace `poker_ai` in the command
with the configured `POSTGRES_USER` and `POSTGRES_DB`.

## Persistence check

The named `postgres_data` volume persists PostgreSQL data across container restarts.
Use a disposable database without an existing `fnd02_smoke` table. Substitute your configured
user and database throughout if needed. Run each step only if the previous one succeeds.

```powershell
docker compose --env-file .env.local exec postgres psql -U poker_ai -d poker_ai -c "CREATE TABLE fnd02_smoke (id integer PRIMARY KEY); INSERT INTO fnd02_smoke VALUES (1);"
docker compose --env-file .env.local stop postgres
docker compose --env-file .env.local up -d --wait --wait-timeout 120 postgres
docker compose --env-file .env.local ps
```

Continue only after startup succeeds and the service reports `(healthy)`. Expect one row with ID `1`.

```powershell
docker compose --env-file .env.local exec postgres psql -U poker_ai -d poker_ai -c "SELECT * FROM fnd02_smoke;"
```

For a clean-machine test, keep the table for the reset check below. Otherwise, remove only
the table you created:

```powershell
docker compose --env-file .env.local exec postgres psql -U poker_ai -d poker_ai -c "DROP TABLE fnd02_smoke;"
```

## Stop and reset

Stop containers without deleting the database volume:

```bash
docker compose --env-file .env.local stop
docker compose --env-file .env.local start
```

Remove containers and network state while preserving the database volume:

```bash
docker compose --env-file .env.local down
```

**Destructive reset.** Proceed only if all database data in this Compose project may be discarded.
Delete the volume and recreate the database:

```bash
docker compose --env-file .env.local down -v
docker compose --env-file .env.local up -d --wait --wait-timeout 120 postgres
```

## Clean-machine smoke test (TC-FND-02)

On a fresh machine or VM with a new checkout and no existing project data, follow initial
setup, service health and the persistence check. Leave the synthetic table in place.
Run the destructive reset above only in that disposable project. After healthy startup,
verify that the table is gone. The result must be `t`.

```powershell
docker compose --env-file .env.local exec postgres psql -U poker_ai -d poker_ai -Atc "SELECT to_regclass('public.fnd02_smoke') IS NULL;"
```

Clean up the disposable project with `docker compose --env-file .env.local down -v`.
Record the checkout revision, OS, Docker and Compose versions, image pull, health,
row before reset, table absence after reset and cleanup in [progress](progress.md).

## API and web services

API-01 provides the `api` Compose service. It exposes live health and synthetic
status/echo contracts; it does not add PostgreSQL persistence, identity or financial
behavior. The authorized web task owns the React/Vite service and ports.

## Troubleshooting

- If Compose reports that `POSTGRES_PASSWORD` is unset, copy `.env.example` to
  `.env.local` and pass `--env-file .env.local`.
- If port 5432 is already in use, change `POSTGRES_PORT` in `.env.local`; the container
  continues to listen internally on port 5432.
- If startup fails after an environment change, inspect logs and verify the volume. Reset
  with `down -v` only if the existing disposable database may be discarded.
- Do not store real personal or financial data in local smoke tests.
