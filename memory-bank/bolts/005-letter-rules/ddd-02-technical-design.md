---
bolt: 005-letter-rules
stage: design
stage_number: 2
created: '2026-12-13T00:00:00Z'
---

# Bolt 005 — Letter Rules: Technical Design

## Architecture pattern

The bolt follows the shape the other units established: an endpoint group that maps routes and
does no business logic, a service that holds the rules, the entity as a plain domain class, and
the tenant scope applied in the data-access layer.

```text
Rules/LetterRuleEndpoints.cs     ← routes only
Rules/LetterRuleService.cs       ← create, activate, list, get; the transactions
Rules/RuleValidator.cs           ← the field-level checks; pure, no database
Domain/Rules/LetterRule.cs       ← the entity
Domain/Rules/TriggerType.cs      ← the closed trigger set
Domain/Rules/RuleSeverity.cs     ← the closed severity set
Domain/Rules/RuleStatus.cs       ← draft, active, retired
Data/Configurations/LetterRuleConfiguration.cs   ← the table and the filtered unique index
```

The validator is **pure**. It takes the rule's fields and the templates it points at, and
answers "is this allowed to exist?" — no database, no clock, no request context. That is what
lets the unit-test project prove every rejection without a host.

The service is where the transaction lives, because a transaction is the application's unit of
work rather than the entity's.

## Layer structure

| Layer | Holds | Must not |
|---|---|---|
| Endpoint | route, auth, the request/response shape | touch the database, hold a rule |
| Service | the transaction, the ordering of the checks | read the request's meaning out of a dictionary |
| Validator | the field checks | know about HTTP |
| Entity | the data and its invariants | query the database, reach into another unit |
| Configuration | the table, the columns, the indexes | hold behaviour |

## API design

### `POST /api/v1/letter-rules` — create a draft

**Role:** HR officer.

Request:

```json
{
  "name": "licence_expiring_30_days",
  "triggerType": "licenceExpiring",
  "thresholdDays": 30,
  "severity": "warning",
  "coolDownDays": 30,
  "condition": { "documentType": "licence" },
  "templateId": 1
}
```

Response `201`:

```json
{
  "id": 1,
  "name": "licence_expiring_30_days",
  "triggerType": "licenceExpiring",
  "thresholdDays": 30,
  "severity": "warning",
  "coolDownDays": 30,
  "condition": { "documentType": "licence" },
  "templateId": 1,
  "templateName": "licence_expiring_warning",
  "status": "draft",
  "createdAtUtc": "2026-12-13T00:00:00Z",
  "activatedAtUtc": null,
  "retiredAtUtc": null
}
```

**Failures**

| Status | Field | When |
|---|---|---|
| `422` | `name` | The name is empty. |
| `422` | `triggerType` | The trigger is not one of the six. |
| `422` | `thresholdDays` | Out of range. |
| `422` | `severity` | Not one of the three. |
| `422` | `coolDownDays` | Negative. |
| `422` | `templateId` | No such template in this company, or one that cannot render in both languages. |
| `422` | `condition` | An unknown key, or a value of the wrong type. |
| `409` | `name` | The name is taken in this company. |

### `POST /api/v1/letter-rules/{ruleId}/activate` — activate

**Role:** HR officer.

Response `200` with the rule as above, now `status: "active"`.

| Status | Field | When |
|---|---|---|
| `404` | `ruleId` | No such rule in this company. |
| `409` | `status` | The rule is not a draft, or another activation won the race. |
| `422` | `templateId` | The template has been edited since the rule was created and no longer renders in both languages. |

The `409` from the race is produced by the same `IUniqueViolationDetector` the trip unit uses:
the insert-then-catch order, with the database deciding. The application's own retirement of
the previous rule happens first, in the same transaction, so the common case — activating a
replacement — never touches the index's failure path. The index is the safety net for two
activations arriving at the same instant.

### `GET /api/v1/letter-rules` — list

**Roles:** HR officer, operations director, fleet manager.

Returns the caller's own company's rules, ordered by name. The paging, sorting and filtering
arrive in unit 008.

### `GET /api/v1/letter-rules/{ruleId}` — one

**Roles:** HR officer, operations director, fleet manager.

A rule of another company is a `404`, never a `403`.

## Data model

### `LetterRules`

