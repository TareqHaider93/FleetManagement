---
id: 009-start-trip-mobile
unit: 003-trips
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 003-trips
implemented: true
---

# Story: 009-start-trip-mobile

## User Story

**As a** driver
**I want** to start my trip through the versioned mobile API
**So that** the trip record reflects reality

## Acceptance Criteria

- [x] **AC9.1** — Given a driver with a valid token, when they start their assigned trip, then the trip is started.
- [x] **AC9.2** — Given a truck whose documents have expired, when the driver starts the trip, then the start is refused and the response names the expired document.
- [x] **AC9.3** — Given a driver, when they start a trip assigned to another driver, then the response is 404.
- [x] **AC9.4** — Given a caller, when they call the mobile surface, then the path is versioned under /api/v1/mobile/v1 and the version appears in the OpenAPI document.

## Technical Notes

- The mobile surface is a separate endpoint group mounted alongside the public `/api/v1`
  group. The mobile contract versions independently of the public REST surface — decision O1.
- The route is `POST /api/v1/mobile/v1/trips/{id}/start`.
- The trip moves from `assigned` to `started`, and `StartedAtUtc` is set. `completed` is
  modelled but not reachable — the brief asks for assignment and start, and a completion
  endpoint with no stated requirement would be inventing scope.
- The expiry check **runs again at start**. A document can expire between the assignment and
  the start, so the start does not trust the assignment. The refusal is a `409` naming the
  document.
- A trip assigned to another driver answers `404`, not `403` — the tenant-boundary rule, and
  the driver-scoping rule, both apply.
- The mobile surface is mounted so its version segment appears in the OpenAPI document.

## Dependencies

### Requires
- 007-assign-trip (Assign a truck and a driver to a trip)
- 008-idempotent-trip (A retried trip creation returns the original trip)

### Enables
- 006-letter-dispatch — a letter may be triggered by a trip, and the letter log refers to one

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Driver starts their own assigned trip | `started`, with `StartedAtUtc` set |
| Truck's document expired since assignment | `409`, naming the document |
| Driver starts another driver's trip | `404` |
| Trip already started | `409` — the state does not allow it |
| Trip in an unknown state | `409` |

## Out of Scope

- Completing a trip
- GPS tracking
- The mobile app itself — the phone is a *caller* of this API, not part of it
