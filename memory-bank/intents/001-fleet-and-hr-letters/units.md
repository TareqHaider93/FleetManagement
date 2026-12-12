---
intent: 001-fleet-and-hr-letters
phase: inception
status: units-decomposed
created: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

# Fleet and HR Letters - Unit Decomposition

## Units Overview

This intent decomposes into 8 units of work. The unit is the unit of work, not a layer of the
system: each one is a vertical slice, complete from the database up to the HTTP response and
back down through a test. One unit is in flight at a time, and a unit is finished before the
next one starts.

The order is the **risk order**. The riskiest assumption is proven first, because if it turns
out to be wrong, everything after it has to be redone.

### Unit 1: 001-access-and-tenancy

**Description**: Sign-in, roles, and the rule that no client company sees another's data. This
unit establishes the tenant boundary and the error contract that every later unit builds on.

**Stories**:

- 001-sign-in: Sign in with a password and receive a token
- 002-scoped-records: Records are scoped to the caller's company and, for a driver, to themselves
- 003-cross-tenant-404: Another company's record answers 404

**Deliverables**:

- The ASP.NET Core Identity setup on the EF Core model — users, roles, and `ClientCompanyId` on
  the user
- JWT issuing and validation, carrying the role and the client company
- The tenant scope applied in the data-access layer, so a query that forgot its scope cannot be
  written outside it
- The typed error contract, used by every later unit
- The migration and the seed data: the three client companies, and the roles and users in them

**Dependencies**:

- Depends on: nothing — this is the foundation
- Depended by: 002, 003, 004, 005, 006, 007, 008

**Estimated Complexity**: M

### Unit 2: 002-fleet-documents-and-expiry

**Description**: Trucks and their licence, registration and insurance records, with the expiry
status computed in Dhaka time. This unit retires the police-stop scenario.

**Stories**:

- 004-record-documents: Record a truck's licence, registration and insurance
- 005-expiry-dhaka-time: Expiry status is computed in Dhaka time
- 006-expired-blocks: An expired document blocks assignment and names the document

**Deliverables**:

- The `Truck` and `TruckDocument` entities, with `ExpiryDate` stored as a civil `date`
- The injected clock, with the `TodayInDhaka()` conversion — the one place the system clock is
  read
- The expiry policy: a document is expired when `expiry_date < today_in_dhaka`, so a document
  expiring today is still valid for the whole of that day
- The error that names each expired document
- The migration and the seed data: trucks, and documents that are valid, expiring and expired

**Dependencies**:

- Depends on: 001-access-and-tenancy — the tenant scope and the clock are needed before a
  document can be stored or judged
- Depended by: 003, 004, 005, 008

**Estimated Complexity**: M

### Unit 3: 003-trips

**Description**: Assigning a truck and a driver to a trip, and starting a trip through the
versioned mobile API — idempotently, and blocked by an expired document. This unit retires both
the unsafe trip at start and the duplicate trip from a dropped signal.

**Stories**:

- 007-assign-trip: Assign a truck and a driver to a trip
- 008-idempotent-trip: A retried trip creation returns the original trip
- 009-start-trip-mobile: Start a trip through the versioned mobile API

**Deliverables**:

- The `Trip` entity and its states — `assigned`, `started`, `completed`
- The versioned mobile surface at `/api/v1/mobile/v1`, with the `Idempotency-Key` header
- The unique index on `(ClientCompanyId, IdempotencyKey)`, and the replay that returns the
  original trip with `200` rather than a second `201`
- The assignment and start paths, both refusing an expired document by name
- The migration and the seed data: trips in each state

**Dependencies**:

- Depends on: 001-access-and-tenancy (the tenant scope), 002-fleet-documents-and-expiry (the
  expiry check)
- Depended by: 006, 007, 008

**Estimated Complexity**: M

### Unit 4: 004-letter-templates

**Description**: Letter templates as plain text in English and Bangla, with the driver's details
substituted and the template content never executed.

**Stories**:

