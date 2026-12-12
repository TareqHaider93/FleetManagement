---
id: 013-create-rule
unit: 005-letter-rules
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 005-letter-rules
implemented: true
---

# Story: 013-create-rule

## User Story

**As an** HR officer
**I want** to create a rule as data and have it validated on save
**So that** a broken rule never sends a letter

## Acceptance Criteria

- [ ] **AC13.1** — Given a rule naming a known template, a known trigger and a valid threshold, when I save it, then the rule is stored as a draft and validated.
- [ ] **AC13.2** — Given a rule naming a template that does not exist, when I save it, then the save is rejected and names the unknown template.
- [ ] **AC13.3** — Given a rule with an out-of-range threshold or a negative cool-down, when I save it, then the save is rejected and names the bad field.
- [ ] **AC13.4** — Given a saved rule, when I inspect it, then it is data — a trigger, a threshold, a template, a cool-down and a whitelisted condition object — not code.

## Technical Notes

- A rule is created as a **draft**. It cannot fire until it is activated — story 014.
- The trigger type is a **closed set** in code. An unknown trigger is rejected; the evaluator
  in unit 006 switches on a fixed set and has a default branch that never fires.
- The condition object is stored as JSON and its **shape** is validated against a fixed
  whitelist of keys, defined in code. An unknown key is a `422` naming it.
- The threshold is a whole number of days in range; the cool-down is a whole number of days,
  zero or more. A negative cool-down would send the same letter forever.
- A rule cannot point at a template that cannot render in both languages — that check runs at
  creation **and** again at activation, because the template may be edited in between.
- Every rejection is a `422` naming the bad field, so HR knows what to correct without
  reading the code.

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope — a rule belongs to a client company)
- 004-letter-templates — the renderer and the two-language check

### Enables
- 014-activate-rule (Activate a rule and retire the previous one atomically)
- 016-send-letter (A rule sends a letter in the driver's language)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Valid rule | Stored as a draft |
| Unknown template | `422`, naming the template |
| Unknown trigger | `422`, naming the trigger |
| Threshold below the minimum | `422`, naming `thresholdDays` |
| Negative cool-down | `422`, naming `coolDownDays` |
| Condition object with an unknown key | `422`, naming the key |
| Template that renders in one language only | `422`, naming the template |
| Condition object with no keys | Accepted — it matches on the trigger alone |

## Out of Scope

- Activation — story 014
- The one-active-rule constraint — story 015
- Running the rule — unit 006
