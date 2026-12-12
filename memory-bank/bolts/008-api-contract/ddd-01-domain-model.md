---
unit: 008-api-contract
bolt: 008-api-contract
stage: model
stage_number: 1
status: complete
created: '2026-12-13T00:00:00Z'
---

# Bolt 008 — API Contract: Domain Model

## What this bolt is

This bolt has no new business rules. It has no new entities, no new aggregates and no new
domain events. It has one thing the seven earlier bolts did not have: a **contract**.

That makes this document different from the seven before it. Where the others modelled what
the system *does*, this one models what the system *promises*. A promise has no life of its
own — it is a shape, and its worth is in the fact that every caller can rely on it.

So the domain model here is a model of **promises and their violations**.

## The audit, first

A contract bolt's first job is to find out what is actually there. The audit was run against
the code before anything was designed, because designing a contract for endpoints that do not
exist would be designing it twice.

### The list endpoints, as they are

| Endpoint | Shape now | Paged? | Sortable? | Filterable? |
|---|---|---|---|---|
| `GET /api/v1/users` | `{items: [...]}` | **No** | fixed: user name | no |
| `GET /api/v1/drivers` | `{items: [...]}` | **No** | fixed: name | no |
| `GET /api/v1/trucks/{id}/documents` | `{truckId, plateNumber, todayInDhaka, documents: [...]}` | **No** | fixed: document type | no |
| `GET /api/v1/letter-templates` | `{templates: [...]}` | **No** | fixed: name | no |
| `GET /api/v1/letter-rules` | `{rules: [...]}` | **No** | fixed: id | no |
| `GET /api/v1/letters` | `{letters, page, pageSize, totalCount}` | **Yes** | fixed: created at desc | by driver, rule, status |

**Five of the six list endpoints return an unbounded collection.** This is the audit's first
finding, and it is the finding the unit predicted: seven units built independently, and the
shared rule was never enforced anywhere.

The sixth — the letter log, added by bolt 007 — is paged, because bolt 007 needed paging for
its own story. It did it in its own way: its own `ReadPaging` private method, its own
`LetterListResponse` with `Page`, `PageSize` and `TotalCount`. **That is exactly the shape
the unit brief warns against** — six list shapes where there should be one.

### The five list shapes

| Shape | Where | Why it differs |
|---|---|---|
| `{items: [...]}` | users, drivers | the oldest shape, from unit 001 |
| `{documents: [...]}` plus three siblings | truck documents | the response carries the truck's plate and the date the verdict was made against, so it is not a bare list |
| `{templates: [...]}` | letter templates | the collection is named after the resource |
| `{rules: [...]}` | letter rules | the collection is named after the resource |
| `{letters, page, pageSize, totalCount}` | letter log | the only paged one |

Five names for the same thing. A client written against one endpoint cannot read another
without knowing which shape it got.

### The error contract, as it is

The error machinery is in good shape and needs almost nothing:

| Piece | Where | State |
|---|---|---|
| `ApiError` — field, code, message | `Common/Errors.cs` | one shape, correct |
| `ApiErrorResponse` — `{errors: [...]}` | `Common/Errors.cs` | one shape, correct |
| `ErrorCodes` — the stable machine codes | `Common/Errors.cs` | seven codes |
| `ApiExceptionHandler` | `Common/ExceptionHandling.cs` | one middleware, every exception through it |
| `ValidationProblemTranslator` | `Common/ExceptionHandling.cs` | a binding failure names the field |
| `ApiStatusCodeHandler` | `Common/ExceptionHandling.cs` | the framework's own 401 and 403 wear the contract |

**The audit's second finding is a status code outside the documented set.** The unit brief
says the status codes are `400`, `401`, `403`, `404`, `409` and `422`, and nothing else. But
`ApiExceptionHandler.Translate` maps `DbUpdateException` to **409 Conflict** — and
`DbUpdateException` is not only a conflict. It is what a **unique index violation** raises,
which is a conflict, but it is also what any other database failure raises: a deadlock, a
foreign key violation, a connection failure. Those are not conflicts with the current state;
they are the server failing. A client that branches on 409 to say "someone else changed this,
try again" would be told that when the database was down.

The third finding is the content type. The handler writes `application/problem+json` while the
body is **not** a problem document — it is the `{errors: [...]}` shape. The content type
promises a shape the body does not have. A generated client that trusts the content type
would parse a problem document and find no `type`, no `title`, no `status`.

