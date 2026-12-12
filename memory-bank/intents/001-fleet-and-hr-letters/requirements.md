---
intent: 001-fleet-and-hr-letters
phase: inception
status: units-defined
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Requirements: Fleet and HR Letters

> Elaborated from the BMAD business documents in `aidlc-docs/` — the BRD, the PRD and the SRS.
> Those documents are the source; this file is the machine-readable form the Construction agent
> reads. Where they differ, `aidlc-docs/` wins.

## Intent Overview

Acme Logistics runs 80 trucks and 110 drivers for three client companies from one depot. Last
month a truck left with an expired licence and expired insurance and the police stopped it.
Separately, HR writes warning letters by hand — late, duplicated, and in English only, for a
fleet where half the drivers read Bangla. And the drivers' phone app logs two trips whenever
the signal drops.

This intent delivers the backend that ends all three failures:

- **No unsafe trip.** An expired licence, registration or insurance blocks a trip at assignment
  and again at start, judged in Dhaka time.
- **Reliable trips on a bad network.** A retried trip request returns the original trip, never a
  second one.
- **Letter rules HR can change without a release.** The rules are validated rows of data, not
  code, and they send one letter per cool-down in the driver's own language, retried if the mail
  fails.
- **No data crossing between client companies.** Every record belongs to one client company, and
  another company's record answers `404`, not `403`.

The deliverable is the **API**. There is no mobile app here — the driver-facing surface is a
versioned mobile API designed to be called once per screen, with errors a phone can display as
they arrive.

## Business Goals

| Goal | Success Metric | Priority |
|------|----------------|----------|
| No unsafe trip leaves the depot | No trip starts with an expired licence, registration or insurance | Must |
| Trips are reliable on a bad network | A retried trip creation never produces a second trip | Must |
| HR changes letter rules without a release | A rule is edited and activated through the API; no redeploy | Must |
| No data crosses between client companies | No client company can read another's records | Must |
| Letters reach every driver in their own language | Every letter is sent in the driver's `PreferredLanguage` | Must |

---

## Functional Requirements

### FR-1: An expired document blocks assignment and trip start
- **Description**: A truck's licence, registration and insurance each carry an expiry date. When a
  truck is assigned to a trip, and again when the trip is started, every one of its documents is
  checked. If any has expired, the request is refused with `422` naming each expired document.
  Expiry is judged in Dhaka time: a document whose expiry date is **today** is still valid for
  the whole of that day, and expires from the first instant of the next Dhaka day.
- **Acceptance Criteria**: A document expiring today is valid; a document expired yesterday is
  expired; the comparison uses the server's Dhaka date, not UTC and not a client clock; the
  refusal names the document that expired.
- **Priority**: Must
- **Related Stories**: 004-record-documents, 005-expiry-dhaka-time, 006-expired-blocks,
  007-assign-trip, 009-start-trip-mobile

### FR-2: Trips are created and started through the versioned mobile API, idempotently
- **Description**: The mobile surface lives at `/api/v1/mobile/v1/...`, versioned independently of
  the public REST surface at `/api/v1`. A trip creation carries an `Idempotency-Key` header; the
  pair `(client company, key)` is unique in the database. A replay returns the original trip with
  `200`, never a second `201`.
- **Acceptance Criteria**: A repeated key returns the original trip; a different key creates a
  new trip; the uniqueness is enforced by the database, not only by an application check; a
  trip start is refused when a document has expired.
- **Priority**: Must
- **Related Stories**: 007-assign-trip, 008-idempotent-trip, 009-start-trip-mobile

### FR-3: Every record belongs to exactly one client company
- **Description**: Every tenant-owned table carries `ClientCompanyId`, and the scope is applied
  in the data-access layer rather than per endpoint. A record belonging to another company
  answers `404`, so the response never reveals that it exists. A driver sees only their own
  records; a manager sees only their team's.
- **Acceptance Criteria**: Another company's record answers `404`; a driver sees only their own
  records; a manager sees only their own team's; a role may not call another role's endpoint.
- **Priority**: Must
- **Related Stories**: 001-sign-in, 002-scoped-records, 003-cross-tenant-404

