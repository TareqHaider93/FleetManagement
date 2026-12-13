---
id: 010-templates
unit: 004-letter-templates
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 004-letter-templates
implemented: true
---

# Story: 010-templates

## User Story

**As an** HR officer
**I want** to create and edit a letter template as plain text
**So that** I own the wording without a release

## Acceptance Criteria

- [x] **AC10.1** — Given an HR officer, when I save a template with placeholders and both language texts, then the template is stored as plain text with its placeholders.
- [x] **AC10.2** — Given an HR officer, when I edit a template, then the edit is saved and no release is needed.
- [x] **AC10.3** — Given a template, when it is stored, then its text is never evaluated, executed or interpolated beyond named placeholders.

## Technical Notes

- The body and subject columns map to `nvarchar(max)` — plain text, long enough for a full
  letter.
- The template is owned by a client company, and the tenant scope applies to it.
- `{{placeholder}}` with double braces, so the syntax cannot collide with a `{` in a JSON body
  or an escaped brace in a document number.
- Editing a template edits it **in place**. There is no version history — only the letters
  already sent keep their rendered text.
- The template is stored; nothing evaluates it on the way in. The renderer (story 011) is the
  only thing that reads placeholders, and it only ever replaces a *named* placeholder.
- The seed includes one template whose text looks like script, so the proof is visible in the
  running system and not only in a test.

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope — a template belongs to a client company)

### Enables
- 011-render-bilingual (A template renders in the driver's language)
- 012-templates-never-execute (Template text is never executed)
- 013-create-rule (Create a rule as data and validate it)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Save with both languages | Stored with both texts and their placeholders |
| Edit a template | Saved; no deployment involved |
| Body with `<script>` or `{{7*7}}` | Stored as literal text; nothing evaluated |
| Template in another company | Not reachable — `404` |
| Empty body in one language | The template may be drafted, but it cannot be attached to a rule |

## Out of Scope

- Rendering — story 011
- The proof that text is never executed — story 012
- Rich text, HTML, attachments, images
