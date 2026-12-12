# Software Requirements Specification — Fleet and HR Letters

BMAD agent: Winston, the System Architect

## 1. Scope

A REST API with a database and a versioned mobile API for drivers, for the HR module's project-3
brief. No mobile app, GPS tracking, fuel, maintenance or bulk downloads.

## 2. Chosen stack, and why

> The module rules require the stack and the database rationale in the SRS. The full reasoning,
> including what was rejected, is in `docs/adr/`.

### 2.1 Back end — .NET 10 minimal API

`dotnet` is one of the permitted stack names. A minimal API maps endpoints to resources with the
fewest layers between a route and a handler, and produces the committed OpenAPI document directly
through Swashbuckle. Model binding and validation give the typed error responses the module rules
require — 422 naming the bad fields, 401, 403, 404, 409, never a stack trace. See
`docs/adr/0001-dotnet-minimal-api.md`.

### 2.2 Database — SQL Server with Entity Framework Core

The module rules allow any database the stack supports well, provided the reason is written here.
The domain is genuinely relational: a trip references a truck, a driver and a client company.
SQL Server gives first-class `date` typing, so an expiry date stores as a civil date with no
timezone ambiguity, and the database enforces what the domain requires — a unique constraint on the
idempotency key, and a filtered unique index ensuring at most one active rule per client company
and trigger type. EF Core supplies versioned migrations and seed data. See
`docs/adr/0002-sql-server-with-ef-core.md`.

### 2.3 Authentication — ASP.NET Core Identity with JWT bearer tokens

The brief needs a versioned mobile API, and the mobile surface is a bearer-token surface: a phone
holds a token and attaches it per request, rather than maintaining a cookie jar. Identity handles
password hashing and roles on the same EF Core model; a single login endpoint issues a signed JWT
carrying the user id, the client-company scope and the role. See
`docs/adr/0003-identity-and-jwt.md`.

### 2.4 Structure — one API project, two test projects

One deployable unit keeps a vertical slice a single focused change. Unit tests and API tests sit
in their own projects because the module rules require them in their own folders with their own
configuration. See `docs/adr/0004-single-api-project.md`.

### 2.5 Tenancy — `ClientCompanyId` column

One database with a client-company foreign key on every tenant-owned table, scoped in the
data-access layer rather than per endpoint. A separate database per company would triple the
operational surface for a boundary the scoped data-access layer already enforces. See
`docs/adr/0005-tenant-scoped-rows.md`.

## 3. Functional requirements

| ID | Requirement |
|---|---|
| FR1 | An expired licence, registration or insurance blocks assignment and trip start, judged in Dhaka time |
| FR2 | Trips are created and started through the versioned mobile API; a retry never creates a second trip |
| FR3 | Every record belongs to exactly one client company; no company sees another's |
| FR4 | HR rules are stored as data and send a letter once per cool-down, in the driver's language, retried when mail fails |
| FR5 | A dry run of any rule renders letters and sends nothing |
| FR6 | Templates are plain text and are never executed |

## 4. The decisions the brief leaves open

Each is stated here with the choice and the reason, as the module rules require.

### 4.1 What "expires today" means

**Decision.** A document is expired from the first instant of the day *after* its expiry date in
Dhaka time (UTC+6). A document whose expiry date is today is valid for the whole of that day. The
comparison is `expiry_date < today_in_dhaka`.

**Reason.** Expiry dates are printed on licences and insurance policies and are read as "valid
through the end of that date". Blocking a truck at 00:01 on the expiry date would stop a fleet
that was fully compliant the previous minute, and an officer could not explain it. The same
day-granularity matches the module rule that deadlines are judged in Dhaka time, so one rule — the
Dhaka civil day — governs both fleet compliance and any other deadline in the project.

**Consequence.** The expiry date is stored as a civil date, not a timestamp. The comparison uses
the server's Dhaka date, never a client clock.

### 4.2 How a rule is written, validated and kept from clashing

**Decision.** A rule is a row of validated data, never code. It holds a machine key, a trigger
type drawn from a fixed set, an optional threshold in days, a severity, a template reference, a
cool-down, and a condition object whose keys are whitelisted and whose values are typed. No free
form expression, no scripting, no evaluation of stored text.