### The OpenAPI document, as it is

| Property | State |
|---|---|
| Generated from the running application | **Yes** — `OpenApiWriter` starts the app and asks Swashbuckle |
| Committed | **Yes** — `docs/api/openapi.yaml` |
| Regenerated in the same change as the code | **Yes** — the bolt 007 close-out did it |
| **A test that fails when it drifts** | **No** — the document has been regenerated by hand, each time |
| Location | `docs/api/openapi.yaml` — named `openapi`, two folders deep. AC23.2's rule is met |
| Examples on every endpoint | **No** — the document carries schemas and summaries, no worked examples |
| The mobile surface as its own path group | **Yes** — `/api/v1/mobile/v1/trips` appears |

**The audit's fourth finding is the drift test.** The document is regenerated by a command a
developer runs when they remember. The unit brief is blunt about it: *"the document is
regenerated whenever someone remembers, which is not a rule."* The document has been correct so
far because the author remembered. Nothing enforces it.

The fifth finding is the examples. AC23.3 asks the document to describe every endpoint *"with
examples"*, and it does not. Swashbuckle can be told to attach an example to each response,
and nothing in the project tells it to.

### The cross-tenant 404

The rule is in `Common/Tenancy.cs` and it is applied in the data-access layer, so a query that
forgot its scope cannot be written outside the layer. That is the right design and it holds
wherever `InScope` is used.

The audit checks it endpoint by endpoint:

| Endpoint | Scope applied in | Cross-tenant answer |
|---|---|---|
| `GET /api/v1/users/{id}` | `InScope` | 404 |
| `GET /api/v1/trucks/{id}/documents` | `InScope`, on the truck | 404 |
| `GET /api/v1/letter-templates/{id}` | `InScope` | 404 |
| `GET /api/v1/letter-rules/{id}` | `InScope` | 404 |
| `GET /api/v1/trips/{id}` | `InScope` | 404 |
| `GET /api/v1/letters` | `InScope` | absent from the result |

**The audit's sixth finding is the one that matters.** Every *read* is scoped. But the
**writes** are a different question. A `PUT` to another company's template, a `POST` that
activates another company's rule, a `POST` that starts another company's trip — each of those
must also answer 404, not 403 and not a silent success.

The write paths are spread across six services, each written at a different time by a different
part of the plan. **Seven units built independently** means seven chances to have written one
of them without the scope check. This is the finding the bolt most needed to make, because
the whole system's guarantee rests on that single behaviour.

## The concepts

### `PageRequest`

What the caller asked for, read from the query string.

| Field | Type | Default | Meaning |
|---|---|---|---|
| `Page` | int | 1 | the page, one-based |
| `PageSize` | int | 20 | how many rows a page holds |
| `SortBy` | string? | null | the column to order by, from the endpoint's allow-list |
| `SortDirection` | `SortDirection` | `Ascending` | `asc` or `desc` |

The request is a **value**. It holds no query, no scope and no connection. It is parsed from
the query string by one shared reader, so every endpoint reads a page the same way and a bad
page is refused the same way.

**Why the sort direction is a value and not a string.** `SortDirection` is a closed set of two.
A direction that is neither is a `422` naming the field, not a silent fallback to ascending —
because a caller who asked for descending and got ascending would not know the data was
ordered the wrong way.

### `PageResult<T>`

One page of results.

| Field | Type | Meaning |
|---|---|---|
| `Items` | `IReadOnlyList<T>` | the rows of this page |
| `Page` | int | the page, one-based |
| `PageSize` | int | how many rows a page holds |
| `TotalCount` | int | how many rows the filters matched, across every page |
| `TotalPages` | int | how many pages that is |

**Why the total is carried.** A caller that has paged to the last page needs to know whether
there is more. A total count is the only answer that does not require the caller to fetch one
page past the end.

**Why the total is counted in the database.** A count over the loaded page would be the size of
the page, which is a number that says nothing. The count runs against the same scoped,
filtered query, so it counts the rows the caller may see — no more.

### `SortField` and the allow-list

An endpoint declares the columns it can be sorted on, by name:

```text
GET /api/v1/users          →  userName, createdAt
GET /api/v1/drivers        →  name, id
GET /api/v1/letter-templates →  name, id
GET /api/v1/letter-rules   →  name, triggerType, status, id
GET /api/v1/letters        →  createdAt, sentAt, id
```

