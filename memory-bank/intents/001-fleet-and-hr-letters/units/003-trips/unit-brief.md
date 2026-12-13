---
unit: 003-trips
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Trips

## Purpose

A trip is created once, started once, and only when it is safe. This unit assigns a truck and a
driver to a trip and starts it through the **versioned mobile API**, with the idempotency that
makes a dropped signal harmless.

It comes third because it retires two failures at once: the unsafe trip that leaves the depot
with an expired document, and the duplicate trip the drivers' app logs whenever the signal
drops.

## Scope

### In Scope
- The `Trip` entity, owned by a client company, with its states — `assigned`, `started`,
  `completed`
- The `Driver` entity, owned by a client company, with an optional link to a login and a
  preferred language
- Assigning a truck and a driver to a trip
- Creating a trip through the versioned mobile surface at `/api/v1/mobile/v1/trips`, with an
  `Idempotency-Key` header
- The unique index on `(ClientCompanyId, IdempotencyKey)`, and the replay that returns the
  original trip with `200` rather than a second `201`
- Starting a trip, refused when the truck's documents have expired
- The migration and the seed: drivers, trucks, and trips in each state

### Out of Scope
- The trip list endpoint's paging and filtering — unit 008
- Completing a trip — the brief asks for assignment and start; completion adds a state without a
  stated requirement
- GPS tracking — out of scope in the brief
- Route optimisation and fuel — out of scope
- A mobile app — the phone is a *caller* of this API, not part of it

---

## Assigned Requirements

| FR | Requirement | Priority |
|----|-------------|----------|
| FR-2 | Trips are created and started through the versioned mobile API; a retry never creates a second trip | Must |
| FR-1 | An expired licence, registration or insurance blocks assignment and trip start, judged in Dhaka time | Must |

---

## Domain Concepts

### Key Entities
| Entity | Description | Attributes |
|--------|-------------|------------|
| `Driver` | A person who drives. Exists in the fleet records whether or not they have a login. | `Id`, `ClientCompanyId`, `UserId?`, `Name`, `NameBn`, `Phone`, `PreferredLanguage`, `TruckId?` |
| `Trip` | A movement of a truck with a driver. | `Id`, `ClientCompanyId`, `TruckId`, `DriverId`, `IdempotencyKey`, `Status`, `Origin`, `Destination`, `CreatedAtUtc`, `StartedAtUtc?` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `Assign` | Create an assigned trip | The truck, the driver, the route, the idempotency key | The trip, or a `422` naming the expired document |
| `Start` | Move an assigned trip to `started` | The trip, the current Dhaka date | The started trip, or a `422` naming the expired document |
| `FindByIdempotencyKey` | Look up a trip by its company and key | The company, the key | The original trip, or nothing |

---

## Story Summary

| Metric | Count |
|--------|-------|
| Total Stories | 3 |
| Must Have | 3 |
| Should Have | 0 |
| Could Have | 0 |

### Stories
| Story ID | Title | Priority | Status |
|----------|-------|----------|--------|
| 007-assign-trip | Assign a truck and a driver to a trip | Must | Complete |
| 008-idempotent-trip | A retried trip creation returns the original trip | Must | Complete |
| 009-start-trip-mobile | Start a trip through the versioned mobile API | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| 001-access-and-tenancy | The tenant scope, and the identity a driver's optional login hangs off |
| 002-fleet-documents-and-expiry | The expiry check that blocks assignment and start |

### Depended By
| Unit | Reason |
|------|--------|
| 006-letter-dispatch | A letter may be triggered by a trip, and the letter log refers to one |
| 007-dry-run-and-log | The letter log shows the trip that triggered a letter |
| 008-api-contract | Its lists include trips and drivers |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| Driver phone app | The caller of the mobile surface. Not built here. | Medium — a flaky network is the reason the idempotency key exists |

---

## Technical Context

### Suggested Technology
EF Core entities over SQL Server. The idempotency guarantee is a unique index on
`(ClientCompanyId, IdempotencyKey)` — not an application check — so a retry that races the
original still cannot create a second trip. The mobile surface is a separate endpoint group
under `/api/v1/mobile/v1`, mounted alongside the public `/api/v1` group.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| `POST /api/v1/mobile/v1/trips` | API | REST, with the `Idempotency-Key` header |
| `POST /api/v1/mobile/v1/trips/{id}/start` | API | REST |
| `FleetDbContext` | DB | EF Core |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Drivers | SQL | 110 | Permanent |
| Trips | SQL | Growing — one per trip | Permanent; the idempotency key stays unique forever |

---

## Constraints

- **The idempotency key is unique per company, in the database.** The uniqueness is not an
  application check, because a check can be raced. Two concurrent requests with the same key
  must not produce two trips.
- **A replay returns `200` with the original trip**, never a second `201`. The phone cannot
  tell the difference between a new trip and a replay unless the status code says so.
- **The key is required on the mobile surface.** A missing key is a `422`, not a silently
  non-idempotent trip.
- **The expiry check runs twice** — once at assignment, once at start. A document can expire
  between the two, so the start re-checks rather than trusting the assignment.
- **The route prefix is `/api/v1/mobile/v1`.** The mobile contract versions independently of
  the public REST surface — decision O1.
- **The trip's company comes from the token**, never from the request body, so a caller cannot
  file a trip under another company.

---

## Success Criteria

### Functional
- [x] A truck and a driver can be assigned to a trip
- [x] A repeated idempotency key returns the original trip, not a second one
- [x] A different idempotency key creates a new trip
- [x] The uniqueness is enforced by the database — a concurrent duplicate is refused
- [x] A trip can be started through the mobile API
- [x] A trip start is refused when a document has expired, and the refusal names the document
- [x] The expiry check runs at start, not only at assignment

### Non-Functional
- [ ] Trip creation responds within 250 ms at p95, including the expiry check — *not test-enforced: there is no timing test on the trip-creation endpoint.*
- [ ] The replay path adds no extra query in the common case — the insert's outcome says
      whether it was new — *not test-enforced: the suite has no query counter, so this is true by inspection of the code rather than by a test.*

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 003-trips | DDD | 007-assign-trip, 008-idempotent-trip, 009-start-trip-mobile | The trip, the mobile surface, and the database constraint that makes a retry safe |

---

## Notes

**The idempotency key is the unit's real subject.** The trip itself is routine; the guarantee
that a retry cannot create a second trip is the hard part, because it has to hold under
concurrency and it has to hold across a process restart. That is why it is a unique index
rather than a lookup-then-insert.

**The replay path needs a decision.** When the insert violates the unique index, the original
trip is fetched by the key and returned with `200`. The alternative — checking for the key first
and inserting after — has a race window. The insert-then-catch order is deliberate.

**`Completed` is modelled but not reachable.** The trip's states include `completed`, because
the entity should describe the domain honestly, but no endpoint moves a trip into it. The brief
asks for assignment and start; a completion endpoint with no stated requirement would be
inventing scope. The state is there for the next unit to use, not for this one to expose.

**The driver's language is on the driver, not on the request.** `PreferredLanguage` decides
which language a letter is written in — that is unit 006, but the field lands here, because a
driver is first created in this unit.
