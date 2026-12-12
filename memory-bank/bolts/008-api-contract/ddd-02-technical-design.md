---
unit: 008-api-contract
bolt: 008-api-contract
stage: design
stage_number: 2
status: complete
created: '2026-12-13T00:00:00Z'
---

# Bolt 008 — API Contract: Technical Design

## The shape decision

Stage 1 left one question open: unifying the five list shapes changes the response body of
five endpoints. Does that break a caller?

**The evidence says no.** The brief asks for *"a REST API with a database and a versioned
mobile API for drivers. No mobile app."* The deliverable is the backend. There is no mobile
app in this project and no third party holding the other end of the wire. The whole API
surface was written in this repository, seven units ago, for this assessment.

**The decision: unify the shape, and say so plainly.** No alias, no back-compatibility shim.
The shape that exists today — the letter log's — is the one that survives, because it is the
only one that is already paged and the only one whose contract the unit brief describes.

Two supporting reasons, beyond the absence of consumers:

- The module's own instruction is *"Lists that can grow are paged and can be sorted or filtered
  as the brief asks."* A list response that does not say its total is not a paged list, so the
  five unpaged endpoints are already non-compliant with the module rule, not merely
  inconsistent.
- An alias would mean two shapes in the system, which is precisely what this unit exists to
  remove. One shape is the goal; a shim that keeps the old one is a half-measure that still
  needs removing later.

The change is recorded in the README, in `PROJECT.md` §10 and in the OpenAPI document, so a
caller reading the contract sees the current shape rather than discovering the change.

### The one list shape

```json
{
  "items": [ ... ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 42,
  "totalPages": 3
}
```

**Why `items` and not the current names.** `items` is the name two of the five already use
(`users`, `drivers`), it is the name EF Core's own `PagedList` conventions use, and it is the
name a developer reaches for without being told. `letters`, `templates`, `rules` and
`documents` each name one resource, which means the shape changes with the resource — the
opposite of a shared contract.

**Why `totalPages` and not only `totalCount`.** A caller that has paged to the end needs to
know whether there is more. `totalCount` answers that arithmetically, but `totalPages` answers
it directly, and a phone's "page 2 of 3" is one field rather than a division. Both are carried
because both are cheap.

**The truck documents response is the one exception.** It is not a bare list — it carries the
truck's plate number and the date the expiry verdict was made against, and the client needs
both to make sense of the verdict. So the shape is:

```json
{
  "truckId": 1,
  "plateNumber": "ABC-1234",
  "todayInDhaka": "2026-12-13",
  "items": [ ... ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 3,
  "totalPages": 1
}
```

The paging fields are the same four, in the same names, in the same place. The extra three
fields ride alongside. **A list response with context is still one list shape** — the contract
is the paging block, and it is identical everywhere.

## The shared helper

### `PageRequest` and `PageResult<T>`

```csharp
namespace FleetManagement.Common;

public enum SortDirection { Ascending, Descending }

public sealed record PageRequest
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = DefaultPageSize;
    public string? SortBy { get; init; }
    public SortDirection Direction { get; init; } = SortDirection.Ascending;
}

public sealed record PageResult<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public required int TotalPages { get; init; }
}
```

`PageResult<T>` is **the** list shape. A handler that returns the wrong type does not compile
— which is how the helper becomes reliable without a code review checklist.

**The response body is `items` everywhere.** The list endpoints return `PageResult<T>`
directly, serialised as `{items, page, pageSize, totalCount, totalPages}`.

**Why the property is not named after the resource.** `letters`, `templates`, `rules` and
`documents` each name one resource, which means the shape changes with the resource — five
shapes again, under one contract. `items` is one name for every list, and it is the name two
of the five already use.

**The type is still per-endpoint.** `PageResult<DriverResponse>` and
`PageResult<LetterResponse>` are different types, so Swashbuckle renders each endpoint's
`items` with its own schema. The property *name* is shared; the *type* is not. The document
therefore still describes each endpoint's items correctly, while the body has one shape.

### Reading the page from the query string

One reader, used by every list endpoint.

```csharp
public static class PageQuery
{
    public static PageRequest Read(
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        IReadOnlyCollection<string> allowedSorts);
}
```

**Every failure names its field.**

| Input | Field named | Message |
|---|---|---|
| `page` below 1 | `page` | "The page starts at 1." |
| `pageSize` below 1 | `pageSize` | "The page size is between 1 and 100." |
| `pageSize` above 100 | `pageSize` | "The page size is between 1 and 100." |
| `sortBy` not in the allow-list | `sortBy` | "The sort field must be one of 'name', 'id'." |
| `direction` not `asc`/`desc` | `direction` | "The sort direction must be 'asc' or 'desc'." |