Validation on save rejects a rule whose trigger or template does not exist, whose threshold falls
outside its permitted range, whose cool-down is negative, or whose template cannot render in both
English and Bangla. A rule is edited as a **draft**; activation atomically retires the previous
active rule of that type, and a database constraint guarantees at most one active rule per client
company and trigger type.

**Reason.** The brief requires rules HR can change without a release, so the rule must be data.
The brief forbids templates running as code, which pushes the whole rule into a validated,
whitelisted shape rather than an expression language. A uniqueness constraint is stronger than
checking at runtime: it makes a double send structurally impossible rather than merely unlikely,
and it settles the "kept from clashing with another" question without needing a conflict-resolution
policy.

### 4.3 Cool-down length, and what counts as the same letter

**Decision.** The cool-down is **30 days** by default, overridable per rule. Two letters are the
same letter when they share the same client company, driver, rule, template and language. The
window runs from the last **successful** send, not the last attempt.

**Reason.** Thirty days matches a warning letter's natural cadence — long enough for a driver to
renew and for HR to stop chasing, short enough that a still-expired document is not left
unremarked for a quarter. Keying on rule, template and language keeps a licence warning and an
insurance warning independent, and keying on the *successful* send means a mail outage does not
silently suppress the next letter for a month.

### 4.4 How the mobile API is versioned

**Decision.** The mobile surface is versioned by URL path: `/api/v1/mobile/v1/...`. The public REST
surface carries `/api/v1`; the mobile contract carries `/mobile/v1`. The two versions move
independently, so a change to the mobile contract never forces a version bump on the HR
endpoints, or the reverse.

**Reason.** The brief asks for a versioned mobile API and a phone client that must pin a contract.
A path prefix is explicit in the URL a driver app is configured with, visible in the access log,
cacheable, and needs no header negotiation that the phone's HTTP stack might not support. The
`Accept`-header scheme was rejected for exactly that reason. Putting the mobile version in its own
segment rather than reusing `/api/v1` is what makes the two surfaces independently versionable.

### 4.5 How a retried trip creation is made harmless

**Decision.** Trip creation carries an `Idempotency-Key` request header. The key is required on
the mobile surface — a missing or blank key is a `422` naming the header, not a silently
non-idempotent trip. The key is held unique **per client company** by a database unique index
on `(ClientCompanyId, IdempotencyKey)`, so two companies may use the same key without
colliding.

The order is **insert-then-catch**. The insert is attempted; if it violates the unique index, the
original trip is fetched by the key and returned with **`200`**. A first creation answers
`201`.

**Reason.** The brief says a retry must never create a second trip, and the driver app's whole
reason for sending a key is a network that drops signals. An application check — "does a trip with
this key exist?" followed by an insert — has a race window between the two statements: two
concurrent requests both see nothing, both insert, and two trips exist. Only a database
constraint closes that window, because the constraint is what decides. This is the same reasoning
as §4.2's clash prevention: a uniqueness constraint is stronger than checking at runtime.

The `200`-versus-`201` distinction is what makes a replay legible to the phone. The response
bodies of a new trip and a replay are the same trip, so without the status code the app cannot
tell a first submission from a repeat — and would show the driver a "trip created" confirmation
for something it had already recorded.

Making the key **required** rather than optional closes the hole where a phone that forgot the
header would get a non-idempotent trip. The failure is loud and names the header, so the
mistake is found in development rather than in a driver's complaint.

**Consequence.** The key is scoped to a company, never globally unique, so the lookup that
answers a replay must be scoped the same way. The replay path adds no extra query in the common
case: the insert's outcome says whether it was new.

### 4.6 Which documents block a trip

**Decision.** All three legal documents — the driving licence, the vehicle registration and the
insurance certificate — block both the assignment and the trip start. The refusal is a `409` and
it names **every** expired document, with its type, its number and the day it expired.

The check runs at the assignment **and again at the start**. A document can expire between the
two, so the start re-reads the truck's documents rather than trusting the assignment.

**Reason.** The brief's incident was a truck that left with an expired licence and expired
insurance, and the police stopped it. Blocking only the assignment would close half the hole:
the assignment happens at the depot in the morning and the truck may leave hours later, on a
document that expired in between. The two checks are cheap — one indexed read — and the second
one is the one that matches the moment the risk is real.

