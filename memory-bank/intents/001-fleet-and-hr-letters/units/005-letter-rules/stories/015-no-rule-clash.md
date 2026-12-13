---
id: 015-no-rule-clash
unit: 005-letter-rules
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 005-letter-rules
implemented: true
---

# Story: 015-no-rule-clash

## User Story

**As the** operations director
**I want** only one active rule per company and trigger
**So that** two warnings never contradict each other

## Acceptance Criteria

- [x] **AC15.1** — Given two rules for one company and one trigger, when both are activated, then the second activation is refused, leaving one active rule.
- [x] **AC15.2** — Given the same trigger in two different client companies, when both are activated, then both are active, because the rule is scoped per company.

## Technical Notes

- The guarantee lives in a **filtered unique index**:
  `UNIQUE (ClientCompanyId, TriggerType) WHERE Status = 'active'`.
- The index is the guarantee, not the application. Two requests landing at the same instant
  cannot both succeed — the loser is a `409`.
- The client company is **part of the key**, so two companies can each hold an active rule for
  the same trigger. That is the scoping working as intended, not a loophole.
- The behaviour is: activating a second rule for the same trigger **retires the first**
  (story 014) rather than refusing. The refusal is the safety net for the race — when two
  activations collide, the index refuses one of them.
- The seed contains rules in each state — draft, active, retired — so the states are visible
  in the running system.

## Dependencies

### Requires
- 014-activate-rule (Activate a rule and retire the previous one atomically)

### Enables
- 016-send-letter (A rule sends a letter in the driver's language)
- 008-api-contract — the rule list is audited there

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Two rules, one company, one trigger, both activated | One active, one retired |
| Two rules, one company, one trigger, activated concurrently | One wins, the other is `409` |
| The same trigger in two companies | Both active |
| A rule in `draft` and one in `active` for the same trigger | Both rows exist; only one is active |
| A retired rule and a new active rule for the same trigger | Allowed — the index filters on `active` only |

## Out of Scope

- The activation transaction itself — story 014
- Rule history browsing
