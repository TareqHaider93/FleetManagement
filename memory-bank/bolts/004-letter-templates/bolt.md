---
id: 004-letter-templates
unit: 004-letter-templates
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 010-templates
  - 011-render-bilingual
  - 012-templates-never-execute
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T19:25:14Z'
current_stage: null
stages_completed:
  - model
  - design
requires_bolts:
  - 001-access-and-tenancy
enables_bolts:
  - 005-letter-rules
requires_units:
  - 001-access-and-tenancy
blocks: true
complexity:
  avg_complexity: 1
  avg_uncertainty: 1
  max_dependencies: 1
  testing_scope: 2
---

# Bolt: 004-letter-templates

## Overview

The letter template as plain text in two languages, and the renderer that substitutes a
driver's details into it. The smallest of the letter bolts, and the one where a quiet
dangerous failure hides.

## Objective

Deliver the `LetterTemplate` entity, the pure plain-text renderer with `{{placeholder}}`
substitution, and the proof that stored text is never executed — with a test for each of the
9 acceptance criteria.

## Stories Included

- **010-templates**: Create and edit a template as plain text (Must)
- **011-render-bilingual**: A template renders in the driver's language (Must)
- **012-templates-never-execute**: Template text is never executed (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. implement**: Complete → src/api/
- [x] **4. test**: Complete → ddd-03-test-report.md — 169 tests, 0 failures, 85.5% line coverage

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope — a template belongs to a client company)

### Enables
- 005-letter-rules (a rule points at a template, and validation checks it renders in
  both languages)

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 9 criteria, one test each, named after the criterion
- [x] Tests passing — 169 tests, 0 failures, 85.5% line coverage
- [x] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] The migration and seed committed — templates in both languages, including one whose text
      looks like script
- [x] The renderer contains no `string.Format`, no Razor, and no expression parser
- [x] A test proving `{{7*7}}` renders as the literal text `{{7*7}}`

## Notes

**The "never execute" story is worth reading twice.** It looks like security theatre — of
course a template is not code — but a template is *stored* text that later reaches a
*renderer*, and that pair is where injection lives. The defence is not a blocklist; it is
that the renderer has no interpreter in it at all.

**The renderer is pure.** It takes a template, a language and a set of values, and returns a
string. No clock, no database, no request context. That makes it trivially testable and keeps
it out of the p95 budget.

**`{{name}}` with braces, not `{name}`.** The double brace is unambiguous in plain text and
cannot collide with the `{` of a JSON body or an escaped brace in a document number.

**An unknown placeholder is left alone.** Dropping it would hide a typo; throwing would lose a
letter over one misspelt word. Leaving `{{DrvrName}}` visible is harmless, and the reader can
still act on the letter.

**This bolt could run alongside 002 or 003.** It needs only the tenant scope from 001. The
sequential order is kept anyway — the risk ordering matters more than the calendar.
