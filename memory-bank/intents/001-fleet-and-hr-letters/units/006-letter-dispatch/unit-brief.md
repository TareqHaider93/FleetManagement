---
unit: 006-letter-dispatch
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Letter Dispatch

## Purpose

Running a rule: match the drivers, suppress the letters that are inside their cool-down, send
the rest in each driver's own language, and retry a failed send rather than lose it.

It comes sixth because it is the largest unit and the one where every earlier piece finally
meets. The cool-down, the language choice and the retry path live together here, and each of
them is a way to get the *wrong number of letters* into the world — which is the failure HR
actually notices.

## Scope

### In Scope
- The `Letter` entity, and the `LetterDeliveryAttempt` history that survives a retry
- The rule evaluator, which reads rows and never evaluates stored text
- The cool-down guard, keyed on (client company, driver, rule, template, language) and measured
  from the last **successful** send
- The mail transport interface, with a console transport as the default
- The retry-with-backoff path for a failed send
- The language choice: the driver's `PreferredLanguage` decides which rendering is sent
- The migration and the seed: sent, suppressed and failed letters

### Out of Scope
- The dry run — unit 007. This unit sends for real; the dry run is a dispatch that stops first
- The rule itself and its validation — unit 005
- The template and the renderer — unit 004
- A queue or a background worker — the brief does not ask for one; a run is synchronous, and
  the retry is in-process
- SMS or WhatsApp delivery — the transport carries letters, and only letters

---

## Assigned Requirements

| FR | Requirement | Priority |
|----|-------------|----------|
| FR-4 | A warning letter is driven by a rule that HR can change as validated data, one letter per driver per cool-down, and a failed send is retried rather than lost | Must |

---

## Domain Concepts

### Key Entities
| Entity | Description | Attributes |
|--------|-------------|------------|
| `Letter` | One letter, addressed to one driver, produced by one rule run. Owned by a client company. | `Id`, `ClientCompanyId`, `DriverId`, `RuleId`, `TemplateId`, `Language`, `Subject`, `Body`, `Status`, `SuppressionReason?`, `SentAtUtc?`, `CreatedAtUtc` |
| `LetterDeliveryAttempt` | One attempt to deliver one letter. A letter has many. | `Id`, `LetterId`, `AttemptNumber`, `StartedAtUtc`, `CompletedAtUtc?`, `Outcome`, `ErrorMessage?` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `Evaluate` | Find the drivers a rule matches | The active rule, the rows | The matching driver ids |
| `CheckCoolDown` | Whether a driver is inside the cool-down for this rule, template and language | The company, the driver, the rule, the template, the language, the last successful send | Send, or suppress with the reason |
| `RenderFor` | Render the template in the driver's own language | The template, the driver | The subject and body |
| `Send` | Hand the letter to the transport | The letter | Success, or a failure that is recorded |
| `Retry` | Retry a failed send with backoff | The failed letter | The letter, or an exhausted retry |
| `ResolveLanguage` | Choose the language for a driver | The driver | `en` or `bn` |

---

## Story Summary

| Metric | Count |
|--------|-------|
| Total Stories | 3 |
| Must Have | 3 |
| Should Have | 0 |
| Could Have | 0 |

### Stories
| Story ID | Title | Priority | Status |
|----------|-------|----------|--------|
| 016-send-letter | A rule sends a letter in the driver's language | Must | Complete |
| 017-cool-down-suppression | A second send inside the cool-down is suppressed | Must | Complete |
| 018-retry-failed-send | A failed send is retried and does not consume the cool-down | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| 001-access-and-tenancy | The tenant scope — the cool-down is keyed on the client company, and every letter is scoped |
| 004-letter-templates | The renderer that turns a template into a letter |
| 005-letter-rules | The rule that is run |

### Depended By
| Unit | Reason |
|------|--------|
| 007-dry-run-and-log | A dry run is a dispatch that stops before sending, and the log reads what was sent |
| 008-api-contract | Its lists include letters |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| Mail transport | Carries the rendered letter to the driver. An interface with a pluggable transport; the console transport in development. | **Low** for the demonstration — nothing external is required to run or test the system. **High** in production — a mail outage must not consume the cool-down |

---

## Technical Context

### Suggested Technology
EF Core entities over SQL Server. The evaluator reads rows and compares values — it never
parses or evaluates a stored expression, because the rule's condition object is a whitelisted
set of structured fields, not text.

