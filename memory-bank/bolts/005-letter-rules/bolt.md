---
id: 005-letter-rules
unit: 005-letter-rules
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 013-create-rule
  - 014-activate-rule
  - 015-no-rule-clash
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T19:40:21Z'
current_stage: null
stages_completed: []
requires_bolts:
  - 001-access-and-tenancy
  - 004-letter-templates
enables_bolts:
  - 006-letter-dispatch
requires_units:
  - 001-access-and-tenancy
  - 004-letter-templates
blocks: true
complexity:
  avg_complexity: 2
  avg_uncertainty: 2
  max_dependencies: 2
  testing_scope: 2
---

# Bolt: 005-letter-rules

## Overview

HR's letter policy held as validated data, with the filtered unique index that stops two
rules for one trigger from both being active. This bolt proves that HR can change policy
without a release, and that a broken rule can never send a letter.

## Objective

Deliver the `LetterRule` entity with its trigger, threshold, severity, cool-down and
whitelisted condition object; the validator that refuses a rule that could never work; the
draft/active split; the atomic activation; and the filtered unique index — with a test for
each of the 9 acceptance criteria.

## Stories Included

- **013-create-rule**: Create a rule as data and validate it (Must)
- **014-activate-rule**: Activate a rule and retire the previous one atomically (Must)
- **015-no-rule-clash**: Two rules for one trigger cannot both be active (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. implement**: Complete → src/api/
- [x] **4. test**: Complete → ddd-03-test-report.md

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope)
- 004-letter-templates (the renderer and the two-language check)

### Enables
- 006-letter-dispatch (the rule to run)

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 9 criteria, one test each, named after the criterion
- [x] Tests passing
- [x] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] The migration and seed committed — rules in each state: draft, active, retired
- [x] The filtered unique index present in the migration, over `(ClientCompanyId, TriggerType)`
      where the status is `active`
- [x] A test proving a concurrent double activation is refused with `409`

## Notes

**The filtered unique index is the point of the bolt.** The application can be careful, but
"careful" is not a guarantee against two requests landing at the same instant. The client
company is part of the key, so company A and company B can each hold an active rule for the
same trigger — the scoping is automatic.

**Activation retires rather than deletes.** A retired rule with its retirement date is the
evidence that the policy changed and when.

**Validation runs twice.** At creation, and again at activation — the template can be edited
in between, and a rule that would render an empty Bangla letter must not become active.

**The trigger set is closed and lives in code.** HR cannot invent a trigger. The alternative —
a configurable trigger the evaluator interprets — is the "stored text gets executed" failure
the template bolt exists to prevent, in a different costume.