### FR-4: HR rules are data, and send one letter per cool-down, retried on failure
- **Description**: A letter rule is a validated row: a machine key, a trigger type from a fixed
  set, an optional threshold, a severity, a template reference, a cool-down, and a whitelisted
  condition object. There is no expression language and no stored text is evaluated. At most one
  rule per client company and trigger type can be active — enforced by a filtered unique index.
  A run matches drivers, checks the cool-down, and sends in each driver's own language. The
  cool-down is 30 days by default, keyed on (client company, driver, rule, template, language),
  and measured from the last **successful** send, so a failed send is retried rather than
  swallowed.
- **Acceptance Criteria**: A rule with an unknown template is rejected; a rule that cannot render
  in both languages is rejected; only one rule per trigger can be active; activation retires the
  previous active rule atomically; a second send inside the cool-down is suppressed; a different
  template or language is a different letter; a failed send is retried and does not consume the
  cool-down.
- **Priority**: Must
- **Related Stories**: 013-create-rule, 014-activate-rule, 015-no-rule-clash, 016-send-letter,
  017-cool-down-suppression, 018-retry-failed-send

### FR-5: A dry run renders letters and sends nothing
- **Description**: Any rule can be run in dry-run mode. The letters are rendered — in both
  languages, with the real driver details — and returned to HR, but nothing is sent. The dry run
  leaves an auditable trace that it happened.
- **Acceptance Criteria**: A dry run returns the rendered letters; no mail is sent; the output is
  readable enough for HR to act on; the run is recorded.
- **Priority**: Must
- **Related Stories**: 019-dry-run, 020-letter-log

### FR-6: Templates are plain text and are never executed
- **Description**: A letter template is plain text in English and Bangla, with `{{placeholder}}`
  substitution. The text is never evaluated, never interpreted, and never executed. A template
  that cannot render in both languages is rejected when a rule referencing it is validated.
- **Acceptance Criteria**: Template text containing script-like content is stored and rendered as
  literal text, not run; a template missing one language is rejected; a template renders with the
  driver's details substituted.
- **Priority**: Must
- **Related Stories**: 010-templates, 011-render-bilingual, 012-templates-never-execute

### FR-7: The API is the product
- **Description**: Every list that can grow is paged, sortable and filterable. Every error is
  typed and names the bad fields. The committed OpenAPI document is generated from the code and
  matches it, with examples. The mobile surface is called once per screen.
- **Acceptance Criteria**: A missing required field is `422` naming the field; a bad value is
  `422` naming the field; an unknown record is `404`; a conflicting write is `409`; no endpoint
  returns a stack trace; a list is paged, sortable and filterable; the OpenAPI document matches
  the code.
- **Priority**: Must
- **Related Stories**: 001-sign-in, 021-paged-lists, 022-error-contract, 023-openapi-current

---

## Non-Functional Requirements

### Performance
| Requirement | Metric | Target |
|-------------|--------|--------|
| API response time | p95 latency for a list endpoint | < 200 ms |
| Trip creation | p95 latency including the expiry check | < 250 ms |
| Letter rendering | p95 latency for a dry-run render | < 2 s for 50 drivers |

### Scalability
| Requirement | Metric | Target |
|-------------|--------|--------|
| Fleet size | Trucks | 80 |
| Drivers | Drivers | 110 |
| Client companies | Tenants | 3 |
| Concurrent users | Active sessions | 50 |
| Letter volume | Letters per rule run | Up to 110 |

### Security
| Requirement | Standard | Notes |
|-------------|----------|-------|
| Authentication | JWT bearer, ASP.NET Core Identity | Passwords hashed; tokens carry the role and the client company |
| Authorization | Role checks on every route | Enforced server-side; a client-side check is not authorisation |
| Tenant isolation | `ClientCompanyId` scoped in the data-access layer | Another company's record answers `404` |
| Secrets | Environment variables only | `.env` is gitignored; no password, key or token in any committed file |
| Dependency hygiene | No known high or critical advisories | `TreatWarningsAsErrors` turns a NuGet advisory into a build failure |
| Logs | No passwords, tokens or personal data | A driver's name and phone number are personal data |

### Reliability
| Requirement | Metric | Target |
|-------------|--------|--------|
| Availability | Uptime | 99.5% |
| Recovery | RTO | < 1 hour |
| Trip durability | A trip is never lost on a retry | The idempotency key makes a retry a read, not a write |
| Letter durability | A failed send is retried | The retry history survives, and the cool-down is not consumed |

