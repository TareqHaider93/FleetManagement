---
unit: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Access and Tenancy

## Purpose

Sign-in, roles, and the tenant boundary. This unit makes the one guarantee the whole system
rests on: **no client company ever sees another client's data**, and no unauthenticated caller
reaches a protected endpoint.

It comes first because it is the riskiest assumption. If the boundary is wrong, every unit after
it is wrong too — and a cross-company leak is the worst failure this system can have.

## Scope

### In Scope
- The ASP.NET Core Identity setup on the EF Core model — users, roles, and `ClientCompanyId` on
  the user
- Sign-in: a valid password returns a token; a wrong password is `401`; a missing or malformed
  token is `401`
- The JWT: issuing, validating, and carrying the role and the client company
- The tenant scope, applied in the data-access layer so a query that forgot its scope cannot be
  written outside it
- The rule that another company's record answers `404`, not `403`
- The rule that a driver sees only their own records
- The typed error contract, which every later unit uses
- The migration and the seed: the three client companies, the roles, and the users in them

### Out of Scope
- Password reset, email confirmation, and social login — not in the brief
- The fleet, the trips and the letters — units 002, 003 and 004
- A registration endpoint — the brief does not ask for self-service signup; users are seeded
- Refresh tokens — the brief does not ask for them, and adding them speculatively is exactly the
  "future-proofing" the project rules forbid

---

## Assigned Requirements

| FR | Requirement | Priority |
|----|-------------|----------|
| FR-3 | Every record belongs to exactly one client company; another company's record answers `404` | Must |
| FR-7 | The API is the product — typed errors, a current OpenAPI document | Must |

---

## Domain Concepts

### Key Entities
| Entity | Description | Attributes |
|--------|-------------|------------|
| `ClientCompany` | A tenant. Acme Logistics serves three of them. | `Id`, `Name`, `NameBn`, `CreatedAtUtc` |
| `ApplicationUser` | A person who signs in — a driver, a fleet manager, an HR officer, or an operations director. Extends ASP.NET Core Identity. | `Id`, `UserName`, `PasswordHash`, `ClientCompanyId`, `DriverId?`, `IsActive` |
| `ApplicationRole` | A role. Identity's role store, on the same EF Core model. | `Id`, `Name` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `SignIn` | Verify a password and issue a token | user name, password | A JWT with the role and the client company claims, and its expiry |
| `ResolveScope` | Read the caller's client company and role from the token | The authenticated principal | The scope every query is filtered by |
| `Scope` | Apply that scope to a query | A queryable, the scope | A queryable that can only ever return the caller's rows |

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
| 001-sign-in | Sign in with a password and receive a token | Must | Complete |
| 002-scoped-records | Records are scoped to the caller's company and, for a driver, to themselves | Must | Complete |
| 003-cross-tenant-404 | Another company's record answers 404 | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| None | This is the foundation. It depends only on the stack. |

### Depended By
| Unit | Reason |
|------|--------|
| 002-fleet-documents-and-expiry | A document is stored and judged inside a tenant scope |
| 003-trips | A trip belongs to a company, and its idempotency key is unique per company |
| 004-letter-templates | A template belongs to a company |
| 005-letter-rules | A rule belongs to a company, and one active rule per company per trigger |
| 006-letter-dispatch | The cool-down is keyed on the client company |
| 007-dry-run-and-log | The letter log is scoped to a company |
| 008-api-contract | Every endpoint it audits is behind the auth this unit builds |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| None | Identity, JWT and the database are all in-process | Low |

---

## Technical Context

### Suggested Technology
ASP.NET Core Identity with the EF Core store, JWT bearer authentication from
`Microsoft.AspNetCore.Authentication.JwtBearer`, and the same `FleetDbContext` for the Identity
tables and the fleet tables. The ADR that fixes this choice is `docs/adr/0003-identity-and-jwt.md`.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| Identity tables | DB | EF Core, same migration history |
| `POST /api/v1/auth/login` | API | REST |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Client companies | SQL | 3 | Permanent |
| Users | SQL | ~120 | Permanent — a user is not deleted, only deactivated |
| Roles and user roles | SQL | 4 roles | Permanent |

---

## Constraints

- **Passwords are hashed** and never logged. Identity handles the hashing.
- **Every route is checked on the server.** A client-side check is not authorisation.
- **Cross-tenant access is `404`, not `403`** — the response must not reveal that the record
  exists. This is the module rule M3, and it is why the scope is applied in the data-access
  layer rather than as a check in the endpoint.
- **The token carries the client company**, so the scope is read from the token rather than
  looked up per request.
- **A driver is scoped twice** — to their company, and to themselves. A driver in company A
  cannot see driver B's records in company A.
- **The seed creates the users**, because the brief does not ask for a registration flow. The
  seeded passwords are documented in the README and are dev-only.

---

## Success Criteria

### Functional
- [x] A valid password returns a token carrying the role and the client company
- [x] A wrong password is rejected with `401`
- [x] A missing or malformed token is rejected with `401`
- [x] The password is stored hashed, never in plain text
- [x] Another company's record answers `404`
- [x] A driver sees only their own records
- [x] A role may not call another role's endpoint — it gets `403`

### Non-Functional
- [ ] Passwords, tokens and personal data never appear in the logs — *not test-enforced: the suite has no log capture, so this is true by inspection of the code rather than by a test.*
- [x] No password, key or token appears in any committed file
- [ ] The sign-in endpoint responds within 200 ms at p95 — *not test-enforced: there is no timing test on the sign-in endpoint.*

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors, and no rule was switched off to hide a warning
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 001-access-and-tenancy | DDD | 001-sign-in, 002-scoped-records, 003-cross-tenant-404 | The tenant boundary, the token and the error contract — complete and proven end to end |

---

## Notes

**The risk in this unit is the scope, not the sign-in.** Signing in is routine; applying a
tenant scope that a later unit cannot forget is not. The scope lives in the data-access layer,
so the only way to write an unscoped query is to go around that layer deliberately — which then
does not compile.

**The `404`, not `403`, rule cuts both ways.** It protects the tenant boundary, and it also
means a user who guesses an id gets the same answer whether or not the record exists. The
error contract must not leak that distinction through timing or through a different body.

**`401` versus `403` is a real distinction here.** `401` means "we do not know who you are" —
a missing or invalid token. `403` means "we know who you are, and you may not do this" — a
driver calling a fleet manager's endpoint. A cross-tenant read is neither; it is `404`.
