---
bolt: 005-letter-rules
stage: model
stage_number: 1
created: '2026-12-13T00:00:00Z'
---

# Bolt 005 — Letter Rules: Domain Model

## The problem this model solves

HR's warning policy is the thing the brief most wants to be changeable without a deployment.
"HR can change the policy without waiting for a release" only means something if the policy is
**data** — a row the system reads — rather than code the system runs.

Data that the system reads is only safe if the shape of that data is closed. A policy expressed
as a formula the evaluator interprets is code wearing a disguise: it would need its own parser,
its own error handling, and its own security review, and HR would be writing programs rather
than policy. So this model closes the shape in three places:

- the **trigger set** is a fixed enumeration the evaluator switches on, and which therefore
  cannot grow without a release;
- the **condition object** is a fixed set of keys, checked against a whitelist in code;
- the **threshold, severity and cool-down** are bounded numbers, not expressions.

Everything a rule can say is therefore enumerable at design time. The evaluator in unit 006
reads a rule; it never interprets one.

## Entities

### `LetterRule`

The aggregate root of this unit. One warning policy, owned by one client company.

| Attribute | Type | Notes |
|---|---|---|
| `Id` | `int` | Identity |
| `ClientCompanyId` | `int` | The tenant. Part of the uniqueness key. |
| `Name` | `string` (≤ 100) | The human key, unique within the company |
| `TriggerType` | `TriggerType` | What fires the rule. A closed set. |
| `ThresholdDays` | `int` | How far ahead the trigger fires, in whole days. Bounded. |
| `Severity` | `RuleSeverity` | How serious it is. A closed set. |
| `CoolDownDays` | `int` | The gap between two letters to the same driver for this rule. Zero or more. |
| `ConditionJson` | `string` | The whitelisted condition object, stored as JSON. Never interpreted. |
| `LetterTemplateId` | `int` | The template this rule sends. A foreign key, not a key. |
| `Status` | `RuleStatus` | `draft`, `active` or `retired`. |
| `RetiredAtUtc` | `DateTime?` | When it was retired. Null until it is. |
| `CreatedAtUtc` | `DateTime` | When it was created. |
| `ActivatedAtUtc` | `DateTime?` | When it became active. Null while it is a draft. |

**Why the template is a foreign key and not a key.** A rule points at a *template row*, so
retiring or editing the template is visible to every rule that points at it. A key would have
left a dangling name that no longer resolves to anything. The template's `Name` remains the
human key — it is what HR reads in the UI and what the seed names — but the relationship is
carried by the id.

**Why `RetiredAtUtc` exists.** A retired rule is evidence that the policy changed and when.
The rule table is the answer to "why did this driver get a letter on the 3rd and not on the
17th?" Deleting the row would destroy that answer.

### Value objects

There are none, in the strict sense. The enumerations below are closed sets, and the numeric
bounds are checked at the boundary rather than wrapped in a type of their own — because a
`ThresholdDays` value object would add ceremony without adding a rule the database could not
also hold.

## Enumerations

### `TriggerType`

What can fire a rule. The set the evaluator in unit 006 switches on.

| Value | Meaning |
|---|---|
| `LicenceExpiring` | A driver's truck licence is within the threshold of expiry |
| `LicenceExpired` | A driver's truck licence has expired |
| `RegistrationExpiring` | A driver's truck registration is within the threshold of expiry |
| `RegistrationExpired` | A driver's truck registration has expired |
| `InsuranceExpiring` | A driver's truck insurance is within the threshold of expiry |
| `InsuranceExpired` | A driver's truck insurance has expired |

The set is closed **and it is the truth**. The alternative — HR naming a trigger the evaluator
cannot evaluate — is the "stored text gets executed" failure the template unit exists to
prevent, in a different costume. Adding a trigger means adding a case to the evaluator, which
means a release. That is the deliberate trade.

