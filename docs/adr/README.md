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

## Format of a new ADR

Copy `docs/adr/0001-dotnet-minimal-api.md`, renumber, and add a row to the table above.
