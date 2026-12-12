---
id: ddd-01-domain-model
bolt: 003-trips
intent: 001-fleet-and-hr-letters
stage: model
created: 2026-12-13T00:00:00Z
updated: 2026-12-13T00:00:00Z
---

# Domain Model: Trips

## Purpose

This model covers the trip, the driver it belongs to, the assignment that creates it and the
start that moves it on. The trip itself is routine. The hard part of this unit is not the
entity — it is the guarantee that a retried creation cannot produce a second trip, and that
guarantee belongs to the database rather than to the application.

## Bounded Contexts

| Context | Responsibility | In this bolt |
|---------|----------------|--------------|
| **Trips** | Trips, drivers, the mobile surface, idempotency | Everything |
| **Access & Tenancy** | Who the caller is, which company they belong to | Inherited — the scope, the error contract |
| **Fleet** | Trucks, documents, expiry | Inherited — the expiry check that blocks |
| **Letters** | Templates, letters, dispatch, log | Not yet — units 004, 006, 007 |
| **Rules** | HR rules as data | Not yet — unit 005 |

Trips is a separate context from Access & Tenancy but shares its tenant boundary: a trip and a
driver both carry the `ClientCompanyId` that context defines, and every query is scoped by the
scope that context resolves. Trips also reads Fleet, but only through the expiry check — the
trip context does not own a truck's documents.

## Entities

### Driver

A person who drives. Exists in the fleet records whether or not they have a login.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Id` | `int` | Identity key |
| `ClientCompanyId` | `int` | The tenant that owns the driver |
| `UserId` | `string?` | The login, when the driver has one. Optional |
| `Name` | `string` | Required. The driver's name |
| `NameBn` | `string` | The name in Bangla — the module rule that names work in Bangla |
| `Phone` | `string` | The driver's contact number. **Never logged** |
| `PreferredLanguage` | `PreferredLanguage` | `en` or `bn`. Decides the language of the letters |
| `TruckId` | `int?` | The truck the driver is normally assigned to. Optional |
| `IsActive` | `bool` | An inactive driver cannot be assigned to a trip |
| `CreatedAtUtc` | `DateTime` | Stored in UTC |

**Invariants**
- `ClientCompanyId` is required. A driver with no company has no scope, and a query with no
  scope returns nothing.
- `UserId` is **optional**. A driver exists in the fleet records whether or not they have a
  login — the brief has 110 drivers and a handful of logins. Making the login required would
  mean inventing 107 accounts.
- `UserId`, when present, is unique. Two drivers sharing one login would make the driver's own
  scope ambiguous.
- `PreferredLanguage` is the driver's own, not the caller's and not the request's. The letter
  unit reads it to decide which language a letter is written in.
- The driver's `ClientCompanyId` always equals the company of the user they are linked to.
- A driver's phone number never reaches a log.

### Trip

A movement of a truck with a driver.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Id` | `int` | Identity key |
| `ClientCompanyId` | `int` | The tenant, from the token — never from the body |
| `TruckId` | `int` | The truck making the movement |
| `DriverId` | `int` | The driver making it |
| `IdempotencyKey` | `string` | The key the phone sent. Unique **per company** |
| `Status` | `TripStatus` | `Assigned`, `Started` or `Completed` |
| `Origin` | `string` | Required. Where the trip starts |
| `Destination` | `string` | Required. Where the trip ends |
| `CreatedAtUtc` | `DateTime` | Stored in UTC |
| `StartedAtUtc` | `DateTime?` | Null until the trip starts |

**Invariants**
- `ClientCompanyId` comes from the **token**, never from the request body. A caller that could
  name its own company would own the whole system, and a trip filed under another company
  would make the letter log lie about who owns what.
- `IdempotencyKey` is required and unique **per company**. The uniqueness is a database index,
  not an application check — a check can be raced, an index cannot.
- `Origin` and `Destination` are required and non-blank. A trip without a route is not a trip.
- `StartedAtUtc` is null while the trip is `Assigned` and set once it is `Started`. The
  timestamp is written in UTC and displayed in Dhaka.
