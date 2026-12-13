# FleetManagement

ERP fleet management module backend for Acme Logistics — a multi-tenant service covering trucks,
drivers, trips and HR warning letters. Acme Logistics operates 80 trucks and 110 drivers for three
client companies from a single depot. Last month a truck left with an expired licence and expired
insurance; the police stopped it and the client threatened to leave. This service makes that
impossible by blocking an unsafe trip at the point of assignment, and it gives HR officers the
ability to change when warning letters are sent without waiting for a deployment.

The API is the product. There is no mobile app here — the driver-facing surface is a versioned
mobile API, designed to be called once per screen, with errors a phone can display as they are.

**Stack:** .NET 10 minimal API, Entity Framework Core, SQL Server, Docker.
**Test:** xUnit, with a separate API test project using `WebApplicationFactory`.

## Setup

Docker is the only prerequisite. The whole stack — API and database — runs in containers, so no
.NET SDK is needed on the host.

```bash
git clone https://github.com/TareqHaider93/FleetManagement.git
cd FleetManagement
docker compose up -d --wait
```

That is the whole setup. One command, no setup file, no secret on the command line. It builds the
images, starts SQL Server, waits for it to accept connections, applies the migrations, seeds the
database, starts the API and returns only when the API answers `/health` — so when the command
returns, the service is genuinely ready to be called.

The API is then on `http://localhost:8080`, and Swagger is at `http://localhost:8080/swagger`.

### Environment variables

**None of these are required.** Every one has a development default in `docker-compose.yml`, so
the command above works on a fresh clone with no `.env` file at all. Set one only if you need to
change the default.

| Variable | Default | What it does |
|---|---|---|
| `Fleet_Api_Port` | `8080` | The host port the API is published on. Change it if 8080 is taken. |
| `Fleet_Db_Host_Port` | `1433` | The host port SQL Server is published on. It is only needed to run the API on the host instead of in a container — inside the compose network the API reaches the database as `db`. Change it if 1433 is taken. |
| `Fleet_Db_Container_Secret` | a development-only password | The `sa` password for the local database container. Must be 8 characters or more with an upper case, a lower case, a digit and a symbol. |
| `Jwt__Key` | a development-only signing key | The key that signs the access tokens. At least 32 bytes. |

The two defaults are **for local development only**. Change them before anything is shared:

```bash
cp .env.example .env
```

`.env` is gitignored and must never be committed. See `.env.example` for the full list, including
the settings used when the API runs outside Docker.

### Stopping it

```bash
docker compose down        # stop, keep the database
docker compose down -v     # stop, delete the database
```

### Running the tests

```bash
docker compose run --rm test
```

That runs both test projects — `src/tests/FleetManagement.Tests` for the business rules away from
the database and the network, and `src/tests/FleetManagement.Api.Tests` for each endpoint with good
input and bad input, checking the status code and the body — and writes a coverage report into
`coverage/`.

`make test` is the same thing for a host that has `make` installed. `make install`, `make up`,
`make down`, `make reset`, `make test-unit`, `make test-api`, `make coverage` and `make lint` all
exist; where `make` is not installed, the equivalent Docker command is in the `Makefile`.

The linter is the compiler with warnings as errors:

```bash
make lint
```

### The endpoints it serves

The API serves `/health`, the sign-in, company and user endpoints, the truck-document endpoints,
the trip and driver endpoints, the versioned mobile trip surface, the letter-template endpoints,
the letter-rule endpoints, the letter-dispatch endpoints, the letter log, and the Swagger UI. The
full endpoint list is the committed OpenAPI document at `docs/api/openapi.yaml`, which is generated
from the running application and checked against the code by a test that fails the build when the
two drift apart.

## Usage

With the stack running, Swagger is at `http://localhost:8080/swagger`.

```bash
# Health check
curl http://localhost:8080/health
```

Sign in with one of the seeded users. Every seeded user shares the development password, which
is documented in `src/api/FleetManagement/Data/Seed/SeedData.cs` and is development-only — it
never touches a real deployment:

