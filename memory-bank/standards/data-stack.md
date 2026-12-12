# Data Stack

## Overview

SQL Server 2022, reached through Entity Framework Core 10. Migrations carry the schema; seed
data makes the app tryable on first start. The database enforces the two rules that must not be
left to application code — the trip idempotency key and the one-active-rule-per-trigger rule.

## Database

SQL Server 2022, running in a container.

**Rationale.** The domain is relational: trucks, documents, drivers, trips, rules and letters
relate to each other and to a client company. SQL Server gives first-class date typing, so an
expiry date stores as a civil date with no timezone ambiguity — which matters, because expiry is
judged in Dhaka time and the rule is "valid through the end of the expiry date" (D1). It also
gives filtered unique indexes, which is how "at most one active rule per (company, trigger)" is
enforced structurally rather than by a runtime check.

The module rules leave the database open — "use any database your stack supports well, and write
why in the SRS" — so this is a choice with a reason, recorded in `aidlc-docs/srs.md` §2.2 and in
`docs/adr/0002-sql-server-with-ef-core.md`.

## ORM / Database Client

Entity Framework Core 10, with migrations and a seed.

**Rationale.** EF Core supplies versioned migrations, so a schema change never lands as an
edited entity file alone, and a seed means the app runs at once. Tenant scope is applied inside
the data-access layer rather than per endpoint, so a query that forgot its scope cannot be
written outside that layer.

InMemory EF Core is used for the unit tests, so the business rules are exercised away from the
database and the network.

## Decision Relationships

- **SQL Server `date` type → the expiry rule.** `ExpiryDate` is a `date`, not a `datetime`, so
  there is no timestamp to convert and no timezone to get wrong (D1, M2).
- **EF Core migrations → the fresh clone.** Migrations and seed run at container start, so
  `docker compose up` is enough to try the app.
- **Filtered unique index → no rule clash.** The database refuses two active rules for one
  trigger, which makes a double send structurally impossible (D2).

## Source

`docs/adr/0002-sql-server-with-ef-core.md`, `docs/adr/0005-tenant-scoped-rows.md`,
`aidlc-docs/srs.md` §2.2 and §7, `PROJECT.md` §7.