The cool-down guard is a query against the letters table, indexed on
`(ClientCompanyId, DriverId, RuleId, TemplateId, Language)` and filtered to the successful
sends. The mail transport is an interface (`IMailer`) with a console implementation as the
default, registered in DI so a test can substitute a transport that fails on demand.

The retry is in-process with exponential backoff, capped at a small number of attempts. Each
attempt gets its own `LetterDeliveryAttempt` row, so the history survives.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| `FleetDbContext` | DB | EF Core |
| `IMailer` | In-process | .NET interface |
| `POST /api/v1/letter-rules/{id}/run` | API | REST |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Letters | SQL | Growing — one per matched driver per run | Permanent — the letter log in unit 007 reads it |
| Delivery attempts | SQL | Growing — one per attempt per letter | Permanent — the history survives a retry |

---

## Constraints

- **The cool-down is measured from the last successful send.** A failed send does not consume
  the window. This is the rule that stops a mail outage from silently skipping a driver for
  thirty days.
- **The cool-down key is (client company, driver, rule, template, language).** A letter in
  Bangla does not consume the window for the English letter, and a different template is a
  different letter.
- **The letter is rendered in the driver's `PreferredLanguage`.** The preference lives on the
  driver, and a driver's language can change.
- **A suppressed letter is recorded, not dropped.** The log in unit 007 shows what was
  suppressed and why; a silent skip is indistinguishable from a bug.
- **The evaluator reads rows and never evaluates stored text.** No expression is parsed, no
  condition is compiled. The rule's conditions are structured fields, compared with `>=` and
  `<=`.
- **Each attempt is a row.** A letter that failed twice and succeeded on the third has three
  attempt rows and one successful send date.
- **The transport is an interface.** The console transport is the default, so the system runs
  and is testable with no external service.
- **No personal data is logged.** A send logs the letter id and the outcome, not the subject,
  the body, or the driver's phone number.

---

## Success Criteria

### Functional
- [x] Running a rule produces a letter for each matching driver
- [x] The letter is rendered in the driver's own language
- [x] A driver whose preference is Bangla receives the Bangla rendering
- [x] The rendered letter carries the driver's real details
- [x] A driver inside the cool-down receives no letter, and the suppression is recorded with
      its reason
- [x] The cool-down is measured from the last successful send
- [x] A letter in one language does not suppress the same rule's letter in another language
- [x] A different template for the same rule does not suppress the first template's letter
- [x] A failed send is retried, and a later attempt succeeds
- [x] Each attempt is recorded separately
- [x] A failed send does not consume the cool-down — a later successful send resets the window
- [x] A send that fails every attempt is recorded as failed, not left pending
- [x] Running a rule with no matching driver produces no letters and no error

### Non-Functional
- [x] A run over 50 drivers completes within 2 seconds
- [ ] The cool-down check is one indexed query per matched driver, not a query per driver per
      candidate letter — *not test-enforced: the suite has no query counter, so this is true by inspection of the code rather than by a test.*
- [x] The retry backoff does not hold a database transaction open
- [ ] No driver's name, phone number, letter subject or letter body appears in the logs — *not test-enforced: the suite has no log capture, so this is true by inspection of the code rather than by a test.*

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 006-letter-dispatch | DDD | 016-send-letter, 017-cool-down-suppression, 018-retry-failed-send | The dispatch: the evaluator, the cool-down guard, the language choice and the retry path |

---

## Notes

**The cool-down is measured from the last successful send, and that is the whole unit.** The
naive implementation marks the letter as sent when it is handed to the transport, and then a
mail outage means every driver in the company silently loses their warning letter for thirty
days. Nobody notices, because the letters look like they were sent. Measuring from the
successful send — and recording each attempt — is what makes the failure visible and
recoverable.

**The language is part of the cool-down key.** This is a real decision with a real cost: if a
driver switches from English to Bangla, they get the Bangla letter immediately, because the
English letter did not consume the Bangla window. The alternative — one window per driver per
rule — would mean a driver who changes language stops hearing from HR for a month. The first
behaviour is the more defensible one.

**The run is synchronous.** The brief does not ask for a queue or a worker, and adding one
would mean the retry outlives the request, which is a different design with a different
operational story. A run is a request; the retry happens inside it; the letter and its attempts
are recorded either way.

**Suppression is recorded, not skipped.** A letter that was suppressed is a letter in the
table with a status and a reason. The letter log in unit 007 reads exactly these rows, which
is why the dispatch writes them even though nothing is sent. HR asking "why did driver X not
get the licence letter?" must have an answer, and the answer is a row.