Naming **every** expired document rather than the first one is what makes the refusal actionable.
A driver who is handed "your insurance expired" and then "your licence expired" makes two trips
to the office; a driver handed both at once makes one.

**Consequence.** The refusal is `409` and not `422`. The request is well-formed and the caller is
allowed to make it, but the truck's current state forbids it — `422` would blame the request and
`403` would say the caller may not do this at all, and neither is true.

### 4.7 How a letter template is rendered

**Decision.** A template is **plain text** with `{{name}}` placeholders. The renderer is a
literal scan for `{{name}}`: **no templating engine, no `string.Format`, no Razor, no regular
expression, no expression parser**. The substitution is literal and **single-pass** — the value
is written to the output and never rescanned.

Two behaviours, and they are different:

| Case | Result |
|---|---|
| A placeholder the letter knows, with no value | an **empty string** |
| A placeholder the letter does not know | **left as written** |

The caller supplies the set of known placeholder names separately from the values, which is
what makes the two cases distinguishable.

**Reason.** A template is *stored* text that later reaches a *renderer*, and that pair is where
injection lives. The defence is therefore **structural**, not a blocklist: the rendering path
contains no interpreter, so there is nothing for stored text to escape into. `{{7*7}}` renders
as the literal characters `{{7*7}}` because the renderer has no arithmetic — not because a rule
caught it. A blocklist cannot be complete, and a blocklist against a renderer with no
interpreter is a defence against nothing while looking like a defence.

The two placeholder behaviours come from two different failures. A **known** placeholder with
no value is a bug in the dispatch, and "Dear ," is ugly but readable — "Dear {{DriverName}}"
sends the bug to the driver. An **unknown** placeholder is a typo in the template, and leaving
`{{DrivrName}}` visible is harmless while dropping it would hide the typo and throwing would
lose the letter over one misspelt word.

**Consequence.** The renderer is **pure**: it takes a template, a language, the known
placeholder names and the values, and returns the rendered subject and body. It reads no clock,
no database and no request context, so it takes no I/O and is testable with no fixture. The
language is the **driver's**, never the caller's and never the request's.

A template must have a subject and a body in **both** English and Bangla. A template with no
text in a language at all is a mistake rather than a draft, and is refused with a `422` naming
the field. A rule may only point at a template that renders in both languages — that rule is
enforced where the rule is created.

### 4.8 What the clash key of a rule is

**Decision.** The clash key is `(client_company_id, trigger_type)`. The **threshold is not part
of it.** At most one rule for a given company and trigger is active at any moment, enforced by a
**filtered unique index** over the active rows:

```sql
UNIQUE (ClientCompanyId, TriggerType) WHERE Status = 'active'
```

Changing a threshold is therefore a **policy change**, not an addition: HR creates a draft and
activates it, and the activation retires the previous active rule for that trigger in the same
transaction, with a retirement date.

**Reason.** The threshold, the severity and the cool-down tune *how* a warning is delivered; the
trigger names *what* is being warned about. A company that held two active rules for one trigger
would hold two policies for one thing, and a driver receiving both could not tell which one was
the real one. It would also make the cool-down ambiguous — §4.3 keys "same letter" on the rule,
so two active rules for one trigger would each consume their own cool-down and a driver could
receive both. The guarantee would hold only by accident, because two rules would clash only if
they also shared a threshold.

Putting the threshold in the key was considered and rejected. `PROJECT.md` D2 carried
`(client_company_id, trigger_type, threshold_days)` and has been corrected; the stories and the
unit brief both state one active rule per company and trigger, and the brief leaves the key to
be decided.

**Why the database, not an application check.** An application check has a race window between
the check and the write: two activation requests arriving at the same instant both read "no
active rule for this trigger" and both activate. The index has no such window — the write is the
test and the database decides. The loser is a `409`. This is the same mechanism, and the same
detection seam, as the idempotency guarantee in §4.5.

**Consequence.** The threshold becomes a **version** of the policy rather than a dimension of
it, so the rule table is a history: "we warned at 60 days until the 3rd, at 30 days since". The
evaluator reads exactly one rule per trigger per company, in one indexed query, and that
unambiguity is what §4.3's cool-down depends on.

