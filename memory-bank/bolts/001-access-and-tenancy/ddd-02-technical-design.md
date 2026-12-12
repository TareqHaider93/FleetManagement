---
id: ddd-02-technical-design
bolt: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
stage: design
created: 2026-12-12T00:00:00Z
updated: 2026-12-12T00:00:00Z
---

# Technical Design: Access and Tenancy

## Architecture Pattern

Layered monolith with a domain layer that owns the rules, a data-access layer that owns the
tenant boundary, and a thin endpoint layer that maps routes. This is ADR-0001 (minimal API)
and ADR-0004 (one API project, two test projects) applied to access and tenancy.

```
Endpoint layer      →  maps routes, binds models, returns results. No business logic,
                       no direct DbContext access.
Application layer   →  orchestration: sign-in, scope resolution. Domain services.
Domain layer        →  entities, value objects, invariants. No EF attributes, no HTTP types.
Data-access layer   →  DbContext, EF configurations, migrations, seed, the scoped-query
                       extensions that apply the tenant scope.
```

The one rule that shapes everything: **the tenant scope is applied in the data-access layer**.
An endpoint receives a `TenantScope` and hands it to a query; it never writes a `Where` clause
on `ClientCompanyId` itself.

## Layer Structure and File Map

```text
src/api/FleetManagement/
  Program.cs                       ← composition root: Identity, JWT, DbContext, seed, endpoints
  Auth/
    SignInRequest.cs               ← DTO: user name + password
    SignInResponse.cs              ← DTO: token, expiry, role, client company
    JwtTokenService.cs             ← issues and validates the token
    TokenClaims.cs                 ← the claim names, in one place
    SignInEndpoints.cs             ← POST /api/v1/auth/login
    Roles.cs                       ← the four role constants
  Common/
    Clock.cs                       ← IClock, SystemClock, Dhaka conversion
    Tenancy.cs                     ← TenantScope, ScopeAccessor, scoped query extensions
    Errors.cs                      ← ApiError, ApiErrorResponse, ErrorCodes
    Results.cs                     ← the result types endpoints return
    ExceptionHandling.cs           ← the middleware that turns any exception into the contract
  Contracts/
    ClientCompanyResponse.cs
    UserResponse.cs
  Data/
    FleetDbContext.cs
    Configurations/
      ClientCompanyConfiguration.cs
      ApplicationUserConfiguration.cs
      ApplicationRoleConfiguration.cs
    Migrations/
    Seed/
      SeedData.cs
      Seeder.cs
  Domain/
    Tenancy/
      ClientCompany.cs
      ApplicationUser.cs
      ApplicationRole.cs
  Endpoints/
    CompanyEndpoints.cs            ← GET /api/v1/companies (the tenant's own company)
    UserEndpoints.cs               ← GET /api/v1/users (scoped)
  Tenancy/
    ScopeResolver.cs               ← principal → TenantScope
```

Tests:

```text
src/tests/FleetManagement.Tests/       ← domain rules, no database, no network
  Auth/
    ScopeResolverTests.cs
    JwtTokenServiceTests.cs
src/tests/FleetManagement.Api.Tests/
  Auth/
    SignInEndpointTests.cs
  Tenancy/
    ScopedRecordTests.cs
    CrossTenantTests.cs
  Infrastructure/
    ApiFactory.cs                    ← WebApplicationFactory with InMemory swapped in
    SeededFactory.cs
```

## API Design

### `POST /api/v1/auth/login`

Public. No token required.

**Request**
```json
{ "userName": "acme.driver1", "password": "..." }
```

**Response 200**
```json
{
  "token": "<jwt>",
  "tokenType": "Bearer",
  "expiresAtUtc": "2026-12-12T06:00:00Z",
  "expiresAt": "2026-12-12T12:00:00+06:00",
  "userId": "…",
  "clientCompanyId": 1,
  "role": "Driver"
}
```

**Response 401** — wrong password, unknown user, or an inactive user. The body is identical in
all three cases, so the endpoint does not reveal which user names exist.

