# ADR 0004 — One API project, two test projects

**Status:** Accepted

## Context

The module rules require tests kept "in their own folders, with their config, fixtures and test data committed", and the SUBMISSION.md `parts:` list describes one line per folder — each with its own stack name.

The brief builds a back end only. There is no mobile app (explicitly out of scope), no web app, and therefore no UI test part and no browser automation.

The module rules also require a **vertical slice** approach: one user-visible capability complete from data to service to endpoint to test, finished before the next begins. That has an effect on project structure — a slice usually touches several folders of one project, and a split into many small projects would add ceremony to every slice without adding isolation.

## Options considered

### A. One API project, two test projects

**For:** one deployable unit, one build, one container image. Slices stay inside a single project, so a vertical slice is one focused change rather than a multi-project edit. The two test projects separate unit tests from API tests, which the module rules require as different kinds of test with different setups.
**Against:** the domain will grow — tenants, drivers, fleet documents, trips, letters, rules — and one project can end up a large folder. The mitigation is folder discipline inside the project, not more `.csproj` files.

### B. Vertical slices as separate projects

**For:** each capability isolated with its own assembly boundary.
**Against:** heavy ceremony per slice; several projects to restore, build, containerise and version; the slices are not independently deployable, so the isolation buys nothing at runtime. It works against the requirement to finish one slice before starting the next.

### C. One project for everything, tests included

**For:** the fewest moving parts.
**Against:** test packages and source packages in one assembly means the test dependencies ship with the application; the module rules ask for tests with their own config and fixtures in their own folders; coverage and test discovery get muddier.

## Decision

**One API project at `src/api/FleetManagement/`, with two test projects under `src/tests/`:**

| Path | Purpose |
|---|---|
| `src/api/FleetManagement/` | The application. `Auth/`, `Contracts/`, `Data/`, `Domain/`, `Endpoints/`, `Security/` |
| `src/tests/FleetManagement.Tests/` | Unit tests — business rules only, no database, no network |
| `src/tests/FleetManagement.Api.Tests/` | API tests — each endpoint with good input and bad input, checking status code and body |

The solution is `FleetManagement.slnx` at the repository root. The `src/api/` prefix is kept because the SUBMISSION.md `parts:` list names a folder per app, and a future web part would sit at `src/web/`.

## Consequences

- `dotnet test` from the repository root runs both test projects; the `Makefile` wraps it for the checker.
- The API test project uses `WebApplicationFactory<Program>`, which is why `Program.cs` ends with `public partial class Program;`.
- If the domain grows past what one project carries comfortably, split by bounded context (tenancy, fleet, trips, letters) rather than by feature slice — and record that as a new ADR.