**Consequence.** A company cannot run two warning cadences for one trigger at once. It must
fold them into one rule and let the condition object carry the distinction. This is the price
of the guarantee, and it is the right price: the alternative is two policies for one thing.

### 4.9 What opens the cool-down window

**Decision.** The cool-down window opens at the last **successful** send and at nothing else. A
letter's send time is set only when the transport confirms the delivery, and the cool-down query
reads **only the successful sends**. A failed send consumes nothing. A suppressed letter consumes
nothing.

**Reason.** §4.3 says the window runs from the last successful send, and the difference between
that and the alternatives is the difference between a promise kept and a promise broken. The
transport is outside the system's control: a mail server that is down for two hours would, under
any rule that opens the window on the attempt or on the hand-over, consume the window for every
driver in the company. Nobody would notice, because the letters would exist, their status would
be `sent`, and their send times would be set — every one of them a letter that never arrived.

The failure is worst exactly when it is most likely. An outage hits every driver at once, and it
is the scenario the brief opens with: a warning letter is the only thing standing between the
company and a lost client.

**Why the status filter, and not the send time.** The cool-down query reads the sent rows over
a filtered index on `(ClientCompanyId, DriverId, RuleId, TemplateId, Language)`. Filtering on
the status rather than on a non-null send time is deliberate: the status is the fact, and the
send time is a consequence of it. A letter that failed is not sent, and a letter that was
suppressed is not sent, and neither opens a window.

**The filter is written against the ordinal.** The status column holds an integer, so the
index's filter names the ordinal of the `sent` state. A filter written against the wrong
ordinal would match nothing, and the failure is silent and in the dangerous direction — the
cool-down would stop suppressing, and every driver would be warned on every run. The mitigation
is a test that asserts the **suppression**, not the index's existence: a filter that matched
nothing would let the second letter through, and the test would fail.

**Consequence.** A mail outage costs a warning letter's *timeliness*, not its existence. The
next run sends it, because no successful send ever opened the window. The letter's history also
tells the truth: a failed letter is `failed`, with its attempt rows and no send time, and an
operator reading the log can tell "we warned him" from "we tried".

**Consequence.** The letter needs two facts rather than one — a status and a send time — and
they are written together, in the same save, only on success. A single field set at the moment
the letter is handed to the transport is a *different design* with a worse failure mode, and it
looks identical until the mail server is down.

### 4.10 What a dry run is

**Decision.** A dry run is a **mode on the rule run**, not a separate operation. The run route
carries a `mode` query parameter — `POST /api/v1/letter-rules/{ruleId:int}/run?mode=dry` — whose
default is `live`. An unknown value is a `422` naming the field `mode`, because a client that
types `mode=diry` has asked for something that does not exist, and answering with a live run
would send letters it did not mean to send.

A dry run **renders the real letters and sends nothing**. It writes **no** `Letter` row, because
a letter row is a statement that a letter existed — it was rendered, addressed and handed to the
transport — and a dry run produces no such letter. It writes a `RuleRun` trace, in both modes,
so "we only tested it" is an evidenced statement.

A dry run **reads the cool-down but does not move it**. It evaluates the same guard with the
same arguments and reports the letters a live run would have suppressed, with the same reasons —
a preview that ignored the cool-down would show HR a letter queued for a driver who was already
chased, and they would go and fix the wrong thing. The window moves only on a successful send,
and a dry run has no successful send, so §4.9 applies unchanged: **read the cool-down, report the
suppression, do not move the window.**

A dry run's letters carry their **own status vocabulary** — `wouldSend` and `wouldSuppress` —
which is deliberately not `LetterStatus`. No letter row exists for a preview, so `sent` would be
a false statement in the contract and `suppressed` would suggest a letter that was held back when
nothing was ever recorded.

**Reason.** The preview and the real run must not be able to disagree, because the whole point of
the preview is that a human reads it and decides. A second implementation of the matching, the
cool-down check and the rendering would drift the moment one of them changed, and the drift would
be invisible — the preview would look correct and the real run would do something else. One
implementation with a flag, read at one branch, makes that impossible. The mode is a parameter
rather than a route segment for the same reason: one operation in the OpenAPI document, one
place to extend, one place to refuse an unknown value.

