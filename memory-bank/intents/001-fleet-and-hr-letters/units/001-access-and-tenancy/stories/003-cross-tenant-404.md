---
id: 003-cross-tenant-404
unit: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 001-access-and-tenancy
implemented: true
---

# Story: 003-cross-tenant-404

## User Story

**As a** user
**I want** another company's record to answer 404
**So that** the API never reveals that it exists

## Acceptance Criteria

- [x] **AC3.1** — Given a record belonging to another client company, when the caller reads it by id, then the response is 404, never 403, and the body names no such record.
- [x] **AC3.2** — Given a record belonging to another client company, when the caller lists the collection it belongs to, then the record is absent from the result.

## Technical Notes

- Cross-tenant access is `404`, not `403`. A `403` would confirm the record exists, and the
  response must not reveal that — module rule M3.
- The `404` body must not leak the distinction between "does not exist" and "belongs to
  someone else", through the wording, the body shape, or the timing.
- The scope is applied in the data-access layer, so a record outside the scope is simply not
  found. The endpoint never sees it to reject it specially.
- The rule holds for reads and for lists. Unit 008 re-checks it on every endpoint added after
  this one.

## Dependencies

### Requires
- 001-sign-in (Sign in with a password and receive a token)
- 002-scoped-records (Records are scoped to the caller's company and, for a driver, to themselves)

### Enables
- Every later unit — the `404` rule is the tenant boundary's outward face

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Another company's record, by id | `404`, with a "no such record" body |
| Another company's record, in a list | Absent from the result |
| A record that does not exist at all | `404`, with the same body — indistinguishable |
| A driver asking for another driver's record in the same company | `404` |

## Out of Scope

- The error body shape in detail — unit 008 audits it
- Row-level security in the database
