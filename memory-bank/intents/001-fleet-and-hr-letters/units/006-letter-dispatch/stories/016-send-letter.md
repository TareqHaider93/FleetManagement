---
id: 016-send-letter
unit: 006-letter-dispatch
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 006-letter-dispatch
implemented: true
---

# Story: 016-send-letter

## User Story

**As an** HR officer
**I want** an active rule to send a warning letter in the driver's language
**So that** the driver knows what to fix

## Acceptance Criteria

- [x] **AC16.1** — Given an active rule and a driver who breaks it, when the rule runs, then a letter is sent in that driver's language.
- [x] **AC16.2** — Given a driver who does not break the rule, when the rule runs, then no letter is sent.
- [x] **AC16.3** — Given a sent letter, when it is stored, then it records the company, the driver, the rule, the template, the language and the send time.

## Technical Notes

- The run path is `POST /api/v1/letter-rules/{id}/run`.
- The evaluator **reads rows and never evaluates stored text**. The rule's condition object
  is structured, whitelisted fields, compared with `>=` and `<=` — no expression is parsed
  and no condition is compiled.
- The language comes from the driver's `PreferredLanguage`. The preference lives on the
  driver, and a driver's language can change.
- The stored letter holds the **rendered** subject and body — the text that was sent — not a
  reference that would be re-rendered later. The letter log reads this row.
- The mail transport is an interface (`IMailer`) with a console implementation as the default,
  so the system runs and is testable with no external service.
- The send logs the letter id and the outcome. It does **not** log the subject, the body, the
  driver's name or the driver's phone number.

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope — the cool-down is keyed on the client company)
- 004-letter-templates — the renderer
- 005-letter-rules — the rule to run

### Enables
- 017-cool-down-suppression (A second send inside the cool-down is suppressed)
- 018-retry-failed-send (A failed send is retried and does not consume the cool-down)
- 019-dry-run (Dry run renders letters and sends nothing)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Driver breaks the rule | One letter, in the driver's language |
| Driver does not break the rule | No letter |
| Driver prefers Bangla | The Bangla rendering is sent |
| Rule with no matching driver | No letters, and no error |
| Transport fails | The letter is recorded as failed — story 018 |

## Out of Scope

- The cool-down — story 017
- The retry — story 018
- The dry run — story 019
- SMS or WhatsApp delivery
