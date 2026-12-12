<!-- bmad:context -->
<!-- Verified 2026-12-11 against unborn-main (no commits yet). Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## FleetManagement

ERP fleet management module backend for Acme Logistics — multi-tenant trucks, drivers, trips and HR warning letters. .NET 10 minimal API, EF Core, SQL Server, Docker. BMAD writes the business documents into `aidlc-docs/`; spec.md AI-DLC consumes them into `memory-bank/`.

## Policy

- Never commit `.env`, a password, a key or a token — old commits are scanned too. Keep secrets in environment variables only.
- Never commit `.claude/` or `.specsmd/` — AI tool folders, their skills and their settings are forbidden in the repo.
- Never edit the AI-DLC rules in `.aidlc/aidlc-rules/`; they are read, not modified.
- Keep the repo public until the results are out; only the last commit before the deadline is counted.
- Never push code you have not read; no AI tool as co-author in commits.

## Where things are

- Business documents the checker reads: `aidlc-docs/` — `brd.md`, `prd.md`, `srs.md`, `personas.md`, `epics.md`, `stories/`, `qa-checkpoints.md`, plus `aidlc-docs/inception/application-design/` for the architecture and ERD.
- AI-DLC working state: `aidlc-docs/aidlc-state.md` and `aidlc-docs/audit.md` — update from the first prompt, answer every `[Answer]:` line.
- spec.md AI-DLC tree: `memory-bank/` (standards, project context, intents, units, stories, bolts). Generated from `aidlc-docs/`; do not hand-edit it. The project is initialised — `project.yaml`, the three required standards, the decision index, the project context, the story index and the operations context exist. The intent does not yet.
- BMAD agents and scripts: `_bmad/` — committed, and `core.output_folder` in `_bmad/config.toml` points at `aidlc-docs/`.
- Stack and database rationale: `docs/adr/` — one decision per file, with what was rejected and why.
- Decisions, guardrails and the vertical slice plan: `PROJECT.md`. Read before designing anything.
- Ingested sources: `docs/raw/` (originals) and `docs/notes/` (readable restatements, each pointing at its raw).
- API source: `src/api/FleetManagement/`. Tests: `src/tests/FleetManagement.Tests/`, `src/tests/FleetManagement.Api.Tests/`.

## Running and verifying

- Start the stack with `docker compose up` — API and SQL Server both run in containers. Migrations and seed run on start once the first slice lands; today the API serves `/health` and Swagger only.
- Run tests with `make test`; it runs the whole solution in a container (`test` service) and writes a coverage report into `coverage/`. The checker runs `make install` and `make test` on a fresh clone.
- Docker and `make` are the host prerequisites; the .NET SDK is not needed on the host because everything runs in a container.
- TODO (no endpoints yet): the committed OpenAPI document is `docs/api/openapi.yaml`; regenerate it in the same change as any endpoint edit.
- TODO (no tests yet): the coverage threshold is decided with the first test.

## Conventions that differ from defaults

- Expiry is judged in Dhaka time (UTC+6). A document is valid **through the end of its expiry date**; it expires from the first instant of the next day. Compare against the server's Dhaka date, never a client clock.
- Store timestamps in UTC; convert to Dhaka only for display and comparison.
- Cross-tenant and cross-user access returns **404**, never 403 — the response must not reveal that the record exists.
- Weekend is Friday and Saturday; count working days only.
- Names, letter text and search work in Bangla as well as English, from saving to printing.
- Validation errors return **422 naming the bad fields**; other codes are 401, 403, 404, 409. Never a stack trace.
- A letter's cool-down is 30 days, keyed on (client company, driver, rule, template, language), measured from the last **successful** send — a failed send does not consume the window.
- Rules are data rows, never code. No `eval`, no expression language; a rule holds a whitelisted condition object only.
- Tenant scope is applied in the data-access layer, never per endpoint — a query that forgets its scope must not compile.
- Build vertically: one user-visible capability end to end — data, service, endpoint, test — finished before the next begins.
- Test first (red → green), then the minimum code to pass. Comment only *why*.
- Business logic depends on abstractions, not on EF Core or the mail transport, so rules unit-test without a database.

## Known pitfalls

- `sqlserver` in `docker-compose.yml` needs `MSSQL_SA_PASSWORD` set from the environment with a strong password; the container will not start without it, and the failure message does not say so plainly.
- EF Core migrations are applied at container start, so a second container starting against the same volume will fail on the already-applied migration — reset with `docker compose down -v`.
- EF Core's `DateTime` has no timezone; store UTC and convert explicitly, or expiry comparisons will silently use the server's local zone.
- `Program.cs` ends with `public partial class Program;` so the API test project can use `WebApplicationFactory` — removing it breaks the API tests.

<!-- /bmad:context -->
