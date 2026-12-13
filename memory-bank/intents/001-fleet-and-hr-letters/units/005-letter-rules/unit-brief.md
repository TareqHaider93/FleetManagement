---
unit: 005-letter-rules
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Letter Rules

## Purpose

HR's warning policy, held as **validated data**: a trigger, a threshold, a severity, a
cool-down, and a whitelisted condition object. HR changes the policy without a deployment, and
the system refuses a rule that could never work.

It comes fifth because the rule is the thing that decides *whether* a letter is sent — and a
rule that is wrong is worse than no rule at all. A rule with a bad threshold chases every
driver in the company; a rule with two active versions sends two letters where one was meant.

## Scope

### In Scope
- The `LetterRule` entity, owned by a client company, with the trigger type, the threshold, the
  severity, the cool-down and the condition object
- The trigger set — the fixed list of things that can fire a rule
- The validator: an unknown trigger is rejected, an unknown template is rejected, an
  out-of-range threshold is rejected, a negative cool-down is rejected, and a template that
  cannot render in both languages is rejected
- The draft/active split — a rule is created as a draft and becomes active only on activation
- The activation that retires the previous active rule of the same trigger in one transaction
- The filtered unique index — at most one active rule per (client company, trigger type)
- The migration and the seed: rules in each state — draft, active, retired

### Out of Scope
- Running a rule, and matching drivers — unit 006
- The dry run — unit 007
- The template itself, and the renderer — unit 004. This unit only points at a template and
  checks that it is usable
- A rule history browser — a retired rule stays in the table with its retirement date
- Scheduled rules — the brief does not ask for a scheduler; a rule is run when HR runs it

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
| `LetterRule` | One warning policy. Owned by a client company. | `Id`, `ClientCompanyId`, `Name`, `TriggerType`, `ThresholdDays`, `Severity`, `CoolDownDays`, `ConditionJson`, `TemplateId`, `Status`, `RetiredAtUtc?`, `CreatedAtUtc` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `CreateRule` | Create a draft rule and validate it | The name, trigger, threshold, severity, cool-down, condition, template | The draft rule, or a `422` naming the bad field |
| `ActivateRule` | Make a draft active and retire the previous active rule of the same trigger | The rule id | The active rule, the retired rule, both in one transaction |
| `ValidateCondition` | Check the condition object against the whitelist | The condition object | `true`, or `false` naming the unknown key |
| `ResolveActiveRule` | Find the active rule for a trigger in a company | The company, the trigger type | The active rule, or nothing |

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
| 013-create-rule | Create a rule as data and validate it | Must | Complete |
| 014-activate-rule | Activate a rule and retire the previous one atomically | Must | Complete |
| 015-no-rule-clash | Two rules for one trigger cannot both be active | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| 001-access-and-tenancy | The tenant scope — a rule belongs to a client company, and the active-rule uniqueness is per company |
| 004-letter-templates | A rule points at a template, and validation checks the template renders in both languages |

### Depended By
| Unit | Reason |
|------|--------|
| 006-letter-dispatch | The dispatch runs the active rule for a trigger |
| 007-dry-run-and-log | A dry run runs a rule without sending |
| 008-api-contract | Its lists include rules |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| None | Rules are data in the same database | Low |

---

## Technical Context

### Suggested Technology
EF Core entities over SQL Server. The condition object is stored as a JSON column, and its
*shape* is validated by the application against a fixed whitelist of keys — the whitelist is a
closed set in code, so an unknown key is a compile-time-visible constant rather than a
configuration that could drift.

The one-active-rule-per-trigger guarantee is a **filtered unique index** — a unique index over
`(ClientCompanyId, TriggerType)` with a filter that includes only the rows whose status is
`active`. The activation retires the previous active rule and activates the new one in one
transaction, so a failure halfway leaves the old rule active rather than none.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| `FleetDbContext` | DB | EF Core |
| `GET /api/v1/letter-rules` | API | REST |
| `POST /api/v1/letter-rules` | API | REST |
| `POST /api/v1/letter-rules/{id}/activate` | API | REST |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Letter rules | SQL | ~30 — a handful per company per trigger | Permanent; a retired rule is kept with its retirement date |

