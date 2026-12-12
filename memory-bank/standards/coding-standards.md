# Coding Standards

## Overview

Plain C# with the compiler as the first reviewer. Nullable reference types on, warnings treated
as errors, short single-purpose functions, and comments that explain *why* rather than *what*.
The rules that matter most are the ones the module grades: no linter rule switched off to hide a
warning, no dead code, a test named after every acceptance criterion, and an error contract a
phone can display verbatim.

## Code Formatting

**Tool**: `dotnet format` (the .NET SDK's own formatter)

**Key Settings**:
- Indentation: 4 spaces
- Line length: 120 characters
- File-scoped namespaces
- `var` where the type is obvious from the right-hand side

**Enforcement**: the compiler, with `TreatWarningsAsErrors=true`. Formatting is not the point;
the point is that the build is clean with zero warnings.

## Linting

**Tool**: the C# compiler plus `TreatWarningsAsErrors`

**Base Config**: `.NET 10` SDK defaults, with nullable reference types enabled

**Strictness**: strict

**Key Rules**:
- Warnings are errors — a build with a warning does not pass
- A NuGet security advisory (NU1902/NU1903) is a build error, which is how "no known high or
  critical security holes" is enforced rather than asserted
- No linter rule is ever switched off to hide a warning — the code is fixed instead
- `dotnet format --verify-no-changes` must report no changes

## Naming Conventions

| Element | Convention | Example |
|---------|------------|---------|
| Types, classes, records | PascalCase | `TruckDocument`, `LetterRule` |
| Methods, properties, parameters | PascalCase | `IsExpiredOn`, `ExpiryDate` |
| Local variables, parameters | camelCase | `dhakaToday`, `clientCompanyId` |
| Constants | PascalCase | `DefaultCoolDownDays` |
| Interfaces | `I` prefix | `IClock`, `IMailer` |
| Async methods | `Async` suffix | `SendAsync`, `ListAsync` |
| EF Core entity collections | plural | `Trucks`, `LetterRules` |

**File Naming**:
- One type per file, named after the type: `TruckDocument.cs`
- Test classes named after the case they prove: `ExpiredDocumentBlocksTripStartTests`

## File Organization

**Pattern**: domain-driven, one folder per domain area

**Structure**:
```text
src/api/FleetManagement/
  Program.cs          ← composition root
  Auth/               ← login, token issue, claims, roles
  Common/             ← tenant scope, the clock, the error contract
  Contracts/          ← request and response DTOs
  Data/               ← DbContext, EF configurations, migrations, seed
  Domain/             ← entities, value objects, policies
  Endpoints/          ← minimal API endpoint groups, one per module
  Tenancy/            ← client companies
  Drivers/
  Fleet/              ← trucks, documents, expiry
  Trips/              ← the versioned mobile API, idempotency
  Letters/            ← templates, rendering, dispatch
  Rules/              ← HR rules, validation, activation, dry run
src/tests/
  FleetManagement.Tests/     ← business rules, no database, no network
  FleetManagement.Api.Tests/ ← each endpoint once with good input, once with bad
```

**Conventions**:
- **Tests**: their own projects under `src/tests/`, never inside the API project
- **Contracts**: DTOs live in `Contracts/`, never in `Domain/`
- **Index files**: none — no barrel exports in a C# project
- **Endpoints**: map routes only. No business logic, no direct database access

## Testing Strategy

**Framework**: xUnit 2.9 with FluentAssertions for assertions and NSubstitute for mocks
**Coverage Target**: 80% on the API project (a module rule); a coverage report is written per
test project on every run

**Test Types**:

| Type | Tool | When to Use |
|------|------|-------------|
| Unit | xUnit, EF Core InMemory | A business rule — expiry, cool-down, rule validation, rendering. Away from the database and the network |
| API | xUnit, `WebApplicationFactory<Program>` | Each endpoint, once with good input and once with bad, checking the status code **and** the body |

**Conventions**:
- **Test naming**: named after the case it proves, in the snake case the QA checkpoints use —
  `expired_document_blocks_trip_start`, `letter_suppressed_inside_cool_down`. The name is the
  trace from the acceptance criterion to the test that proves it
- **Test structure**: Arrange, Act, Assert — with the acceptance criterion named in a comment
  above the test
- **Mock strategy**: minimal, and only at boundaries. The clock is injected, so a Dhaka-time
  boundary case is tested at a fixed instant rather than by mocking the system time. The mail
  transport is an interface, so a failed send is simulated
- **The rule**: every acceptance criterion and every edge case has at least one test

## Error Handling

**Pattern**: errors are values, not exceptions that escape. Validation failures become the
structured error shape; no exception reaches the client as a stack trace

**Custom Errors**: yes — a typed error contract, one shape for the whole API, so a phone can
display it as it arrives

**API Errors**:

| Situation | Status | Body |
|---|---|---|
| A missing or invalid field | 422 | the bad field named, with a code and a message |
| No or bad token | 401 | the same error shape |
| A record of another company, or another user | **404** | never 403 — the response must not reveal that the record exists |
| A conflicting write | 409 | the same error shape |

The contract:

```json
{
  "errors": [
    { "field": "expiryDate", "code": "expired", "message": "The licence expired on 2026-12-10." }
  ]
}
```

## Logging

**Tool**: the built-in `Microsoft.Extensions.Logging`, structured, through Serilog-style scopes
where useful

**Format**: structured, with the request id so a phone error can be traced to a server log

**Levels**:

| Level | Usage |
|---|---|
| `error` | Something failed and needs attention — a failed send, an unhandled fault |
| `warn` | Something unexpected but handled — a validation failure, a suppressed letter |
| `info` | A business event — a letter sent, a rule activated, a trip started |
| `debug` | Technical detail, development only |

**Rules**:
- **Always log**: the request id, the method, the path, the status and the duration; business
  events that a client company would ask about
- **Never log**: passwords, tokens, API keys, or personal data — a driver's name and phone
  number are personal data and stay out of the logs

## Conventions that differ from the defaults

These come from the module rules and the brief, and they override a stock .NET habit:

- **The clock is injected.** Nothing calls `DateTime.UtcNow` directly. One abstraction owns UTC
  storage and the Dhaka conversion
- **Timestamps are stored in UTC** and converted to `Asia/Dhaka` only for display and comparison
- **Expiry is inclusive.** A document whose expiry date is today is valid for the whole of that
  day; it expires from the first instant of the next Dhaka day
- **Tenant scope lives in the data-access layer**, never in an endpoint, so a query that forgot
  its scope cannot be written outside it
- **Idempotency is enforced in the database**, with a unique index — not by an application check
- **Rules are data.** No `eval`, no expression language; a rule holds a whitelisted condition
  object, and template text is never executed
- **Comments explain *why*.** If a comment says what the code does, the code should be rewritten
- **No dead code, no debug lines, no commented-out blocks** in committed code

## Source

`PROJECT.md` §8 (development practice), the module build, code and test rules in §3.3, §3.5 and
§3.6, and `aidlc-docs/qa-checkpoints.md` for the names the tests must carry.
