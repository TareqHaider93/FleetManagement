---
intent: 001-fleet-and-hr-letters
phase: inception
status: context-defined
created: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

# Fleet and HR Letters - System Context

## System Overview

The backend for Acme Logistics, a fleet operator running 80 trucks and 110 drivers for three
client companies from one depot. It is one deployable container talking to one database
container.

The system does three things. It **refuses unsafe trips** — a truck whose licence, registration
or insurance has expired cannot be assigned to a trip or started on one. It **keeps trips
reliable on a bad network** — a retried trip request returns the original trip, never a second
one. And it **runs HR's warning letters** — the rules are validated data that HR changes without
a deployment, and each driver is chased once per cool-down in their own language, with a failed
send retried rather than lost.

Everything else is a boundary. The system never sees a driver's face, never moves a truck, and
never talks to a client company's own systems. It is a set of HTTP endpoints and a database, and
its product quality *is* its error messages, its pagination and its OpenAPI document.

## Context Diagram

```mermaid
C4Context
    title System Context - Fleet and HR Letters

    Person(director, "Operations director", "Needs the four outcomes evidenced")
    Person(manager, "Fleet manager", "Assigns trucks and drivers to trips")
    Person(hr, "HR officer", "Changes when and how warning letters are sent")
    Person(driver, "Driver", "Starts a trip from a phone, reads letters in Bangla")
    Person(rep, "Client company rep", "Reads their own company's operations")

    System(api, "FleetManagement API", "The backend. REST surface at /api/v1 and a versioned mobile surface at /api/v1/mobile/v1. The API is the product.")

    System_Ext(mail, "Mail transport", "Carries the rendered letters to the driver. Pluggable; a console transport in development.")
    System_Ext(phone, "Driver phone app", "Not built here. Calls the versioned mobile API. This is why the mobile contract is versioned independently.")
    System_Ext(clients, "Client company systems", "Not integrated. Their data lives in this system, scoped by client company.")

    Rel(director, api, "Reads outcomes across their company")
    Rel(manager, api, "Manages trucks, documents and trip assignment")
    Rel(hr, api, "Manages templates and rules, runs and reads letters")
    Rel(driver, phone, "Starts a trip, reads letters")
    Rel(rep, api, "Reads their own company's records")

    Rel(phone, api, "Calls the mobile API once per screen")
    Rel(api, mail, "Sends letters, retried on failure")

    UpdateLayoutConfig($c4ShapeInRow="3", $c4BoundaryInRow="1")
```

## Actors

- **Operations director** (Human): needs the four outcomes evidenced. Reads across their own
  client company — never another's.
- **Fleet manager** (Human): assigns a truck and a driver to a trip. The assignment is refused
  when a document is expired, and the error names the document.
- **HR officer** (Human): changes when and how warning letters are sent, and previews them with
  a dry run before anything goes out.
- **Driver** (Human): starts a trip from a phone, often with poor signal; reads letters in Bangla.
- **Client company representative** (Human): reads their own company's operations and nothing
  else.
- **Driver phone app** (System): not built here. It is a *client* of the mobile API, and it is
  the reason the mobile contract carries its own version segment.

## External Systems

- **Mail transport** — Outbound. Carries the rendered letter to the driver. Purpose: deliver the
  warning letter. Integration type: an interface with a pluggable transport; a console
  transport in development and in seed, so the app runs with no external dependency and a failed
  send can be simulated. Risk: **Low** for the demonstration (nothing external is required), **High**
  in production (a mail outage must not consume the cool-down — that is FR-4).
- **Driver phone app** — Inbound. Not built in this project. Purpose: the caller of the versioned
  mobile surface. Integration type: REST over `/api/v1/mobile/v1`. Risk: **Medium** — the phone
  is on a flaky network, which is exactly what the idempotency rule exists for.
- **Client company systems** — **Not integrated.** Their operational data lives in this system,
  scoped by client company. No connection, no sync, no export. Risk: **None** — deliberately out
  of scope.

## Data Flows

### Inbound

| Data | From | Format | Validation |
|---|---|---|---|
| Sign-in credentials | Every actor | JSON `{userName, password}` | The password is verified against the hash; a wrong password is `401` |
| Truck and document records | Fleet manager | JSON | `422` naming each bad field |
| Trip assignment and start | Driver phone | JSON + `Idempotency-Key` header | The body is validated; the key must be present on the mobile surface |
| Letter templates | HR officer | JSON, plain text in two languages | Both languages required; the text is stored, never executed |
| Letter rules | HR officer | JSON | The trigger type is from a fixed set; the template must exist and render in both languages; the threshold and cool-down are in range; the condition object is whitelisted |
| Query parameters for lists | Every actor | Query string | The page, sort and filter values are validated |

### Outbound

| Data | To | Format | Guarantee |
|---|---|---|---|
| A JWT carrying the role and the client company | Every actor | JWT | Expires; the claims are read server-side on every request |
| The rendered letter | The mail transport | Plain text, one language | Retried on failure; a failed send does not consume the cool-down |
| List pages | Every actor | JSON | Paged, sortable and filterable |
| Error responses | Every actor | JSON `{errors: [{field, code, message}]}` | Typed status — `422`, `401`, `403`, `404`, `409`. Never a stack trace |
| The OpenAPI document | Any consumer of the API | OpenAPI 3.0 | Generated from the running application, committed in the same change as the code |

## High-Level Constraints

- **The API is the product.** There is no UI in this project, so the contract, the error messages
  and the pagination *are* the user interface. One call per screen.
- **The mobile surface versions independently.** `/api/v1/mobile/v1` for the phone contract,
  `/api/v1` for the public REST surface. A change to one never forces a version bump on the
  other.
- **One command starts everything.** `docker compose up` brings up the API and the database.
  Migrations and seed data run at API start, so a fresh clone is tryable at once.
- **No external service is required to run or test the system.** The mail transport is an
  interface; the console transport is the development default.
- **The clock is injected.** No code calls `DateTime.UtcNow` directly, so the Dhaka-time
  boundaries are testable at a fixed instant.
- **Tenant scope is applied in the data-access layer.** An endpoint never writes a company filter,
  so a forgotten scope is a compile error rather than a leak.
- **The database enforces what must not be forgotten.** The idempotency key and the
  one-active-rule-per-trigger rule are constraints, not application checks.
- **Bilingual from the start.** Names and letters carry English and Bangla, and the preference
  lives on the driver.
- **Nothing is ever executed from stored text.** Templates and rule conditions are data.

## Key NFR Goals

- **Performance**: p95 under 200 ms for a list endpoint, under 250 ms for a trip creation
  including the expiry check, and under 2 s to render a dry run for 50 drivers.
- **Security**: passwords hashed; role checks on every route; cross-tenant access answered `404`;
  no password, key or token in any committed file; no personal data in the logs.
- **Reliability**: a trip is never lost to a retry — the idempotency key makes a retry a read;
  a failed letter send is retried, and the cool-down survives the failure.
- **Compliance**: timestamps stored in UTC and judged in Dhaka time; working days exclude Friday
  and Saturday; Bangla and English work end to end.
- **Quality**: 80% coverage on the API project, a coverage report per test project, a linter
  that reports no errors, and a test named after every one of the 80 acceptance criteria.
