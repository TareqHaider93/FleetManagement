# Domain Model — bolt 004-letter-templates

**Bolt.** 004-letter-templates
**Stories.** 010-templates, 011-render-bilingual, 012-templates-never-execute
**Date.** 2026-12-13

## The shape of this bolt

The smallest of the letter bolts: one entity, one pure function, and the proof that stored
text is never executed. There is no workflow here and no state machine. A template is text in
two languages; the renderer substitutes a driver's details into it.

The one thing worth reading twice is the renderer. A template is *stored* text that later
reaches a *renderer*, and that pair is where injection lives. The defence here is not a
blocklist — there is no list of dangerous strings. The defence is that the renderer has no
interpreter in it at all: there is nothing to escape into.

## Entities

### `LetterTemplate`

The text of one warning letter, in two languages. Owned by a client company.

| Property | Type | Rules |
|---|---|---|
| `Id` | `int` | Identity. |
| `ClientCompanyId` | `int` | From the token, never from the body. A caller that could name its own company would own the whole system. |
| `Name` | `string` | The human key, unique per company. A rule points at a template by id; `Name` is what HR sees. |
| `SubjectEn` | `string` | The English subject. Required — a template with no subject in a language cannot be sent in that language. |
| `SubjectBn` | `string` | The Bangla subject. |
| `BodyEn` | `string` | The English body. |
| `BodyBn` | `string` | The Bangla body. |
| `CreatedAtUtc` | `DateTime` | Stored in UTC. |
| `UpdatedAtUtc` | `DateTime?` | Null until the template is edited. The edit is in place; there is no version history. |

**Invariants.**

- A template has a subject and a body in **both** languages. A template with no text in a
  language at all is a mistake, not a draft, and is refused with a `422` naming the language.
  (A template may still be *attached* to a rule only if it renders in both languages — that
  rule is enforced in unit 005.)
- The text is **plain**. It is stored as `nvarchar(max)` and is never interpreted on the way
  in.
- `Name` is unique within a company, not across the system. Two companies may both have a
  template called `licence_expiring`.
- Editing a template edits it **in place**. There is no version history: only the letters
  already sent keep their rendered text, so the history of what a driver was told survives in
  the letter log, not in the template.

**Not on the entity.** The template does not carry a "rendered" flag, a "version number" or a
"last sent" field. Those are facts about letters, and a letter is a separate thing (unit 006).

### `LetterTemplate` and the driver — no link

The template does not know any driver. The link between a template and a driver is made at
render time, by the dispatch (unit 006), which holds the driver's details and the template's
text. A template that held driver references would be a template that had to be edited every
time a driver joined or left.

## Value objects

There are none in this bolt. The renderer takes a template, a language and a dictionary of
values, and returns a rendered letter. A `RenderedLetter` record would be a value object with
two fields and no behaviour; a plain record is enough.

## Enumerations

`PreferredLanguage` — reused from unit 003, in `Domain/Drivers/`. The renderer takes the
language of the **driver**, never the language of the caller and never the language of the
request. A Bangla-speaking driver gets a Bangla letter even when the HR officer who wrote the
template reads English.

## Domain services

### `LetterRenderer`

The one service in this bolt. It is **pure**: it takes a template, a language and the
placeholder values, and returns the rendered subject and body. It reads no clock, no database
and no request context, so it takes no I/O and is trivially testable.

**The contract.**

1. The placeholder syntax is `{{name}}` — **double** braces. The double brace is unambiguous in
   plain text and cannot collide with the `{` of a JSON body or an escaped brace in a
   document number.
2. Substitution is **literal and single-pass**. The placeholder is replaced by the value; the
   value is never rescanned. A driver whose name contains `{{` therefore cannot cause a second
   substitution.
3. A **known** placeholder with no value renders as an **empty string**, not as `{{name}}`.
   A letter that says "Dear ," is ugly but readable; a letter that says "Dear {{DriverName}}"
   sends the bug to the driver.
4. An **unknown** placeholder is **left as written**. Dropping it would hide a typo; throwing
   would lose the letter over one misspelt word. `{{DrivrName}}` left visible is harmless,
   and the reader can still act on the letter. This is the one place the renderer is forgiving
   rather than strict.
5. Nothing in the rendering path **evaluates**. No `string.Format`, no Razor, no templating
   engine, no expression parser, no scripting engine. `{{7*7}}` renders as the literal
   characters `{{7*7}}`, not `49`.
6. `$(whoami)`, backticks and `<script>` are just characters. There is no shell and no HTML
   parser in the path.

**Placeholders.** The renderer substitutes by **name** from a supplied set of values. The set
is whatever the caller passes — the dispatch will pass the driver's name, the truck's plate,
the document's number and expiry date. The renderer itself knows no placeholder names; it
knows only the syntax. That is what keeps it pure and what keeps a new placeholder from
needing a renderer change.

**Known versus unknown.** The renderer distinguishes a known placeholder from an unknown one
by asking: *did the caller supply a value for this name?* A name with a value is substituted.
A name with no value is left as written. This is the simplest rule that gives both behaviours
the brief asks for, and it needs no list of known names.

Wait — this conflicts with rule 3 above. Let the renderer take a set of **known** names
separately from the values, so the two cases are distinguishable:

- A name in the known set with no value → **empty string**.
- A name not in the known set → **left as written**.

That is what the dispatch supplies: the set of names the letter has, and the values for the
ones it could fill. A typo in the template is not in the known set, so it stays visible.

## Domain events

None. Nothing in this bolt changes the state of the world that another part of the system
reacts to. A template being edited is not an event anyone else cares about; the letters that
later use it are.

## Repository interfaces

| Interface | Purpose |
|---|---|
| `ILetterTemplateRepository` | Read a template by id within a company; list a company's templates; check that a name is free. |

The write path — create and update — goes through the same context the other units use. There
is no need for a repository abstraction over a single-aggregate write, and the scoped-query
extension does the tenant narrowing in the data-access layer as it does everywhere else.

## Ubiquitous language

| Term | Meaning |
|---|---|
| **Template** | The stored text of a letter, in English and in Bangla. |
| **Subject** | The first line of a letter. |
| **Body** | The rest of the letter. |
| **Placeholder** | A `{{name}}` marker in the text, replaced by a value at render time. |
| **Known placeholder** | A name the caller supplied as part of the letter's shape. |
| **Unknown placeholder** | A name nobody supplied — a typo, left visible. |
| **Render** | Substitute the values into the text. A pure operation. |
| **Rendered letter** | The subject and body after substitution. |
| **Edit** | Replace a template's text in place. No release, no version. |

## Invariants carried forward from earlier bolts

- The **tenant scope** lives in the data-access layer. A template of another company is a
  `404`, never a `403`.
- The **error contract** is the one from bolt 001: a `422` names the field, and the field is
  the language (`SubjectEn`, `BodyBn`) rather than a prose message.
- **Timestamps** are stored in UTC and displayed in Dhaka time.
- **Logging never carries personal data.** A template body is not personal data, but a
  rendered letter is — it carries the driver's name. The renderer logs nothing at all.
