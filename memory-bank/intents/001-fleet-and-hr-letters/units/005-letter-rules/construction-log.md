---
unit: 005-letter-rules
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: letter-rules

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 005-letter-rules | 013-create-rule, 014-activate-rule, 015-no-rule-clash | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| 2026-12-13 | Decision corrected | The clash key changed from `(company, trigger, threshold)` to `(company, trigger)` | `PROJECT.md` D2 contradicted story 015's AC15.1, which says one active rule per company and trigger. The threshold version would have let two rules for one trigger both stay active, which would have made the cool-down ambiguous and the guarantee almost never fire | Learner, via ADR 0008 |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the three stories share one entity and one validator.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 005-letter-rules | 013-create-rule, 014-activate-rule, 015-no-rule-clash | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 005-letter-rules | started | Stage 1: model |
| 2026-12-13 | 005-letter-rules | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 005-letter-rules | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 005-letter-rules | stage-complete | implement → test — Stage 3 (adr) produced ADR 0008. The clash key is a genuinely new decision: not covered by ADR 0001–0007, and `PROJECT.md` D2 had it wrong |
| 2026-12-13 | 005-letter-rules | completed | All stages done — 214 tests, 0 failures, 85.1% line coverage |

## Execution Summary

| Metric | Value |
|--------|-------|
| Original bolts planned | 1 |
| Current bolt count | 1 |
| Bolts completed | 1 |
| Bolts in progress | 0 |
| Bolts remaining | 0 |
| Replanning events | 1 |

## Notes

**The clash key was the bolt's real decision.**
The bolt was planned around `(company, trigger)`, which is what the stories say. `PROJECT.md`
D2 said `(company, trigger, threshold)` — and D2 had been carried since before the stories were
written. The stories won, and the reasoning went into ADR 0008.

The threshold version of the key is not merely a different preference. It would have made the
guarantee almost never fire: two rules for one trigger clash only if they also share a
threshold, so the common case — HR activating a replacement with a slightly different
threshold — would have left **both** active and both sending. It would also have made the
cool-down ambiguous, because D3 keys "same letter" on the rule.

**The threshold is a version of the policy, not a dimension of it.**
Under the corrected key, changing a threshold is a policy change made by activating a
replacement, and the previous rule is retired with a date. The rule table is therefore a
history — "we warned at 60 days until the 3rd, at 30 days since" — which is exactly what an
HR officer is asked for when a driver disputes a letter.

**The filter is written against the ordinal, and the test proves it.**
`UX_LetterRules_Active_Company_Trigger` filters on `Status = 1`, because the column holds the
ordinal of `active`. A filter written against the wrong ordinal would match nothing, and the
index would silently let the clash through while still reporting uniqueness. The mitigation
is a test that asserts the *refusal* rather than the index's existence.

**The clash is proved by writing it directly.**
The API's activation path retires the previous rule before activating the new one, so the
index never sees two active rows on that path — and a test that went through the API would
prove nothing. `the_database_refuses_a_second_active_rule_for_one_trigger` writes the clash
directly: it sets a second rule to active without retiring the first, and asserts the write
is refused.

**EF Core dropped one of the two indexes the design called for.**
The design asked for a non-unique index on `(ClientCompanyId, TriggerType)` for the
evaluator's lookup, alongside the filtered unique one. EF Core removed the non-unique index
from the migration, because the filtered unique index already covers those columns. The
configuration was changed to match rather than the migration being hand-edited to add an
index nothing needs.

**The status is spelled in lower case, and the trip status was left alone.**
The API's machine-readable vocabulary — the error codes — is lower case, so a client that
branches on a code reads one convention throughout. The trip API serialises its status as the
enum, and that was left alone: the trip surface is the versioned mobile contract, and unit
008 audits the whole status contract at once.

**The validator is pure, so twenty-three of its cases need no host.**
It takes the rule's fields and the templates it points at, and answers "is this allowed to
exist?" — no database, no clock, no request context. That is what lets the domain tests
cover every rejection without a fixture, and it is why the domain tests carry cases the API
tests only reach indirectly.

**The trigger set is closed, and the tests say so.**
`a_number_is_not_a_trigger` exists because `Enum.TryParse` accepts `"7"` as a trigger name.
The validator checks `Enum.IsDefined` as well, so a rule cannot name a trigger outside the
six.

**The whitelist is asserted exactly.**
`the_whitelist_holds_only_the_keys_the_evaluator_understands` asserts the key set, so a key
added to the code without a test fails the build. The whitelist is the rule's substitute for
a parser, and a whitelist that drifts is a parser that nobody reviews.

**The seeded rules make the scoping visible.**
Four rules: one active, one draft for the same trigger, one retired with a date, and one
active in a *different company* with the *same name* and the *same trigger*. Blue Ocean
needed a template of its own, so the seed adds one.

**The expression tree restriction bit again.**
`OnlyHaveUniqueItems(rule => (rule.ClientCompanyId, rule.TriggerType))` does not compile:
an expression tree may not contain a tuple literal. The projection was moved out of the
tree. This is the second time the restriction has bitten in this project.
