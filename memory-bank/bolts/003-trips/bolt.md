---
id: 003-trips
unit: 003-trips
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 007-assign-trip
  - 008-idempotent-trip
  - 009-start-trip-mobile
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T19:10:33Z'
current_stage: null
stages_completed:
  - model
  - design
  - implement
  - test
requires_bolts:
  - 001-access-and-tenancy
  - 002-fleet-documents-and-expiry
enables_bolts:
  - 006-letter-dispatch
requires_units:
  - 001-access-and-tenancy
  - 002-fleet-documents-and-expiry
blocks: true
complexity:
  avg_complexity: 3
  avg_uncertainty: 2
  max_dependencies: 2
  testing_scope: 3
---

# Bolt: 003-trips

## Overview

The trip, the mobile surface, and the database constraint that makes a retry safe. This bolt
retires two failures at once: the unsafe trip that leaves the depot with an expired document,
and the duplicate trip the drivers' app logs whenever the signal drops.

## Objective

Deliver the `Trip` and `Driver` entities, the versioned mobile surface at
`/api/v1/mobile/v1`, the unique index on `(ClientCompanyId, IdempotencyKey)`, the replay that
returns the original trip with `200`, and the assignment and start paths that refuse an
expired document — with a test for each of the 10 acceptance criteria.

## Stories Included

- **007-assign-trip**: Assign a truck and a driver to a trip (Must)
- **008-idempotent-trip**: A retried trip creation returns the original trip (Must)
- **009-start-trip-mobile**: Start a trip through the versioned mobile API (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. implement**: Complete → src/api/
- [x] **4. test**: Complete → ddd-03-test-report.md

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope)
- 002-fleet-documents-and-expiry (the expiry check)

### Enables
- 006-letter-dispatch (a letter may be triggered by a trip, and the letter log refers
  to one)

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 10 criteria, one test each, named after the criterion
- [x] Tests passing — 139 tests, 0 failures
- [ ] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] The migration and seed committed — drivers, trucks, and trips in each state
- [x] A test proving two concurrent requests with the same key produce exactly one trip
- [x] A test proving the replay returns `200`, not a second `201`

## Notes

**The idempotency key is the bolt's real subject.** The trip itself is routine; the guarantee
that a retry cannot create a second trip is the hard part, because it has to hold under
concurrency and across a process restart.

**The uniqueness lives in the database.** A unique index on `(ClientCompanyId, IdempotencyKey)`,
not an application check — a check can be raced. The insert-then-catch order is deliberate: the
check-then-insert order has a race window between the two statements.

**A replay returns `200`, never a second `201`.** The phone cannot tell the difference between
a new trip and a replay unless the status code says so.

**The expiry check runs twice.** A document can expire between the assignment and the start,
so the start re-checks rather than trusting the assignment.

**`Completed` is modelled but not reachable.** The entity should describe the domain honestly,
but no endpoint moves a trip into it — the brief asks for assignment and start, and a
completion endpoint with no stated requirement would be inventing scope.
