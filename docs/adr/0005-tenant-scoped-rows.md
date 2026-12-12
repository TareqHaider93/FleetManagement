# ADR 0005 — Tenant isolation by client-company column, not per-company database

**Status:** Accepted

## Context

The brief's third requirement is blunt: "Every record belongs to one client company, and no company sees another's." The module rules add: "Each user sees only their own records, and a manager only their team's. **Anyone else's answers 404.**"

Acme Logistics serves **three client companies** from **one depot**. Each company has its own drivers, trucks, documents, trips and letters. A leak across that boundary is the worst failure this system can have — worse than a wrong expiry date — because it exposes one client's operations to another.

## Options considered

### A. A `ClientCompanyId` column on every tenant-owned table

**For:** one database, one connection string, one migration path, one container — simple to run and simple to test. Isolation is enforced by a filtered query applied in the data-access layer, so a query that forgets its scope is caught by the compiler rather than at review. Cross-tenant access returns 404, which satisfies the module rule without revealing that the record exists.
**Against:** isolation depends on every query remembering its filter. The defence is that the filter is not written per query — the data-access layer owns it, so a forgotten scope is a type error rather than a leak. Row-level security in SQL Server would add a second layer at the cost of connection-context management.

### B. A separate database per client company

**For:** the strongest possible isolation — a query physically cannot reach another company's rows. Backup and restore per customer. A noisy-neighbour problem is structurally impossible.
**Against:** with only three companies, it triples the operational surface — three migrations, three connections, three restore paths — for a boundary that a scoped data-access layer already enforces. Every query in the application must now also select the right database, which moves the failure mode from "forgot a filter" to "opened the wrong connection"; the wrong-connection mistake is harder to spot. It also complicates the seed data and the test fixtures considerably.

### C. Schema-per-company

**For:** isolation comparable to separate databases, with a shared server.
**Against:** every schema change is applied three times; migrations become combinatorial; and the cross-company query that reporting would eventually need becomes awkward. More complexity than the isolation benefit justifies at this size.

### D. A hybrid — one database with row-level security policies

**For:** the isolation of separate databases with one schema, enforced by the database rather than the application.
**Against:** SQL Server row-level security depends on session context that must be set per request — a moving part that fails silently into a permissive mode if the context is not set. It is the right answer at a larger scale, and too subtle for a system whose correctness is being judged on exactly this property.

## Decision

**A `ClientCompanyId` column on every tenant-owned table, with tenant scoping applied in the data-access layer.**

The scope comes from the authenticated caller's token and is applied by the repository, never by the endpoint. A driver additionally sees only their own records; a fleet manager sees only their own team's.

## Consequences

- Every tenant-owned entity carries `ClientCompanyId` as a required foreign key, indexed.
- Queries reach the database only through repositories that apply the scope. Direct `DbContext` access from an endpoint is a design error.
- Cross-tenant and cross-user access returns **404**, never 403 — the response must not reveal that another company's record exists.
- A driver-company mismatch is a **404**, consistent with the module rule that "anyone else's answers 404".
- This boundary is the first thing the API tests must cover: one test per endpoint proving another company's data is invisible, and one proving a cross-tenant request answers 404.