### Compliance
| Requirement | Standard | Notes |
|-------------|----------|-------|
| Time zone | `Asia/Dhaka` (UTC+6) | Timestamps stored in UTC; dates and deadlines judged in Dhaka time |
| Working days | Friday and Saturday are the weekend | Working days counted excluding them |
| Languages | Bangla and English | Names, letters and searches work in both, from saving to printing |

---

## Constraints

### Technical Constraints

**Project-wide standards**: the required standards are loaded from `memory-bank/standards/` by the
Construction agent — tech-stack, data-stack and coding-standards.

**Intent-specific constraints**:
- One deployable API. The public surface is `/api/v1`; the mobile surface is `/api/v1/mobile/v1`.
  The two version independently.
- One API project, two test projects: `FleetManagement.Tests` (business rules, away from the
  database and the network) and `FleetManagement.Api.Tests` (each endpoint, good input and bad).
- The clock is injected. No code calls `DateTime.UtcNow` directly, so a Dhaka-time boundary case
  is tested at a fixed instant.
- Tenant scope is applied in the data-access layer, so a query that forgot its scope cannot be
  written outside it.
- Idempotency and the one-active-rule-per-trigger rule are enforced by database constraints, not
  by application checks.
- The mail transport is an interface, with a console transport in development, so the app runs
  with no external dependency and a failed send can be simulated.
- Everything runs in Docker. `docker compose up` starts the API and the database; `make test`
  runs the suite in a container.

### Business Constraints
- A letter's cool-down is 30 days, overridable per rule.
- Templates are plain text and are never executed.
- A rule that fails validation stays a draft, and a draft sends nothing.
- A dry run sends nothing, but leaves an auditable trace.
- Seed data is invented and minimal: 1 depot, 3 client companies, a handful of trucks, drivers
  and expired documents, plus sample rules and templates in both languages.
- Working days exclude Friday and Saturday.

---

## Assumptions

| Assumption | Risk if Invalid | Mitigation |
|------------|-----------------|------------|
| The brief's fleet numbers (80 trucks, 110 drivers) are the ceiling, not a floor | The design would not scale past it | The design is relational and indexed; a fleet 100× larger needs no structural change |
| The mail transport is pluggable, and no real mail server is needed to demonstrate the system | A real transport would need credentials and an external service | The interface is defined from the start; a console transport is the development default |
| "Valid through the end of the expiry date" is the reading HR expects | HR would be surprised by a truck blocked at 00:01 on the expiry date | The decision and its reason are written in the SRS (D1) and stated in the API's own error message |
| Half the drivers read Bangla, so Bangla is a first-class language rather than a translation layer | Bangla would need a retrofit across the schema | Names and letters carry both languages from the start, and the preference is a field on the driver |
| A client company is the only tenant boundary; there is no depot-level or region-level scope | A finer boundary would need another column | The boundary is a column, so a second scope is a second column rather than a redesign |

---

## Open Questions

| Question | Owner | Due Date | Resolution |
|----------|-------|----------|------------|
| O2 — Idempotency key transport | Learner | Before V3 | Resolved: `Idempotency-Key` header, unique on `(client company, key)`, the original trip returned on replay |
| O3 — Dry-run semantics | Learner | Before V7 | Resolved: `POST /letter-rules/{id}/dry-run` returns the rendered letters, sends nothing, logs the run |
| O4 — Mail transport | Learner | Before V6 | Resolved: a pluggable `Mailer` interface, console transport for dev and seed, retry handled by a jobs table and not in-request |
| O5 — Rule authoring surface | Learner | Before V5 | Resolved: rules and templates are edited through the REST API by the HR role; no admin UI is in scope |
| O6 — Which documents block a trip | Learner | Before V2 | Resolved: licence, registration and insurance all block; the error names each expired document |
| O7 — Seed data scope | Learner | Before V2 | Resolved: 1 depot, 3 client companies, a handful of trucks and drivers, sample rules and templates in both languages |

O1 — the mobile API versioning scheme — was ratified on 2026-12-11 and is not open. See
`PROJECT.md` §6.
