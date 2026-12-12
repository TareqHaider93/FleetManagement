---
unit: 008-api-contract
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: api-contract

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 008-api-contract | 021-paged-lists, 022-error-contract, 023-openapi-current | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| 2026-12-13 | Decision recorded | The list response body is `{items, page, pageSize, totalCount, totalPages}` everywhere, with no alias for the old per-resource names | The module's own rule says lists that can grow are paged. Five of the list endpoints did not carry a total, so they were already non-compliant, not merely inconsistent. An alias would keep two shapes in the system — which is exactly what this unit exists to remove | Learner, via the unit's technical design |
| 2026-12-13 | Decision recorded | The failure content type is `application/json`, not `application/problem+json` | The body is the `{errors: [...]}` shape, not a problem document. Writing a problem content type and then not writing a problem document is the worst of both | Learner, via the unit's technical design |
| 2026-12-13 | Decision recorded | A unique-index violation is a `409`; every other database failure is a `500` | A client that branches on 409 to say "someone else changed this, try again" would be told that when the database was down, and the operator would chase a phantom concurrency problem | Learner, via ADR 0011 |

No bolt was split, appended, reordered or rescoped. The unit is one subject seen from three
sides: the list shape, the error shape, and the document that describes both.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 008-api-contract | 021-paged-lists, 022-error-contract, 023-openapi-current | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 008-api-contract | started | Stage 1: model |
| 2026-12-13 | 008-api-contract | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 008-api-contract | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 008-api-contract | stage-complete | implement → test — Stage 3 (adr) produced ADR 0011. Separating a conflict from a server fault changes how a client branches on failures, and no existing ADR covered it |
| 2026-12-13 | 008-api-contract | completed | All stages done — 347 tests, 0 failures, 90.81% merged line coverage |

## Execution Summary

| Metric | Value |
|--------|-------|
| Original bolts planned | 1 |
| Current bolt count | 1 |
| Bolts completed | 1 |
| Bolts in progress | 0 |
| Bolts remaining | 0 |
| Replanning events | 3 |

## Notes

**The audit found four holes, and the code was fixed rather than the tests.**
That is the point of doing the audit last and as its own unit. An undeclared query parameter
was silently ignored, so a caller could not tell a garbage filter from a filter that matched
nothing. The sort refusal did not name the field it refused. Timestamps were written without
the UTC marker — EF Core and SQLite lose the `DateTimeKind` — so every timestamp the API
returned was six hours wrong. The health check was the one operation with no name and no
described response.

**An ignored query parameter is a contract hole, not a missing feature.**
Minimal APIs bind the parameters they declare and ignore the rest. `GET /api/v1/drivers?nickname=Rahim`
answered `200` with the whole list, because `nickname` was never looked at. The refusal now
lives in `PageQuery.RefuseUnknownQuery` and is wired into all six list endpoints, next to the
reader — so an endpoint cannot gain a filter without declaring it.

**The list shape is enforced by the type, not by a review checklist.**
`PageResult<T>` is the only list shape, so a handler that returns the wrong type does not
compile. The property *name* is shared across every list; the *type* is not, so the document
still describes each endpoint's items correctly.

**The truck documents response is the one exception, and it is not a second shape.**
It carries the truck's plate number and the date the expiry verdict was made against, and
the client needs both to make sense of the verdict. The paging block is the same four fields,
in the same names, in the same place. A list response with context is still one list shape.

**The count runs against the scoped and filtered query.**
`totalCount` counts the rows the caller may see — no more. The scope is applied first, in
the data-access layer, so a filter can only ever subtract from what the scope allows. The
order is fixed: **scope → filter → sort → count → page**.

**A tie-breaker on the primary key makes the sort order total.**
Two rows with the same name have no order between them, and a page drawn from an unordered
set is not stable. The tie-breaker makes the page reproducible.

**The drift test compares the parsed documents, not the bytes.**
A byte comparison fails on a harmless key reordering, and the fix is always "run the
command" — which trains the team to regenerate rather than to look. The old byte-comparison
test was deleted and replaced by `Contract/OpenApiDriftTests.cs`. The comparison is on the
**paths**, the **operations** and the **schemas** — the things a consumer depends on. The
`info` block is left out: its description may be edited without any endpoint changing.

**SharpYaml, not the OpenAPI reader.**
`Microsoft.OpenApi.Readers` 1.6.22 carries GHSA-7pxr-59rr-hqj2 and 2.0.0-preview9 carries
GHSA-v5pm-xwqc-g5wc — both high-severity advisories the module rules forbid, and the
second would also force a `Microsoft.OpenApi` bump that breaks Swashbuckle 7.2.0. SharpYaml
2.1.1 installs with no advisory and parses the committed YAML into a tree the test compares
as canonical JSON.

**The health check is now a described operation.**
It was the only operation in the document with no `operationId` and no `content` on its
`200` — the one a consumer could not bind to. It now has a name, a summary, a declared
response type and a worked example.

**The trip list was not built, and the gap is recorded.**
`GET /api/v1/trips` does not exist. The story names trips in scope; the unit brief says
*"New endpoints — this unit changes the shape of existing ones, it does not add features."*
The brief wins, because the trip list belongs to unit 003. The gap is named in this log, in
the audit and in the state file rather than hidden behind a passing test.

**The cross-tenant audit uses two callers.**
The HR officer for the HR endpoints, the FleetManager for the mobile endpoint. The rule
being tested is the tenant, so the role is satisfied first and the tenant is then the only
thing left to refuse. One caller for all eight cases answered `403` on the template `PUT`
before the tenant was ever consulted — which is the audit working, on the wrong endpoint.

**One assembly, two reports.**
Both test projects reference the same production assembly, so both coverage reports
instrument the same 4385 lines. The project's real coverage is the **union** of the lines each
project reached — 90.81% merged. The API-only figure, 89.19%, is what the integration suite
reaches on its own. Reporting one without saying which it is would be a number that says
nothing.

**This is the last bolt. Everything after this is verification.**
