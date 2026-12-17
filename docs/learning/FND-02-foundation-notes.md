# FND-02 local-development learning notes

## Containers and Compose

A container packages an application and its runtime assumptions, while Docker Compose
coordinates multiple local services. Compose is useful here because PostgreSQL can be
started and stopped with the same configuration across developer machines.

The current Compose topology contains only PostgreSQL. This is intentional: FND-01
established that no API or web source exists, and API-01 and the later web task own those
components.

## Host and container ports

In `127.0.0.1:${POSTGRES_PORT:-5432}:5432`, the first field binds the published port
to the developer machine’s loopback interface. Host tools connect to `127.0.0.1` on
the middle port, which defaults to 5432. Set `POSTGRES_PORT=5433` if 5432 is occupied.
PostgreSQL still listens on the last port, 5432, inside the container. A future API on
the same Compose network can use `postgres:5432` because Compose resolves the service
name. Inside that API container, `127.0.0.1` points back to the API container itself.

## Volumes and reset behavior

The `postgres_data` named volume survives container restarts and `docker compose down`.
It is the persistent local database state. `docker compose down -v` removes the named
volume and therefore discards disposable local data.

Use a named volume for stable local persistence and a destructive reset command only for
the explicit reset journey. Do not document `down -v` as routine shutdown.

## Health checks and startup

`pg_isready` asks PostgreSQL whether it accepts connections. The Compose health check
lets an operator distinguish a running container from a database that is ready to use.
Startup ordering later should depend on health, not only container creation.

## Environment variables

Compose reads defaults and `.env.local` overrides. The repository tracks only
`.env.example`, never a real local environment file. The example password is intentionally
non-sensitive and local-only. Production credentials must use the approved secret and
identity mechanisms from later deployment work, not this file.

## Interview questions

1. **Why use a named volume for local PostgreSQL?**
   It keeps local data across container restarts while the database engine remains
   replaceable.

2. **Why require an explicit destructive reset?**
   It prevents routine stop/start operations from losing development data and makes the
   data-loss consequence visible.

3. **Why is PostgreSQL the only Compose service now?**
   API-01 and the web implementation task have not yet created runnable application
   projects. Starting or documenting nonexistent projects would create false readiness
   evidence.

4. **What does a health check prove?**
   It proves that the configured database process is accepting the tested readiness
   condition. It does not prove application health or data correctness until API and
   integration projects exist.

5. **When should environment-specific compose changes be added?**
   When their corresponding application components are authorized and available, so
   ports, dependencies and health checks match implemented behavior.
