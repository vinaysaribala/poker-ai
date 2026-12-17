# Local development

FND-02 establishes the local PostgreSQL dependency for later API and web implementation.
The repository has no runnable API or web projects yet. Docker Compose must not be
documented as running application components until API-01 and a web task create them.

## Prerequisites

- Docker Desktop or Docker Engine with Docker Compose v2.
- A repository checkout.

Docker Compose is the approved local-only topology (TECH-10). No Azure resource,
identity provider, paid service or real player data is used.

## Initial setup

From the repository root:

```bash
cp .env.example .env.local
docker compose --env-file .env.local up -d postgres
docker compose --env-file .env.local ps
docker compose --env-file .env.local logs -f postgres
```

On Windows PowerShell, copy the template with:

```powershell
Copy-Item .env.example .env.local
docker compose --env-file .env.local up -d postgres
docker compose --env-file .env.local ps
docker compose --env-file .env.local logs -f postgres
```

The password in `.env.example` is deliberately local-only and disposable. Do not copy
production credentials into `.env.local`, `.env.example`, source files or documentation.
Both `.env.local` and environment-specific local variants are ignored by Git.
PostgreSQL's host port is bound to `127.0.0.1`, not other machines on the network.
PostgreSQL initializes its database, user and password only when the volume is empty;
changing those values later does not update an existing database.

## Service health

Wait until the `postgres` service reports `(healthy)`:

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
With no application schema yet, verify the engine and volume using disposable SQL:

```powershell
docker compose --env-file .env.local exec postgres psql -U poker_ai -d poker_ai -c "CREATE TABLE fnd02_smoke (id integer PRIMARY KEY); INSERT INTO fnd02_smoke VALUES (1);"
docker compose --env-file .env.local restart postgres
docker compose --env-file .env.local ps
docker compose --env-file .env.local exec postgres psql -U poker_ai -d poker_ai -c "SELECT * FROM fnd02_smoke;"
```

Wait until PostgreSQL is healthy after the restart; the query should return `1`.
Use only a disposable database without an existing `fnd02_smoke` table. Remove the
smoke table when the smoke test is complete:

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

Delete disposable local data and recreate a clean database:

```bash
docker compose --env-file .env.local down -v
docker compose --env-file .env.local up -d postgres
```

Use `down -v` only when all local database data may be discarded.

## API and web services

The Compose file currently contains PostgreSQL only because no API or web application
exists. API-01 is responsible for establishing the ASP.NET Core host and adding its
service/build configuration. The authorized web task is responsible for adding the
React/Vite service and its ports. These tasks must update this guide and remove the
corresponding no-service limitation.

Until those projects exist, do not claim API health, OpenAPI, browser health or application
startup commands.

## Troubleshooting

- If Compose reports that `POSTGRES_PASSWORD` is unset, copy `.env.example` to
  `.env.local` and pass `--env-file .env.local`.
- If port 5432 is already in use, change `POSTGRES_PORT` in `.env.local`; the container
  continues to listen internally on port 5432.
- If startup fails after an environment change, inspect logs and verify the volume. Reset
  with `down -v` only if the existing disposable database may be discarded.
- Do not store real personal or financial data in local smoke tests.