```bash
# Sign in
curl -X POST http://localhost:8080/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"acme.hr","password":"Fleet@2026"}'

# Use the token
curl http://localhost:8080/api/v1/users \
  -H "Authorization: Bearer $(curl -s -X POST http://localhost:8080/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"userName":"acme.hr","password":"Fleet@2026"}' | grep -o '\"token\":\"[^\"]*\"' | cut -d'\"' -f4)"
```

The seeded users, one per role:

| User name | Company | Role |
|---|---|---|
| `acme.admin` | Acme Logistics | Operations director |
| `acme.manager` | Acme Logistics | Fleet manager |
| `acme.hr` | Acme Logistics | HR officer |
| `acme.driver1` | Acme Logistics | Driver (English) |
| `acme.driver2` | Acme Logistics | Driver (Bangla) |
| `blue.admin` | Blue Ocean Transport | Operations director |
| `blue.driver1` | Blue Ocean Transport | Driver (English) |
| `green.manager` | Green Valley Cargo | Fleet manager |
| `green.driver1` | Green Valley Cargo | Driver (Bangla) |

**The seed fixes some identifiers and leaves others to the database.** A rule points at its
template by id and a letter at its driver by id, so those identifiers are fixed. A truck
document is identified by its truck and its type, and a delivery attempt by its letter and its
attempt number, so their identifiers are left to the database. SQL Server refuses an explicit
value for an identity column unless `IDENTITY_INSERT` is on for that table — and refuses a row
with no explicit value while it is on — so the two have to agree table by table. That agreement
is what `src/api/FleetManagement/Data/Seed/IdentityInsert.cs` holds, and
`src/tests/FleetManagement.Api.Tests/Data/SeedIdentityInsertTests.cs` asserts it.

The seeded trucks cover the three cases that matter. Truck 1's documents are all valid; truck 2's
licence expires today and is still valid for the whole of that day; truck 3's insurance expired
yesterday; truck 4's insurance never expires; truck 5's licence and insurance both expired.

```bash
# A truck's documents, with their expiry status against the server's Dhaka date
curl http://localhost:8080/api/v1/trucks/1/documents \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

The driver-facing surface is versioned separately from the public REST API:

```bash
# Create a trip  (V3)
curl -X POST http://localhost:8080/api/v1/mobile/v1/trips \
  -H 'Authorization: Bearer eyJhbGciOi...' \
  -H 'Idempotency-Key: <a uuid unique to this request>' \
  -H 'Content-Type: application/json' \
  -d '{"truckId":1,"driverId":1,"origin":"Depot","destination":"Gazipur"}'
```

Sending the same `Idempotency-Key` again returns the original trip rather than creating a second
one — the uniqueness is enforced by the database. The first creation answers `201`; the replay
answers `200`.

A trip is refused if any of the truck's three documents has expired, and the refusal names each
expired document with its type, number and expiry date. The check runs at the assignment **and
again at the start**, because a document can expire in between.

```bash
# Start an assigned trip
curl -X POST http://localhost:8080/api/v1/mobile/v1/trips/1/start \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

Dates and deadlines are judged in Dhaka time (UTC+6), and timestamps are stored in UTC. Expiry is
inclusive of the expiry date: a document whose expiry date is today is valid for the whole of that
day. Cross-tenant and cross-user access returns `404`, never `403`, so a response never reveals
that another company's record exists.

## Letter templates

A letter template is plain text in English and Bangla. The placeholders are written `{{name}}`,
and the renderer substitutes a driver's details into them:

```bash
# A template's text (V4)
curl http://localhost:8080/api/v1/letter-templates/1 \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

The renderer contains **no interpreter** — no templating engine, no `string.Format`, no Razor,
no regular expression, no expression parser. It is a literal single-pass scan for `{{name}}`, so
stored text is never executed: `{{7*7}}` renders as `{{7*7}}` because the renderer has no
arithmetic, not because a rule caught it.

Two placeholder behaviours, and they differ on purpose:

- A **known** placeholder with no value renders as an empty string.
- An **unknown** placeholder is left as written, so a typo stays visible rather than silently
  dropping a word from a letter.

A template must carry both languages. A request that is missing one is refused with `422`, and
the refusal names the missing field (`subjectEn`, `subjectBn`, `bodyEn`, `bodyBn`). Two
templates in the same company cannot share a name; a clash answers `409`.

Four templates are seeded: `licence_expiring_warning`, `insurance_expiring_warning`,
`registration_expired_notice` and `script_looks_alike_template` — the last one whose body reads
like script, so the property that stored text is never executed is visible in the running system
and not only in a test.

## Letter rules

An HR rule is **data, not code**: a trigger, a threshold in days, a severity, a letter template,
a cool-down in days and a condition object with whitelisted keys. HR changes when a warning is
sent without a deployment.

```bash
# The rules of the caller's company (V5)
curl http://localhost:8080/api/v1/letter-rules \
  -H 'Authorization: Bearer eyJhbGciOi...'

# Activate a draft rule — HR officers only
curl -X POST http://localhost:8080/api/v1/letter-rules/2/activate \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

The guarantee that matters: **at most one active rule per company and trigger.** It is a filtered
unique index on `(ClientCompanyId, TriggerType)` over the active rows, not an application check —
two requests landing at the same instant cannot both win. The threshold is deliberately *not* part
of the key: a changed threshold is a policy change made by activating a replacement, and the
previous rule is retired with a date. The rule table is therefore the history.

Activation retires rather than deletes, and validates again — the template can be edited in
between, and a rule that would render an empty Bangla letter must not become active.

Four rules are seeded, one in each lifecycle state plus the per-company case. Rule 4 is the point
of the fourth row: **the same trigger, the same rule name, two companies, both active.**

| Id | Company | Name | Trigger | Status |
|---|---|---|---|---|
| 1 | Acme | `licence_expiring_30_days` | `licenceExpiring` | active |
| 2 | Acme | `licence_expiring_60_days` | `licenceExpiring` | draft |
| 3 | Acme | `insurance_expired_notice` | `insuranceExpired` | retired |
| 4 | Blue Ocean | `licence_expiring_30_days` | `licenceExpiring` | active |

## Letter dispatch

Running a rule finds the drivers it matches, sends each one a letter in their own language, and
records what happened to every letter.

```bash
# Run a rule — HR officers only
curl -X POST http://localhost:8080/api/v1/letter-rules/1/run \
  -H 'Authorization: Bearer eyJhbGciOi...'

# The letter log — no subject and no body, because a log is read over a shoulder
curl http://localhost:8080/api/v1/letters \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

The run answers `200` with a summary — how many drivers matched, how many letters were sent, how
many were suppressed and how many failed. A run where one letter failed is a **successful run with
one failure in it**: telling HR that nothing was sent when forty letters did go out is the worst
possible lie.

**The cool-down opens at the last successful send, and at nothing else.** A letter sent for one
rule, template and language is not sent again for thirty days; a different template or a different
language is a different letter and is sent. A *failed* send consumes nothing — the letter is still
due on the next run — so a mail outage does not spend a month's warning on one afternoon.

**A failed send is retried three times, with the wait doubling** — one second, then two. Every
attempt is recorded as a row with its outcome and its reason, so the history survives the retry.
A transport that throws is a failed attempt, not a crash.

**The letter stores the text as it went out**, not a reference to the template. A letter that
stored only the template id could be re-rendered later against a template that had since changed,
and the history would show a warning nobody actually sent.

Three letters are seeded. Letter 3 is the point of the seed: it has **no send time**, in the same
company and for the same driver and rule as a successful send — so that driver is still due the
letter, because the failed send consumed nothing.

## Dry run

A dry run is the same run with the transport withheld: it finds the drivers, renders the letters
they would receive, and sends nothing.

```bash
# Dry run a rule — HR officers only
curl -X POST 'http://localhost:8080/api/v1/letter-rules/1/run?mode=dry' \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

The answer carries the counts and the letters themselves:

```json
{
  "ruleId": 1,
  "mode": "dry",
  "matchedDrivers": 3,
  "sent": 0,
  "suppressed": 1,
  "failed": 0,
  "letters": [
    {
      "driverId": 1,
      "driverName": "Rahim Uddin",
      "templateId": 1,
      "language": "en",
      "status": "wouldSend",
      "subject": "Your licence expires on 2026-12-30",
      "body": "Dear Rahim Uddin, your licence DOC-0001 expires on 2026-12-30."
    },
    {
      "driverId": 2,
      "driverName": "Karim Mia",
      "templateId": 1,
      "language": "bn",
      "status": "wouldSuppress",
      "subject": null,
      "body": null,
      "suppressionReason": "A letter for this rule, template and language was already sent on 2026-11-20."
    }
  ]
}
```

**The dry run renders the real letter, not a placeholder.** The driver's actual name, the actual
expiry date, the actual sentence — because the question is whether the letter reads correctly for
*this* driver, not whether the template has a name in it.

**The dry run reads the cool-down but does not consume it.** It has to read it, or the preview
would be a lie: HR would see a letter queued for a driver who was already chased, and would fix
the wrong thing. But the window opens only on a successful send, and a preview is not a send.

**The statuses are `wouldSend` and `wouldSuppress`, not the letter statuses.** A dry run writes
no letter row, so there is no letter whose status could be reported — calling it `sent` would be
a lie in the field name.

**The run is recorded either way.** A `RuleRun` row carries the mode and the four counts, so
"we only tested it" is an evidenced claim rather than an assertion. Two runs are seeded: one live
over three drivers that sent two, and one dry over the same three that sent none.

`mode` accepts `live` or `dry`. An absent or blank mode is a live run, so the older call still
sends. Anything else is refused with a `422` that names the `mode` field.

## The letter log

The log is what HR reads to answer "did driver X get the letter, and when".

```bash
# Paged — 20 per page by default, 100 at most
curl 'http://localhost:8080/api/v1/letters?page=1&pageSize=20' \
  -H 'Authorization: Bearer eyJhbGciOi...'

# Filtered by driver, by rule, and by outcome
curl 'http://localhost:8080/api/v1/letters?driverId=1&ruleId=1&status=sent' \
  -H 'Authorization: Bearer eyJhbGciOi...'
```

The answer carries the page and the total:

```json
{
  "items": [
    {
      "id": 1,
      "driverId": 1,
      "ruleId": 1,
      "templateId": 1,
      "language": "en",
      "status": "sent",
      "suppressionReason": null,
      "sentAtUtc": "2026-12-08T09:14:22Z",
      "createdAtUtc": "2026-12-08T09:14:21Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 3,
  "totalPages": 1
}
```

`status` accepts `pending`, `sending`, `sent`, `suppressed` or `failed`. Anything else is refused
with a `422` that names the `status` field; so is a `page` below 1 or a `pageSize` outside 1–100.

**The log carries no subject and no body.** A letter's text is the driver's business, and a log is
read over a shoulder. The dry run is the opposite — it is a preview for the person who asked for
it, so it carries the text.

## Every list has the same shape

Every list endpoint in the API — users, drivers, truck documents, letter templates, letter
rules and letters — answers with the same body:

```json
{
  "items": [ ... ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 42,
  "totalPages": 3
}
```

The rows are under `items` in every list, whatever the resource is called. The paging block is
the contract, and it is identical everywhere.

The one exception is the truck documents list, which carries the truck's context alongside the
same paging block, because the client needs it to make sense of the expiry verdict:

```json
{
  "truckId": 1,
  "plateNumber": "Dhaka-Metro-ga-11-7788",
  "todayInDhaka": "2026-12-12",
  "items": [ ... ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 3,
  "totalPages": 1
}
```

**Every list can be paged, sorted and filtered.** The query parameters each one accepts are in
the OpenAPI document, and each endpoint refuses a parameter it does not declare — so a garbage
filter is a `422` that names it, never a silent answer with the wrong rows.

