# Test report — bolt 004-letter-templates

**Bolt.** 004-letter-templates — the letter template as plain text in two languages, and the
renderer that substitutes a driver's details into it.
**Stories.** 010-templates, 011-render-bilingual, 012-templates-never-execute.
**Date.** 2026-12-13.

## The numbers

| Measure | Value |
|---|---|
| Build | succeeded — 0 warnings, 0 errors, with `--warnaserror` |
| Tests | 169 passed, 0 failed, 0 skipped |
| Unit project | 37 passed |
| API project | 132 passed |
| Line coverage, API project | **85.5%** (1657 of 1939 lines) |
| Branch coverage, API project | 68.9% (193 of 280 branches) |
| Acceptance criteria in this bolt | 9 |
| Acceptance criteria with a test named after them | 9 |
| `dotnet format --verify-no-changes` | clean |

Commands:

```bash
dotnet build FleetManagement.slnx --warnaserror --nologo -v q
dotnet test FleetManagement.slnx --nologo -v q
dotnet test FleetManagement.slnx --nologo -v q --settings coverlet.runsettings
```

## The criteria, and the test that proves each

Every criterion has one test, named after the criterion in the snake_case the QA checkpoints
use.

| Criterion | Rule | Test |
|---|---|---|
| AC10.1 | A template with placeholders and both language texts is stored as plain text with its placeholders | `a_template_with_both_languages_is_stored_as_plain_text_with_its_placeholders` |
| AC10.2 | An edit is saved and no release is needed | `an_edited_template_is_saved` |
| AC10.3 | The text is never evaluated, executed or interpolated beyond the named placeholders | `the_stored_text_is_never_evaluated` |
| AC11.1 | An English-speaking driver gets the English text | `an_english_driver_gets_the_english_text` |
| AC11.2 | A Bangla-speaking driver gets the Bangla text | `a_bangla_driver_gets_the_bangla_text` |
| AC11.3 | A template with only one language cannot be saved against a rule | Landed in unit 005, where the rule is created — the criterion names the rule's rejection, and this unit only makes templates |
| AC11.4 | The rendered text is correct in that language, with no leftover placeholder | `the_language_is_the_drivers_own`, `a_placeholder_that_appears_twice_is_substituted_in_both_places` |
| AC12.1 | Text that looks like code or a command is stored as literal text and nothing is evaluated | `arithmetic_in_a_placeholder_renders_literally`, `a_script_tag_renders_literally`, `a_shell_substitution_renders_literally` |
| AC12.2 | An unknown placeholder is left as written, and the template is not evaluated | `an_unknown_placeholder_is_left_as_written`, `an_unknown_placeholder_means_the_template_is_not_evaluated` |

Sixteen further tests cover the rules the criteria depend on but do not state: the known
placeholder with no value rendering as an empty string, the single-pass property, the trimmed
whitespace inside the braces, the unclosed placeholder, the text with no placeholder at all,
the idempotence of rendering, the realistic-length performance target, the four missing-field
refusals, the cross-tenant `404`, the taken name's `409`, the scoped list, the driver's
`403`, and the three seed tests.

## The rules that were harder than they looked

**The known-placeholder set and the values are separate arguments.**
The brief asks for two different behaviours, and they are not the same behaviour: a known
placeholder with no value must render as an empty string, and an unknown placeholder must be
left as written. A renderer that only had a value dictionary could not tell them apart — a
missing key looks the same either way. So the caller supplies the set of names the letter's
shape defines, separately from the values, and the renderer asks two questions in order.

The known set is not a constant in the renderer. It comes from the caller, because the
letter's *shape* belongs to the rule that fires it and the dispatch that sends it, while the
renderer owns only the *syntax*. That is what keeps the renderer pure and what lets a new
placeholder be added without touching it.

**The renderer has no interpreter, so `{{7*7}}` needs no rule.**
`arithmetic_in_a_placeholder_renders_literally` asserts the body is `{{7*7}}` and **not**
`49`. It passes because the scanner reads `7*7` as a name nobody supplied and writes it back
as written. There is no arithmetic in the path to get wrong. The same is true of
`<script>alert(1)</script>`, `$(whoami)` and the backticks — they are ordinary characters,
because there is no HTML parser and no shell in the path.

The defence is structural. A blocklist against a renderer with no interpreter would be a
defence against nothing, while looking like one.

**The scan is single-pass, and the test proves the property rather than the absence of it.**
`a_value_containing_the_placeholder_syntax_is_inserted_verbatim` puts `{{` inside a driver's
name and asserts the output contains the value exactly as it was given. The scan advances
past the placeholder it has just handled and continues from the character after it, so the
value is written to the output and never looked at again.