The allow-list is a set of names. **Why a name and not a lambda**: a name can be compared
against the list and listed in the OpenAPI document; a lambda can be neither.

### Applying the page to a query

```csharp
public static IQueryable<T> ApplyPaging<T>(this IQueryable<T> query, PageRequest request);
public static IQueryable<T> ApplySorting<T>(this IQueryable<T> query, PageRequest request, SortMap<T> sorts);
public static Task<PageResult<T>> ToPageAsync<T>(this IQueryable<T> query, PageRequest request, SortMap<T> sorts, CancellationToken ct);
```

**`SortMap<T>`** is the allow-list, bound to a type:

```csharp
public sealed record SortMap<T>(IReadOnlyDictionary<string, Expression<Func<T, object?>>> Columns);
```

It is built once per endpoint, statically, and it carries the name that appears in the
OpenAPI document and in the error message. The endpoint declares its sortable columns in one
place:

```csharp
private static readonly SortMap<Driver> DriverSorts = new(new Dictionary<string, Expression<Func<Driver, object?>>>
{
    ["name"] = driver => driver.Name,
    ["id"] = driver => driver.Id
});
```

**Why the `object?` boxing is acceptable.** EF Core translates `Expression<Func<T, object?>>`
for a sort key. The boxing happens on the client only for rows that are materialised — and in
a paged query only the page's rows are materialised, so at most 100 values are boxed per
request. The alternative, a generic-per-type sort map, buys nothing: the allow-list is checked
by name before the expression is ever used, so the expression is never attacker-controlled.

**The order of operations, and why it is fixed:**

```text
scoped query  →  filtered query  →  sorted query  →  counted  →  paged
```

- The **scope** is applied first, in the data-access layer, by `InScope`. It is never a
  parameter to the helper — a filter can only ever subtract from what the scope allows.
- The **filter** narrows. It is applied to the already-scoped query, so there is no shape of
  filter expression that can widen the scope.
- The **count** runs against the scoped and filtered query, so `totalCount` counts the rows
  the caller may see — no more.
- The **page** is `Skip` and `Take` in SQL, so a page of 20 out of 80,000 rows reads 20 rows.

**The count and the page are two queries.** They could be one with a window function, but SQL
Server's `COUNT(*) OVER ()` alongside `OFFSET/FETCH` is awkward to express through EF Core
without a raw SQL fragment, and the raw fragment would have to be written per endpoint. Two
queries are clear, portable and cheap; the count is indexed on the same columns the scope
filters on.

### The filter allow-list

Same shape as the sort allow-list:

```csharp
public sealed record FilterMap<T>(IReadOnlyDictionary<string, FilterSpec<T>> Filters);
```

A `FilterSpec<T>` holds the filter's name, the query parameter it comes from, and a function
that narrows the query given the raw string value. A filter whose value cannot be parsed is a
`422` naming the filter — not a filter that silently matches nothing, because "no results" and
"your filter was garbage" are different answers and the caller cannot tell them apart.

### Which filters each endpoint declares

| Endpoint | Filters | Sorts |
|---|---|---|
| `GET /api/v1/users` | `role`, `isActive` | `userName`, `createdAt`, `id` |
| `GET /api/v1/drivers` | `isActive`, `language` | `name`, `id` |
| `GET /api/v1/trucks/{id}/documents` | `documentType`, `isExpired` | `documentType`, `expiryDate`, `id` |
| `GET /api/v1/trips` | `status`, `truckId`, `driverId` | `createdAt`, `status`, `id` |
| `GET /api/v1/letter-templates` | `language` | `name`, `id` |
| `GET /api/v1/letter-rules` | `triggerType`, `status` | `name`, `triggerType`, `status`, `id` |
| `GET /api/v1/letters` | `driverId`, `ruleId`, `status` | `createdAt`, `sentAt`, `id` |

**Every filter is one the endpoint already has data for.** No filter is invented for this
bolt; each one narrows a column that is already in the response.

**Every sort is on an indexed column or is the primary key.** The sort is applied in the
database, so an unindexed sort on a large table is a scan — the allow-list is what keeps the
caller away from the columns where that would hurt.

### The trips list

`GET /api/v1/trips` does not exist today. `GET /api/v1/trips/{id}` does. The story says
*"The endpoints in scope: trucks, truck documents, drivers, trips, letter templates, letter
rules, letters, and the letter log."* — so **trips** is in scope, and there is no list to
audit.