```json
{ "errors": [ { "field": "userName", "code": "unauthorized", "message": "The user name or password is not correct." } ] }
```

**Response 422** — a missing field.

```json
{ "errors": [ { "field": "password", "code": "required", "message": "The password is required." } ] }
```

### `GET /api/v1/companies/current`

Protected. Returns the caller's own company. The scope decides which row is returned — the
endpoint has no company id in the route.

**Response 200**
```json
{ "id": 1, "name": "Acme Logistics Ltd", "nameBn": "অ্যাকমি লজিস্টিকস লিঃ" }
```

### `GET /api/v1/users`

Protected. Restricted to `FleetManager`, `HrOfficer`, `OperationsDirector`. Returns the
caller's company's users — never another company's.

**Response 200**
```json
{ "items": [ { "id": "…", "userName": "acme.driver1", "role": "Driver", "clientCompanyId": 1 } ] }
```

This endpoint exists to give the tenant boundary something real to be proven against, in this
bolt. Unit 008 replaces this shape with the paged one.

**Response 403** — a `Driver` calling it.

**Response 401** — no token, a malformed token, or an expired token.

### The `404` demonstration

`GET /api/v1/users/{id}` is added in a later unit when there are records to look up by id.
In this bolt, the `404` rule is proven against `GET /api/v1/users/{id}`: reading a user of
another company answers `404` with the same body as reading a user id that does not exist.
The endpoint is:

```text
GET /api/v1/users/{id}   → 200, 401, 403, 404
```

`404` body:

```json
{ "errors": [ { "field": "id", "code": "not_found", "message": "No such record." } ] }
```

The wording says "no such record", not "no such user in your company". The two cases must be
indistinguishable.

## The Token

### Claims

| Claim | Type | Value | Why |
|-------|------|-------|-----|
| `sub` | `string` | the user id | the standard subject claim |
| `client_company_id` | `int` | the tenant | the scope is read from the token, not looked up |
| `role` | `string` | the role name | the policy check reads it |
| `driver_id` | `int` (optional) | the driver's id | the driver-level scope |
| `jti` | `string` | a unique token id | so a token can be traced without logging it |

Claim names live in `Auth/TokenClaims.cs` — one place, so a typo cannot silently change the
scope.

### Signing

HMAC-SHA256 with the key from configuration (`Jwt__Key`). The key must be at least 32 bytes;
the app refuses to start otherwise. A development default exists so a fresh clone runs with no
`.env`, and it is marked dev-only in the README.

### Validation

`JwtBearer` with `ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, `ValidateIssuerSigningKey`
all on. `ClockSkew` is 30 seconds — long enough for a phone's clock drift, short enough that an
expired token is not usable.

### Expiry

The lifetime comes from `Jwt__AccessTokenMinutes` (default 60), and the *issued* token's expiry
is computed from the injected `IClock`, so a test can issue a token that has already expired
and assert the `401`.

## The Tenant Scope

### `TenantScope`

```csharp
public sealed record TenantScope
{
    public int ClientCompanyId { get; }
    public string UserId { get; }
    public string Role { get; }
    public int? DriverId { get; }
    public bool IsDriver { get; }
}
```

A scope always has a company. There is no "unscoped" instance, so no query can be written
without one.

### Applying the scope

```csharp
public static IQueryable<Truck> InScope<Truck>(this IQueryable<Truck> query, TenantScope scope)
    where Truck : ITenantOwned
```

`ITenantOwned` is the marker every tenant-owned entity implements:

```csharp
public interface ITenantOwned
{
    int ClientCompanyId { get; }
}
```

The scope extension takes the scope as a required argument, so the compiler refuses a query
that has not been scoped. The driver-level scope is a second, separate extension:

```csharp
public static IQueryable<Truck> ForDriver<Truck>(this IQueryable<Truck> query, TenantScope scope)
    where Truck : ITenantOwned, IDriverOwned
