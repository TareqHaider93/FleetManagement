---
id: ddd-02-technical-design
bolt: 003-trips
intent: 001-fleet-and-hr-letters
stage: design
created: 2026-12-13T00:00:00Z
updated: 2026-12-13T00:00:00Z
---

# Technical Design: Trips

## Architecture

A layered monolith, unchanged from units 001 and 002. The Trips context sits inside the same
ASP.NET Core project as the others, because the boundary between them is a convention the
compiler does not enforce.

```
Endpoints  ──▶  Trips (TripService, IdempotencyGuard)  ──▶  Data (EF Core)
                     ▲                                        │
                     │                                        ▼
              Common (clock, scope, errors)            Fleet (ExpiryPolicy)
```

The rule: the **idempotency guarantee lives in the database**, not in the application. The
application's job is to insert, notice the unique violation, fetch the original and answer
`200`. The index is what makes the guarantee hold under concurrency and across a restart.

## File Map

```
src/api/FleetManagement/
  Domain/Drivers/
    Driver.cs                     ← the entity
    PreferredLanguage.cs          ← the enum
  Domain/Trips/
    Trip.cs                       ← the entity
    TripStatus.cs                 ← the enum
  Contracts/
    TripContracts.cs              ← the request and response DTOs
  Trips/
    TripService.cs                ← assign and start
    IdempotencyGuard.cs           ← insert-then-catch
    TripEndpoints.cs              ← the public REST group
    MobileTripEndpoints.cs        ← the versioned mobile group
  Data/Configurations/
    DriverConfiguration.cs
    TripConfiguration.cs
  Data/Migrations/                ← the migration
  Data/Seed/                      ← the drivers and their trips
```

The `Domain/` folder holds the entities and the value objects. The `Trips/` folder holds the
domain services and the endpoints. `Contracts/` holds the DTOs — never in `Domain/`.

## Data Model

### Drivers

| Column | Type | Notes |
|--------|------|-------|
| `Id` | `int` | Identity, clustered |
| `ClientCompanyId` | `int` | Foreign key to `ClientCompanies`, required |
| `UserId` | `nvarchar(450)` | **Nullable.** The login, when the driver has one |
| `Name` | `nvarchar(200)` | Required |
| `NameBn` | `nvarchar(200)` | Required |
| `Phone` | `nvarchar(30)` | Required. **Never logged** |
| `PreferredLanguage` | `int` | The enum, stored as its integer |
| `TruckId` | `int?` | Foreign key to `Trucks`. Nullable — the usual truck |
| `IsActive` | `bit` | Required |
| `CreatedAtUtc` | `datetime2` | Required |

Indexes:
- `IX_Drivers_ClientCompanyId` — the scoped list.
- `UX_Drivers_UserId` — **filtered** on `UserId IS NOT NULL`. A driver with no login is
  allowed; two drivers sharing one login are not.

### Trips

| Column | Type | Notes |
|--------|------|-------|
| `Id` | `int` | Identity, clustered |
| `ClientCompanyId` | `int` | Foreign key to `ClientCompanies`, required |
| `TruckId` | `int` | Foreign key to `Trucks`, required |
| `DriverId` | `int` | Foreign key to `Drivers`, required |
| `IdempotencyKey` | `nvarchar(100)` | Required. The key the phone sent |
| `Status` | `int` | The enum, stored as its integer |
| `Origin` | `nvarchar(200)` | Required |
| `Destination` | `nvarchar(200)` | Required |
| `CreatedAtUtc` | `datetime2` | Required |
| `StartedAtUtc` | `datetime2` | **Nullable.** Null until the trip starts |

**The unique index that carries the guarantee:**

```sql
CREATE UNIQUE INDEX UX_Trips_ClientCompany_IdempotencyKey
    ON Trips (ClientCompanyId, IdempotencyKey);
```

It is unique **per company**, not globally. Two companies may use the same key without
colliding, because the key is only ever compared within the caller's own company.

The index is the whole mechanism. An application check — "does a trip with this key exist?"
followed by an insert — has a race window between the two statements: two concurrent requests
both see nothing, both insert, and two trips exist. The insert-then-catch order has no window,
because the insert itself is the test.

Other indexes:
- `IX_Trips_ClientCompanyId` — the scoped list.
- `IX_Trips_TruckId` — a truck's trips.
- `IX_Trips_DriverId` — a driver's trips.

## API Design

### The mobile surface

Decision O1: the mobile contract versions independently of the public REST surface. The
mobile routes live under `/api/v1/mobile/v1`, where the first `v1` is the public REST version
and the second is the mobile contract version.

| Method | Route | Purpose |
|--------|-------|---------|
| `POST` | `/api/v1/mobile/v1/trips` | Assign a truck and a driver to a trip |
| `POST` | `/api/v1/mobile/v1/trips/{tripId}/start` | Start a trip |

The `Idempotency-Key` header is **required** on the creation route. A missing or blank one is
a `422` naming the header — not a silently non-idempotent trip.

The surface is mounted as its own endpoint group with its own Swagger tag, so the version
segment appears in the OpenAPI document as its own path. AC9.4 asks for exactly that.

### The public surface

| Method | Route | Purpose |
|--------|-------|---------|
| `GET` | `/api/v1/drivers` | The company's drivers |
| `GET` | `/api/v1/trips/{tripId}` | One trip of the caller's own company |

