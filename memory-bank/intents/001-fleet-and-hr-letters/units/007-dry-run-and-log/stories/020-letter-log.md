---
id: 020-letter-log
unit: 007-dry-run-and-log
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 007-dry-run-and-log
implemented: true
---

# Story: 020-letter-log

## User Story

**As an** HR officer
**I want** to list the letters that were sent and the ones suppressed
**So that** I can see what happened

## Acceptance Criteria

- [ ] **AC20.1** — Given sent and suppressed letters, when I list them, then both appear, each with its company, driver, rule, template, language and outcome.
- [ ] **AC20.2** — Given a list of letters, when I request it, then it is paged.
- [ ] **AC20.3** — Given a list of letters, when I filter it, then it is filterable by driver, rule and outcome.

## Technical Notes

- The endpoint is `GET /api/v1/letters`.
- The log reads the `Letter` table. It does **not** reconstruct — the row holds the subject
  and body as they were sent. Re-rendering from the current template would be wrong the moment
  HR edits a template: the log would show a letter that was never sent.
- A suppressed letter appears in the log with its **suppression reason**. A log entry with no
  reason is an unanswered question.
- The log is **scoped**: only the caller's own company's letters appear, and the scope is
  applied in the data-access layer rather than as a filter in the endpoint.
- Paging and filtering here follow the shared helper built in unit 008 — this story proves
  the letter log works; unit 008 audits that it matches the contract everywhere.
- The letter body and the driver's phone number are not written to the application log.

## Dependencies

### Requires
- 006-letter-dispatch (the letters, the suppressions and the attempt history)
- 007-dry-run-and-log — the run trace

### Enables
- 008-api-contract — the letter log's paging is audited there

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Sent and suppressed letters both exist | Both appear, each with its outcome |
| Another company's letters | Absent from the result |
| A letter whose template has since been edited | The subject and body are the ones that were sent |
| A suppressed letter | Appears, with the reason |
| Filtering by a driver with no letters | An empty page, not an error |

## Out of Scope

- The full list contract audit — unit 008
- Editing a letter after it is sent — the sent text is the record