---

## Constraints

- **The condition object is a whitelist.** Only the known keys are accepted. An unknown key is
  a `422` naming it. There is no free-form expression, no formula language, and no way for
  HR to write a rule that the evaluator has to interpret.
- **The trigger type is a closed set.** An unknown trigger is rejected at creation. The
  evaluator in unit 006 switches on a fixed set and has a default branch that never fires.
- **A rule is created as a draft.** Activation is a separate, explicit act. A rule HR is still
  working on cannot fire.
- **Activation retires the previous active rule atomically.** Both changes happen in one
  transaction. A half-done activation is not a state the system can be in.
- **The database enforces one active rule per (company, trigger).** Not an application check —
  a filtered unique index. Two concurrent activations cannot both succeed, and the loser is a
  `409`, not a second active rule.
- **A rule cannot point at a template that cannot render in both languages.** The check runs at
  creation and again at activation, because the template may have been edited in between.
- **The cool-down is a whole number of days**, zero or more, and the threshold is a whole
  number of days in range. A negative cool-down would send the same letter forever.

---

## Success Criteria

### Functional
- [x] A rule can be created with a trigger, a threshold, a severity, a cool-down and a template
- [x] A rule with an unknown trigger is refused, naming the trigger
- [x] A rule pointing at a template that does not exist is refused, naming the template
- [x] A rule with a threshold outside the allowed range is refused, naming the field
- [x] A rule with a negative cool-down is refused, naming the field
- [x] A rule whose condition object contains an unknown key is refused, naming the key
- [x] A rule whose template cannot render in both languages is refused
- [x] A new rule is a draft, and a draft does not fire
- [x] Activating a draft makes it active and retires the previous active rule for the same
      trigger
- [x] The previous rule keeps its history — it is retired, not deleted
- [x] Two rules for one trigger in one company cannot both be active
- [x] Two rules for the same trigger in *different* companies can both be active
- [x] A concurrent activation of two rules for one trigger is refused with `409`

### Non-Functional
- [ ] The active-rule lookup is a single indexed query — *not test-enforced: the suite has no query counter, so this is true by inspection of the code rather than by a test.*
- [x] Validation failures name the field, so HR knows what to correct without reading the code
- [ ] The condition object is never logged in full — it is policy, not personal data, but it is
      still not useful in a log — *not test-enforced: the suite has no log capture, so this is true by inspection of the code rather than by a test.*

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 005-letter-rules | DDD | 013-create-rule, 014-activate-rule, 015-no-rule-clash | The rule as validated data, and the database constraint that stops two rules for one trigger from both firing |

---

## Notes

**The trigger set is closed and lives in code.** HR cannot invent a trigger. That is a real
constraint on what the product can do, and it is the right one for this system: the trigger
types are the things the domain actually knows how to evaluate — a document expiring, a licence
expired, a registration expired. Adding a trigger means adding a case to the evaluator, which
means a release. The alternative — a configurable trigger that the evaluator interprets — is
exactly the "stored text gets executed" failure the templates unit exists to prevent, in a
different costume.

**The filtered unique index is the point of the unit.** The application can be careful, but
"careful" is not a guarantee against two requests landing at the same instant. The index is
the guarantee: `UNIQUE (ClientCompanyId, TriggerType) WHERE Status = 'active'`. It also makes
the per-company scoping automatic — company A and company B can each have an active rule for
the same trigger, because the company is part of the key.

**Activation retires rather than deletes.** A retired rule with its retirement date is the
evidence that the policy changed and when. If a driver asks why they got a letter on one date
and not on another, the answer is in the rule table.

**Validation runs twice.** At creation, and again at activation. The template can be edited
between the two — HR can point a rule at a template and then break that template's Bangla
body. A rule that would render an empty Bangla letter must not become active, so activation
re-checks what creation checked.