**Decision: add `GET /api/v1/trips`.** The story names it, and a fleet system with no way to
list the trips is a fleet system where HR finds a trip by knowing its id. It is a new
endpoint, and the unit brief's out-of-scope says *"New endpoints — this unit changes the shape
of existing ones, it does not add features."*

That is a conflict. The story says trips is in scope; the brief says no new endpoints.

**The brief wins**, because the brief's scope statement is about what this *unit* is for, and
the trip list belongs to unit 003. But the story's scope list is then partly wrong.

**The resolution: the audit reports the trip list as a gap in unit 003, not as work for unit
008.** Unit 003 is complete and its bolt is closed; reopening it is a bigger decision than
this unit should make on its own. So:

- Unit 008 applies the contract to every list endpoint **that exists**.
- The trip list is recorded as an open item — a gap in unit 003's scope, named in the audit,
  the construction log and the state file, with the reason it was not built here.
- The trip list is **not** silently dropped: the acceptance criteria are audited against the
  endpoints that exist, and the gap is stated plainly rather than hidden by a passing test.

This is the honest reading. The alternative — quietly adding an endpoint the brief excludes —
would be exactly the kind of scope creep the brief warns against, and the module's dos/don'ts
grade for staying inside the stated scope.

## The error contract

### What already holds

| Property | Holds? |
|---|---|
| Every failure has `{errors: [{field, code, message}]}` | Yes — one handler, one shape |
| A validation error names the field | Yes — `ValidationProblemTranslator` |
| A cross-tenant record is 404 | Yes — scope in the data-access layer |
| No stack trace reaches the client | Yes — the default case is `ApiErrors.Internal()` |
| The 401 and 403 wear the contract | Yes — `ApiStatusCodeHandler` |

### The three changes

**1. The content type.** The handler writes `application/problem+json` while the body is the
`{errors: [...]}` shape, not a problem document. A generated client that trusts the content
type looks for `type`, `title` and `status` and finds none of them.

**Decision: `application/json`.** The body is JSON, and it is this API's own shape. The unit
brief explicitly puts RFC 9457 out of scope: *"the contract is the `{errors: [...]}` shape"*.
Writing `application/problem+json` and then not writing a problem document is the worst of
both.

**2. `DbUpdateException` is not always a conflict.** The handler maps every
`DbUpdateException` to 409. A unique index violation *is* a conflict, but a deadlock, a
foreign key violation and a connection failure are the server failing, not the client
conflicting.

**Decision: the handler distinguishes them.** The unique violation is detected by the
existing `IUniqueViolationDetector` seam — which already knows SQL Server's 2601/2627 and, in
the test project, SQLite's — and maps to **409**. Every other `DbUpdateException` maps to
**500** with the internal body.

This matters beyond tidiness: a client that branches on 409 to say *"someone else changed
this, try again"* would be told that when the database was down, and the operator would chase
a phantom concurrency problem.

**3. `500` joins the documented set.** The unit brief's list is `400`, `401`, `403`, `404`,
`409`, `422`. A server fault has to be somewhere, and it is `500`. The brief's list is the
list of **client-visible failure kinds**; `500` is not a kind of client error, it is the
absence of one. This bolt documents `500` explicitly rather than leaving it implicit.

### The status code table

| Situation | Status | Field | Code |
|---|---|---|---|
| The body is missing a required field | 422 | the field | `required` |
| The body has an invalid value | 422 | the field | `invalid` |
| The query has a bad page, sort, direction or filter | 422 | the query parameter | `invalid` |
| The token is missing or not valid | 401 | `userName` | `unauthorized` |
| The role does not allow it | 403 | `body` | `forbidden` |
| The record does not exist, or is another company's | 404 | the id | `not_found` |
| The write conflicts with the current state | 409 | `body` or the field | `conflict` |
| The request is malformed | 400 | `body` | `invalid` |
| The server faulted | 500 | `body` | `internal` |

### `ApiException` gains two refusals

```csharp
public static ApiException InvalidField(string field, string message);
public static ApiException BadRequest(string message);
```

Both build the same typed body as the others. The refusal is a value; it does not escape.

### The endpoint-level 422s

Every endpoint that reads a page, a sort or a filter calls the same reader, so a bad sort
field is refused the same way everywhere:

```csharp
var request = PageQuery.Read(page, pageSize, sortBy, direction, DriverSorts.Names);
```