- 010-templates: Create and edit a template as plain text
- 011-render-bilingual: A template renders in the driver's language
- 012-templates-never-execute: Template text is never executed

**Deliverables**:

- The `LetterTemplate` entity, carrying the subject and body in both languages
- The renderer: `{{placeholder}}` substitution over plain text, with no evaluation of any kind
- The rule that a template must be able to render in both languages to be usable by a rule
- The migration and the seed data: templates in both languages, including one whose text looks
  like script

**Dependencies**:

- Depends on: 001-access-and-tenancy (the tenant scope). It does **not** depend on 002 or 003
- Depended by: 005, 006, 007

**Estimated Complexity**: S

### Unit 5: 005-letter-rules

**Description**: HR's letter rules as validated data — a whitelisted condition object, a
validation that rejects a rule that cannot work, and a database constraint that stops two rules
for one trigger from both being active.

**Stories**:

- 013-create-rule: Create a rule as data and validate it
- 014-activate-rule: Activate a rule and retire the previous one atomically
- 015-no-rule-clash: Two rules for one trigger cannot both be active

**Deliverables**:

- The `LetterRule` entity, with the trigger type, the threshold, the severity, the cool-down and
  the whitelisted condition object
- The validator: an unknown trigger or template is rejected, an out-of-range threshold is
  rejected, a negative cool-down is rejected, and a template that cannot render in both languages
  is rejected
- The draft/active split, and the activation that retires the previous active rule of the same
  trigger in one transaction
- The filtered unique index — at most one active rule per (client company, trigger type)
- The migration and the seed data: rules in each state

**Dependencies**:

- Depends on: 001-access-and-tenancy (the tenant scope), 004-letter-templates (a rule points at a
  template, and validation checks that the template renders in both languages)
- Depended by: 006, 007

**Estimated Complexity**: M

### Unit 6: 006-letter-dispatch

**Description**: Running a rule — matching the drivers, suppressing the letters that are inside
their cool-down, sending the rest in the driver's own language, and retrying a failed send.

**Stories**:

- 016-send-letter: A rule sends a letter in the driver's language
- 017-cool-down-suppression: A second send inside the cool-down is suppressed
- 018-retry-failed-send: A failed send is retried and does not consume the cool-down

**Deliverables**:

- The `Letter` entity, and the `LetterDeliveryAttempt` history that survives a retry
- The rule evaluator, which reads rows and never evaluates stored text
- The cool-down guard, keyed on (client company, driver, rule, template, language) and measured
  from the last **successful** send
- The mail transport interface, with the console transport and the retry-with-backoff path
- The migration and the seed data: sent, suppressed and failed letters

**Dependencies**:

- Depends on: 001-access-and-tenancy, 004-letter-templates (the renderer), 005-letter-rules (the
  rule to run). It does **not** depend on 002 or 003 — a letter is about a driver, not a trip
- Depended by: 007, 008

**Estimated Complexity**: L

### Unit 7: 007-dry-run-and-log

**Description**: Running a rule without sending anything, and reading back what was sent — the
letter log with the reason each letter was suppressed.

**Stories**:

- 019-dry-run: Dry run renders letters and sends nothing
- 020-letter-log: List sent letters and suppressions

**Deliverables**:

- The dry-run mode on the rule run: the letters are rendered with the real driver details and
  returned, and nothing is sent
- The auditable trace that a dry run happened
- The letter log endpoint, listing sent letters and the suppression reason for each one

**Dependencies**:

- Depends on: 006-letter-dispatch (the matching, the cool-down check and the rendering all
  come from there — a dry run is a dispatch that stops before sending)
- Depended by: 008

**Estimated Complexity**: S

### Unit 8: 008-api-contract

**Description**: The API contract audit — every list paged, sortable and filterable; every error
typed and naming the bad fields; and the OpenAPI document matching the code.

**Stories**:

- 021-paged-lists: Lists are paged, sortable and filterable
- 022-error-contract: Errors are typed and name the bad fields
- 023-openapi-current: The OpenAPI document matches the code

**Deliverables**:

- Paging, sorting and filtering applied to every list endpoint
- The error contract audited across every endpoint, including the ones the earlier units added
- The OpenAPI document regenerated from the running application and committed in the same change

**Dependencies**:

- Depends on: 001 through 007 — it audits what the earlier units built, so it can only run last
- Depended by: nothing; it is the last unit before verification

**Estimated Complexity**: M

## Unit Dependency Graph

```text
[001-access-and-tenancy] ──> [002-fleet-documents-and-expiry] ──> [003-trips]
         │                              │                              │
         │                              └──────────┐                   │
         │                                         │                   │
         └─> [004-letter-templates] ──> [005-letter-rules] ──> [006-letter-dispatch]
                                                                       │
                                                                       └──> [007-dry-run-and-log]
                                                                                      │
                                                                                      └──> [008-api-contract]
```

`001-access-and-tenancy` feeds every unit. `002` feeds `003`. `004` feeds `005`, which feeds
`006`, which feeds `007`, which feeds `008`.

## Execution Order

The order follows the risk, not the calendar.

1. **001-access-and-tenancy** — the tenant boundary. If this is wrong, every unit after it is
   wrong too.
2. **002-fleet-documents-and-expiry** — the police-stop scenario. The Dhaka-time rule is the
   one with a subtle edge (the expiry date is inclusive).
3. **003-trips** — the unsafe trip at start, and the duplicate trip from a dropped signal. The
   idempotency uniqueness must live in the database.
4. **004-letter-templates** — bilingual correctness, and the proof that template text is never
   executed.
5. **005-letter-rules** — the rule clash, and the proof that HR can change policy without a
   release.
6. **006-letter-dispatch** — the duplicate and missing letters. The largest unit: the cool-down,
   the language choice and the retry path together.
7. **007-dry-run-and-log** — the dry run HR can read and act on.
8. **008-api-contract** — the "API is the product" feel. Last, because it audits everything
   before it.

Units 004 and 005 could be built in parallel with 002 and 003 — they depend only on the tenant
scope from 001. That is an optimisation for a schedule that is not tight, and it is deliberately
not taken: the risk ordering matters more, and the slice discipline of one unit in flight at a
time is what keeps each slice small enough to finish.

## Coverage Check

Every one of the 23 stories and all 80 acceptance criteria sit in exactly one unit.

| Story | Unit | FR |
|---|---|---|
| 001-sign-in | 001-access-and-tenancy | FR-3, FR-7 |
| 002-scoped-records | 001-access-and-tenancy | FR-3 |
| 003-cross-tenant-404 | 001-access-and-tenancy | FR-3 |
| 004-record-documents | 002-fleet-documents-and-expiry | FR-1 |
| 005-expiry-dhaka-time | 002-fleet-documents-and-expiry | FR-1 |
| 006-expired-blocks | 002-fleet-documents-and-expiry | FR-1 |
| 007-assign-trip | 003-trips | FR-1, FR-2 |
| 008-idempotent-trip | 003-trips | FR-2 |
| 009-start-trip-mobile | 003-trips | FR-1, FR-2 |
| 010-templates | 004-letter-templates | FR-6 |
| 011-render-bilingual | 004-letter-templates | FR-6 |
| 012-templates-never-execute | 004-letter-templates | FR-6 |
| 013-create-rule | 005-letter-rules | FR-4 |
| 014-activate-rule | 005-letter-rules | FR-4 |
| 015-no-rule-clash | 005-letter-rules | FR-4 |
| 016-send-letter | 006-letter-dispatch | FR-4 |
| 017-cool-down-suppression | 006-letter-dispatch | FR-4 |
| 018-retry-failed-send | 006-letter-dispatch | FR-4 |
| 019-dry-run | 007-dry-run-and-log | FR-5 |
| 020-letter-log | 007-dry-run-and-log | FR-5 |
| 021-paged-lists | 008-api-contract | FR-7 |
| 022-error-contract | 008-api-contract | FR-7 |
| 023-openapi-current | 008-api-contract | FR-7 |