The trigger names a **document type** and an **expiry state**, rather than one trigger per
document type and per state. Six values rather than three times two keeps the enumeration
readable and gives the evaluator's switch one arm per value.

### `RuleSeverity`

How serious the warning is. It is recorded, not interpreted — nothing in this system changes
its behaviour based on severity yet, and inventing a behaviour nobody asked for would be
speculation. It is here because it is in the brief and because it is what a human reads first.

| Value | Meaning |
|---|---|
| `Info` | A notice |
| `Warning` | The default |
| `Critical` | The most serious |

### `RuleStatus`

The lifecycle of a rule.

| Value | Meaning |
|---|---|
| `draft` | Being worked on. Cannot fire. |
| `active` | In force. Exactly one per (company, trigger). |
| `retired` | Superseded. Kept with its retirement date. |

The draft/active split is the whole point of story 014. A rule HR is still working on cannot
chase every driver in the company, so a rule is created as a draft and activation is a separate,
explicit act.

## The condition object

A rule may narrow itself with a condition object — a small set of key/value pairs that further
qualify the trigger. It is stored as JSON text and its **shape** is checked against a
whitelist defined in code.

### The whitelist

| Key | Type | Meaning |
|---|---|---|
| `documentType` | string | Which kind of document the trigger applies to. One of `licence`, `registration`, `insurance`. |
| `truckId` | number | A single truck. |
| `driverId` | number | A single driver. |

**Why the whitelist is a closed set in code.** A condition object is data the system reads, so
it needs the same discipline as the template text. A free-form object would need an evaluator
of its own, and an evaluator of its own is an interpreter — the thing this unit is built to
avoid. With a whitelist, the condition's *meaning* is a fixed function the evaluator already
has, and only its *values* vary.

**An empty condition object is accepted.** A rule with no condition matches on the trigger
alone, which is the common case: "warn every driver whose licence expires within 30 days".

**An unknown key is a `422` naming the key.** Not a silent drop. A silently dropped key would
make a rule that does not do what HR wrote, which is worse than a refused save.

**The condition object is never logged in full.** It is policy, not personal data, but it is
still not useful in a log — and a driver id in a log is a personal datum.

## Domain rules

### R1 — A rule is created as a draft

A rule that has never been activated has `Status = draft` and `ActivatedAtUtc = null`. It
cannot fire. The evaluator reads the active rule for a trigger and never a draft.

### R2 — Activation retires the previous active rule of the same trigger, atomically

Activating a draft makes it active and retires the rule that was active for the same
`(company, trigger)`. Both writes happen in one transaction. A half-done activation is not a
state the system can be in: either the old rule is retired and the new one is active, or
nothing changed.

### R3 — At most one active rule per (company, trigger)

This is the guarantee, and it lives in the **database**, not in the application:

```sql
UNIQUE (ClientCompanyId, TriggerType) WHERE Status = 'active'
```

An application check has a race window between the check and the write. Two requests landing
at the same instant both see no active rule and both activate. The index has no such window —
the insert itself is the test, and the database decides. The loser is a `409`.

The client company is **part of the key**, so two companies can each hold an active rule for
the same trigger. That is the scoping working as intended, not a loophole.

### R4 — A rule cannot point at a template that cannot render in both languages

Checked at creation **and again at activation**. The template can be edited in between — HR can
point a rule at a template and then break that template's Bangla body — so activation re-checks
what creation checked. A rule that would render an empty Bangla letter must not become active.

### R5 — The trigger set is closed

An unknown trigger is refused at creation, naming the trigger. The evaluator's switch has a
default arm that never fires.

### R6 — The threshold is a whole number of days in range

`0 ≤ ThresholdDays ≤ 365`. Zero means "on the day". The upper bound exists so a rule cannot
warn about a document that expires next decade.

### R7 — The cool-down is a whole number of days, zero or more

A negative cool-down would send the same letter forever, so it is refused. Zero means "one
letter per evaluation, no gap" — legal, and the evaluator treats it as no suppression.

