---
id: 001-sign-in
unit: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 001-access-and-tenancy
implemented: true
---

# Story: 001-sign-in

## User Story

**As a** signed-in user
**I want** to sign in with my password and receive a token
**So that** I can call the API

## Acceptance Criteria

- [ ] **AC1.1** — Given a registered user with the right password, when they sign in, then a signed token carrying the user id, the client-company scope and the role is returned.
- [ ] **AC1.2** — Given a registered user with the wrong password, when they sign in, then the request is rejected with 401 and no token is returned.
- [ ] **AC1.3** — Given a request with no token or a malformed token, when it calls a protected endpoint, then the request is rejected with 401.
- [ ] **AC1.4** — Given a stored password, when the database is inspected, then it is stored as a hash, never as plain text.
- [ ] **AC1.5** — Given a user holding a token, when they call an endpoint reserved for another role, then the call is refused, because the role is checked on the server and not in the client.

## Technical Notes

- ASP.NET Core Identity with the EF Core store, on the same `FleetDbContext` and the same
  migration history as the fleet tables.
- JWT bearer via `Microsoft.AspNetCore.Authentication.JwtBearer`. The token carries the
  user id, the `ClientCompanyId` and the role — the scope is read from the token, not looked
  up per request.
- The role check is a server-side policy on every route. A client-side check is not
  authorisation.
- `401` means "we do not know who you are"; `403` means "we know who you are, and you may
  not do this"; a cross-tenant read is `404` (story 003).
- The password hash is never logged, and the token is never written to a committed file.
- ADR `docs/adr/0003-identity-and-jwt.md` fixes this choice.

## Dependencies

### Requires
- None — this is the first story of the first unit

### Enables
- 002-scoped-records (Records are scoped to the caller's company and, for a driver, to themselves)
- 003-cross-tenant-404 (Another company's record answers 404)
- Every later unit — every protected endpoint needs the token and the scope

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Wrong password | `401`, no token in the body, and no hint about which part was wrong |
| Missing token on a protected route | `401` |
| Malformed or expired token | `401` |
| Valid token, wrong role | `403` |
| Inactive user (`IsActive = false`) | `401` — the token is not issued |
| Two users in different companies | Each token carries its own `ClientCompanyId` |

## Out of Scope

- Password reset, email confirmation, social login
- A registration endpoint — users are seeded
- Refresh tokens
