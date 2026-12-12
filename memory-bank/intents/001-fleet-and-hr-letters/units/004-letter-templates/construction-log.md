---
unit: 004-letter-templates
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: letter-templates

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 004-letter-templates | 010-templates, 011-render-bilingual, 012-templates-never-execute | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| — | — | — | — | — |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the three stories share one entity and one renderer.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 004-letter-templates | 010-templates, 011-render-bilingual, 012-templates-never-execute | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 004-letter-templates | started | Stage 1: model |
| 2026-12-13 | 004-letter-templates | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 004-letter-templates | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 004-letter-templates | stage-complete | implement → test — Stage 3 (adr) produced ADR 0007. The renderer's placeholder semantics are a genuinely new decision: not covered by ADR 0001–0006 or by D1–D3/O1–O7 |
| 2026-12-13 | 004-letter-templates | completed | All stages done — 169 tests, 0 failures, 85.5% line coverage |

## Execution Summary

| Metric | Value |
|--------|-------|
| Original bolts planned | 1 |
| Current bolt count | 1 |
| Bolts completed | 1 |
| Bolts in progress | 0 |
| Bolts remaining | 0 |
| Replanning events | 0 |

## Notes

**The renderer has no interpreter, so `{{7*7}}` needs no rule.**
The defence against injection is structural, not a blocklist. There is no templating engine,
no `string.Format`, no Razor, no regular expression and no expression parser in the path, so
there is nothing for stored text to escape into. `{{7*7}}` renders as `{{7*7}}` because the
renderer has no arithmetic — not because a rule caught it. A blocklist against a renderer with
no interpreter would be a defence against nothing, while looking like one.

**The known-placeholder set and the values are separate arguments.**
The brief asks for two different behaviours: a known placeholder with no value renders as an
empty string, and an unknown placeholder is left as written. A renderer with only a value
dictionary could not tell them apart, because a missing key looks the same either way. The
caller supplies the set of names the letter's shape defines, separately from the values, so
the renderer can ask two questions in order.

**The known set belongs to the caller, not to the renderer.**
The letter's *shape* belongs to the rule that fires it and the dispatch that sends it; the
renderer owns only the *syntax*. That is what keeps the renderer pure — no clock, no
database, no request context — and what lets a new placeholder be added without touching it.
Seventeen of the unit tests need no database, no clock and no host.

**The scan is single-pass.**
The scanner advances past the placeholder it has just handled and continues from the
character after it, so a value containing `{{` is written to the output and never looked at
again. A driver whose name contains braces cannot cause a second substitution.

**The `nvarchar(max)` column type broke the whole test schema.**
The four text columns were first mapped with an explicit `.HasColumnType("nvarchar(max)")`.
The migration was right — it is SQL Server's own type — but the API test suite builds its
schema from the model with `EnsureCreated()`, and SQLite rejects `nvarchar(max)` with *"near
"max": syntax error"*. Every test in the API project failed at once, 82 of them, because the
fixture's constructor threw. The fix was to drop the explicit column type and let the
provider map it: SQL Server maps an unbounded string to `nvarchar(max)` on its own, and the
migration still emits it.

**One test was wrong and was corrected, not the code.**
`a_value_containing_the_placeholder_syntax_is_inserted_verbatim` asserted both that the body
was `Dear Rahim {{Uddin, the truck is DHA-11-ACME.` and that it did **not** contain
`{{Uddin,`. The second assertion contradicts the first — `{{Uddin,` is a substring of the
value that was correctly inserted verbatim. The assertion was wrong about the rule it meant
to check, so it was replaced with one that tests the property actually wanted.

**The seed carries the proof.**
`script_looks_alike_template` is seeded with a body that reads like script, so the property
that stored text is never executed is visible in the running system and not only in a test.
An operator can open the template and see it; a developer can read the seed and see the
intent.

**The `422` names the language.**
The field is the request field name — `subjectEn`, `subjectBn`, `bodyEn`, `bodyBn` — so the
phone can put the marker on the right input box without parsing a message, and the field name
itself says which language is missing.

**`PUT` rather than `POST` and `PATCH`.**
An edit replaces the whole template. A `PATCH` with partial fields would need a merge rule
for each of the five fields, and each merge rule is a decision nobody asked for.