```

which adds `DriverId == scope.DriverId` **on top of** the company filter — never instead of it.
A driver in company A can never see driver B's records in company A, and can never see
anything in company B.

### Resolving the scope

`ScopeResolver.Resolve(ClaimsPrincipal)` reads the claims of a validated token. It throws
`ScopeNotFoundException` if the company claim is missing — the request is answered `401`, never
served unscoped.

The scope is available to endpoints as a scoped service, populated per request from the
principal. It is never read from the request body, a query string or a caller-controlled
header.

## Security

| Concern | How it is handled |
|---------|-------------------|
| Password storage | ASP.NET Core Identity's `PasswordHasher` — PBKDF2, per-user salt. Never plain text, never logged |
| Password comparison | `UserManager.CheckPasswordAsync` — constant-time, and it re-hashes on demand if the hash is outdated |
| Token integrity | HMAC-SHA256, signed with the configured key; the key is validated at startup |
| Token lifetime | Configurable minutes, computed from the injected clock |
| Authorisation | Server-side policy per endpoint. `401` for unknown identity, `403` for known identity without permission |
| Tenant isolation | Applied in the data-access layer, never in the endpoint |
| Existence leaks | Cross-tenant reads answer `404` with the same body and wording as a row that does not exist |
| User enumeration | A wrong user name and a wrong password give the same `401` body |
| Injection | Every query is parameterised by EF Core. No string-built SQL anywhere |
| Log hygiene | Passwords, tokens, driver names and phone numbers are never logged. The sign-in log carries the user id, the client company and the outcome |
| Secret hygiene | No password, key or token in a committed file. The seeded passwords are dev-only and documented in the README |

## Data Model

### `ClientCompanies`

| Column | Type | Notes |
|--------|------|-------|
| `Id` | `int` | PK, identity |
| `Name` | `nvarchar(200)` | required, unique |
| `NameBn` | `nvarchar(200)` | required |
| `CreatedAtUtc` | `datetime2` | required |

### Identity tables

`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`,
`AspNetUserTokens`, `AspNetRoleClaims` — Identity's standard schema, on the same
`FleetDbContext` and the same migration history as the fleet tables.

`AspNetUsers` gains:

| Column | Type | Notes |
|--------|------|-------|
| `ClientCompanyId` | `int` | FK → `ClientCompanies.Id`. Required. Indexed |
| `DriverId` | `int?` | FK → `Drivers.Id`. Nullable — only drivers have one. Set in unit 003 |
| `IsActive` | `bit` | required, default `true` |
| `Language` | `nvarchar(10)` | `en` or `bn`. default `en` |

`DriverId` is created in this bolt as a nullable column without its FK constraint, because the
`Drivers` table arrives in unit 003. The constraint is added by that unit's migration. A
nullable column with no constraint is honest about not existing yet; a dangling FK would fail
the migration.

### Indexes

| Table | Index | Why |
|-------|-------|-----|
| `AspNetUsers` | `ClientCompanyId` | every scoped user query filters on it |
| `AspNetUsers` | `UserName` (unique) | Identity's own index |

## Error Handling

One shape, one producer.

```csharp
public sealed record ApiError(string Field, string Code, string Message);