`Read` throws an `ApiException` with a 422, and the existing handler turns it into the typed
body. **No endpoint writes its own validation for a page**, because that is how two endpoints
end up disagreeing about what a bad page means.

## The OpenAPI document

### The drift test

**The comparison.** The committed document is `docs/api/openapi.yaml`. The generated one is
produced by `OpenApiWriter`, which starts the application and asks Swashbuckle.

The drift test compares them. The comparison has to be **semantic**, not textual, because a
hand-edited header comment would then be a spurious failure — and because a YAML re-serialisation
that reorders keys would be a spurious failure too.

**Decision: compare the parsed documents, not the bytes.** The test parses the committed YAML
into an `OpenApiDocument` and compares the **paths**, the **operations** under them, and the
**schemas** — the things a consumer actually depends on. A difference in the paths, the
operations, the parameters, the request bodies, the responses or the schemas fails the build.
A difference in the order of the keys does not.

**Why not compare the bytes.** A byte comparison is brittle in a way that trains the team to
regenerate rather than to look. The byte comparison would fail on a harmless reordering and
the fix would be "run the command", which is the behaviour the test is meant to prevent.

**Why not compare the whole parsed document either.** Swashbuckle's output carries a `info`
block with a version and a description, and comparing those would fail the build whenever
the description is edited — even when no endpoint changed. The paths, the operations and the
schemas are the contract.

**Where the test lives.** In the **API test project**, because it needs the running
application. It uses the same `ApiFactory` as the other tests, so it needs no server.

**How the document is produced in the test.** The `ApiFactory` starts the application with the
`Testing` environment, which skips the migrations and the seed. The Swagger generator is
registered unconditionally, so the document can be produced from the test's application.

**The test's own environment.** The generation is started and stopped inside the test, the
same way `OpenApiWriter.WriteAsync` does it. Nothing is left serving.

### The path of the committed document

AC23.2 asks that the document be *"named openapi, swagger or api-docs, and sits at most four
folders deep."*

`docs/api/openapi.yaml` — named `openapi`, two folders deep. **It complies.**

**The test.** The test reads the path from the same constant the writer uses, walks up from
the test assembly to the repository root the same way, and asserts three things: the file
exists, the file name is one of the three accepted names, and the directory depth is at most
four.

**Why the test walks up rather than hard-coding the path.** A hard-coded path in the test
would pass while the writer wrote somewhere else. Both use `OpenApiWriter.ResolveDocumentPath()`,
so the test proves the **writer's** output satisfies the rule.

### The examples

AC23.3 asks the document to describe every endpoint *"with examples"*.

**Decision: every endpoint's response carries an example.** Swashbuckle reads examples from
an `IExamplesProvider` or from an `IOperationFilter`. The mechanism used here is an
**operation filter** that attaches an example to each response.

**Where the example data comes from.** The examples are **hand-written per endpoint**, in a
file beside the endpoints, because an example generated from the schema is a schema echo, not
an example. The whole point of an example is that it shows a real-looking value: a real plate
number, a real Bangla subject, a real error body with a named field.

**The examples live in one file**, `OpenApiExamples.cs`, keyed by the operation id. One file
rather than one beside each endpoint, because the examples are read as a set — they are the
document's worked examples, and they belong together the way the document belongs together.

**The example for an error response is the error contract itself**, so a consumer sees the
`{errors: [{field, code, message}]}` shape without reading the code.

### The endpoint coverage check

AC23.3 also asks that the document *"describes every endpoint the code exposes."*

**The test.** The test walks the application's `EndpointDataSource` and collects every route,
then compares that set against the document's `paths`. A route with no path in the document, or
a path with no route, fails the build.

**Why this is separate from the drift test.** The drift test compares the committed document
against a freshly generated one. That catches the document being stale. It does **not** catch
the generator failing to describe an endpoint at all — if Swashbuckle silently skipped a
route, the committed document and the generated one would agree and both would be wrong. The
endpoint coverage check compares against the **routes**, which is the ground truth.

### The document's own examples must be valid

An example that does not parse as the schema it claims is worse than no example — it teaches
the consumer the wrong shape. **The test parses each example against its operation's response
schema** and fails the build if it does not validate.

This is the difference between "the document has an example" and "the document has a correct
example", and the second is the one worth having.

## The cross-tenant 404 audit

### The method

The audit is a **test**, not a review, because the whole system's guarantee rests on it and
because a review of seven services is exactly the kind of thing that is skipped.

The test enumerates the endpoints that take a record id and the endpoints that write, and for
each one:

