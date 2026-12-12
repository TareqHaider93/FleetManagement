---
bolt: 005-letter-rules
stage: test
stage_number: 5
created: '2026-12-13T00:00:00Z'
---

# Bolt 005 — Letter Rules: Test Report

## The result

| Measure | Value |
|---|---|
| Tests | **214** — 60 domain, 154 API |
| Failures | **0** |
| Line coverage, API project | **85.1%** (2145 of 2521 lines) |
| Branch coverage, API project | **69.8%** (254 of 364 branches) |
| Line coverage, both projects merged | **87.6%** (2208 of 2521 lines) |
| Build warnings | **0** |
| `dotnet format --verify-no-changes` | clean |
| `artifact-validator.cjs` | 0 issues |

The prior bolt reported 85.5% and 86.3% for the API project. The number moved because the
code moved: the rule validator and the rule endpoints are almost entirely covered, and the
letter template's uncovered lines — the two-language check the template unit could not reach
from a template request — are now covered from the rule side.

## The nine acceptance criteria

| Criterion | Test | Where |
|---|---|---|
| AC13.1 — a rule naming a known template, a known trigger and a valid threshold is stored as a draft and validated | `a_valid_rule_is_stored_as_a_draft_and_validated` | `Rules/LetterRuleEndpointTests.cs` |
| AC13.2 — a rule naming a template that does not exist is rejected, naming the unknown template | `a_template_that_does_not_exist_is_refused_and_named` | `Rules/LetterRuleEndpointTests.cs` |
| AC13.3 — an out-of-range threshold or a negative cool-down is rejected, naming the bad field | `a_bad_number_is_refused_and_names_the_field` | `Rules/LetterRuleEndpointTests.cs` |
| AC13.4 — a saved rule is data — a trigger, a threshold, a template, a cool-down and a whitelisted condition object — not code | `a_saved_rule_is_data_and_comes_back_as_it_was_stored` | `Rules/LetterRuleEndpointTests.cs` |
| AC14.1 — activating a validated draft makes the rule active | `activating_a_draft_makes_it_active` | `Rules/LetterRuleEndpointTests.cs` |
| AC14.2 — activating a new rule for a trigger retires the old one in the same operation, so exactly one is active | `activating_a_second_rule_for_one_trigger_retires_the_first` | `Rules/LetterRuleEndpointTests.cs` |
| AC14.3 — an activation that would leave two active rules is refused by the database constraint | `the_database_refuses_a_second_active_rule_for_one_trigger` | `Rules/LetterRuleEndpointTests.cs` |
| AC14.4 — a draft rule sends nothing | `a_draft_rule_is_not_the_active_rule_for_its_trigger` | `Rules/LetterRuleEndpointTests.cs` |
| AC15.1 — two rules for one company and one trigger cannot both be active | `two_rules_for_one_trigger_in_one_company_cannot_both_be_active` | `Rules/LetterRuleEndpointTests.cs` |
| AC15.2 — the same trigger in two different client companies can both be active | `the_same_trigger_in_two_companies_can_both_be_active` | `Rules/LetterRuleEndpointTests.cs` |

Nine criteria, ten tests — AC13.3 is a three-case theory, and AC13.1's threshold case is also
covered by the domain test `a_valid_rule_is_allowed_to_exist`.

## The domain tests

The validator is pure, so its twenty-three tests need no database, no clock and no host. They
are in `src/tests/FleetManagement.Tests/Domain/Rules/RuleValidatorTests.cs`:

- the valid rule is allowed to exist;
- the threshold is refused below the minimum and above the maximum, naming `thresholdDays`;
- the cool-down is refused when negative, naming `coolDownDays`;
- an unknown trigger is refused, naming the trigger **and the value** that was refused;
- **a number is not a trigger** — `Enum.TryParse` accepts `"7"` as a trigger name, so the
  validator checks `Enum.IsDefined` as well;
- every trigger in the closed set is accepted, in any case;
- an unknown severity is refused;
- a missing template is refused, naming `templateId`;
- a template that cannot render in both languages is refused, naming the template;
- an empty name is refused;
- a condition with an unknown key is refused, naming the key;
- a condition with no keys is accepted;
- a condition value of the wrong type is refused, naming the key;
- a condition that is not a JSON object is refused;
- a condition that is not valid JSON is refused;
- every whitelisted key with the right value type is accepted;
- **the whitelist holds only the keys the evaluator understands** — the test asserts the exact
  key set, so a key added to the code without a test fails the build.

## The three findings

### 1. `PROJECT.md` D2 had the wrong clash key, and the stories were right

D2 read:

> a partial unique index ensures **at most one active rule per (client_company_id,
> trigger_type, threshold_days)**.

Story 015's AC15.1 says *"only one active rule per company and trigger"*, and the unit brief
says the same. The brief itself does not state the key — it asks the learner to decide it.

The threshold version of the key is worse than it looks, for three reasons:

1. **The guarantee would almost never fire.** Two rules for one trigger would clash only if
   they also shared a threshold — so the common case, HR activating a replacement with a
   slightly different threshold, would leave **both** active and both sending.
2. **The cool-down would become ambiguous.** D3 keys "same letter" on the rule, so two active
   rules for one trigger would each consume their own cool-down and a driver could receive
   both.
3. **The threshold becomes a version, not a dimension.** Under the corrected key, changing the
   threshold is a policy change made by activating a replacement, and the rule table becomes
   the history: "we warned at 60 days until the 3rd, at 30 days since".

ADR 0008 records the decision, the options and the consequences. `PROJECT.md` D2 was
corrected, and SRS §4.8 was added.

### 2. A separate non-unique index over the same columns was redundant

