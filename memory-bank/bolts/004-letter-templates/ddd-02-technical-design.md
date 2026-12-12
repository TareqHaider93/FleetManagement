# Technical Design — bolt 004-letter-templates

**Bolt.** 004-letter-templates
**Stories.** 010-templates, 011-render-bilingual, 012-templates-never-execute
**Date.** 2026-12-13

## Architecture

No new architecture. The bolt follows the shape the earlier bolts established: a domain entity
under `Domain/`, an EF configuration under `Data/Configurations/`, the domain service under a
domain folder, the endpoints under that same folder, and the request and response contracts
under `Contracts/`.

```text
src/api/FleetManagement/
  Domain/Letters/
    LetterTemplate.cs          ← the entity
  Data/Configurations/
    LetterTemplateConfiguration.cs
  Letters/
    LetterRenderer.cs          ← the pure renderer
    LetterTemplateEndpoints.cs ← create, update, list, read
  Contracts/
    LetterTemplateContracts.cs ← the request and response DTOs
```

The renderer is a **static class**, like `ExpiryPolicy`. Both are pure functions of their
arguments, and both earn their keep by being trivially testable with no fixture at all.

## The renderer — the design that matters

### The signature

```csharp
public static RenderedLetter Render(
    LetterTemplate template,
    PreferredLanguage language,
    IReadOnlySet<string> knownPlaceholders,
    IReadOnlyDictionary<string, string> values)
```

Four arguments, and each one earns its place:

- `template` — the text.
- `language` — **the driver's** language. Not the caller's, not the request's.
- `knownPlaceholders` — the set of names the letter's shape defines. This is what makes an
  unknown placeholder distinguishable from a known one with no value.
- `values` — the values for the names that could be filled.

### Why `knownPlaceholders` is a separate argument

The brief asks for two different behaviours, and they are not the same behaviour:

| Case | Expected | Why |
|---|---|---|
| A known placeholder with no value | empty string | "Dear ," is ugly but readable; "Dear {{DriverName}}" sends the bug to the driver |
| An unknown placeholder | left as written | `{{DrivrName}}` visible is harmless; dropping it would hide the typo and throwing would lose the letter |

If the renderer only had a value dictionary, it could not tell these apart — a missing key
looks the same either way. So the caller states which names exist, and the renderer asks two
questions in order: *is this name known?* *do I have a value for it?*

The set of known names is not a constant. It comes from the caller, because the letter's shape
belongs to the rule that fires it (unit 005) and the dispatch that sends it (unit 006), not
to the renderer. The renderer knows the **syntax**; the caller knows the **content**.

### The algorithm

A single left-to-right scan of the text. No regular expression — a regex would need escaping
rules of its own, and the syntax is small enough to scan.

```csharp
// Walk the text looking for the next "{{".
//   - "}}" ends the name.
//   - a name in the known set with a value → the value.
//   - a name in the known set with no value → an empty string.
//   - a name not in the known set → the placeholder, exactly as written.
//   - no closing "}}" → the rest of the text, verbatim.
// The scan never restarts on the substituted text, so a value containing "{{"
// cannot cause a second substitution.
```

The single-pass property is a property of the **scan**, not of the output. The scanner advances
past the placeholder it just handled and continues from the character after it. A value that
contains `{{` is written to the output and never looked at again.

### What is deliberately absent

The renderer contains **no** `string.Format`, **no** Razor, **no** `string.Interpolation` on
the template text, **no** regular expression, and **no** expression parser. There is no
interpreter in the path, so there is nothing to escape into. `{{7*7}}` is a name that is not
in the known set, so it is left exactly as written — not because a blocklist caught it, but
because the renderer has no arithmetic.

`<script>alert(1)</script>` is not special. It has no `{{`, so the scanner copies it as
ordinary characters. `$(whoami)` and backticks are ordinary characters. The output is plain
text and the transport is plain text, so there is no HTML parser downstream either.

### The performance target

A letter body is a few hundred characters. A single scan is O(n). The unit brief's target —
a realistic-length body renders well under a millisecond — is met by a scan that allocates
one `StringBuilder` and one output string.

## Data model

### `LetterTemplates`

| Column | Type | Notes |
|---|---|---|
| `Id` | `int` | Identity. |
| `ClientCompanyId` | `int` | Foreign key. Indexed. |
| `Name` | `nvarchar(100)` | The human key. Unique **per company**. |
| `SubjectEn` | `nvarchar(max)` | Plain text. |
| `SubjectBn` | `nvarchar(max)` | Plain text. |
| `BodyEn` | `nvarchar(max)` | Plain text. |
| `BodyBn` | `nvarchar(max)` | Plain text. |
| `CreatedAtUtc` | `datetime2` | Stored in UTC. |
| `UpdatedAtUtc` | `datetime2?` | Null until edited. |

**Index.** `UX_LetterTemplates_ClientCompany_Name` — unique on `(ClientCompanyId, Name)`. Two
companies may both have a template called `licence_expiring`; one company may not have two.

**Why `nvarchar(max)` for the text.** A letter body is plain text and can be long. `max`
rather than a fixed length because a template's wording is HR's business, and a length limit
would be a rule nobody asked for. The table is tiny — a handful of templates per company.

**No version column.** The edit is in place. A version number would imply a history that does
not exist, and the history that does exist — what a driver was actually told — lives in the
letters sent, in unit 006.

## API design

