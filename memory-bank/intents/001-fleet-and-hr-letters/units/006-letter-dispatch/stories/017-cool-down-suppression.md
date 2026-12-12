---
id: 017-cool-down-suppression
unit: 006-letter-dispatch
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 006-letter-dispatch
implemented: true
---

# Story: 017-cool-down-suppression

## User Story

**As an** HR officer
**I want** a second letter inside the cool-down suppressed
**So that** the same driver is not chased every day

## Acceptance Criteria

- [ ] **AC17.1** — Given a letter sent for a rule, template and language, when the same letter is due again inside 30 days, then it is suppressed and the suppression is recorded.
- [ ] **AC17.2** — Given a rule's cool-down, when it is read, then it is 30 days by default, overridable per rule.
- [ ] **AC17.3** — Given the same letter, when it is due again after 30 days, then it is sent again.
- [ ] **AC17.4** — Given the same rule and driver but a different template, when it is due, then it is sent, because a different template is a different letter.
- [ ] **AC17.5** — Given the same rule, template and driver but a different language, when it is due, then it is sent, because a different language is a different letter.

## Technical Notes

- The cool-down key is **(client company, driver, rule, template, language)**. AC17.4 and
  AC17.5 follow from the key, not from a special case.
- The window is measured from the **last successful send** — story 018 is what makes this
  precise, and the two stories are the same rule seen from two sides.
- The default cool-down is **30 days**, overridable per rule through `CoolDownDays`.
- A suppressed letter is **recorded, not dropped** — a row with a status and a suppression
  reason. A silent skip is indistinguishable from a bug, and HR asking "why did driver X not
  get the letter?" needs an answer.
- The check is one indexed query per matched driver, over an index on
  `(ClientCompanyId, DriverId, RuleId, TemplateId, Language)` filtered to successful sends.
- Language in the key is a deliberate trade-off: a driver who switches language gets the new
  letter immediately, rather than going silent for a month.

## Dependencies

### Requires
- 016-send-letter (A rule sends a letter in the driver's language)

### Enables
- 018-retry-failed-send (A failed send is retried and does not consume the cool-down)
- 019-dry-run (Dry run renders letters and sends nothing)
- 020-letter-log (List sent letters and suppressions)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Due again inside the window | Suppressed, with the reason recorded |
| Due again after the window | Sent |
| Different template, same rule and driver | Sent |
| Different language, same rule, template and driver | Sent |
| Different company, same driver id | Unaffected — the company is part of the key |
| Rule with a 7-day cool-down | The window is 7 days, not 30 |
| Cool-down of zero days | Every run sends |

## Out of Scope

- The retry path — story 018
- The letter log's paging — story 020 and unit 008