The design called for two indexes on `(ClientCompanyId, TriggerType)`: a non-unique one for
the evaluator's lookup and the filtered unique one for the guarantee. EF Core dropped the
non-unique one from the migration, because the filtered unique index already covers those
columns and a second index over the same columns would be a copy with a different uniqueness
rule.

That was correct, and the configuration was changed to match rather than the migration being
hand-edited to add an index nothing needs. The design document now says so.

### 3. The status was spelled `Active`, not `active`

The first run of the activation test failed:

```
Expected body!.Status to be "active", but "Active" differs near "Act" (index 0).
```

The response was serialising the enum's name directly. The API's machine-readable vocabulary
— the error codes — is lower case, so a client that branches on a code reads one convention
throughout rather than two. The rule's names are now spelled in lower case explicitly, in
`StatusName`, rather than left to `ToString()`.

The trip API serialises its status as the enum, and that was left alone: the trip surface is
the versioned mobile contract and unit 008 audits the whole error and status contract at
once. Changing it here would have changed a shipped contract for no reason.

## Two decisions the tests forced

**The activation endpoint is HR-only, and that is right.** The first run of the two-companies
test failed with `403` on the second activation: the test had signed in as `blue.admin`, an
operations director, and activation is HR's act. The test was wrong, not the code — it was
seeded an HR officer in the second company instead.

**The clash is proved by writing it directly.** `the_database_refuses_a_second_active_rule_for_one_trigger`
does not activate two rules through the API, because the API's activation path retires the
previous rule before activating the new one — so the index never sees two active rows on that
path, and the test would prove nothing.

The test writes the clash directly instead: it sets a second rule to `active` without
retiring the first, and asserts the write is refused. That is exactly what the filtered
unique index is for, and it is the only way to reach the guarantee through the test suite.

## What the coverage does not cover

85.1% of the API assembly is covered by the API test project; 87.6% across both projects.
The uncovered lines are the ones that only a real SQL Server reaches:

- The `DbUpdateException` catch in the activation path fires only when two activations
  collide at the same instant. The test suite cannot produce that race — SQLite serialises
  the writes — so the catch is reached by the direct-clash test but its **rollback** path is
  the one line not covered.
- The EF Core migrations are excluded from the report by `coverlet.runsettings`, because they
  are generated from the model and are covered by running them against a real database.
- The `FleetDbContextFactory` is excluded, because it only runs under `dotnet ef`.

The domain tests carry the twenty-three validator cases that the API tests only reach
indirectly, which is why the unit test project exists alongside the API one.

## The seed

The seed carries four rules, one in each lifecycle state plus the per-company case:

| Id | Company | Name | Trigger | Status |
|---|---|---|---|---|
| 1 | Acme | `licence_expiring_30_days` | `licenceExpiring` | active |
| 2 | Acme | `licence_expiring_60_days` | `licenceExpiring` | draft |
| 3 | Acme | `insurance_expired_notice` | `insuranceExpired` | retired |
| 4 | Blue Ocean | `licence_expiring_30_days` | `licenceExpiring` | active |

Rule 4 is the point of the fourth row: **the same trigger, the same rule name, two companies,
both active.** The per-company scoping is visible in the running system rather than only in a
test.

Blue Ocean needed a template of its own, so the seed adds one — template 5.

Four seed tests cover it:

- `the_seeded_rules_cover_the_draft_the_active_and_the_retired_case`
- `the_seeded_rules_hold_at_most_one_active_rule_per_company_and_trigger`
- `the_seeded_rules_show_the_same_trigger_active_in_two_companies`
- `a_seeded_rule_points_at_a_template_of_its_own_company`

## A note on the expression tree

The seed test that checks the clash key initially used a tuple literal inside a LINQ
expression:

```csharp
active.Should().OnlyHaveUniqueItems(rule => (rule.ClientCompanyId, rule.TriggerType));
```

`OnlyHaveUniqueItems` takes an expression tree, and an expression tree may not contain a
tuple literal — CS8143. The test was rewritten to project the pair to a string, which the
expression tree can carry.

This is the second time xUnit's expression-tree restriction has bitten in this project (the
first was `is` pattern-matching in the trip tests). It is worth remembering because the
error names the language rather than the library, and the fix is always to move the
projection out of the tree.

## The filter is written against the ordinal, and the test proves it

`UX_LetterRules_Active_Company_Trigger` filters on `Status = 1`, because the column holds the
ordinal of `active`. A filter written against the wrong ordinal would match nothing, and the
index would silently let the clash through while still reporting uniqueness.

The mitigation is `two_rules_for_one_trigger_in_one_company_cannot_both_be_active`, which
asserts the *refusal* rather than the index's existence — a filter that matched nothing
would let the second activation through, and the test would fail. The direct-clash test
covers the same ground from the other side.

## The migration

`20261212193144_AddLetterRules` creates:

- the `LetterRules` table, with `ConditionJson` as `nvarchar(max)` and the timestamps as
  `datetime2`;
- the foreign key `FK_LetterRules_LetterTemplates_LetterTemplateId`, with `Restrict` on
  delete — a template cannot be deleted while a rule points at it;
- `UX_LetterRules_Active_Company_Trigger`, unique over `(ClientCompanyId, TriggerType)` with
  the filter `Status = 1`;
- `UX_LetterRules_ClientCompany_Name`, unique over `(ClientCompanyId, Name)`.

The column type is left to the provider, exactly as the template's text columns are: SQL
Server maps an unbounded string to `nvarchar(max)`, and the explicit type is not readable by
another provider. The API test suite builds its schema from the model with
`EnsureCreated()`, and SQLite rejects `nvarchar(max)` — the failure mode bolt 004 found.