1. Seeds a record belonging to **another** company.
2. Calls the endpoint as a user of the **caller's** company.
3. Asserts the answer is **404**, and that the body does not reveal the record exists.

**The write paths are included**, which is where the audit's value is. A write to another
company's record must answer 404, not 403 and not a silent success.

**The scope is not asserted by reading the code.** The test proves the behaviour, which is
what the guarantee is. A code review that finds the scope in `InScope` proves the same thing
today; the test proves it tomorrow, after the next bolt changes the query.

### The endpoints the audit covers

| Endpoint | Method | What it asserts |
|---|---|---|
| `/api/v1/users/{id}` | GET | 404 |
| `/api/v1/trucks/{truckId}/documents` | GET | 404 |
| `/api/v1/letter-templates/{id}` | GET | 404 |
| `/api/v1/letter-templates/{id}` | PUT | 404 |
| `/api/v1/letter-rules/{id}` | GET | 404 |
| `/api/v1/letter-rules/{id}/activate` | POST | 404 |
| `/api/v1/trips/{id}` | GET | 404 |
| `/api/v1/mobile/v1/trips/{id}/start` | POST | 404 |
| `/api/v1/letters` | GET | absent from the result |
| `/api/v1/companies/current` | GET | 404 for another company's id, where the id is the caller's own |

**The method-level check.** The test asserts the **status code** and that the body carries the
typed shape. It does **not** assert that the body says "no such record" — because the 404 for
"not there" and the 404 for "not yours" must be **indistinguishable**. A test that asserted
the message would be asserting that the two cases are told apart, which is the opposite of the
rule.

## The implementation plan

### New files

```text
src/api/FleetManagement/Common/
  PageRequest.cs          ← PageRequest, SortDirection
  PageResult.cs           ← PageResult<T>
  PageQuery.cs            ← the reader and the applier
  SortMap.cs              ← SortMap<T>, FilterMap<T>, FilterSpec<T>

src/api/FleetManagement/OpenApiExamples.cs   ← the worked examples
src/api/FleetManagement/OpenApiOperationFilter.cs ← attaches the examples

src/tests/FleetManagement.Tests/Common/
  PageQueryTests.cs       ← the reader and the applier, without a database

src/tests/FleetManagement.Api.Tests/Contract/
  PagedListContractTests.cs
  ErrorContractTests.cs
  OpenApiDriftTests.cs
  CrossTenantContractTests.cs
```

### Changed files

| File | Change |
|---|---|
| `Common/Errors.cs` | `InvalidField`, `BadRequest` |
| `Common/ExceptionHandling.cs` | the content type; `DbUpdateException` → 409 only for a unique violation, else 500 |
| `Contracts/Responses.cs` | the list responses become `PageResult<T>` |
| `Contracts/TripContracts.cs` | the driver list becomes `PageResult<DriverResponse>` |
| `Contracts/FleetResponses.cs` | the documents response gains the paging block |
| `Contracts/LetterTemplateContracts.cs` | the template list becomes `PageResult<LetterTemplateResponse>` |
| `Contracts/LetterRuleContracts.cs` | the rule list becomes `PageResult<LetterRuleResponse>` |
| `Contracts/LetterDispatchContracts.cs` | the letter list becomes `PageResult<LetterResponse>` |
| `Endpoints/UserEndpoints.cs` | paged, sorted, filtered |
| `Trips/TripEndpoints.cs` | the driver list paged, sorted, filtered |
| `Fleet/FleetEndpoints.cs` | the documents list paged, sorted, filtered |
| `Letters/LetterTemplateEndpoints.cs` | the template list paged, sorted, filtered |
| `Rules/LetterRuleEndpoints.cs` | the rule list paged, sorted, filtered |
| `Letters/LetterDispatchEndpoints.cs` | the letter list moves onto the shared helper |
| `Program.cs` | the operation filter is registered |
| `docs/api/openapi.yaml` | regenerated |

### The order

1. The shared helper and the list shape, with its domain tests.
2. Each endpoint moved onto the shape, one at a time, with the OpenAPI document regenerated
   after each — so a failure is local rather than a pile-up at the end.
3. The error contract changes, with the 409/500 split.
4. The examples and the operation filter.
5. The contract tests: paging, sorting, filtering, the error contract, the drift, the
   endpoint coverage, the cross-tenant audit.

## The performance requirement

*"A list endpoint responds within 200 ms at p95 on the seeded data."*

