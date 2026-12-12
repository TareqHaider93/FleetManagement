---
id: ddd-01-domain-model
bolt: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
stage: model
created: 2026-12-13T00:00:00Z
updated: 2026-12-13T00:00:00Z
---

# Domain Model: Fleet Documents and Expiry

## Purpose

This model covers the trucks, the three legal documents each truck holds, and the rule that
decides whether a document has expired. The rule is one comparison against the server's Dhaka
date, and the whole unit exists to get that comparison right.

## Bounded Contexts

| Context | Responsibility | In this bolt |
|---------|----------------|--------------|
| **Fleet** | Trucks, documents, expiry | Everything |
| **Access & Tenancy** | Who the caller is, which company they belong to | Inherited — the scope, the error contract |
| **Trips** | Trips, drivers, the mobile surface | Not yet — unit 003 |
| **Letters** | Templates, letters, dispatch, log | Not yet — units 004, 006, 007 |
| **Rules** | HR rules as data | Not yet — unit 005 |

Fleet is a separate context from Access & Tenancy but shares its tenant boundary: every truck
and every document carries the `ClientCompanyId` that context defines, and every query is
scoped by the scope that context resolves.

## Entities

### Truck

A vehicle in the fleet, owned by a client company.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Id` | `int` | Identity key |
| `ClientCompanyId` | `int` | The tenant that owns the truck |
| `PlateNumber` | `string` | Required. The registration plate, unique across the system |
| `PlateNumberBn` | `string` | The plate in Bangla — the module rule that names work in Bangla |
| `Model` | `string` | The vehicle model. Free text |
| `IsActive` | `bool` | An inactive truck is not assignable, but its documents stay |
| `CreatedAtUtc` | `DateTime` | Stored in UTC |

**Invariants**
- `PlateNumber` is unique across the system. Two trucks with the same plate would make the
  seeded data ambiguous and a driver's assignment ambiguous.
- `ClientCompanyId` is required. A truck with no company has no scope, and a query with no
  scope returns nothing — the scope can never widen.
- A truck is never deleted. A truck that leaves the fleet is deactivated, because its documents
  and its trip history are the reason the letter unit can say what happened.

### TruckDocument

One of a truck's three legal documents. A licence, a registration or an insurance.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Id` | `int` | Identity key |
| `ClientCompanyId` | `int` | The tenant, copied from the truck |
| `TruckId` | `int` | The truck the document belongs to |
| `DocumentType` | `DocumentType` | `Licence`, `Registration` or `Insurance` |
| `Number` | `string` | Required. The document's own number |
| `ExpiryDate` | `DateOnly?` | The civil day the document stops being valid. **A `date`, not a `datetime`** |
| `IssuedBy` | `string` | Who issued it. Free text |
| `IsActive` | `bool` | A superseded document is deactivated, not deleted |
| `CreatedAtUtc` | `DateTime` | Stored in UTC |

**Invariants**
- `ExpiryDate` is nullable. A document with no expiry date is **non-expiring**, not expired —
  the two are different facts and the difference decides whether a truck can move.
- `ExpiryDate` is a `DateOnly`, mapped to SQL Server's `date`. A timestamp would drag a
  timezone into a value that is a civil day, and the bug would only surface on the expiry
  date itself.
- One active document of each type per truck. A renewed licence is a new record and the old
  one is deactivated, so the history of a truck being out of date is never lost.
- `ClientCompanyId` is required and always equals the truck's own company.

### DocumentType

The three legal documents, as an enum.

| Value | Meaning |
|-------|---------|
| `Licence` | The driving licence |
| `Registration` | The vehicle registration |
| `Insurance` | The insurance certificate |

All three block a trip — decision O6. The type is an enum rather than a free string so the
expiry error can name the document in words without a lookup table.

## Value Objects

### ExpiryStatus

The state of one document on one Dhaka date.

| Attribute | Type | Notes |
|-----------|------|-------|
| `DocumentId` | `int` | The document the status is about |
| `DocumentType` | `DocumentType` | Which document it is |
| `ExpiryDate` | `DateOnly?` | The stored civil date, unchanged |
| `IsExpired` | `bool` | The verdict |
| `IsNonExpiring` | `bool` | True when there is no expiry date at all |

**Invariants**
- `IsExpired` and `IsNonExpiring` are never both true. A document with no expiry date cannot
  have expired.
- The status is a value computed on read. It is never stored in a column, because a stored
  verdict drifts the moment the date changes.

### ExpiredDocumentSummary

What the refusal names. The endpoint that refuses a truck says which documents are the
problem, so the driver or the fleet manager knows what to fix.

| Attribute | Type | Notes |
|-----------|------|-------|
| `DocumentType` | `DocumentType` | Which document expired |
| `Number` | `string` | The document's number |
| `ExpiryDate` | `DateOnly?` | The day it expired |

### DhakaDay

