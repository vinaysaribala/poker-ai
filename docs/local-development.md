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
