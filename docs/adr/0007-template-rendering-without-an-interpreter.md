# ADR 0007 — Template rendering without an interpreter

**Status:** Accepted

## Context

A letter template is **stored text** that later reaches a **renderer**. That pair is where
injection lives: the template is written by an HR officer through an API, kept in the database
for months, and rendered later into a letter that goes to a driver. Anything that gives stored
text a way to be *interpreted* turns "someone in HR typed a phrase" into "someone in HR typed a
command".

The brief is explicit that a template is **plain text**: no HTML, no Markdown, no formatting
language, no rich text. It is read by a driver on a phone, and it is plain text in the
transport too.

The renderer also has to satisfy two behaviours that look contradictory:

1. A placeholder whose value the caller does not have must render as an **empty string**, not
   as `{{DriverName}}`. A letter that says "Dear ," is ugly but readable; a letter that says
   "Dear {{DriverName}}" sends the bug to the driver.
2. A placeholder the caller does not know at all must be **left as written**. Dropping it would
   hide a typo; throwing would lose the letter over one misspelt word.

These are two different behaviours, and a renderer that only has a value dictionary cannot
tell them apart — a missing key looks the same either way.

## Options considered

### A. A templating engine — Scriban, Liquid, Razor, Handlebars

**For:** battle-tested, feature-rich, and the industry default. Scriban, for instance, handles
loops, conditionals and filters.
**Against:** every one of these is an **interpreter**. They parse the stored text into an
abstract syntax tree and then *execute* it. That is the exact thing the brief forbids, and the
exact thing that makes a template a code path rather than a piece of text. A template engine
also brings a dependency, a syntax to document, and a class of failure — a template that
throws at render time loses the letter.

### B. `string.Format` with `{0}`, `{1}`

**For:** in the BCL, no dependency, and the format string is a familiar thing.
**Against:** `string.Format` **parses** its format string. It resolves `{0}` to an argument,
and a malformed brace throws `FormatException`. It is also positional, so the template carries
no names: `Dear {0}` and `Your licence {1}` give nothing to grep for and nothing to validate.
Worse, the braces are single, so the syntax collides with the `{` of a JSON body and with an
escaped brace in a document number.

### C. A regular expression with a replacement evaluator

**For:** one line of pattern, and the replacement is a `MatchEvaluator` that can do anything.
**Against:** the replacement is a **callback**, so whatever the callback does is what the
stored text causes. A regex also carries its own escaping rules, and the double-brace syntax
would need them to be handled correctly at every step.

### D. A literal scan for `{{name}}`, with the known names supplied by the caller

**For:** the scanner does exactly one thing — it finds `{{`, reads a name up to `}}`, and
writes either a value or the placeholder back. There is no parse step and no execution step,
so there is nothing to escape into. `{{7*7}}` is a name that happens to contain a digit and a
star; it is not arithmetic, because the scanner never evaluates a name. The caller's known-name
set is what separates "known but empty" from "unknown and left alone".
**Against:** it is code to write and to test, and it does not do loops or conditionals — which
the brief does not ask for.

### E. A blocklist of dangerous patterns

**For:** nothing to implement.
**Against:** it is a blocklist. It cannot be complete, because the dangerous thing is not a
particular string — it is the *presence of an interpreter*. A blocklist against a renderer with
no interpreter is a defence against nothing, while looking like a defence, which is worse than
having none.

## Decision

**A literal scan for `{{name}}`. No interpreter, no parser, no regular expression, no
`string.Format`, no Razor.**

The renderer takes four arguments: the template, the language, the **known placeholder names**,
and the **values**. The known-name set is separate from the values, and that separation is what
makes the two required behaviours distinguishable:

| Case | Result |
|---|---|
| Name in the known set, with a value | the value |
| Name in the known set, with no value | an empty string |
| Name not in the known set | the placeholder, exactly as written |

The known set is not a constant. It comes from the caller, because the letter's **shape**
belongs to the rule that fires it (unit 005) and the dispatch that sends it (unit 006), while
the renderer owns only the **syntax**. That is what keeps the renderer pure — no clock, no
database, no request context — and what lets a new placeholder be added without touching it.

Two properties of the scan matter:

**It is single-pass.** The scanner advances past the placeholder it has just handled and
continues from the character after it. A value containing `{{` is written to the output and
never looked at again, so a driver whose name is `Rahim {{Uddin` cannot cause a second
substitution.

**It is forgiving in exactly one place.** An unclosed `{{` is left as written, because the
renderer cannot know whether the author meant to close it further down.

### The consequence that decides everything

`{{7*7}}` renders as the literal characters `{{7*7}}`, not `49` — **not** because a rule
caught it, but because the renderer has no arithmetic. `<script>alert(1)</script>`,
`$(whoami)` and backticks are ordinary characters, because there is no HTML parser and no
shell in the path. The defence is structural, and a blocklist is not needed anywhere.

## Consequences

### Positive

- The security property is structural. There is no interpreter to escape into, so there is no
  injection to find — and no blocklist to keep up to date.
- The renderer is a pure function of its four arguments. It takes no I/O, reads no clock and
  needs no fixture, so its tests are the fastest in the suite.
- A typo in a template is visible in the rendered letter rather than silently dropped.
- No dependency, and no template syntax to document beyond `{{name}}`.

### Negative

- No loops, no conditionals, no filters. A letter that needs "for each expired document" must
  have that section written per document type. This is a deliberate limit: the brief asks for
  plain text with named placeholders, and every one of those features is an interpreter.
- The caller must supply the known-name set. Getting it wrong means a known placeholder is
  left as written instead of rendering empty — visible, not silent, but still a wrong letter.
- The scanner is code that has to be written correctly. The tests in this bolt exist for that
  reason.

### Risks

- **A placeholder with an unusual shape.** The scanner reads a name as everything between `{{`
  and the next `}}`, trimmed. A name with a space or a newline inside is still a name and is
  simply never in the known set, so it is left as written. No exception, no hang.
- **A caller that grows the known set carelessly.** If a caller puts a wildcard in the known
  set, every name becomes "known" and the empty-string rule would swallow typos. The known set
  is a fixed list of literal names, built by the caller from the rule's shape.

## Related

- **Stories**: 010-templates, 011-render-bilingual, 012-templates-never-execute
- **Standards**: `memory-bank/standards/coding-standards.md` — "Templates are plain text. No
  `string.Format`, no Razor, no expression parser. `{{name}}` substitution only, single-pass."
- **Previous ADRs**: ADR-0001 (.NET 10 minimal API) — the reason the renderer lives in the
  domain project and is reachable from a plain unit test
- **SRS**: §4.7
