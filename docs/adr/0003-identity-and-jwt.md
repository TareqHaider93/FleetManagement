# ADR 0003 — ASP.NET Core Identity with JWT bearer tokens

**Status:** Accepted

## Context

The module rules require sign-in "where the brief has users: passwords stored hashed, each role allowed only its own actions, and every route checked on the server". The brief has three kinds of user: **fleet managers**, **HR officers** and **drivers**.

There is a second, decisive constraint. The brief requires a **versioned mobile API for drivers**, and says "The API is the product. Errors a phone can show as they are, one call per screen." A phone client holds a token and attaches it per request; it does not maintain a browser cookie jar. The mobile surface therefore needs a bearer-token scheme.

The reference solution on this machine uses **OpenIddict** — a self-hosted OAuth 2.0 / OpenID Connect server — and its ADR 0001 explains the reasoning: hosted identity providers need cloud setup, and IdentityServer needs a commercial licence, so a self-hosted server was chosen.

## Options considered

### A. ASP.NET Core Identity with JWT bearer tokens

**For:** Identity handles password hashing, lockout and role storage out of the box, on the same EF Core model as the rest of the database. A single `POST /api/v1/auth/login` endpoint verifies the password and issues a signed JWT carrying the user id, company id and role. Bearer validation is a few lines of middleware. Small, legible, and exactly as much as the brief asks for.
**Against:** no refresh tokens and no third-party clients — if the brief later needs a driver app with long sessions, token refresh has to be added. The scheme is not a full OIDC provider, so no external identity provider can federate in.

### B. OpenIddict, mirroring the reference solution

**For:** a complete, standards-compliant OAuth 2.0 / OIDC server; refresh-token rotation and token storage; the learner has a working implementation to copy; no commercial licence, unlike IdentityServer.
**Against:** substantially more machinery than the brief needs — authorization code flow, client seeding, JWKS management, refresh rotation, token revocation — none of which the brief mentions. The brief's requirement is a versioned mobile API with bearer tokens, not a public identity platform. This is a lot of surface area to get right, and getting it wrong puts the security of the whole API at risk.

### C. Cookie authentication only

**For:** the simplest possible scheme in ASP.NET Core; no token handling at all.
**Against:** cookies do not fit a mobile client — the driver app would need a cookie container, and cross-origin mobile requests make cookie handling awkward. The brief's "one call per screen" on a phone points at a bearer token, and the versioned mobile API would need a second scheme anyway.

### D. Duende IdentityServer

**For:** the reference implementation of OpenID Connect in .NET.
**Against:** requires a commercial licence for production use, which the reference solution's ADR 0001 explicitly identifies as a problem for a publicly shared learning repository.

## Decision

**ASP.NET Core Identity for users, roles and password hashing, with JWT bearer tokens issued by a minimal `POST /api/v1/auth/login` endpoint.**

Roles are `FleetManager`, `HrOfficer` and `Driver`. The `Driver` role additionally carries the driver's own client-company scope, so a driver can only ever reach their own records — enforced on the server, per the module rules.

## Consequences

- Passwords are hashed by ASP.NET Core Identity. Password hashes are never logged, never returned by an endpoint, and never appear in an error body.
- Token signing uses a key from configuration (`Jwt__Key`), read from the environment. It is never committed; `.env` is gitignored and `.env.example` carries only a placeholder.
- Access tokens are short-lived (60 minutes by default). If long driver sessions turn out to be needed, refresh tokens become a follow-up decision and a new ADR.
- Role checks happen server-side on every route. A client-side check is never sufficient — the module rules are explicit that every route is checked on the server.
- Cross-tenant and cross-user access returns **404**, not 403, so a response never reveals that another company's record exists.