The civil date in `Asia/Dhaka`, wrapped so it cannot be confused with a UTC date.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Date` | `DateOnly` | The civil day |

**Invariants**
- A `DhakaDay` is never built from a client-supplied value. It comes from the injected clock
  and nothing else.

## Domain Services

### ExpiryPolicy

The one place the expiry rule lives.

| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `IsExpiredOn` | Whether a document has expired on a given Dhaka date | The document, the Dhaka day | `expiry_date < dhakaToday` |
| `StatusOf` | The status of one document on a given Dhaka day | The document, the Dhaka day | An `ExpiryStatus` |
| `StatusesOf` | The status of every active document of a truck | The truck's documents, the Dhaka day | The list of statuses |
| `ExpiredDocumentsOf` | The expired documents of a truck | The truck's documents, the Dhaka day | The list of `ExpiredDocumentSummary` |

**Invariants**
- The comparison is `expiry_date < today_in_dhaka`. The expiry date itself is **still valid**,
  for the whole of that day. The naive reading — "expired when the expiry date is in the past"
  — blocks a truck at 00:01 on the expiry date, stopping a fleet that was compliant the
  previous minute.
- A document with no expiry date never expires.
- The Dhaka day comes from the injected clock. The client's clock is never consulted.

### Clock

The system clock, read in one place.

| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `UtcNow` | The current instant | Nothing | The current UTC time |
| `DhakaToday` | The current civil date in Dhaka | Nothing | The `DateOnly` the expiry is judged against |

**Invariants**
- Nothing else calls `DateTime.UtcNow`. A test injects a clock frozen on the expiry date
  rather than mocking the system time.
- The conversion goes through `TimeZoneInfo`, not a hardcoded offset. Dhaka has no daylight
  saving, so UTC+6 all year — but a hardcoded offset is a silent bug the first time anyone
  asks about a different zone.

## Domain Events

### DocumentRecorded

A document was recorded against a truck.

| Attribute | Type | Notes |
|-----------|------|-------|
| `TruckId` | `int` | The truck |
| `DocumentType` | `DocumentType` | Which document |
| `DocumentId` | `int` | The recorded document |
| `ExpiresOn` | `DateOnly?` | The expiry date, if it has one |

### DocumentExpired

A document passed its expiry date. This is the trigger the letter unit will hang its rules on,
so the event carries enough to name the document.

| Attribute | Type | Notes |
|-----------|------|-------|
| `TruckId` | `int` | The truck |
| `DocumentType` | `DocumentType` | Which document |
| `DocumentId` | `int` | The expired document |
| `ExpiryDate` | `DateOnly` | The day it expired |

**Note.** The event is raised by the evaluator, not stored. Nothing in this unit subscribes to
it; unit 005's rule evaluator and unit 006's dispatcher are the subscribers.

## Repository Interfaces

| Interface | Responsibility |
|-----------|----------------|
| `ITruckRepository` | Load a truck by id, list a company's trucks, save a truck |
| `ITruckDocumentRepository` | Load a truck's documents, load one document by id, save a document, find a truck's active document of a type |

**Invariants**
- Every read takes the `TenantScope` as a required argument and filters on
  `ClientCompanyId` in the data-access layer. A repository that forgot its scope would return
  another company's truck, so the scope is not optional and not a parameter the caller can
  leave null.
- The document repository returns a truck's documents through the truck's own scope, so a
  document cannot be read by naming its id and skipping the truck.

## Ubiquitous Language

| Term | Meaning | Not |
|------|---------|-----|
| **Truck** | A vehicle in a client company's fleet | Driver, vehicle registration |
| **Document** | One of a truck's three legal documents | Letter, file, attachment |
| **Licence** | The driving licence | Permit |
| **Registration** | The vehicle registration certificate | Registration of the driver |
| **Insurance** | The insurance certificate | Policy number |
| **Expiry date** | The last civil day the document is valid | The moment it expires |
| **Expired** | `expiry_date < today in Dhaka` | Expiring, due, about to expire |
| **Non-expiring** | A document with no expiry date | Valid forever, unlimited |
| **Dhaka day** | The civil date in `Asia/Dhaka` | UTC date, local date |
| **Block** | Refuse an assignment or a start because a document expired | Reject, fail, error |

## Invariants Carried Forward

From unit 001, still binding here:

- The tenant scope lives in the data-access layer, never in an endpoint.
- Cross-tenant read is `404`, never `403`.
- Timestamps are stored in UTC and judged and displayed in `Asia/Dhaka`.
- The error contract is the shared `ApiErrorResponse` shape.
- Logging never carries a driver's name, a phone number or a document number.

New here:

- `ExpiryDate` is a `date`, not a `datetime`.
- Expiry is inclusive: `expiry_date < today_in_dhaka`.
- A document with no expiry date is non-expiring, not expired.
- The clock is injected. Nothing calls `DateTime.UtcNow` directly.
- The expiry status is computed on read, never cached.
- One active document of each type per truck; a replaced document is deactivated, not deleted.
- The refusal names each expired document.