public sealed record ApiErrorResponse(IReadOnlyList<ApiError> Errors);
```

The body is serialised as `{"errors": [{"field": …, "code": …, "message": …}]}` — camelCase,
because `JsonSerializerDefaults.Web` is the default in a minimal API.

### Status codes

| Situation | Status | Code |
|-----------|--------|------|
| Missing or invalid field | `422` | `required`, `invalid` |
| No token, malformed token, expired token | `401` | `unauthorized` |
| Authenticated but not permitted | `403` | `forbidden` |
| Not found, or belongs to another company | `404` | `not_found` |
| Conflicting write | `409` | `conflict` |

### Producing them

- **Model binding failures** — a `ValidationProblemDetails` is translated by the exception
  handler into the contract, with the offending field named. The translation is one method, so
  every binding failure in the whole API has the same shape.
- **Domain refusals** — endpoints return a `Result` type; the mapping from a result to a
  response is one method.
- **Unhandled exceptions** — the handler catches them, logs the exception *without* personal
  data, and returns a `500` in the same shape with the field `body` and the code `internal`.
  The stack trace never reaches the client.

### The `404` body

```json
{ "errors": [ { "field": "id", "code": "not_found", "message": "No such record." } ] }
```

"Not found" and "belongs to someone else" produce byte-identical bodies. The handler does not
distinguish them, and the endpoint never sees another company's row to distinguish it.

## Non-Functional Requirements

| NFR | How it is met | How it is checked |
|-----|---------------|-------------------|
| Sign-in under 200 ms at p95 | One user lookup, one hash verification, one HMAC sign | A benchmark test over the seeded users |
| Passwords never in the logs | The sign-in log carries the user id and the outcome only | A test that captures the log and asserts the password is absent |
| Tokens never in a committed file | The key comes from configuration; the dev default is documented as dev-only | A secrets sweep over the tracked files |
| No stack trace in a response | The handler builds the body itself | An API test that triggers an error and asserts the body shape |
| Coverage above 80% on the API project | Every acceptance criterion has a test | `make coverage` |
| The OpenAPI document matches the code | Swashbuckle generates it from the running app; it is regenerated in the same change | A diff against the committed `docs/api/openapi.yaml` |

## Seed

Three client companies, four roles, and the users in them. The seed runs at startup when
`Seed__Enabled` is true, which is the default for development.

### Client companies

| Id | Name | NameBn |
|----|------|--------|
| 1 | Acme Logistics Ltd | অ্যাকমি লজিস্টিকস লিঃ |
| 2 | Blue Ocean Transport | ব্লু ওশান ট্রান্সপোর্ট |
| 3 | Green Valley Cargo | গ্রিন ভ্যালি কার্গো |

### Roles

`FleetManager`, `HrOfficer`, `OperationsDirector`, `Driver`.

### Users

| User name | Company | Role | Language |
|------------|---------|------|----------|
| `acme.admin` | 1 | OperationsDirector | en |
| `acme.manager` | 1 | FleetManager | en |
| `acme.hr` | 1 | HrOfficer | en |
| `acme.driver1` | 1 | Driver | en |
| `acme.driver2` | 1 | Driver | bn |
| `blue.admin` | 2 | OperationsDirector | en |
| `blue.driver1` | 2 | Driver | en |
| `green.manager` | 3 | FleetManager | en |
| `green.driver1` | 3 | Driver | bn |

The seeded password is dev-only, documented in the README, and never written to a log. The
seed is idempotent — it inserts a row only if it is not already there, so a restart does not
duplicate it.

### The seed and the `404` test

Company 1 and company 2 both have a driver. A test signs in as `acme.driver1` and reads
`blue.driver1`'s id: the answer is `404`, and the body is identical to the body for a
user id that does not exist at all.

## External Dependencies

None. Identity, JWT and EF Core are all in-process. The database is SQL Server in a container,
and the API test project swaps it for EF Core InMemory so the suite needs no server.

## Migration

One migration, `InitialCreate`, in `Data/Migrations/`. It creates the Identity tables, the
`ClientCompanies` table and the extra `AspNetUsers` columns.

The API applies migrations at startup, so a fresh clone is tryable at once — the module rule.
In the API test project the migration is skipped, because the InMemory provider has no
migrations; the schema comes from the model.

## Implementation Order

1. `Common/Clock.cs`, `Common/Errors.cs`, `Common/Results.cs`, `Common/Tenancy.cs`
2. `Domain/Tenancy/*` — the entities, with no EF attributes
3. `Data/FleetDbContext.cs` and the configurations
4. `Auth/*` — the token service, the claims, the roles, the sign-in endpoint
5. `Tenancy/ScopeResolver.cs`
6. `Endpoints/CompanyEndpoints.cs`, `Endpoints/UserEndpoints.cs`
7. `Common/ExceptionHandling.cs` — the handler and the translation
8. `Program.cs` — wire it all up
9. The migration, then the seed
10. The tests

## Out of Scope

- Password reset, email confirmation, social login
- A registration endpoint — the brief does not ask for self-service signup
- Refresh tokens — not in the brief, and speculative
- Row-level security in the database — the scope is in the data-access layer
- Paging, sorting and filtering on the list endpoints — unit 008