A sort field that is not on the list is a `422` naming it. Not a silent no-op, and **not a
query against an arbitrary column**.

**Why the allow-list is not optional.** Sorting on an arbitrary column is an unindexed scan at
best. At worst it is a way to order by a column the caller guessed the name of, and the
caller's guess reaches the database as an identifier. The allow-list turns that from a
question into a refusal.

**Why the allow-list is a name and not a lambda.** A name is comparable — it can be checked
against the list, and it can be listed in the OpenAPI document. A lambda cannot be compared to
anything, so it cannot be checked, and it cannot be described to a caller.

### `FilterField` and the filter allow-list

The same argument, for the same reason: a filter on an arbitrary column is a way to probe the
database for values the caller was not meant to see.

Each endpoint declares the filters it accepts — the driver, the rule, the status, the active
flag, the trigger. An unknown filter is a `422` naming it.

**The filter can never widen the tenant scope.** The scope is applied by `InScope` in the
data-access layer, **before** the filter narrows the query. The order matters: a filter can
only ever subtract from what the scope allows. There is no shape of filter expression that
can widen it, because the filter is applied to an already-scoped query.

### `PageQuery`

The shared reader and applier. One place that reads the page from the query string, one place
that applies it to a query.

```text
ReadPage(page, pageSize, sortBy, sortDirection, allowedSorts)  →  PageRequest
ApplyPaging(query, request)                                      →  the page's rows
ApplySorting(query, request, sorts)                              →  the ordered queryable
CountAsync(query)                                                →  the total
```

**Why the helper is opt-in rather than magic.** A middleware cannot add paging to a handler
that returns a list — the handler has to call the helper. The way to make that reliable is to
have exactly one list shape in the system, so a handler that returns the wrong type does not
compile. The alternative — a convention and a code review checklist — is a checklist that is
skipped.

### `ApiError`, `ApiErrorResponse`, `ErrorCodes`

Unchanged. They already satisfy the contract, and this bolt's job is to make sure every
failure in the system reaches them.

The change this bolt makes is to the **status code set**. The documented set is `400`, `401`,
`403`, `404`, `409` and `422`. The handler currently maps an arbitrary database failure to
409, and the audit widens that: a unique index violation is a **409**, and any other database
failure is a **500** with the internal body.

### `ApiException`

Unchanged in shape. It carries a status code and the typed body, so a refusal is a value
rather than an exception that escapes to the client.

This bolt adds the refusals the contract needs that do not exist yet:
`InvalidField` for a bad sort or filter, `BadRequest` for a malformed request.

### `OpenApiDocument` and the drift

The document is **generated**, never written by hand. That is already true and stays true.

What is new is the **comparison**. The generated document is compared against the committed
file, and a difference fails the build. The comparison is a value: two strings and a verdict.

### The examples

AC23.3 asks for examples. Each endpoint's response carries an example, so a consumer reading
the document sees a worked request and a worked response rather than a schema and a guess.

An example is data. It lives beside the endpoint it describes, in the same place the endpoint
is described, so it cannot drift from the endpoint the way a hand-written document does.

## The aggregate

There is no aggregate here, and that is worth saying plainly.

The other seven bolts modelled aggregates — `Truck`, `LetterRule`, `Trip`, `Letter` — because
they had invariants to protect. This bolt has **no invariant to protect inside the system**:
the contract is about what leaves the system. A caller cannot corrupt the API by misreading a
page number; they can only ask for a page that does not exist.

So the unit is a **contract**, not an aggregate. The consistency boundary is the **response
document**. A response either satisfies the contract or it does not, and the test that proves
it is a contract test rather than a state test.

The one thing that behaves like an invariant is the **tenant scope**, and it is not this
bolt's to define — it belongs to unit 001 and to the data-access layer. What this bolt does is
check that it still holds on every endpoint, including the seven that did not exist when unit
001 shipped.

## The domain events

None. Nothing in this bolt changes a record, so nothing happens that another part of the
system needs to know about.

## The ubiquitous language