The trip list's paging and filtering arrive in unit 008; until then a trip is read by id.

### Status codes

| Situation | Status | Body |
|-----------|--------|------|
| A trip created | `201` | The trip, with its `Location` header |
| A replay of the same key | `200` | The original trip. **Never a second `201`** |
| A trip started | `200` | The started trip |
| A missing or blank `Idempotency-Key` | `422` | The header named |
| A missing `origin` or `destination` | `422` | The field named |
| A truck with an expired document | `409` | Each expired document named |
| A trip already started | `409` | The state named |
| Another company's trip, or another driver's | `404` | Never `403` |

The `201` versus `200` distinction is the whole point of the replay. The phone cannot tell a
new trip from a replay unless the status code says so.

## The Assignment and the Start

Both paths run the same expiry check, and both refuse with the same shape:

```csharp
var expired = ExpiryPolicy.ExpiredDocumentsOf(documents, clock.DhakaToday);

if (expired.Count > 0)
{
    throw ExpiredDocumentException.Build(expired);
}
```

The refusal is the one built in unit 002, so the assignment and the start cannot drift from
each other. The check runs **again** at the start: a document can expire between the assignment
and the moment the driver sets off, and the start does not trust the assignment.

The assignment reads the truck's active documents from the database. The start reads them
again, for the trip's truck. Neither caches the verdict.

## The Idempotency Guard

```csharp
db.Trips.Add(trip);

try
{
    await db.SaveChangesAsync(cancellationToken);
    return (trip, IsNew: true);
}
catch (DbUpdateException exception) when (IsUniqueViolation(exception))
{
    // Another request with the same key got there first. The index decided, not us.
    var original = await db.Trips
        .InScope(scope)
        .FirstAsync(row => row.IdempotencyKey == key, cancellationToken);

    return (original, IsNew: false);
}
```

`IsUniqueViolation` reads SQL Server's error number `2601` (a unique index violation) and
`2627` (a unique constraint violation) out of the inner exception. Only those two are
caught — a foreign key violation or a not-null violation is a real failure and must not be
answered with somebody else's trip.

**The catch must not swallow the failed context state.** After a `DbUpdateException` the
`DbContext` still holds the failed entity, and a second `SaveChanges` would try to insert it
again. The guard therefore detaches the failed trip before fetching the original:

```csharp
db.Entry(trip).State = EntityState.Detached;
```

Without that, the replay path fails on the next write in the same scope — and the scope is
per request, so the failure would surface as a `500` on the replay.

**The common case adds no extra query.** The insert's outcome says whether it was new, so
there is no "does it exist?" read before the write.

## Security

- The trip's `ClientCompanyId` comes from the **token**, never from the request body. A
  request that names another company's id is ignored, and the trip is filed under the
  caller's own company.
- The truck and the driver are looked up **in scope**, so another company's truck is `404`
  before the expiry check runs. The check must not become an oracle that tells a caller which
  truck has an expired document.
- A driver may start only their own trip. The trip is loaded in scope **and** narrowed to the
  caller when the caller is a driver, so another driver's trip is `404` — not `403`.
- A trip created by a fleet manager has no driver scope; a manager may start any trip of their
  own company.
- The `Idempotency-Key` is echoed in the response, never logged. It is a client-supplied
  opaque token and carries no personal data, but it is not the application's to log.

## NFRs

| Requirement | How it is met |
|-------------|---------------|
| Trip creation within 250 ms at p95 | One insert, one select of the truck's documents, one select of the driver. No extra read for the idempotency check |
| The replay path adds no extra query in the common case | The insert's outcome says whether it was new |
| Coverage above 80% on the API project | Each endpoint gets a good-input and a bad-input test, each acceptance criterion gets a test named after it |
| The OpenAPI document matches the code | Regenerated from the running application and committed in the same change |

## Error Handling

Every failure goes through the shared `ApiExceptionHandler`, so the shape cannot drift
between endpoints.

| Failure | Where it is raised |
|---------|--------------------|
| A missing `Idempotency-Key` | The endpoint, before any query |
| A missing `origin` or `destination` | The endpoint, before any query |
| A truck or a driver of another company | The scoped lookup, as `404` |
| A truck with an expired document | `ExpiredDocumentException.Build`, as `409` |
| A trip already started | The domain rule, as `409` |
| A unique violation on the idempotency key | Caught by the guard, answered as `200` |

## External Dependencies

None. The mobile surface is called by a phone app that is not built here; the only thing the
API needs from it is the `Idempotency-Key` header.

## Migration and Seed

The migration adds `Drivers` and `Trips`, the two indexes and the foreign keys.

The seed adds:

- **Drivers** — one per seeded driver user, linked to their login, plus a driver with no
  login at all, so the optional link is exercised.
- **Trips** — one assigned trip for a valid truck, one started trip, and one trip for a truck
  whose insurance expired, so the refusal can be seen against real data.

The seed stays idempotent, like every other part of it: a row is inserted only when it is not
already there.

## Notes on Open Decisions

**O4 (retry) does not apply here.** The idempotency retry is not a background retry — it is
the phone's retry, answered synchronously. No jobs table is involved.

**The `Completed` state has no endpoint.** It is stored and it is in the enum, but nothing
moves a trip into it. The brief asks for assignment and start; a completion endpoint with no
stated requirement would be inventing scope.
