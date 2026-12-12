# Architecture Decision Records

Each ADR records one decision: what was chosen, what was rejected, and why. The "why" is the part that matters — the code shows *what*, the ADR explains *why*, so the decision is not re-litigated six months later.

Format: [Michael Nygard's template](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions).

These ADRs carry the stack and database rationale that the module rules require in the SRS (`aidlc-docs/srs.md`); the SRS summarises them.

| # | Decision | Status |
|---|---|---|
| [0001](0001-dotnet-minimal-api.md) | .NET 10 minimal API as the back end | Accepted |
| [0002](0002-sql-server-with-ef-core.md) | SQL Server with Entity Framework Core | Accepted |
| [0003](0003-identity-and-jwt.md) | ASP.NET Core Identity with JWT bearer tokens | Accepted |
| [0004](0004-single-api-project.md) | One API project, two test projects | Accepted |
| [0005](0005-tenant-scoped-rows.md) | Tenant isolation by client-company column, not per-company database | Accepted |
| [0006](0006-idempotency-by-unique-index-with-insert-then-catch.md) | Idempotency by a unique index, with insert-then-catch | Accepted |
| [0007](0007-template-rendering-without-an-interpreter.md) | Template rendering without an interpreter | Accepted |
| [0008](0008-one-active-rule-per-company-and-trigger.md) | One active rule per company and trigger, by a filtered unique index | Accepted |
| [0009](0009-measure-the-cool-down-from-the-last-successful-send.md) | The cool-down is measured from the last successful send | Accepted |
| [0010](0010-the-dry-run-is-a-mode-on-the-run-route.md) | The dry run is a mode on the run route, with its own status vocabulary | Accepted |
| [0011](0011-a-conflict-is-a-conflict-and-a-fault-is-a-fault.md) | A unique-index violation is a 409; every other database failure is a 500 | Accepted |

## Format of a new ADR

Copy `docs/adr/0001-dotnet-minimal-api.md`, renumber, and add a row to the table above.