### R8 — The condition object is a whitelist

An unknown key is refused, naming the key.

### R9 — Validation failures name the field

Every refusal is a `422` whose `field` is the **request field name** — `triggerType`,
`templateId`, `thresholdDays`, `coolDownDays`, `condition` — so the phone can put the marker
on the right input box without parsing a message.

### R10 — A retired rule is retired, not deleted

It keeps its row and gains `RetiredAtUtc`. Nothing in this system deletes a rule.

## Aggregates

`LetterRule` is the only aggregate root in this unit. It references `LetterTemplate` by id
but does not own it: a template belongs to the template unit and is edited there. The rule
holds only the reference and the checks that make the reference safe.

## Domain services

### `RuleValidator`

Checks a candidate rule against R4, R5, R6, R7 and R8 and reports the first failure as a
field-and-message pair. It is a service rather than a method on the entity because it needs
the **template** — it has to read the template's two languages — and a rule must not reach
across into the template unit to fetch it.

It answers: "given this rule as described, and these templates, is this rule allowed to exist?"
The question is asked twice: once at creation, once at activation.

### `RuleActivator`

Performs R2 and R3. It loads the rule, re-validates it (R4), retires the previous active rule
for the same trigger, activates the new one, and commits — in one transaction.

It is a service rather than a method on the entity because the transaction is the guarantee,
and a transaction is the application's unit of work, not the entity's.

## Repository interfaces

| Interface | Purpose |
|---|---|
| `ILetterRuleRepository.FindInScopeAsync(scope, ruleId)` | One rule of the caller's own company, or nothing. |
| `ILetterRuleRepository.FindActiveAsync(scope, triggerType)` | The active rule for a trigger in a company, or nothing. This is the single indexed query the evaluator uses. |
| `ILetterRuleRepository.ListInScopeAsync(scope)` | The company's rules, for the list. |
| `ILetterRuleRepository.AddAsync(rule)` | A new draft. |
| `ILetterRuleRepository.SaveChangesAsync()` | The unit of work. |

The scope is a required argument on every method, so a query that forgot its scope does not
compile. That is the same discipline the fleet and trip units use.

## Ubiquitous language

| Term | Meaning here |
|---|---|
| **Rule** | One warning policy. A row, not code. |
| **Trigger** | What fires the rule. A closed set of six. |
| **Threshold** | How many days ahead the trigger fires. |
| **Severity** | How serious it is. Recorded, not yet acted on. |
| **Cool-down** | The gap between two letters to the same driver under this rule. |
| **Condition** | The whitelisted narrowing object. |
| **Draft** | A rule that cannot fire. |
| **Active** | The one rule in force for a trigger in a company. |
| **Retired** | Superseded. Kept with its retirement date. |
| **Activation** | Making a draft active and retiring the previous active rule, in one transaction. |
| **Clash** | Two active rules for one company and one trigger. Never a reachable state. |

## Out of scope for this model

- **Running a rule** — unit 006. This model does not decide which drivers match.
- **The dry run** — unit 007.
- **A rule history browser** — a retired rule stays in the table with its retirement date.
- **Scheduled rules** — the brief asks for no scheduler. A rule runs when HR runs it.
- **Severity changing behaviour** — recorded now, acted on later, if it is ever asked for.

## Open questions this model settles

| Question | Answer | Why |
|---|---|---|
| Can HR write a rule that expresses anything? | No — the trigger set, the condition keys and the numeric bounds are all closed. | A rule the evaluator has to interpret is code. |
| Can a rule fire before it is activated? | No. It is a draft until activation is explicit. | A rule HR is still working on must not chase every driver. |
| What happens to the previous rule on activation? | It is retired, with a date. | The rule table is the evidence that the policy changed and when. |
| Which layer guarantees one active rule per trigger? | The database, through a filtered unique index. | An application check has a race window. |
| Is the template referenced by key or by id? | By id. The name stays the human key. | A key can dangle; an id cannot. |
