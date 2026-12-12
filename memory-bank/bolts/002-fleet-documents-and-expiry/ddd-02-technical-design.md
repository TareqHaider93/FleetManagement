---
id: ddd-02-technical-design
bolt: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
stage: design
created: 2026-12-13T00:00:00Z
updated: 2026-12-13T00:00:00Z
---

# Technical Design: Fleet Documents and Expiry

## Architecture

A layered monolith, unchanged from unit 001. The Fleet context sits inside the same ASP.NET
Core project as the Access & Tenancy context, because the boundary between them is a
convention the compiler does not enforce and a separate assembly would buy nothing at this
size.

```
Endpoints  ──▶  Fleet (domain services)  ──▶  Data (EF Core)
                     ▲
                     │
              Common (clock, scope, errors)
```

The rule: the expiry rule is a **pure function** in the Fleet context. It takes a document and
a Dhaka date and returns a verdict. It never touches the database, never reads a clock and
never reads configuration. That is what makes the boundary test possible without a database.

## File Map

```
src/api/FleetManagement/
  Domain/Fleet/
    Truck.cs                    ← the entity
    TruckDocument.cs            ← the entity
    DocumentType.cs             ← the enum
    ExpiryStatus.cs             ← the value object
    ExpiredDocumentSummary.cs   ← what the refusal names
  Fleet/
    ExpiryPolicy.cs             ← the pure rule — the whole point of the unit
    FleetEndpoints.cs           ← the endpoints
    FleetContracts.cs           ← the request and response DTOs
  Data/Configurations/
    TruckConfiguration.cs
    TruckDocumentConfiguration.cs
  Data/Migrations/              ← the migration
  Data/Seed/                    ← the trucks and their documents
```

The `Domain/` folder holds the entities and the value objects. The `Fleet/` folder holds the
domain service and the endpoints. The split follows the coding standards: an entity does not
know it is persisted, and the rule does not know it is near a database.

## Data Model

### Trucks

| Column | Type | Notes |
|--------|------|-------|
| `Id` | `int` | Identity, clustered |
| `ClientCompanyId` | `int` | Foreign key to `ClientCompanies`, required |
| `PlateNumber` | `nvarchar(50)` | Required, unique across the system |
| `PlateNumberBn` | `nvarchar(50)` | Required |
| `Model` | `nvarchar(100)` | Required |
| `IsActive` | `bit` | Required |
| `CreatedAtUtc` | `datetime2` | Required |

Indexes:
- `IX_Trucks_ClientCompanyId` — the scoped list.
- `UX_Trucks_PlateNumber` — unique.

### TruckDocuments

| Column | Type | Notes |
|--------|------|-------|
| `Id` | `int` | Identity, clustered |
| `ClientCompanyId` | `int` | Foreign key to `ClientCompanies`, required |
| `TruckId` | `int` | Foreign key to `Trucks`, required |
| `DocumentType` | `int` | The enum, stored as its integer |
| `Number` | `nvarchar(100)` | Required |
| `ExpiryDate` | `date` | **Nullable. `date`, not `datetime2`** |
| `IssuedBy` | `nvarchar(200)` | Required |
| `IsActive` | `bool` | Required |
| `CreatedAtUtc` | `datetime2` | Required |

Indexes:
- `IX_TruckDocuments_TruckId` — the truck's documents.
- `IX_TruckDocuments_ClientCompanyId` — the scoped list.

**No unique index on `(TruckId, DocumentType)`.** One active document of each type per truck
is the rule, and a filtered unique index enforces it:

```sql
CREATE UNIQUE INDEX UX_TruckDocuments_Active_Truck_Type
    ON TruckDocuments (TruckId, DocumentType)
    WHERE IsActive = 1;
```

The filter is what makes it correct. A renewed licence is a new row and the old one is
deactivated, so the history of a truck being out of date is never lost — and the database
still refuses two active licences on one truck.

## The Expiry Rule

```csharp
public static bool IsExpiredOn(DateOnly? expiryDate, DateOnly dhakaToday)
    => expiryDate.HasValue && expiryDate.Value < dhakaToday;
```

Two comparisons, no query, no clock. The `expiryDate.HasValue` guard is what makes a
document with no expiry date non-expiring rather than expired.

`ExpiryPolicy` wraps this with the shape the endpoints need:

```csharp
public static ExpiryStatus StatusOf(TruckDocument document, DateOnly dhakaToday)
public static IReadOnlyList<ExpiryStatus> StatusesOf(IEnumerable<TruckDocument> documents, DateOnly dhakaToday)
public static IReadOnlyList<ExpiredDocumentSummary> ExpiredDocumentsOf(
    IEnumerable<TruckDocument> documents, DateOnly dhakaToday)
```

The status is **computed on read**. There is no `IsExpired` column, because a stored verdict
drifts the moment the date changes, and the only thing that would refresh it is a nightly job
that has not been asked for.

## API Design

### `GET /api/v1/trucks/{truckId}/documents`

The expiry status of a truck's documents. Read by an HR officer or a fleet manager.

