# Application architecture — Fleet and HR Letters

BMAD agent: Winston, the System Architect

The API is the product. It is one deployable container talking to one database container.

The tables are in the [ERD](erd.md); the classes, the state machines and the three key flows are
in the [UML diagrams](uml.md).

```mermaid
flowchart TB
    subgraph clients[Clients]
        PHONE[Driver phone app<br/>not built - out of scope]
        WEB[HR and fleet manager<br/>REST API consumers]
    end

    subgraph api[api container - .NET 10 minimal API]
        MIDDLEWARE[Middleware<br/>auth - tenant scope - error contract]
        ROUTER[Endpoint routing<br/>/api/v1 - /api/v1/mobile/v1]

        subgraph modules[Feature areas]
            AUTH[Auth<br/>login - tokens - roles]
            TENANCY[Tenancy<br/>client companies]
            FLEET[Fleet<br/>trucks - documents - expiry]
            TRIPS[Trips<br/>assignment - start - idempotency]
            LETTERS[Letters<br/>templates - rendering - dispatch]
            RULES[Rules<br/>validation - activation - dry run]
        end

        subgraph data[Data access]
            REPOS[Repositories<br/>tenant scope applied here]
        end

        DOMAIN[Domain<br/>entities - value objects - policies]
    end

    subgraph db[db container - SQL Server]
        TABLES[(FleetManagement<br/>EF Core - migrations)]
    end

    subgraph jobs[Background work]
        QUEUE[Dispatch queue<br/>retry with backoff]
    end

    MAIL[Mail transport<br/>pluggable - console in dev]

    PHONE --> ROUTER
    WEB --> ROUTER
    ROUTER --> MIDDLEWARE
    MIDDLEWARE --> modules
    modules --> DOMAIN
    modules --> REPOS
    REPOS --> TABLES
    LETTERS --> QUEUE
    QUEUE --> MAIL
```

## Layers

| Layer | Folder | Rule |
|---|---|---|
| Endpoints | `Endpoints/` | Map routes only. No business logic, no direct database access. |
| Domain | `Domain/` | Entities, value objects and policies. No framework dependencies. |
| Data access | `Data/` | `DbContext`, entity configurations, migrations, seed. Repositories apply tenant scope. |
| Auth | `Auth/` | Login, token issuing, password handling, role policies and ownership handlers. |
| Shared | `Common/` | Tenant scope, the injected clock, the error contract and other cross-cutting guards. |
| Contracts | `Contracts/` | Request and response shapes. What the OpenAPI document describes. |

Beside those, one folder per domain area: `Tenancy/`, `Drivers/`, `Fleet/`, `Trips/`, `Letters/`
and `Rules/`.

## Boundaries that matter

- **Tenant scope is applied in the data-access layer.** An endpoint never writes a company filter.
- **The clock is injected.** Expiry logic reads the current instant through an abstraction, so
  Dhaka-time boundaries are testable at a fixed instant.
- **The mail transport is an interface.** A console transport in development means the app runs
  with no external dependency, and a failed send can be simulated.
- **Letter rules are data.** The rule evaluator reads rows; it never evaluates stored text.

## Runtime

```mermaid
sequenceDiagram
    participant P as Driver phone
    participant A as API
    participant D as SQL Server

    P->>A: POST /api/v1/mobile/v1/trips (Idempotency-Key: abc123)
    A->>D: lookup by (ClientCompanyId, IdempotencyKey)
    alt key seen before
        D-->>A: existing trip
        A-->>P: 200 with the original trip
    else first attempt
        A->>D: insert trip + documents checked for expiry
        D-->>A: new trip
        A-->>P: 201 Created
    end
```

A retry returns the original trip with `200`, never a second `201`. The uniqueness lives in the
database, not in application logic.
