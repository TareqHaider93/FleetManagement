---
id: 002-scoped-records
unit: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 001-access-and-tenancy
implemented: true
---

# Story: 002-scoped-records

## User Story

**As a** user
**I want** my records scoped to my company, and a driver to their own records only
**So that** I never see another's

## Acceptance Criteria

- [ ] **AC2.1** — Given a driver, when they list their records, then only records belonging to them are returned.
- [ ] **AC2.2** — Given a manager, when they list their team's records, then only records belonging to their own team are returned.
- [ ] **AC2.3** — Given a user of one client company, when they read any record, then the company filter is applied in the data-access layer, not in the endpoint.

## Technical Notes

- The tenant scope lives in the data-access layer. A query that forgot its scope cannot be
  written outside that layer — so a forgotten scope is a compile error rather than a leak.
- A driver is scoped **twice**: to their company, and to themselves. A driver in company A
  cannot see driver B's records in company A.
- The scope is resolved from the token's claims on every request. It is never read from a
  request body, a query string, or a header the caller controls.
- "Team" is the client company's own records; the fleet runs one depot, so the company is the
  team boundary.

## Dependencies

### Requires
- 001-sign-in (Sign in with a password and receive a token) — the token carries the scope

### Enables
- 003-cross-tenant-404 (Another company's record answers 404)
- Every later unit — every query in units 002 to 008 runs inside a scope

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Driver lists records | Only their own, and only within their own company |
| Manager lists records | All of the company's records |
| Scope applied in the endpoint instead of the data layer | A compile error, not a runtime leak |
| A record with a null company | Out of every scope — never returned |

## Out of Scope

- The `404` rule for another company's record — story 003
- Row-level security in the database — the scope is in the data-access layer