The trace is written when the run **starts**, so a run that crashes leaves a row with a start and
no end — which is the run most worth knowing about.

**Consequence.** The dry run's response is a **different contract** from the live run's: it
carries the subject and body of each letter, and its counts are honest — `sent` is 0 and
`failed` is 0, because nothing was sent and the transport was never called.

**Consequence.** The letter log carries **no** subject and **no** body. The dry run is a preview
for one person who asked for it; the log is a record read over a shoulder. The asymmetry is
deliberate, and it is the asymmetry the module's rule about not revealing data through a list
requires.

`PROJECT.md` O3 is corrected: its intent is kept in full, but the route is the mode parameter
rather than a separate path. Reason in `docs/adr/0010`.

### 4.11 What each status code means

**Decision.** The status code set is `400`, `401`, `403`, `404`, `409`, `422` and `500`.

| Status | Means | The client's answer |
|---|---|---|
| `400` | The request is malformed | Fix the request |
| `401` | The token is missing or not valid | Log in again |
| `403` | The role does not allow it | Do not offer the action |
| `404` | The record does not exist, **or belongs to another company** | Stop; do not look for it elsewhere |
| `409` | The write was valid but **conflicted with the current state** | Reload and try again |
| `422` | A field or a query parameter was wrong | Show the error against the named field |
| `500` | The server faulted | Retry later; report it |

A **unique-index violation** is a `409`. **Every other database failure is a `500`**, with the
internal body — no detail about what failed reaches the client, and the exception itself is
logged server-side with the request's method and path.

**Reason.** `409` is the one code in the set that asks the client to *act differently*: reload
and try again. That answer is only correct when the world really did change under a valid
write. Answering `409` when the database is unreachable sends the operator after a phantom
concurrency problem — reloading, retrying, blaming another user — while the actual fault, a
dead connection pool, goes unreported because every symptom looks like a user conflict.

The distinction is made by the `IUniqueViolationDetector` seam, which already answers "was that
a uniqueness violation?" for each provider: SQL Server's 2601 and 2627 in the application,
SQLite's 19 and 2067 in the test project. The detection is not re-implemented by inspecting
exception numbers inline, because those numbers are provider-specific and a check written
against one provider's silently does nothing on another. A provider with no configured detector
reports nothing as a unique violation, so its unique violations fall to `500` — the safe
direction, because the client is not told to retry something that will not succeed.

**Consequence.** The error body's content type is `application/json`, not
`application/problem+json`. The body is this API's own `{errors: [{field, code, message}]}`
shape and has no `type`, `title` or `status` in it; advertising a problem document the body
does not contain would make a generated client look for fields that are not there. RFC 9457
`application/problem+json` is out of scope.

**Consequence.** The `404` for "not there" and the `404` for "not yours" are **indistinguishable**.
A test that asserted the message would be asserting that the two cases are told apart, which is
the opposite of the rule.

Reason in `docs/adr/0011`.

## 5. Module-wide rules that apply here

| Rule | Value |
|---|---|
| Working days | Friday and Saturday are the weekend |
| Time zone for dates and deadlines | Asia/Dhaka (UTC+6); timestamps stored in UTC |
| Visibility | A user sees only their own records, a manager only their team's; anyone else's answers 404 |
| Languages | Names, letters and searches work in Bangla as well as English, from saving to printing |
| Errors | 422 naming the bad fields; 401; 403; 404; 409; never a crash or a stack trace |

## 6. Non-functional requirements

See `aidlc-docs/prd.md` §Non-functional requirements.

## 7. Data model

The ERD is maintained at `aidlc-docs/inception/application-design/erd.md` as a Mermaid
`erDiagram`. The classes, the state machines (trip, letter, rule) and the three key flows
(sign-in and tenant scope, idempotent trip creation, letter dispatch with its cool-down) are in
`aidlc-docs/inception/application-design/uml.md`.

## 8. Traceability

| Requirement | Story | Slice | Test |
|---|---|---|---|
| FR1 | US1 | V2, V3 | |
| FR2 | US2 | V3 | |
| FR3 | US3 | V1 | |
| FR4 | US4, US6 | V5, V6 | |
| FR5 | US5 | V7 | |
| FR6 | US4 | V4 | |