| Column | Type | Notes |
|---|---|---|
| `Id` | `int` | Identity, primary key |
| `ClientCompanyId` | `int` | Not null. The tenant. |
| `Name` | `nvarchar(100)` | Not null. The human key. |
| `TriggerType` | `int` | Not null. The closed trigger set, stored as its ordinal. |
| `ThresholdDays` | `int` | Not null. |
| `Severity` | `int` | Not null. |
| `CoolDownDays` | `int` | Not null. |
| `ConditionJson` | `nvarchar(max)` | Not null. The whitelisted condition object, as JSON. |
| `LetterTemplateId` | `int` | Not null. The foreign key to the template. |
| `Status` | `int` | Not null. `draft`, `active` or `retired`. |
| `CreatedAtUtc` | `datetime2` | Not null. |
| `ActivatedAtUtc` | `datetime2` | Null until activated. |
| `RetiredAtUtc` | `datetime2` | Null until retired. |

**Why the enumerations are stored as their ordinal.** The set is closed and lives in code, so
the number is a faithful, compact representation. It is not a bit flag and never will be — a
value outside the set cannot be written, because the column is mapped to the enumeration.

**Why `ConditionJson` has no length limit.** The condition object is small by construction —
three whitelisted keys — so the practical size is bounded by the whitelist, not by the column.
The type is left to the provider, exactly as the template's text columns are: SQL Server maps
an unbounded string to `nvarchar(max)`, and an explicit `nvarchar(max)` is not readable by
another provider. The API test suite builds its schema from the model with `EnsureCreated()`,
and SQLite rejects `nvarchar(max)`.

### Indexes

```sql
-- One active rule per company per trigger. The filter is the whole point: a retired rule and
-- a draft rule for the same trigger do not clash with the active one.
CREATE UNIQUE INDEX UX_LetterRules_Active_Company_Trigger
    ON LetterRules (ClientCompanyId, TriggerType)
    WHERE Status = 1;

-- The list endpoint's ordering, and the uniqueness of the name.
CREATE UNIQUE INDEX UX_LetterRules_ClientCompany_Name
    ON LetterRules (ClientCompanyId, Name);
```

There is no separate non-unique index on `(ClientCompanyId, TriggerType)`. The filtered unique
index already covers those columns, so the evaluator's lookup — the active rule for a trigger
in a company — is served by it. A second index over the same columns would be a copy of the
first with a different uniqueness rule, and EF Core drops it from the migration for exactly
that reason.

**The filtered index is the guarantee.** An application check has a race window between the
check and the write; two requests landing at the same instant both see no active rule and both
activate. The index has no window — the insert is the test and the database decides. The loser
is a `409`, not a second active rule.

**The filter is on the ordinal, not the name.** `Status = 1` is `active`. The migration writes
the ordinal because that is what the column holds, and writing a name here would mean the
filter and the column disagreeing.

### The foreign key

`LetterRules.LetterTemplateId → LetterTemplates.Id`, with a restrict on delete. A template
cannot be deleted while a rule points at it. The rules already state that templates are not
deleted — they are edited in place — so the constraint encodes an existing truth rather than
inventing a new one.

## Validation

The validator runs its checks in a fixed order, and stops at the first failure. The order is
chosen so the cheapest and most fundamental check comes first:

1. **Name** — not empty. `422 name`.
2. **Trigger type** — one of the six. `422 triggerType`. The refusal names the value that was
   refused, so HR can see the typo.
3. **Severity** — one of the three. `422 severity`.
4. **Threshold** — `0 ≤ days ≤ 365`. `422 thresholdDays`.
5. **Cool-down** — `days ≥ 0`. `422 coolDownDays`.
6. **Condition** — the keys are whitelisted and the values are of the right type. `422
   condition`, naming the unknown key.
7. **Template** — the template exists in this company and renders in both languages. `422
   templateId`.

**The template check is last** because it is the only one that needs the database. The first
six are pure.

**The condition object is parsed, not interpreted.** The request carries it as a JSON object;
the validator reads it with `JsonDocument`, walks the properties, and checks each name against
the whitelist. Nothing is evaluated. The value types are checked so a `documentType` that is
not a string is refused rather than quietly coerced.

**The rendered-can-be-both-languages check.** A template renders in both languages when its
English subject, English body, Bangla subject and Bangla body are all non-blank. The renderer
in unit 004 has no concept of a language being absent — the template endpoint already refuses
a template that is missing one, so a stored template always has both. The check exists anyway,
because a template row can be inserted outside the endpoint, and a rule that points at a
one-language template must not become active.

## Activation

