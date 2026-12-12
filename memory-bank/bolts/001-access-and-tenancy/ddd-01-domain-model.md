---
id: ddd-01-domain-model
bolt: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
stage: model
created: 2026-12-12T00:00:00Z
updated: 2026-12-12T00:00:00Z
---

# Domain Model: Access and Tenancy

## Purpose

This model covers the tenant boundary, the token that carries it, and the error contract the
whole API answers with. It is the model the other seven units inherit; if the boundary here is
loose, every later unit is loose too.

## Bounded Contexts

| Context | Responsibility | In this bolt |
|---------|----------------|--------------|
| **Access & Tenancy** | Who the caller is, which company they belong to, what they may do | Everything |
| **Fleet** | Trucks, documents, expiry | Not yet — unit 002 |
| **Trips** | Trips, drivers, the mobile surface | Not yet — unit 003 |
| **Letters** | Templates, letters, dispatch, log | Not yet — units 004, 006, 007 |
| **Rules** | HR rules as data | Not yet — unit 005 |

Access & Tenancy is the shared kernel: every other context's entities carry the
`ClientCompanyId` this context defines, and every other context's queries are scoped by the
scope this context resolves.

## Entities

### ClientCompany

The tenant. Acme Logistics serves three of them. The depot is shared, but the data is not —
a truck document belongs to the client company that owns the truck, and a letter belongs to
the company the driver works for.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Id` | `int` | Identity key |
| `Name` | `string` | English name, required |
| `NameBn` | `string` | Bangla name — the module rule that names work in Bangla |
| `CreatedAtUtc` | `DateTime` | Stored in UTC |

**Invariants**
- `Name` is unique across the system — two companies with the same name would make the
  seeded sign-in ambiguous.
- A company is never deleted; a company with history is deactivated.

### ApplicationUser

A person who signs in. Extends ASP.NET Core Identity, so the password hash, the security
stamp and the role links live on the Identity tables in the same `FleetDbContext`.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Id` | `string` | Identity key (string, not int — Identity's default) |
| `UserName` | `string` | The sign-in name, unique |
| `PasswordHash` | `string` | Identity's hash. Never plain text, never logged |
| `ClientCompanyId` | `int` | The tenant this user belongs to |
| `DriverId` | `int?` | Set only for a driver. Links to `Driver` in unit 003 |
| `IsActive` | `bool` | An inactive user is refused at sign-in with `401` |
| `Language` | `string` | `en` or `bn` — the language the driver's letters are written in |
| `CreatedAtUtc` | `DateTime` | Stored in UTC |

**Invariants**
- `ClientCompanyId` is required. A user with no company has no scope, and a query with no
  scope returns nothing — the scope can never widen.
- `DriverId` is set for the `Driver` role and null for every other role.
- `IsActive = false` means no token is issued, even with the right password.

### ApplicationRole

A role. Identity's role store, on the same EF Core model.

| Role | Name | What it may do |
|------|------|----------------|
| Fleet manager | `FleetManager` | Fleet, documents, trips, drivers |
| HR officer | `HrOfficer` | Letter templates, rules, letters, the log |
| Operations director | `OperationsDirector` | Everything, including rule activation |
| Driver | `Driver` | Only their own trips and their own letters |

**Invariants**
- A role name is unique.
- The four roles are seeded. A role is not created at runtime — the brief asks for no
  administration surface.

## Value Objects

### TenantScope

The resolved scope of a request. **This is the value object the whole system rests on.**

| Attribute | Type | Notes |
|-----------|------|-------|
| `ClientCompanyId` | `int` | The company the caller belongs to |
| `UserId` | `string` | The caller's user id |
| `Role` | `string` | The caller's role |
| `DriverId` | `int?` | The caller's driver id, when they are a driver |

**Invariants**
- A scope always has a `ClientCompanyId`. There is no "unscoped" scope.
- `DriverId` is set if and only if the role is `Driver`.
- The scope is built **only** from the claims of a validated token. It is never built from a
  request body, a query string or a caller-controlled header — a caller that could name its
  own company would own the whole system.

### AccessToken

The issued token and its expiry.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Token` | `string` | The signed JWT |
| `ExpiresAtUtc` | `DateTime` | The moment it stops being valid |
| `ExpiresAt` | `DateTime` | The same moment in Dhaka time, for display |
| `TokenType` | `string` | `Bearer` |

### ApiError

One failure, about one field.

| Attribute | Type | Notes |
|-----------|------|-------|
| `Field` | `string` | The name of the field at fault. `"body"` when the fault is the request as a whole |
| `Code` | `string` | A stable machine code — `required`, `invalid`, `expired`, `not_found`, `forbidden`, `unauthorized`, `conflict` |
| `Message` | `string` | A human message, safe to show on a phone |

**Invariants**
- A validation error always names the field. "The request body is invalid" is not an error
  message; `{"field": "password", "code": "required", "message": "..."}` is.
- A message never carries a stack trace, a password, a token, a driver's name or a phone
  number.

### ApiErrorResponse

The body every failure returns. One shape for the whole API.

```json
{ "errors": [ { "field": "expiryDate", "code": "expired", "message": "The licence expired on 2026-12-10." } ] }
```

**Invariants**
- Never empty — at least one error.
- Every error has all three members. An error with a null field is not an error.
- The body never distinguishes "does not exist" from "belongs to someone else". Both are the
  same `404` body, so a caller cannot probe for the existence of another company's record.

## Domain Services

### ScopeResolver

Turns an authenticated principal into a `TenantScope`.

**Inputs**: the `ClaimsPrincipal` of a validated token.
**Outputs**: a `TenantScope`.
**Rules**: reads the user id, the client company and the role claims. Throws if the client
company claim is missing — a token without a scope is not a usable token, and the request is
answered `401` rather than being served unscoped.

### TokenIssuer

Turns a verified user into an `AccessToken`.

**Inputs**: an `ApplicationUser` and the role names.
**Outputs**: an `AccessToken` carrying the user id, the client company, the role and the
driver id.
**Rules**: refuses an inactive user. The expiry comes from the injected clock, so a test can
issue a token that has already expired.

### SignInService

Verifies a sign-in attempt.

**Inputs**: a user name and a password.
**Outputs**: the `ApplicationUser` on success.
**Rules**: uses Identity's `UserManager.CheckPasswordAsync`, so the comparison is
constant-time and the hash format is Identity's. A wrong user name and a wrong password give
the same answer — `401`, with the same body — so the endpoint does not reveal which user
names exist. A failed attempt never logs the password.

## Domain Events

| Event | Raised when | Carries |
|-------|-------------|---------|
| `UserSignedIn` | A token is issued | User id, client company, role — **never** the password or the token |
| `SignInRejected` | A sign-in is refused | User name, reason code — **never** the password |

The events exist for the audit trail. The log carries the request id, the user id and the
event; it never carries a password, a token, a driver's name or a phone number.

## Repository Interfaces

These are the ports. The adapters are EF Core, in `Data/`.

```csharp
public interface IClientCompanyRepository
{
    Task<ClientCompany?> FindByIdAsync(int id, CancellationToken ct);
    Task<ClientCompany?> FindByNameAsync(string name, CancellationToken ct);
    Task<IReadOnlyList<ClientCompany>> ListAsync(CancellationToken ct);
}

public interface IApplicationUserRepository
{
    Task<ApplicationUser?> FindByUserNameAsync(string userName, CancellationToken ct);
    Task<ApplicationUser?> FindByIdAsync(string id, CancellationToken ct);
    Task<IReadOnlyList<ApplicationUser>> ListByCompanyAsync(int clientCompanyId, CancellationToken ct);
}
```

Every method that can return a row a caller should not see takes the scope as an argument,
so the scope cannot be left off:

```csharp
public interface IScopedRecordRepository
{
    Task<IReadOnlyList<T>> ListAsync(TenantScope scope, CancellationToken ct);
    Task<T?> FindByIdAsync(TenantScope scope, int id, CancellationToken ct);
}
```

The concrete `T` is each unit's own entity. This interface is the shape the tenant boundary
takes for every table that follows.

## Aggregates

### ClientCompany (aggregate root)

Owns nothing else. Its invariant is that it exists and is named. A record that belongs to a
company does not belong to the company's aggregate — a truck belongs to the Fleet context and
carries a `ClientCompanyId`. The company is referenced by id, not composed.

### ApplicationUser (aggregate root)

Owns its own Identity role links. A user's `ClientCompanyId` is a reference, not a
composition — a user does not own its company and a company does not own its users
compositionally, because a company outlives the people in it.

### The tenant boundary, stated once

Every tenant-owned row carries a `ClientCompanyId`. Every read of such a row goes through a
query that has had the scope applied. There is exactly one way to obtain an unscoped
`DbSet`: to go around the data-access layer deliberately. That is the design property that
makes a forgotten scope a compile error rather than a leak.

## Ubiquitous Language

| Term | Meaning |
|------|---------|
| **Client company** | The tenant. The unit of isolation. Acme Logistics serves three. |
| **Scope** | The `TenantScope` resolved from the token: a company, a user, a role, optionally a driver |
| **Fleet manager** | The role that manages trucks, documents, trips and drivers |
| **HR officer** | The role that manages templates, rules, letters and the log |
| **Operations director** | The role that may do everything, including activating a rule |
| **Driver** | The role that sees only their own records |
| **Cross-tenant** | Belonging to another client company |
| **Not found** | The answer for a record that does not exist *and* for one that belongs to another company — deliberately the same answer |
| **Refused** | `403` — we know who you are and you may not do this |
| **Unauthenticated** | `401` — we do not know who you are |

The word "team" in the stories means the client company's own records. The fleet runs one
depot, so the company is the team boundary.

## Invariants Carried Forward

These are established here and inherited by every later unit:

1. **The scope is resolved from the token only.** Never from the request.
2. **The scope is applied in the data-access layer.** An endpoint does not filter.
3. **Cross-tenant is `404`.** Never `403`, never a different body, never a distinguishable
   timing.
4. **One error shape.** `{errors: [{field, code, message}]}`, on every failure, at every
   status code.
5. **`401` is unknown identity; `403` is known identity without permission.** They are never
   interchanged.
6. **Passwords are hashed and never logged.** Tokens are never written to a file or a log.
7. **Timestamps are stored in UTC** and read in Dhaka time.

## Open Questions

None. The brief, the module rules and ADRs 0001–0005 settle everything this bolt needs.
