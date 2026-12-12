---
id: 012-templates-never-execute
unit: 004-letter-templates
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 004-letter-templates
implemented: true
---

# Story: 012-templates-never-execute

## User Story

**As the** operations director
**I want** template text never executed
**So that** editing a template cannot run anything

## Acceptance Criteria

- [ ] **AC12.1** — Given a template whose text looks like code or a command, when it is saved, then it is stored as literal text and nothing is evaluated.
- [ ] **AC12.2** — Given a template with an unknown placeholder name, when it renders, then the placeholder is left as written, and the template is not evaluated.

## Technical Notes

- The defence is **not a blocklist**. There is nothing to escape into, because the rendering
  path contains no interpreter: no expression parser, no scripting engine, no template
  language, no `string.Format`.
- `{{7*7}}` renders as the literal characters `{{7*7}}`, not `49`.
  `<script>alert(1)</script>` renders as literal text and is not interpreted.
- The same principle applies to the rule's condition object — it is structured, whitelisted
  data, never a string the evaluator parses.
- The seed contains a template whose body looks like script, so the property is visible in
  the running system and not only in a unit test.
- A template is *stored* text that later reaches a *renderer*. That pair is where injection
  lives, which is why this story exists as its own story rather than as a line in another.

## Dependencies

### Requires
- 010-templates (Create and edit a template as plain text)
- 011-render-bilingual (A template renders in the driver's language)

### Enables
- 013-create-rule (Create a rule as data and validate it) — a rule's conditions are data too

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| `{{7*7}}` in the body | Renders literally as `{{7*7}}` |
| `<script>alert(1)</script>` in the body | Renders literally; no script is interpreted |
| `$(whoami)` or backticks in the body | Renders literally; no shell is involved |
| Unknown placeholder name | Left as written, template not evaluated |
| Placeholder name matching a real method name | Still just a name — there is no method to call |

## Out of Scope

- Sanitising the output for HTML display — the output is plain text and the transport is plain
  text
- The condition object whitelist — unit 005
