---
created: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

# Deployment context

How the stack runs, and how the Operations phase would verify and monitor it.

## Services

| Service | Image | Port | Purpose |
|---|---|---|---|
| `api` | built from `Dockerfile` (repo root) | 8080 | The REST and versioned mobile endpoints |
| `db` | `mcr.microsoft.com/mssql/server:2022-latest` | 1433 | The database, on a named volume |
| `test` | the same Dockerfile, `test` stage | — | Runs the whole suite in a container |

## Start

One command:

```bash
docker compose up
```

The API waits for the database's health check, not a fixed sleep. Migrations and seed data run
at API start, so a fresh clone is tryable at once. Every compose variable carries a dev-only
default, so the stack runs with no `.env`; a real `.env` overrides them.

## Stop

```bash
docker compose down      # keeps the database
docker compose down -v   # deletes it too
```

Resetting the volume is required after changing the database password: SQL Server binds the `sa`
password when the volume is created, so a new password alone cannot log in against an old volume.

## Configuration

| Setting | Environment variable | Notes |
|---|---|---|
| Connection string | `ConnectionStrings__Fleet` | Set in the compose file |
| Token signing key | `Jwt__Key` | At least 32 bytes; a dev-only default is in the compose file |

`.env` is the local override and is gitignored. `.env.example` is committed and holds every
setting with placeholder values. No password, key or token is in any committed file.

## Verification

```bash
make test        # the whole suite, in a container, with a coverage report
make test-unit   # the business rules, away from the database and the network
make test-api    # each endpoint, good input and bad
make lint        # the compiler with warnings as errors
```

The coverage report is written to `coverage/` on the host. The committed OpenAPI document is
`docs/api/openapi.yaml`, regenerated from the running application and committed in the same
change as any endpoint edit.

## Monitoring

There is no monitoring stack yet — the module does not ask for one, and the service is a single
container with a single database. What exists instead:

- Structured logs through `Microsoft.Extensions.Logging`, with the request id on every request, so
  a phone error can be traced to a server log.
- Health endpoint at `/health`, which the compose file and any deployment check can poll.
- The API's exit behaviour and restart policy are set to `unless-stopped`, so the container comes
  back after a crash.

The logs never contain passwords, tokens or personal data — a driver's name and phone number are
personal data and stay out of the logs.

## Scale

The numbers the service is sized for: 80 trucks, 110 drivers, three client companies, one depot.
One container and one database handle that comfortably. The design choices that would need
revisiting before a much larger fleet: a read replica for reporting, a queue that is not
in-process for letter dispatch, and a separate database per client company if the isolation
requirement ever outgrows the `ClientCompanyId` column.