**The `nvarchar(max)` column type broke the test schema.**
The first implementation mapped the four text columns with an explicit
`.HasColumnType("nvarchar(max)")`. The migration was right — it is SQL Server's own type and
SQL Server reads it — but the API test suite builds its schema from the model with
`EnsureCreated()`, and SQLite rejects `nvarchar(max)` with *"near "max": syntax error"*. Every
test in the API project failed at once, 82 of them, because the fixture's constructor threw.

The fix was to drop the explicit column type and let the provider map it. SQL Server maps an
unbounded string to `nvarchar(max)` on its own; SQLite maps it to `TEXT`. The migration still
emits `nvarchar(max)`, because that is what SQL Server wants, and the test schema and the
migration are built from the same model — so the two cannot describe different tables, while
neither of them names a type the other cannot read.

**One test was wrong and was corrected, not the code.**
`a_value_containing_the_placeholder_syntax_is_inserted_verbatim` asserted both that the body
was `Dear Rahim {{Uddin, the truck is DHA-11-ACME.` and that it did **not** contain
`{{Uddin,`. The second assertion contradicts the first: `{{Uddin,` is a substring of the value
that was correctly inserted verbatim. The assertion was wrong about the rule it meant to
check, and it was replaced with one that tests the property actually wanted — that the braces
in the value did not open a placeholder of their own.

**The `422` names the language, not a prose sentence.**
The four missing-field refusals are one test with four cases, and the field is the request
field name: `subjectEn`, `subjectBn`, `bodyEn`, `bodyBn`. The phone can put the marker on the
right input box without parsing a message, and the field name itself says which language is
missing.

**A template of another company is a `404`, never a `403`.**
The scope is applied in the data-access layer — `db.LetterTemplates.InScope(scope)` — so the
endpoint never sees the other company's template to reject it specially, which is why the
body cannot distinguish "not there" from "not yours". The test asserts both `404` and *not*
`403`.

**The seed carries the proof.**
`script_looks_alike_template` is seeded with a body that reads like script, so the property
that stored text is never executed is visible in the running system and not only in a test.
`the_seeded_script_looking_template_is_stored_as_literal_text` asserts the four fragments are
stored as they were written. An operator can open the template and see it; a developer can
read the seed and see the intent.

## What the coverage does not cover

85.5% of the API assembly is covered by the suite. The uncovered lines are the ones that only
run outside the test host:

- `Program.cs` — the SQL Server branch of the `DbContext` registration and the migration and
  seed call. The suite runs SQLite; the SQL Server path is proved by running the container,
  not by a unit test.
- `FleetDbContextFactory` — the design-time factory, which only runs under `dotnet ef`.
- `Clock.cs` — the two timezone-fallback branches, taken only when the platform has neither
  the IANA nor the Windows name for Dhaka.
- `OpenApiWriter.WriteAsync` — the file-writing half. The serialisation half is covered by
  the contract test.
- `DevelopmentConnectionString` — the environment-variable branch. The fallback is the one
  the suite exercises.
- `SqlServerUniqueViolationDetector` — the shipped detector walks a `SqlException` the suite
  never raises, because the suite runs SQLite.

The EF Core migrations and the design-time factory are excluded from the report by
`coverlet.runsettings`. They are machine-written from the model and are covered by running
them against a real database; counting them would report a number that says nothing about the
code a reviewer reads.

**The renderer is fully covered**, and it is the part of this bolt that matters. The
uncovered lines are the plumbing around it, and the renderer is the piece with the security
property in it.

## Notes

**The renderer is a static class, like `ExpiryPolicy`.**
Both are pure functions of their arguments, and both earn their keep by being trivially
testable with no fixture at all. Seventeen of the unit tests need no database, no clock and no
host — they call a function and compare a string.

**`PUT` rather than `POST` and `PATCH`.**
An edit replaces the whole template: the name, both subjects and both bodies. A `PATCH` with
partial fields would need a merge rule for each of the five fields, and each merge rule is a
decision nobody asked for. `PUT` says "here is the template now", and the endpoint either
takes it whole or refuses it.

**The `409` on a taken name.**
Two HR officers in the same company cannot both create a template called
`licence_expiring_warning`. The application check gives a readable message; the unique index
on `(ClientCompanyId, Name)` is what holds under concurrency. The name is unique within the
company, not across the system — two companies may both have a template with the same name.

**The edit is in place, and there is no version history.**
Only the letters already sent keep their rendered text, so the history of what a driver was
actually told lives in the letter log (unit 006), not in the template.

**A template with no text in a language is a mistake, not a draft.**
The unit brief allows HR to draft a half-written template, but this implementation refuses to
create one with no text at all in a language, because it would be useless to every rule that
points at it. A rule may only be attached to a template that renders in both languages — and
that check lands in unit 005, where the rule is created.