- Requires a company-wide role (fleet manager, HR officer, operations director).
- The truck is loaded through the scoped query, so another company's truck is `404`.
- Every document comes back with its own status, and the expired ones are named.

Response `200`:

```json
{
  "truckId": 1,
  "plateNumber": "DHA-1123",
  "todayInDhaka": "2026-12-13",
  "documents": [
    {
      "id": 11,
      "documentType": "Licence",
      "number": "DL-2026-4471",
      "expiryDate": "2026-12-13",
      "isExpired": false,
      "isNonExpiring": false
    },
    {
      "id": 12,
      "documentType": "Insurance",
      "number": "INS-2025-9910",
      "expiryDate": "2025-11-30",
      "isExpired": true,
      "isNonExpiring": false
    }
  ],
  "expiredDocuments": [
    { "documentType": "Insurance", "number": "INS-2025-9910", "expiryDate": "2025-11-30" }
  ]
}
```

`todayInDhaka` is in the response so a reader can see the date the verdict was made against,
without having to know the server's timezone.

### `POST /api/v1/trucks/{truckId}/documents`

Record a document against a truck. A licence, a registration or an insurance.

- Requires the HR officer role.
- Recording a document of a type the truck already has active **deactivates the old one**
  and stores the new one. The old row stays, so the history survives.
- A truck of another company is `404`.

Request:

```json
{
  "documentType": "Licence",
  "number": "DL-2026-4471",
  "expiryDate": "2026-12-13",
  "issuedBy": "Dhaka Metropolitan Police"
}
```

`expiryDate` is optional. Omitting it stores a non-expiring document.

Response `201`, the stored document with its status.

### Error contract

The shared shape from unit 001, unchanged.

| Status | When |
|--------|------|
| `401` | No token, or a malformed one |
| `403` | The role is not allowed to do this |
| `404` | No such truck, or another company's truck |
| `422` | A required field is missing or malformed. The body names the field |
| `409` | The request contradicts the current state |

## The Block Refusal

Story 006's rule — "an expired document blocks assignment and names the document" — has two
halves. The **shape** of the refusal is proved here; the **blocking** lands in unit 003 where
the assignment and the start live.

The refusal is built here so both callers use the same one:

```csharp
public static ApiException ExpiredDocumentsBlocked(IReadOnlyList<ExpiredDocumentSummary> expired)
```

It returns `409` and a body that names **each** expired document:

```json
{
  "errors": [
    {
      "field": "documents",
      "code": "expired_document",
      "message": "The truck has 1 expired document: Insurance (INS-2025-9910, expired on 2025-11-30)."
    }
  ]
}
```

One error, one message, every expired document named in it. A separate error per document
would make the client loop, and the count is already in the message.

`409` is the right status: the request is well-formed and the caller is allowed to make it,
but the truck's current state forbids it. `422` would blame the request, and `403` would say
the caller may not do this at all — neither is true.

## Security

| Concern | Handling |
|---------|----------|
| Another company's truck | The scoped query, in the data-access layer. `404` |
| A driver reading the fleet | The documents endpoint requires a company-wide role |
| Writing a document | The HR officer role only |
| Logging | The document number, the issuing authority and the driver's name are never logged. The truck id and the document type are |
| The date used for the verdict | The server's Dhaka date from the injected clock. A client-supplied date is never accepted |

## Error Handling

The existing exception pipeline is reused. `ApiExceptionHandler` maps `ApiException` to its
status code and its body, so the expiry refusal needs no new plumbing — it throws an
`ApiException` with `409` and the contract body.

## Non-Functional Requirements

| Requirement | How |
|-------------|-----|
| The expiry check adds no measurable latency | One comparison against an injected date. No query per document |
| The clock is injected | `IClock` is already registered. Nothing calls `DateTime.UtcNow` |
| The expiry date is a civil date | `DateOnly` mapped to SQL Server's `date` |
| Coverage above 80% on the API project | The rule is a pure function, so it is covered by unit tests with no database |
| The OpenAPI document stays current | The `openapi` command regenerates it and the contract test compares it with the committed file |

## External Dependencies

None. The clock is in-process and the database is already there.

## Implementation Order

1. The entities and the enum — `Truck`, `TruckDocument`, `DocumentType`.
2. The value objects — `ExpiryStatus`, `ExpiredDocumentSummary`.
3. `ExpiryPolicy` — the pure rule, with its unit tests, before anything calls it.
4. The EF configurations — the tables, the indexes and the filtered unique index.
5. The migration.
6. The contracts and the endpoints.
7. The seed — trucks with documents that are valid, expiring and expired.
8. The OpenAPI document, regenerated.

## Decisions

**No ADR.** ADR 0001–0005 and PROJECT.md D1–D3 already cover every decision this bolt makes.
The expiry rule is decision D1 in `PROJECT.md`, the document types are decision O6, and the
inclusive comparison is written out in the unit brief. There is nothing new to decide.

**The filtered unique index rather than a check in code.** A check in the code can be
forgotten; the index cannot. The unit brief says one active document of each type per truck,
and the database is the only place that rule holds for every writer, including a script run
against the database by hand.
