# ADR 0001 — .NET 10 minimal API as the back end

**Status:** Accepted

## Context

The module brief asks for a REST API with a database and a versioned mobile API for drivers. The module rules restrict the back end to a permitted list of stack names: `node`, `dotnet`, `php`, `go`, `rust`, `python`, `java`, `kotlin`. The project must expose an OpenAPI document, run in Docker, ship migrations with seed data, and answer every request with a typed error — 422 naming bad fields, 401, 403, 404 or 409, never a stack trace.

The learner already works in .NET. The reference solution on this machine (a separate ERP project) is a .NET solution with a minimal API, `Auth/`, `Data/`, `Domain/`, `Endpoints/` and `Security/` folders, and ADRs in this same format — so the conventions are proven and familiar.

## Options considered

### A. .NET 10 minimal API

ASP.NET Core minimal APIs, mapping endpoints per resource with `MapGet`/`MapPost`, grouped by feature area.

**For:** the permitted list names `dotnet`; a minimal API is the shortest path from an endpoint to an OpenAPI document via Swashbuckle; built-in model binding and validation produce the typed error responses the module requires; first-class support for `net10.0`; container images published by Microsoft; the learner ships with it.
**Against:** no built-in DI-per-endpoint convention without discipline — the folder layout has to carry that; entity framework mapping is explicit rather than convention-driven.

### B. Node with Express or NestJS

**For:** both are permitted; NestJS in particular offers decorators, modules and a validation pipe that map well onto the module rules.
**Against:** the learner is already productive in .NET; NestJS's decorator-heavy style and the DI model need more scaffolding than minimal APIs; the reference solution's proven conventions would be discarded.

### C. Python with FastAPI

**For:** permitted; automatic OpenAPI generation and pydantic validation are excellent; the shortest code for a small API.
**Against:** the ERP domain has enough entities and relationships that the type system earns its keep; async ORM and typed domain models read better in C#; the learner is less practised here.

## Decision

**.NET 10 minimal API**, in `src/api/FleetManagement/`, organised as `Auth/`, `Contracts/`, `Data/`, `Domain/`, `Endpoints/` and `Security/`.

Endpoints are grouped by feature area under `Endpoints/`, each group exposing a static `MapEndpoints` extension method registered from `Program.cs`. Request and response shapes live in `Contracts/` so the OpenAPI document describes types that are not entangled with EF Core entities.

## Consequences

- The committed OpenAPI document comes from Swashbuckle and is written to `docs/api/openapi.yaml` — inside the module's four-folder depth limit.
- The project targets `net10.0` with nullable reference types and implicit usings enabled, and treats warnings as errors so the linter stays silent by construction.
- EF Core is the only way to reach the database; see [ADR 0002](0002-sql-server-with-ef-core.md).