| List | Sorts | Filters |
|---|---|---|
| `GET /api/v1/users` | `userName`, `createdAt`, `id` | `isActive`, `language` |
| `GET /api/v1/drivers` | `name`, `createdAt`, `id` | `isActive`, `language`, `truckId` |
| `GET /api/v1/trucks/{id}/documents` | `documentType`, `expiryDate`, `id` | `documentType`, `isExpired` |
| `GET /api/v1/letter-templates` | `name`, `createdAt`, `id` | — |
| `GET /api/v1/letter-rules` | `name`, `createdAt`, `id` | `status`, `triggerType` |
| `GET /api/v1/letters` | `createdAt`, `sentAt`, `status`, `id` | `driverId`, `ruleId`, `status` |

`direction` is `asc` or `desc` and defaults to `asc`. A `page` below 1, a `pageSize` outside
1–100, an unknown sort field, an unreadable filter value and an undeclared parameter are all
refused with a `422` that names the offending field.

**A suppressed letter appears with its reason.** A log entry with no reason is an unanswered
question.

**The log reads the table, it does not reconstruct.** The `Letter` row holds the subject and body
as they were sent. Re-rendering from the current template would be wrong the moment HR edits a
template — the log would show a letter that was never sent.

**The log is scoped to your company**, and the scope is applied in the data-access layer rather
than as a filter the endpoint writes.

## Every failure has the same shape

Whatever goes wrong, the body is the same:

```json
{
  "errors": [
    {
      "field": "name",
      "code": "required",
      "message": "The rule name is required."
    }
  ]
}
```

The content type is `application/json` — the body is this API's own shape, not an RFC 9457
problem document.

| Situation | Status | `code` |
|---|---|---|
| The body is missing a required field | `422` | `required` |
| The body has an invalid value | `422` | `invalid` |
| The query has a bad page, sort, direction or filter | `422` | `invalid` |
| The token is missing or not valid | `401` | `unauthorized` |
| The role does not allow it | `403` | `forbidden` |
| The record does not exist, or is another company's | `404` | `not_found` |
| The write conflicts with the current state | `409` | `conflict` |
| The request is malformed | `400` | `invalid` |
| The server faulted | `500` | `internal` |

**The failure names the field.** A `422` says which field was wrong and why, so a form can put
the message next to the input.

**A record of another company is a `404`, never a `403`.** A `403` would confirm that the
record exists, which is the one thing the tenant boundary must not leak. The scope lives in
the data-access layer, so this holds everywhere by construction rather than by remembering to
check it in each handler.

**A `409` is a conflict and a `500` is a fault.** A unique-index violation is a conflict — the
client can act on it. A deadlock, a foreign key violation and a connection failure are the
server failing, and a client that branches on `409` to say "someone else changed this, try
again" would be told that when the database was down.

**A `500` carries no stack trace and no internal detail.** The body says the request failed,
and the detail stays in the server log.

## Where things are

| Path | What it holds |
|---|---|
| `src/api/FleetManagement/` | The API — `Auth/`, `Common/`, `Contracts/`, `Data/`, `Domain/`, `Endpoints/` and the domain folders `Tenancy/`, `Drivers/`, `Fleet/`, `Trips/`, `Letters/`, `Rules/` |
| `src/tests/` | `FleetManagement.Tests` (unit) and `FleetManagement.Api.Tests` (API) |
| `aidlc-docs/` | Business documents the checker reads — BRD, PRD, SRS, personas, epics, stories, QA checkpoints, and the Mermaid architecture, ERD and UML diagrams under `inception/application-design/` |
| `_bmad/` | The BMAD agents and scripts the documents are produced with |
| `memory-bank/` | The spec.md AI-DLC working tree — the standards, the project context, the story index, and later the intents, units and bolts |
| `docs/adr/` | Architecture decision records, with the reasoning behind each choice |
| `docs/raw/`, `docs/notes/` | The brief and module instructions, original and restated |
| `tools/` | Generators that keep the documents in step — `make_stories.py` writes the story files |
| `PROJECT.md` | Decisions, guardrails and the vertical slice plan |

`memory-bank/` is generated from `aidlc-docs/` by the spec.md AI-DLC run — do not hand-edit it.
