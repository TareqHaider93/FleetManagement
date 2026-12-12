---
unit: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
created: '2026-12-12T00:00:00Z'
last_updated: '2026-12-12T18:17:35Z'
---

# Construction Log: access-and-tenancy

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 001-access-and-tenancy | 001-sign-in, 002-scoped-records, 003-cross-tenant-404 | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| — | — | — | — | — |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the three stories share one data model and one tenant boundary.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 001-access-and-tenancy | 001-sign-in, 002-scoped-records, 003-cross-tenant-404 | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-12 | 001-access-and-tenancy | started | Stage 1: model |
| 2026-12-12 | 001-access-and-tenancy | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-12 | 001-access-and-tenancy | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-12 | 001-access-and-tenancy | stage-complete | implement → test — Stage 3 (adr) was skipped; ADR 0001–0005 and PROJECT.md D1–D3 already cover every decision |
| 2026-12-12 | 001-access-and-tenancy | completed | All stages done — 75 tests, 0 failures, 86.9% line coverage |

## Execution Summary

| Metric | Value |
|--------|-------|
| Original bolts planned | 1 |
| Current bolt count | 1 |
| Bolts completed | 1 |
| Bolts in progress | 0 |
| Bolts remaining | 0 |
| Replanning events | 0 |

## Notes

**The tenant scope is in the data-access layer, so a forgotten scope does not compile.**
`ScopedQueryExtensions.InScope` and `.ForDriver` take the scope as a required argument and
return a filtered `IQueryable`. An endpoint that forgets the scope has to name a scope it
does not have.

**The `404` rule is proved by comparison, not by inspection.**
`a_record_of_another_company_is_indistinguishable_from_one_that_does_not_exist` compares the
two response bodies byte for byte, so a leak through a different message, a different code or a
different field order fails the test.

**Two defects found by the tests, both in the code.**
The `JwtBearer` default inbound claim mapping rewrote the `role` claim to a schema URI, so
every role-protected endpoint answered `403` to a legitimate caller; the fix is
`MapInboundClaims = false`. And `GET /api/v1/users/{id}` carried the company-wide role
requirement, which refused a driver asking for their own record; the role requirement was
removed and replaced with the driver rule.

**One defect found by the tests, in the test.**
An assertion checked the `401` body did not contain the word "password". The correct message
does contain it. The assertion was wrong about the rule, so the test was corrected and the
reason recorded in `ddd-03-test-report.md`.

**The OpenAPI document is generated, not written.**
`dotnet run --project src/api/FleetManagement -- openapi` starts the application, writes
`docs/api/openapi.yaml` and stops. The contract test regenerates the document and compares it
with the committed file, so an endpoint that changes without the document being regenerated
fails the build.