| Term | Means |
|---|---|
| **contract** | the shape every response takes — the list shape, the error shape, the status codes |
| **the list shape** | the one shape every list response takes. There is one |
| **page** | a numbered slice of a list, with the total that says whether more exists |
| **page request** | what the caller asked for: the page, the size, the sort, the direction |
| **allow-list** | the columns an endpoint may be sorted or filtered on. Named, checked, described |
| **drift** | the committed OpenAPI document differing from the generated one |
| **the documented status codes** | 400, 401, 403, 404, 409, 422 — and 500 for the server's own faults |

The word **contract** does double duty in this project, and the ambiguity is worth naming:
it means both the API's shape and, in `Common/Tenancy.cs`, the tenant scope. Here it always
means the shape. The scope is always called the **scope**.

## What the model says the implementation must do

| # | The model demands | Because |
|---|---|---|
| 1 | One list shape for every list endpoint | Five shapes exist today; a client cannot read two endpoints without knowing which it got |
| 2 | Every list paged, with the total | Five of six return an unbounded collection |
| 3 | The page applied in the database | A count over the loaded page says nothing about the total |
| 4 | Sorting allow-listed per endpoint | An arbitrary column is an unindexed scan and a guess the caller should not be able to make |
| 5 | Filtering allow-listed per endpoint | The same argument |
| 6 | The filter applied after the scope | A filter can only subtract from what the scope allows |
| 7 | The documented status codes, and 500 for the server's own faults | A database failure is not a conflict with the current state |
| 8 | The error content type matches the error body | `application/problem+json` promises a shape the body does not have |
| 9 | The committed document compared against the generated one | A document regenerated when someone remembers is not a rule |
| 10 | Examples on every endpoint | The document is the product's interface here; there is no other one |
| 11 | The cross-tenant 404 checked on every endpoint, writes included | Seven units built independently; the writes are where a forgotten scope would live |
| 12 | The document's location and name checked | AC23.2 asks for it, and a test is the only way to keep it |

## What the model does not decide

- **Whether the shared helper is a class, a record or a set of extension methods.** That is a
  design question, and it belongs to stage 2.
- **Which columns each endpoint sorts on.** Partly a design question — the index decides
  which sorts are cheap — and partly a fact about the schema.
- **How the drift comparison is run.** A test that shells out to the generator, or one that
  compares the committed file against a freshly generated one in-process. A design question.
- **Whether the list shape keeps its existing collection names.** `items`, `letters`,
  `templates`, `rules` and `documents` are five names. One shape means one name, but which
  name is a design question with a compatibility consequence, and stage 2 must answer it
  rather than dodge it.

## The open question this model raises

**Does unifying the list shape break the callers?**

The brief says *"the HR module's users, trips and HR warning letters"* — the audience is a
client company, and nothing in the brief says the API has external consumers yet. But five
list shapes exist, and unifying them changes the response body of five endpoints.

The model does not answer this, because it is not a domain question — it is a question about
who is holding the other end of the wire. Stage 2 must answer it, and it must answer it
**explicitly**, because "we changed the shape and hope nobody was using it" is not a decision.

The safest answer, if the evidence says there are no external consumers, is to unify the shape
and say so plainly in the README and the change log. If the evidence says otherwise, the
unification is additive: the old collection name stays as an alias, and the new one is added.

## The acceptance criteria, and what proves each

| Criterion | Proved by |
|---|---|
| AC21.1 — the response is paged and says the total | A test on every list endpoint: two pages requested, the total correct, the second page holding the remainder |
| AC21.2 — the results come back in the sort order | A test that requests each declared sort field on each endpoint, and one that requests an undeclared one and is refused |
| AC21.3 — only the matching records come back | A test per declared filter, and one that requests an undeclared filter and is refused |
| AC22.1 — a missing required field is 422 and names the field | A test per endpoint that has a body |
| AC22.2 — an invalid value is 422 and names the field | A test per endpoint that has a body |
| AC22.3 — a record that does not exist is 404 | A test per endpoint that takes an id |
| AC22.4 — a write that conflicts is 409 | The rule clash and the expired document, both of which already are 409 |
| AC22.5 — no stack trace and no internal detail | A test that provokes an internal fault and reads the body |
| AC22.6 — a timestamp is shown in Dhaka time | A test on a response that carries a timestamp |
| AC23.1 — the regenerated document's diff against the committed one is empty | The drift test itself |
| AC23.2 — the document's location and name | A test that checks the path |
| AC23.3 — the document describes every endpoint, with examples | A test that compares the document's paths against the application's routes, and one that checks every operation carries an example |
