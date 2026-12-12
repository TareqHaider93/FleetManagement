---
id: 008-idempotent-trip
unit: 003-trips
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 003-trips
implemented: true
---

# Story: 008-idempotent-trip

## User Story

**As a** driver app
**I want** a retried trip creation to return the original trip
**So that** a dropped signal does not log two trips

## Acceptance Criteria

- [ ] **AC8.1** — Given a trip created with an idempotency key, when the same key is sent again, then the original trip is returned, not a second one.
- [ ] **AC8.2** — Given two requests carrying the same idempotency key, when they race, then exactly one trip exists, enforced by the database.
- [ ] **AC8.3** — Given a request with no idempotency key, when it creates a trip, then the request is rejected with 422 and names the missing header.

## Technical Notes

- The uniqueness is a **unique index on `(ClientCompanyId, IdempotencyKey)`** — not an
  application check. A check can be raced; an index cannot. Two concurrent requests with the
  same key must not produce two trips.
- The order is **insert-then-catch**, not check-then-insert. The check-then-insert order has a
  race window between the two statements; the insert-then-catch order has none.
- On a unique violation, the original trip is fetched by the key and returned with **`200`**,
  never a second `201`. The phone cannot tell a new trip from a replay unless the status code
  says so.
- A missing `Idempotency-Key` is a `422` naming the missing header — not a silently
  non-idempotent trip.
- The key is unique **per company**, so two companies may use the same key without colliding.
- The common case adds no extra query: the insert's outcome says whether it was new.

## Dependencies

### Requires
- 007-assign-trip (Assign a truck and a driver to a trip)

### Enables
- 009-start-trip-mobile (Start a trip through the versioned mobile API)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Same key, sequential requests | Second returns the original with `200` |
| Same key, concurrent requests | Exactly one trip row exists |
| Same key, different company | Two separate trips |
| Different key, same truck and driver | A second, distinct trip |
| Missing key | `422`, naming `Idempotency-Key` |
| Empty key | `422`, naming `Idempotency-Key` |

## Out of Scope

- Starting the trip — story 009
- Idempotency on any other endpoint — the mobile trip surface only
