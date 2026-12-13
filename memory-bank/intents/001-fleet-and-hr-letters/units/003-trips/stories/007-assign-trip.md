---
id: 007-assign-trip
unit: 003-trips
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 003-trips
implemented: true
---

# Story: 007-assign-trip

## User Story

**As a** fleet manager
**I want** to assign a truck and a driver to a trip
**So that** the trip is owned before it runs

## Acceptance Criteria

- [x] **AC7.1** — Given a valid truck and a valid driver, when I assign them to a trip, then the trip is created with the truck, the driver, the origin and the destination.
- [x] **AC7.2** — Given a truck whose documents have expired, when I assign it, then the assignment is refused and names the expired document.
- [x] **AC7.3** — Given an assignment with a missing required field, when I save it, then the response is 422 and names the field.

## Technical Notes

- The trip is created in the `assigned` state, with `StartedAtUtc` null.
- The trip's company comes from the **token**, never from the request body, so a caller cannot
  file a trip under another company.
- The expiry check runs here, at assignment, using the injected Dhaka date. A refusal is a
  `409` naming each expired document — the shape proven in story 006.
- The `Driver` entity is created in this unit: a driver exists in the fleet records whether or
  not they have a login. `UserId` is optional; `PreferredLanguage` decides the language of the
  letters in unit 006.
- The trip is created through the versioned mobile surface at `/api/v1/mobile/v1/trips`, with
  the `Idempotency-Key` header.

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope)
- 002-fleet-documents-and-expiry — the expiry check (story 006)

### Enables
- 008-idempotent-trip (A retried trip creation returns the original trip)
- 009-start-trip-mobile (Start a trip through the versioned mobile API)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Valid truck, valid driver | Trip created in `assigned` |
| Expired document on the truck | `409`, naming the document |
| Missing `origin` or `destination` | `422`, naming the field |
| Driver with no login | Accepted — `UserId` is null |
| Body carries another company's id | Ignored — the company comes from the token |

## Out of Scope

- The idempotency replay — story 008
- Starting the trip — story 009
- Completing a trip — the state exists, but no endpoint moves a trip into it
- The trip list endpoint's paging and filtering — unit 008