The seeded data is 80 trucks, 110 drivers and a handful of letters, so every list is small
and the requirement is not about the data volume — it is about the **plan**. A paged query
with `Skip`/`Take` over a small table is fast; a paged query that counted in memory, or
loaded the whole list to sort it, would also be fast at this volume and would not be at the
real one.

**The test.** The test measures the wall-clock time of a list request and asserts it is under
200 ms. It is measured against the wall clock, not the injected clock — the requirement is
about real elapsed time.

**The real proof is the plan, not the clock.** The test asserts the paging is applied in the
database by checking that the response's `totalCount` is larger than the page — which only
holds if the count ran in SQL and the page did too. A helper that loaded everything and
paged in memory would return the same total, so the clock test is the one that catches it.
Both are written.

## The acceptance criteria, mapped to tests

| Criterion | Test | File |
|---|---|---|
| AC21.1 — the response is paged and says the total | `every_list_endpoint_returns_a_page_and_says_the_total` | `PagedListContractTests.cs` |
| AC21.2 — the results come back in the sort order | `every_list_endpoint_sorts_on_the_columns_it_declares` | `PagedListContractTests.cs` |
| AC21.2 — an undeclared sort is refused | `an_undeclared_sort_field_is_refused_and_named` | `PagedListContractTests.cs` |
| AC21.3 — only the matching records come back | `every_list_endpoint_filters_on_the_filters_it_declares` | `PagedListContractTests.cs` |
| AC21.3 — an undeclared filter is refused | `an_undeclared_filter_is_refused_and_named` | `PagedListContractTests.cs` |
| AC21.3 — a filter cannot widen the scope | `a_filter_cannot_widen_the_tenant_scope` | `PagedListContractTests.cs` |
| AC22.1 — a missing field is 422 and names it | `a_missing_required_field_is_refused_and_named` | `ErrorContractTests.cs` |
| AC22.2 — an invalid value is 422 and names it | `an_invalid_value_is_refused_and_named` | `ErrorContractTests.cs` |
| AC22.3 — a record that does not exist is 404 | `a_record_that_does_not_exist_answers_404` | `ErrorContractTests.cs` |
| AC22.4 — a conflicting write is 409 | `a_write_that_conflicts_answers_409` | `ErrorContractTests.cs` |
| AC22.5 — no stack trace, no internal detail | `an_internal_fault_carries_no_stack_trace_and_no_internal_detail` | `ErrorContractTests.cs` |
| AC22.6 — a timestamp is shown in Dhaka time | `a_timestamp_in_a_response_is_shown_in_dhaka_time` | `ErrorContractTests.cs` |
| AC23.1 — the regenerated diff is empty | `the_committed_openapi_document_matches_the_generated_one` | `OpenApiDriftTests.cs` |
| AC23.2 — the document's location and name | `the_committed_openapi_document_is_where_the_rule_says` | `OpenApiDriftTests.cs` |
| AC23.3 — every endpoint is described | `the_openapi_document_describes_every_endpoint_the_code_exposes` | `OpenApiDriftTests.cs` |
| AC23.3 — every endpoint carries examples | `every_endpoint_in_the_openapi_document_carries_an_example` | `OpenApiDriftTests.cs` |
| AC23.3 — the examples are valid | `every_example_in_the_openapi_document_validates_against_its_schema` | `OpenApiDriftTests.cs` |
| the cross-tenant 404, everywhere | `a_record_of_another_company_answers_404_on_every_endpoint` | `CrossTenantContractTests.cs` |

## The ADR question

Is there a genuinely new decision here that ADR 0001–0010 does not cover?

**Yes, one:** the status code set. The unit brief documents `400`, `401`, `403`, `404`, `409`
and `422`, and the implementation maps every database failure to `409`. The decision to
separate the unique-violation conflict from the server's own fault — and to document `500` as
part of the set — is a decision about the API's contract that changes how a client branches on
failures. It is not covered by any existing ADR, and `PROJECT.md` does not state it.

Stage 3 writes ADR 0011 for it.

## What this design does not do

- **It does not add the trip list.** The story names it and the brief excludes it. The gap is
  recorded, not filled.
- **It does not change the tenant scope.** That belongs to unit 001 and to the data-access
  layer. This bolt audits that it still holds.
- **It does not add cursor pagination, full-text search or a hosted API portal.** The stories
  put all three out of scope.
- **It does not localise the error messages.** The story puts that out of scope.
- **It does not make the document portable to RFC 9457.** The story puts that out of scope, and
  the content-type change goes the other way — away from a content type the body does not
  honour.
