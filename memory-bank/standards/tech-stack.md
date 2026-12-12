# Tech Stack

## Overview

A .NET 10 minimal API on EF Core and SQL Server, containerised with Docker. The API is the
product — there is no frontend — so the stack is chosen for how well it produces a typed,
documented HTTP contract with server-side authorisation and a database that can enforce the
rules that must not be left to application code.

## Languages

C# 12 on .NET 10, with nullable reference types enabled and warnings treated as errors.

**Rationale.** `dotnet` is one of the permitted stack names in the module rules. Nullable
reference types and `TreatWarningsAsErrors` make the compiler the first reviewer, which is what
keeps the build clean with zero warnings — a module rule, not a preference.

## Framework

ASP.NET Core minimal API.

**Rationale.** Minimal API maps endpoints straight to resources with the fewest layers, and
Swashbuckle generates the committed OpenAPI document from the same code that serves the requests,
so the contract cannot drift. Model binding gives the typed validation errors the module rules
require (422 naming the bad fields) without a hand-written validation layer.

## Authentication

ASP.NET Core Identity with JWT bearer tokens.

**Rationale.** The mobile surface is a bearer-token surface: a phone holds a token and attaches
it per request. Identity handles password hashing and roles on the same EF Core model, so the
users table and the roles table live in the same database as the fleet data.

## Infrastructure & Deployment

Docker for both the API and the database. `docker compose up` is the single start command.

**Rationale.** The module rule asks for one command that starts the stack; Docker Compose gives
exactly that. The compose file waits for the database's health check rather than a fixed sleep,
and the API container applies migrations and seed data on start, so a fresh clone is tryable at
once. Tests run in the same container image, so the checker's fresh clone behaves identically to
the developer's machine.

## Package Manager

NuGet, with exact version pins in the project file.

**Rationale.** NuGet is the only package manager .NET has. Exact pins make the build
reproducible; `TreatWarningsAsErrors` turns a NuGet security advisory into a build failure, which
is how the "no known high or critical security holes" rule is enforced rather than asserted.

## Decision Relationships

- **Minimal API → Swashbuckle → committed OpenAPI.** The contract is generated from the code, so
  it is regenerated and committed in the same change as any endpoint edit.
- **Identity + EF Core → one database.** The users, roles, fleet and letter tables share one
  schema and one migration history.
- **SQL Server → filtered unique indexes.** The idempotency key and the one-active-rule-per-
  trigger rule are enforced by the database, not by a runtime check that can be forgotten.
- **Docker → the test container.** `make test` runs the suite in the same image the API runs in,
  so the checker needs no local toolchain.

## Source

The full reasoning, including what was rejected, is in `docs/adr/0001`–`0005` and in
`aidlc-docs/srs.md` §2. The decisions are indexed in `PROJECT.md` §7.
