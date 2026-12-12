# ADR 0002 — SQL Server with Entity Framework Core

**Status:** Accepted

## Context

The module rules say: "Use any database your stack supports well, and write why in the SRS." The database is therefore a free choice, but the domain imposes real constraints.

Acme Logistics runs **80 trucks, 110 drivers, three client companies, one depot**. Three properties of the data must hold:

1. **Isolation between client companies.** Every record belongs to exactly one client company and no company sees another's. This must be structural, not a matter of remembering a filter.
2. **Expiry judged on a calendar day, in Dhaka time.** A document's validity is a date, not an instant, and the comparison happens against a specific civil day in UTC+6.
3. **Idempotent trip creation.** A retry from a phone on a bad network must never create a second trip — a uniqueness rule the database must enforce.

## Options considered

### A. SQL Server with Entity Framework Core

**For:** the relational model fits the domain — drivers, trucks, documents, trips and letters are entities with foreign keys, not a document graph. Row-level scoping with a `ClientCompanyId` column plus a filtered query in the data-access layer gives isolation that a single forgotten filter cannot defeat. `date` is a first-class SQL type, so an expiry date stores as a date with no timezone ambiguity. EF Core provides migrations, so the schema is versioned and reproducible, and a unique index gives the database teeth for idempotency.
**Against:** EF Core's `DateTime` has no timezone kind — a footgun that must be closed by convention (see Consequences). Entity configuration is explicit, so a new entity means writing a configuration class.

### B. PostgreSQL with EF Core or Dapper

**For:** partial and expression indexes, which make "one active rule per trigger per company" a clean database constraint; excellent date handling.
**Against:** the learner's existing ERP work is on SQL Server; the brief describes a fleet operator's back office, and SQL Server is the database an organisation of this kind is most likely to already run. The module's examples name `dotnet test` and a Docker compose file, both of which work equally well with either, but the operational familiarity tips the balance.

### C. MongoDB with the MongoDB driver

**For:** schema flexibility; matches the reference solution's own choice; no migration ceremony.
**Against:** the domain is genuinely relational — a trip references a truck, a driver and a client company; enforcing "belongs to exactly one client company" and uniqueness for idempotency keys is far weaker in a document store. Partial unique indexes and check constraints are not available in the same form. For a module that explicitly tests multi-tenancy and idempotency, weakening the database's guarantees is the wrong trade.

### D. SQLite

**For:** zero setup; a file, not a service.
**Against:** the module requires the app to start with one command in Docker alongside a database service; SQLite's file-based concurrency and weaker constraint support make it a poor fit for a rule engine with concurrency-sensitive cool-down windows.

## Decision

**SQL Server with Entity Framework Core**, running in Docker as the `db` service, with migrations applied and seed data loaded at container start.

The isolation model is a `ClientCompanyId` foreign key on every tenant-owned table. Tenant scoping is applied in the data-access layer rather than in each endpoint, so a query that forgets its scope does not compile.

## Consequences

- **SQL Server runs in Docker**, so the whole stack starts with `docker compose up`. The container needs `MSSQL_SA_PASSWORD` set from the environment; it will not start without it.
- **`DateTime` has no timezone.** Store UTC and convert explicitly; treat any `DateTime` reaching the database as UTC by convention, and compare expiry dates using a `DateOnly`-shaped value derived from the Dhaka civil date.
- **Migrations are applied at container start.** Starting a second container against the same volume fails on the already-applied migration — reset the volume with `docker compose down -v`.
- **Uniqueness is enforced by the database**, not by application logic: an idempotency key on trip creation, and a filtered unique index ensuring at most one active rule per client company and trigger type.
- The rationale for the overall stack is summarised in `aidlc-docs/srs.md`, as the module rules require.