- `Status` and `StartedAtUtc` agree: `Started` implies a timestamp, and `Assigned` implies
  none.
- The truck and the driver belong to the **same company** as the trip. A trip is never
  cross-company, and the check is in the data-access layer like every other scope filter.
- A trip is never deleted. Its record is the reason the letter log can say what happened.

### TripStatus

The states of a trip.

| Value | Meaning |
|-------|---------|
| `Assigned` | The truck and the driver are named, and the trip has not moved |
| `Started` | The trip is under way |
| `Completed` | The trip has finished |

**Invariants**
- The states move forward: `Assigned` → `Started` → `Completed`. A trip never goes back.
- `Completed` is **modelled but not reachable** in this unit. The brief asks for assignment and
  start; a completion endpoint with no stated requirement would be inventing scope. The state
  is there for the next unit to use, not for this one to expose.
- The status is stored, not derived from `StartedAtUtc`. A trip's state is a fact about the
  business, and it is read far more often than it is written.

### PreferredLanguage

The language a driver's letters are written in.

| Value | Meaning |
|-------|---------|
| `En` | English |
| `Bn` | Bangla |

**Invariants**
- The language is the **driver's**, never the caller's and never the request's. A letter
  written in the wrong language is worse than no letter.
- The enum has two values rather than a free string, because a third value would be a language
  nobody has a template for, and the renderer would have to guess.

## Value Objects

### IdempotencyKey

The key the phone sent so a retry is harmless.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Value` | `string` | The key as sent, trimmed |

**Invariants**
- The key is **required** on the mobile surface. A missing or blank key is a `422` naming the
  `Idempotency-Key` header — not a silently non-idempotent trip. A trip created without a key
  is a trip that cannot be retried safely, and the phone will retry it.
- The key is scoped to a **company**. Two companies may use the same key without colliding,
  because the key is only ever compared within the caller's own company.
- The key is compared as an opaque string. It is a uuid in practice, but the domain does not
  insist on that — a phone that generates a different opaque token is still safe.

### TripRoute

Where the trip goes.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Origin` | `string` | Required, non-blank, trimmed |
| `Destination` | `string` | Required, non-blank, trimmed |

**Invariants**
- Both ends are required. A missing origin or destination is a `422` naming the field, not a
  trip with a blank end.
- The two may be the same. A trip that returns to the depot is a trip.

### ExpiryVerdict

The answer to "may this truck move today?", taken from Fleet.

| Attribute | Type | Notes |
|-----------|------|-------|
| `ExpiredDocuments` | `IReadOnlyList<ExpiredDocumentSummary>` | The expired documents, named. Empty when the truck may move |

**Invariants**
- The verdict is computed on read, against the server's Dhaka date from the injected clock.
  Never cached — a stored verdict drifts the moment the date changes.
- The verdict is the **same** one at the assignment and at the start. A document can expire
  between the two, so the start re-checks rather than trusting the assignment.

## Domain Services

### TripService

The two operations, and the guard that guards both.

| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `Assign` | Create an assigned trip | The truck, the driver, the route, the key, the company, the clock | The trip, or a refusal naming the expired document |
| `Start` | Move an assigned trip to `Started` | The trip, the clock | The started trip, or a refusal naming the expired document |
| `FindByIdempotencyKey` | Look up a trip by its company and key | The company, the key | The original trip, or nothing |

**Invariants**
- `Assign` checks the expiry **before** it writes. The truck is not allowed to leave the depot
  with an expired licence, and the refusal names each expired document.
- `Start` checks the expiry **again**. The assignment is not evidence that the documents were
  still valid when the driver set off.
- `Start` requires the trip to be `Assigned`. A trip that has already started cannot start
  again — the state does not allow it, and the answer is a `409`.
- `Assign` does not check whether the truck is already on a trip. The brief does not ask for
  that, and the check would need a rule about what "already on a trip" means — a started trip,
  or any trip at all. Inventing it here would be scope the requirements do not carry.

### IdempotencyGuard

The rule that a retry cannot create a second trip.

| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `Insert` | Insert the trip and let the index decide | The trip | The new trip, or the original one that already holds the key |

**Invariants**
- The order is **insert-then-catch**, not check-then-insert. The check-then-insert order has a
  race window between the two statements — two requests both see no trip, both insert, and the
  index refuses the second. The insert-then-catch order has no window, because the insert
  itself is the test.
- The catch is for the **unique index violation only**. A different database failure is a real
  failure and must not be answered with the original trip.
- The replay returns **`200` with the original trip**, never a second `201`. The phone cannot
  tell a new trip from a replay unless the status code says so.
- The common case adds no extra query: the insert's outcome says whether it was new.

## Domain Events

### TripAssigned

A truck and a driver were assigned to a trip.

| Attribute | Type | Notes |
|-----------|------|-------|
| `TripId` | `int` | The trip |
| `TruckId` | `int` | The truck |
| `DriverId` | `int` | The driver |
| `Origin` | `string` | Where it starts |
| `Destination` | `string` | Where it ends |

### TripStarted

A trip began.

| Attribute | Type | Notes |
|-----------|------|-------|
| `TripId` | `int` | The trip |
| `TruckId` | `int` | The truck |
| `DriverId` | `int` | The driver |
| `StartedAtUtc` | `DateTime` | When, in UTC |

**Note.** The events are raised by the service, not stored. Nothing in this unit subscribes to
them; unit 006's dispatcher is the subscriber, because a letter may be triggered by a trip.

## Repository Interfaces

| Interface | Responsibility |
|-----------|----------------|
| `IDriverRepository` | Load a driver by id, list a company's drivers, save a driver, find a driver by user id |
| `ITripRepository` | Load a trip by id, save a trip, find a trip by its company and idempotency key |

**Invariants**
- Every read takes the `TenantScope` as a required argument and filters on
  `ClientCompanyId` in the data-access layer. A repository that forgot its scope would return
  another company's trip, so the scope is not optional and not a parameter the caller can leave
  null.
- The trip repository's lookup by idempotency key is **scoped to the company**. The key is
  only unique within a company, so an unscoped lookup by key alone would return another
  company's trip.
- The trip repository exposes the **insert** separately from the save, so the guard can catch
  the unique violation and answer with the original trip.

## Ubiquitous Language

| Term | Meaning | Not |
|------|---------|-----|
| **Trip** | A movement of a truck with a driver | Journey, consignment, delivery |
| **Assignment** | Naming a truck and a driver to a trip, before it moves | Dispatch, allocation |
| **Start** | The moment the trip begins | Departure, launch |
| **Idempotency key** | The token the phone sends so a retry is harmless | Request id, nonce, trace id |
| **Replay** | A repeated request that returns the original trip | Duplicate, retry, conflict |
| **Driver** | A person who drives, with or without a login | User, operator |
| **Preferred language** | The language a driver's letters are written in | Locale, translation |
| **Expiry verdict** | Whether the truck may move today | Document status, check |

## Invariants Carried Forward

From unit 001:

- The tenant scope lives in the data-access layer, never in an endpoint.
- Cross-tenant read is `404`, never `403`.
- Timestamps are stored in UTC and judged and displayed in `Asia/Dhaka`.
- The error contract is the shared `ApiErrorResponse` shape.
- Logging never carries a driver's name, a phone number or a document number.

From unit 002:

- Expiry is inclusive: `expiry_date < today_in_dhaka`.
- The clock is injected. Nothing calls `DateTime.UtcNow` directly.
- The expiry status is computed on read, never cached.
- The refusal names each expired document.

New here:

- The idempotency key is unique **per company, in the database** — a unique index, never an
  application check.
- The order is insert-then-catch. Check-then-insert has a race window.
- A replay returns `200` with the original trip, never a second `201`.
- A missing or blank `Idempotency-Key` is a `422` naming the header.
- The trip's company comes from the token, never from the request body.
- The expiry check runs at the assignment **and** at the start.
- A trip assigned to another driver answers `404`, not `403`.
- `Completed` is modelled but not reachable.
