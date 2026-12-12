---
id: 014-activate-rule
unit: 005-letter-rules
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 005-letter-rules
implemented: true
---

# Story: 014-activate-rule

## User Story

**As an** HR officer
**I want** to activate a rule and have the previous one retired in the same step
**So that** two rules never fight

## Acceptance Criteria

- [ ] **AC14.1** — Given a validated draft rule, when I activate it, then the rule becomes active.
- [ ] **AC14.2** — Given an active rule for the same trigger, when I activate a new one for that trigger, then the old rule is retired in the same operation, so exactly one is active.
- [ ] **AC14.3** — Given an activation that would leave two active rules, when the write is attempted, then the database constraint refuses it, so the state can never be reached.
- [ ] **AC14.4** — Given a draft rule, when it is inactive, then it sends nothing.

## Technical Notes

- Activation retires the previous active rule of the same trigger **in one transaction**. A
  half-done activation is not a state the system can be in — either the old rule is retired
  and the new one is active, or nothing changed.
- The one-active-rule guarantee is a **filtered unique index** on
  `(ClientCompanyId, TriggerType) WHERE Status = 'active'`. Not an application check.
- Activation **re-validates** the rule — the template may have been edited since creation, so
  a rule that would render an empty Bangla letter must not become active.
- A retired rule keeps its row and gains a retirement date. It is retired, not deleted — the
  rule table is the evidence that the policy changed and when.
- A draft rule sends nothing. The evaluator reads the active rule for a trigger, never a
  draft.

## Dependencies

### Requires
- 013-create-rule (Create a rule as data and validate it)

### Enables
- 016-send-letter (A rule sends a letter in the driver's language)
- 019-dry-run (Dry run renders letters and sends nothing)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Activate a valid draft | The rule becomes active |
| Activate a draft when another is active for the trigger | The old one is retired; exactly one active |
| Two concurrent activations | One wins; the loser is a `409` |
| Activate a rule whose template has since broken | Rejected — validation runs again |
| A draft rule exists and the rule runs | Nothing is sent — a draft does not fire |
| A rule is retired | Its row and retirement date remain |

## Out of Scope

- The per-company scoping of the constraint — story 015
- Running the rule — unit 006