```text
1. Load the rule in scope.  Not found → 404.
2. The rule must be a draft.  Otherwise → 409.
3. Re-validate it.          Failed → 422.  (The template may have been edited since creation.)
4. Find the active rule for the same (company, trigger).
5. Begin a transaction.
6. Retire the previous active rule: Status = retired, RetiredAtUtc = now.
7. Activate this rule: Status = active, ActivatedAtUtc = now.
8. Save.   A unique violation here → 409; the transaction rolls back.
9. Commit.
```

**One transaction, both writes.** A half-done activation is not a state the system can be in.
If step 8 fails, step 6 is rolled back too, so the old rule is still active rather than none.

**The race is at step 8.** Two activations of two different rules for the same trigger, arriving
at the same instant: both retire (nothing to retire), both activate, and the index refuses the
second. The transaction rolls back and the endpoint answers `409`. Exactly one rule is active —
the guarantee holds.

**Re-validating at activation** is not belt-and-braces. The template can be edited between
creation and activation, so a rule that pointed at a good template may now point at a broken
one. A rule that would render an empty Bangla letter must not become active.

## Error handling

| Situation | Status | Body |
|---|---|---|
| A field is missing or out of range | `422` | `ApiErrorResponse` naming the request field |
| No such template, or one that cannot render in both languages | `422` | naming `templateId` |
| The name is taken in this company | `409` | naming `name` |
| The rule is not a draft | `409` | naming `status` |
| Another activation won the race | `409` | naming `status` |
| No such rule in this company | `404` | the standard not-found body |
| The caller is not an HR officer | `403` | the standard forbidden body |
| No or bad token | `401` | the standard unauthorized body |

**The `422` names the request field**, not the entity property. The phone can put the marker on
the right input box without parsing a message, and the field name itself says which language
is missing or which number is out of range.

## Security

- **The rule endpoints are HR-only for writes.** HR officer creates and activates. Operations
  director and fleet manager may read. A driver may do neither.
- **The tenant scope is applied in the data-access layer.** `db.LetterRules.InScope(scope)`
  narrows every read and every write. A rule of another company is a `404` — the endpoint never
  sees it to refuse it specially, so the body cannot distinguish "not there" from "not yours".
- **The template lookup is scoped too.** A rule may point at a template of this company only.
  A rule pointing at another company's template would leak that template's existence through
  the rule's own response.
- **The condition object is never logged in full.** It is policy rather than personal data, but
  a driver id inside it is a personal datum. The log carries the rule's id, its name and its
  trigger — nothing else.
- **The rule's name is not logged either.** A name is HR's wording, which may name a position
  or a person by title.

## Non-functional requirements

| Requirement | How it is met |
|---|---|
| The active-rule lookup is a single indexed query | `FindActiveAsync` is one query against `IX_LetterRules_Company_Trigger`, filtered on `Status = active`. |
| Validation failures name the field | Every `422` carries the request field name. |
| The condition object is never logged in full | The log carries the rule id, name and trigger. |
| Coverage > 80% on the API project | The validator is pure and fully covered; the service is covered through the endpoints. |
| The OpenAPI document is current | Regenerated from the running application and committed in the same change. |
| The build carries no warnings | `TreatWarningsAsErrors`; the design adds no package. |

## External dependencies

None. The rule is data in the same database, and no new package is needed.

## The migration and the seed

The migration creates the table, the three indexes and the foreign key.

The seed carries **rules in each state**, so the states are visible in the running system and
not only in a test:

| Id | Company | Name | Trigger | Status |
|---|---|---|---|---|
| 1 | Acme | `licence_expiring_30_days` | `licenceExpiring` | `active` |
| 2 | Acme | `licence_expiring_60_days` | `licenceExpiring` | `draft` |
| 3 | Acme | `insurance_expired_notice` | `insuranceExpired` | `retired` |
| 4 | Blue Ocean | `licence_expiring_30_days` | `licenceExpiring` | `active` |

Rule 4 is the point of the fourth row: **the same trigger, the same rule name, two
companies, both active.** It is the per-company scoping visible in the seed rather than only
in a test.

Rule 3 is retired with a retirement date, so the "retired, not deleted" truth is visible in
the running system.

The seeded rules need templates of their own company. Acme's seeded templates are ids 1–4;
Blue Ocean needs one, so the seed adds a template for company 2.

## What this bolt deliberately does not build

- **Running a rule** — unit 006 evaluates a rule against the fleet and sends letters.
- **The dry run** — unit 007.
- **Paging, sorting and filtering on the rule list** — unit 008.
- **A rule history browser** — a retired rule keeps its row and its date; the list shows it.
- **Editing a rule in place** — a rule is changed by activating a new one. An in-place edit
  would let a policy change without the history that records it.
