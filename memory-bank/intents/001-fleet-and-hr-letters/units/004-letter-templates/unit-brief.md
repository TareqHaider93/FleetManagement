---
unit: 004-letter-templates
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Letter Templates

## Purpose

A letter template is plain text in two languages, with the driver's details substituted into it.
This unit builds the template and the renderer that turns a template plus a driver into a letter
that can actually be sent.

It comes fourth because the template is the smallest piece of the letters story, and because it
is where a quiet, dangerous failure hides: text that is *stored* and later *rendered* is text
that someone will eventually try to make execute. This unit proves that it never does.

## Scope

### In Scope
- The `LetterTemplate` entity, owned by a client company, carrying a subject and a body in
  English and in Bangla
- Creating and editing a template
- The renderer: `{{placeholder}}` substitution over plain text, with no evaluation of any kind
- The rule that a template must render in both languages to be usable by a rule
- A template whose text looks like script — `{{7*7}}`, `<script>`, `$(whoami)` — rendering
  literally
- The migration and the seed: templates in both languages, including one whose text looks like
  script

### Out of Scope
- The rule that points at a template — unit 005. This unit only makes templates
- Sending a letter, and the cool-down — unit 006
- The dry run — unit 007
- Rich text, HTML, attachments, and images — the brief asks for plain text
- A template version history — replacing a template's text edits it in place; only the letters
  already sent keep their rendered text

---

## Assigned Requirements

| FR | Requirement | Priority |
|----|-------------|----------|
| FR-6 | A letter template is plain text with a driver's details substituted, stored and rendered but never executed | Must |

---

## Domain Concepts

### Key Entities
| Entity | Description | Attributes |
|--------|-------------|------------|
| `LetterTemplate` | The text of one warning letter, in two languages. Owned by a client company. | `Id`, `ClientCompanyId`, `Name`, `SubjectEn`, `SubjectBn`, `BodyEn`, `BodyBn`, `CreatedAtUtc`, `UpdatedAtUtc` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `CreateTemplate` | Create a template with both languages | The name, subject and body in each language | The stored template, or a `422` naming the missing language |
| `UpdateTemplate` | Edit a template's text | The template id, the new text | The updated template |
| `Render` | Substitute the driver's details into a template | The template, a language, the placeholder values | The rendered subject and body — plain text, with every placeholder replaced |
| `CanRenderInBothLanguages` | Whether a template has usable text in English and in Bangla | The template | `true`, or `false` with the missing language named |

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
| 010-templates | Create and edit a template as plain text | Must | Complete |
| 011-render-bilingual | A template renders in the driver's language | Must | Complete |
| 012-templates-never-execute | Template text is never executed | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| 001-access-and-tenancy | The tenant scope — a template belongs to a client company |

### Depended By
| Unit | Reason |
|------|--------|
| 005-letter-rules | A rule points at a template, and rule validation checks the template renders in both languages |
| 006-letter-dispatch | The dispatch renders the template with the driver's details |
| 007-dry-run-and-log | A dry run renders the template and shows the result |
| 008-api-contract | Its lists include templates |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| None | The renderer is in-process and has no dependency | Low |

---

## Technical Context

### Suggested Technology
EF Core entities over SQL Server, with the body columns mapped as `nvarchar(max)` — plain text,
not HTML, and long enough for a full letter. The renderer is a small dedicated class with a
single method; it does not use `string.Format`, Razor, or a templating engine, because every one
of those gives stored text a way to be *interpreted*. Substitution is a literal replacement of
`{{name}}` with a value, and the value is inserted as-is with no second pass.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| `FleetDbContext` | DB | EF Core |
| `GET /api/v1/letter-templates` | API | REST |
| `POST /api/v1/letter-templates` | API | REST |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Letter templates | SQL | ~20 — a handful per client company | Permanent; a template's text is edited in place |

---

## Constraints

- **The template is plain text.** No HTML, no Markdown, no formatting language. The letter is
  read by a driver on a phone, and it is plain text in the transport too.
- **Substitution is literal and single-pass.** `{{name}}` is replaced by the value. The value is
  never rescanned, so a driver whose name contains `{{` cannot cause a second substitution.
- **Nothing in the rendering path evaluates.** No `string.Format`, no Razor, no scripting
  engine, no expression parser. `{{7*7}}` renders as the literal characters `{{7*7}}`.
- **Both languages are required.** A template missing English or Bangla is a `422` naming the
  missing language, and it cannot be attached to a rule.
- **The renderer is pure.** It takes a template, a language and a set of values, and returns a
  string. It reads no clock, no database, and no request context, so it is trivially testable.

---

## Success Criteria

### Functional
- [x] A template can be created with English and Bangla subject and body
- [x] A template missing one of the two languages is refused, and the refusal names it
- [x] A template can be edited
- [x] A template renders in the driver's language, with the driver's details substituted
- [x] A template renders in both languages without error
- [x] `{{7*7}}` renders as the literal text `{{7*7}}`, not `49`
- [x] `<script>alert(1)</script>` renders as literal text, and is not interpreted
- [x] An unknown placeholder is left as-is rather than dropped or throwing
- [x] A missing placeholder value renders as an empty string, not as `{{name}}`

### Non-Functional
- [x] Rendering is a pure in-memory operation — no query, no I/O
- [ ] No personal data appears in the logs when a template is rendered — *not test-enforced: the suite has no log capture, so this is true by inspection of the code rather than by a test.*
- [x] A template body of a realistic length renders well under a millisecond

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 004-letter-templates | DDD | 010-templates, 011-render-bilingual, 012-templates-never-execute | The template entity, the plain-text renderer, and the proof that stored text is never executed |

---

## Notes

**The "never execute" story is the one worth reading twice.** It looks like a security
theatre story — of course a template is not code — but a template is *stored* text that later
reaches a *renderer*, and that pair is where injection lives. The defence is not a blocklist.
It is that the renderer has no interpreter in it at all: there is nothing to escape into. The
seed therefore includes a template whose body looks like script, so the proof is visible in the
running system rather than only in a test.

**`{{name}}` with braces, not `{name}`.** The double brace is unambiguous in plain text and
cannot collide with the `{` of a JSON body or an escaped brace in a document number. The
renderer's replacement is a literal scan for `{{` and `}}`, not a format string — which is also
why it never has to think about how a value containing a brace is escaped.

**An unknown placeholder is left alone.** Dropping it would hide a typo; throwing would make a
letter fail to send because of one misspelt word. Leaving `{{DrivrName}}` in the body is
visible, harmless, and the reader can still act on the letter. This is a deliberate choice, and
it is the one case where the renderer is forgiving rather than strict.

**Both languages or nothing.** The rule that a template must render in both languages is
enforced at *rule* creation (unit 005), not here. This unit lets a half-written template exist
— that is how HR drafts one — but refuses to create a template that has no text in a language
at all, because that is a mistake, not a draft.
