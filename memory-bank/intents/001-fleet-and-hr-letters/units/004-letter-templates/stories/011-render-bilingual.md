---
id: 011-render-bilingual
unit: 004-letter-templates
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 004-letter-templates
implemented: true
---

# Story: 011-render-bilingual

## User Story

**As a** driver
**I want** a letter in my own language
**So that** I understand what is wrong

## Acceptance Criteria

- [x] **AC11.1** — Given a template with English and Bangla text, when a letter is rendered for an English-speaking driver, then the English text is used.
- [x] **AC11.2** — Given the same template, when a letter is rendered for a Bangla-speaking driver, then the Bangla text is used.
- [x] **AC11.3** — Given a template that has only one language, when it is saved against a rule, then the rule is rejected, because a rule must be able to render in both languages.
- [x] **AC11.4** — Given a rendered letter, when it is printed or sent, then the text is correct in that language, with no leftover placeholder.

## Technical Notes

- The renderer is **pure**: it takes a template, a language and a set of values, and returns a
  string. It reads no clock, no database and no request context, so it is trivially testable
  and takes no I/O.
- Substitution is **literal and single-pass**. `{{name}}` is replaced by the value, and the
  value is never rescanned — so a driver whose name contains `{{` cannot cause a second
  substitution.
- The renderer uses **no** `string.Format`, no Razor and no templating engine. Every one of
  those gives stored text a way to be interpreted.
- An unknown placeholder is **left as written**, not dropped and not an error. Dropping it
  would hide a typo; throwing would lose the letter over one misspelt word.
- A missing placeholder value renders as an empty string, not as `{{name}}`.
- AC11.3 is enforced by unit 005 — this story records the rule's existence; the rejection
  itself lands there.

## Dependencies

### Requires
- 010-templates (Create and edit a template as plain text)

### Enables
- 013-create-rule (Create a rule as data and validate it)
- 016-send-letter (A rule sends a letter in the driver's language)
- 019-dry-run (Dry run renders letters and sends nothing)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| English driver | The English subject and body |
| Bangla driver | The Bangla subject and body |
| Unknown placeholder `{{DrivrName}}` | Left as written, visibly wrong to a human |
| Missing value for a known placeholder | Renders as an empty string |
| Value containing `{{` | Inserted verbatim, not rescanned |
| Template missing one language | The rule pointing at it is rejected |

## Out of Scope

- The proof that text is never executed — story 012
- Sending the letter — story 016