| Method | Route | Role | Answers |
|---|---|---|---|
| `POST` | `/api/v1/letter-templates` | `HrOfficer` | `201` created, `422` naming the missing field, `409` when the name is taken |
| `PUT` | `/api/v1/letter-templates/{templateId:int}` | `HrOfficer` | `200` updated, `404`, `422`, `409` |
| `GET` | `/api/v1/letter-templates` | `HrOfficer`, `OperationsDirector` | `200` the company's templates |
| `GET` | `/api/v1/letter-templates/{templateId:int}` | `HrOfficer`, `OperationsDirector` | `200`, `404` |

### Why `POST` and `PUT` and not `POST` and `PATCH`

An edit replaces the whole template — the name, both subjects and both bodies. A `PATCH` with
partial fields would need a merge rule for each of the five fields, and each merge rule is a
decision nobody asked for. `PUT` says "here is the template now", and the endpoint either
takes it whole or refuses it.

### The `422` fields

The field names are the **request field names**, so the phone can put the marker on the right
input box:

| Field | When |
|---|---|
| `name` | Missing or blank |
| `subjectEn` | Missing or blank |
| `subjectBn` | Missing or blank |
| `bodyEn` | Missing or blank |
| `bodyBn` | Missing or blank |

The brief's "a template missing one of the two languages is refused, and the refusal names it"
is satisfied by the field name itself: `subjectBn` says which language is missing, without a
prose message having to say it twice.

**A template with no text in a language is a mistake, not a draft.** This unit refuses it at
creation. A *half-written* template — one that has English but not Bangla — cannot exist,
because it would be useless to every rule that points at it, and the brief says a rule must be
able to render in both languages. The rejection is at the boundary, where the mistake is made.

### The `409` on a taken name

Two HR officers in the same company cannot both create a template called `licence_expiring`.
The check is an application check *and* the unique index, in that order: the check gives a
readable message, the index is what actually holds under concurrency. The insert-then-catch
pattern from bolt 003 is not needed here — the name is not a client-supplied idempotency key
and the conflict is a plain refusal.

### The cross-tenant rule

A template of another company is a `404`, never a `403`. The scope is applied in the
data-access layer — `db.LetterTemplates.InScope(scope)` — so the endpoint never sees the other
company's template to reject it specially.

### Who may write

`HrOfficer` writes. `OperationsDirector` and `FleetManager` read. The brief says the HR
officer owns the wording; the operations director reads the letters that go out. A driver
never sees a template at all — the letter is what a driver receives, not the machinery that
made it.

## Security

- **The template text is never evaluated.** Nothing in the request path interprets it, and
  nothing in the render path interprets it.
- **The renderer logs nothing.** A rendered letter carries the driver's name; the log must
  not.
- **The template body is not personal data**, but it is still not logged: a template body may
  name a position or a person by title, and the module rule says the logs carry no personal
  data. The log records the template id and the outcome, never the text.
- **No injection sink downstream.** The output is plain text over a plain-text transport.

## Error handling

| Status | When |
|---|---|
| `401` | No token, or an expired one. The framework's own answer. |
| `403` | The role is not allowed to write templates. |
| `404` | No such template, or one of another company. |
| `409` | The name is already taken in this company. |
| `422` | A required field is missing or blank. The field is named. |

## Non-functional requirements

- **The renderer is pure.** No query, no I/O, no clock, no request context. It is in the
  domain, not in the endpoint, and it is testable with no fixture.
- **A realistic body renders well under a millisecond.** One scan, one `StringBuilder`.
- **No personal data in the logs.** The renderer logs nothing; the endpoints log the template
  id and the outcome.
- **Coverage above 80%** on the API project.

## External dependencies

None. The renderer is in-process. The only new package is none at all — the renderer uses the
BCL's `StringBuilder` and `StringComparison`.

## Migration and seed

**Migration.** `AddLetterTemplates` — creates the table and the unique index.

**Seed.** Three templates for Acme Logistics, one for each of the three letters the fleet
needs, each with English and Bangla text and real placeholders:

| Name | Letter |
|---|---|
| `licence_expiring_warning` | The licence is about to expire |
| `insurance_expiring_warning` | The insurance is about to expire |
| `registration_expired_notice` | The registration has expired |

**The fourth seeded template is the one that matters.** `script_looks_alike_template` has a
body that reads like script:

```text
{{7*7}} and $(whoami) and `id` and <script>alert(1)</script> are all just text.
```

It is seeded so the property is visible in the running system and not only in a test: an
operator can open it, and a developer can see the seed carries the proof. It carries a
placeholder the renderer will leave alone, because no name in the known set is `7*7`.

## Testing plan

**Domain tests** (`FleetManagement.Tests`, no database):

- The renderer substitutes a known placeholder.
- The renderer leaves an unknown placeholder as written.
- The renderer renders a known placeholder with no value as an empty string.
- The renderer inserts a value containing `{{` verbatim, with no second substitution.
- The renderer renders `{{7*7}}` literally.
- The renderer renders `<script>` literally.
- The renderer renders `$(whoami)` and backticks literally.
- The renderer renders the English text for an English driver and the Bangla text for a Bangla
  driver.
- The renderer leaves an unclosed `{{` alone.
- The renderer does not rescan a substituted value.
- Rendering is idempotent: rendering a rendered letter changes nothing.

**API tests** (`FleetManagement.Api.Tests`):

- A template is created with both languages and stored as plain text, placeholders intact.
- Creating a template without Bangla is a `422` naming `bodyBn` (and the same for the other
  four fields).
- A template is edited and the edit is saved.
- The stored text is never evaluated — the round trip returns the script-looking body
  verbatim.
- A template of another company is a `404`.
- A taken name is a `409`.
- The template list shows only the caller's company's templates.
- The OpenAPI document carries the four routes.
