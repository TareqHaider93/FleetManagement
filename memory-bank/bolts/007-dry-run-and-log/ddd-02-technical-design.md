---
unit: 007-dry-run-and-log
bolt: 007-dry-run-and-log
stage: design
stage_number: 2
created: '2026-12-13T00:00:00Z'
---

# Bolt 007 — Dry Run and Letter Log: Technical Design

## The architecture pattern

The bolt adds no new architectural pattern. It reuses what the project already established:

| Concern | How it is done here | Established by |
|---|---|---|
| Endpoints | minimal API groups, routes only, no business logic | bolt 001 |
| Tenant scope | a scoped query extension applied in the data-access layer | bolt 001, ADR 0005 |
| Time | an injected `IClock`; nothing calls `DateTime.UtcNow` | bolt 002 |
| Rules as data | a whitelisted condition object, compared and never interpreted | bolt 005 |
| Templates as text | a literal scan for `{{name}}`, no interpreter | bolt 004, ADR 0007 |
| The transport | the `IMailer` seam | bolt 006 |
| The wait | the `IDelayProvider` seam | bolt 006 |

The one new thing is the **mode**, and it is a parameter rather than a pattern.

## The layer structure

```text
src/api/FleetManagement/
  Domain/Letters/
    RuleRun.cs                     ← NEW — the trace entity
    RunMode.cs                     ← NEW — live or dry, a closed set
  Letters/
    LetterDispatchService.cs       ← CHANGED — the mode parameter, the trace writes
    LetterDispatchEndpoints.cs     ← CHANGED — the mode query parameter, the log's filters
  Contracts/
    LetterDispatchContracts.cs     ← CHANGED — the dry run's response, the log's filters
  Data/
    FleetDbContext.cs              ← CHANGED — the RuleRuns set
    Configurations/
      RuleRunConfiguration.cs       ← NEW
    Migrations/
      2026xxxxxx_AddRuleRuns.cs    ← NEW — generated, not hand-written
```

Nothing moves. The new entity goes beside `Letter` in `Domain/Letters/`, because a rule run
is about letters.

## The API design

### The dry run — the same route, a mode

```http
POST /api/v1/letter-rules/{ruleId:int}/run?mode=dry
```

The mode is a **query parameter** on the existing route, not a new route. The reasons:

- It is the same operation with a different intent, and the intent belongs in the request.
- The path says *what* is being run; the mode says *how*. A second path would say the same
  thing twice.
- The OpenAPI document then carries one operation with one parameter, rather than two
  operations that drift apart.

The default is `live`. An unknown value is a `422` naming the parameter, not a silently live
run: a client that typos `mode=diry` has asked for something that does not exist, and
answering with a live run would send letters it did not mean to send.

### The letter log — filters on the existing route

```http
GET /api/v1/letters?driverId=3&ruleId=1&status=suppressed&page=1&pageSize=20
```

Every filter is optional. They compose with AND.

| Parameter | Type | Answers |
|---|---|---|
| `driverId` | int | what did we send this driver? |
| `ruleId` | int | what did this rule send? |
| `status` | string | which ones were suppressed, and why? |
| `page` | int | which page |
| `pageSize` | int | how many per page |

### The responses

The dry run's response is the live run's response **plus the text**:

```json
{
  "ruleId": 1,
  "mode": "dry",
  "matchedDrivers": 12,
  "sent": 0,
  "suppressed": 3,
  "failed": 0,
  "letters": [
    {
      "driverId": 3,
      "driverName": "Rahim Uddin",
      "templateId": 1,
      "language": "bn",
      "status": "wouldSend",
      "subject": "লাইসেন্স ২০২৬-১২-২২ তারিখে মেয়াদ শেষ হবে",
      "body": "প্রিয় রহিম উদ্দিন, ...",
      "sentAtUtc": null,
      "suppressionReason": null
    },
    {
      "driverId": 7,
      "driverName": "Karim Mia",
      "templateId": 1,
      "language": "en",
      "status": "wouldSuppress",
      "subject": null,
      "body": null,
      "sentAtUtc": null,
      "suppressionReason": "The same letter was sent on 2026-12-08 and the cool-down of 30 day(s) has not passed."
    }
  ]
}
```

The live run's response keeps its shape, and gains `mode: "live"`.

### The dry run's status vocabulary

The dry run's letters carry one of two statuses, and they are **not** the `LetterStatus` values
— because no letter exists:

| Status | Meaning |
|---|---|
| `wouldSend` | a live run would have sent this letter |
| `wouldSuppress` | a live run would have held this letter back, and the reason is given |

This is a deliberate second vocabulary, and it is the right one. Reusing `sent` for a letter
that was not sent would be a lie in the field name. Reusing `suppressed` would suggest the
letter existed and was held back, when in fact nothing was ever recorded. `wouldSend` and
`wouldSuppress` are honest about the fact that **no letter row exists**.

The suppressed reason is the same text the live run would record, because it is the same
decision from the same guard.

### The log's response

```json
{
  "letters": [
    {
      "id": 42,
      "driverId": 3,
      "ruleId": 1,
      "templateId": 1,
      "language": "bn",
      "status": "sent",
      "suppressionReason": null,
      "sentAtUtc": "2026-12-10T04:15:22Z",
      "createdAtUtc": "2026-12-10T04:15:20Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 57
}
```

The log carries no subject and no body, and no driver name — a log is read over a shoulder.

## The data model

### The new table

```sql
CREATE TABLE RuleRuns (
    Id              int            NOT NULL IDENTITY,
    ClientCompanyId int            NOT NULL,
    RuleId          int            NOT NULL,
    Mode            int            NOT NULL,
    StartedAtUtc    datetime2      NOT NULL,
    CompletedAtUtc  datetime2      NULL,
    MatchedCount    int            NOT NULL,
    SentCount       int            NOT NULL,
    SuppressedCount int            NOT NULL,
    FailedCount     int            NOT NULL,
    CONSTRAINT PK_RuleRuns PRIMARY KEY (Id),
    CONSTRAINT FK_RuleRuns_ClientCompanies FOREIGN KEY (ClientCompanyId)
        REFERENCES ClientCompanies (Id),
    CONSTRAINT FK_RuleRuns_LetterRules FOREIGN KEY (RuleId)
        REFERENCES LetterRules (Id) ON DELETE RESTRICT
);
```

`Mode` is stored as an **integer** — the ordinal — like every other enum in the schema. The
naming is consistent with the rest of the project, and the ordinal is faithful because the set
can never hold a value outside it.

`CompletedAtUtc` is nullable, and `RuleId` is `RESTRICT` on delete: a rule that has been run
is evidence, and the evidence is not deleted with the rule. This is the same reasoning as the
letter's own foreign keys.

### The indexes

```sql
-- The log's own read: one company's letters, newest first.
CREATE INDEX IX_RuleRuns_Company_Started
    ON RuleRuns (ClientCompanyId, StartedAtUtc DESC);

-- The trace of one rule, newest first.
CREATE INDEX IX_RuleRuns_Company_Rule
    ON RuleRuns (ClientCompanyId, RuleId, StartedAtUtc DESC);
```

Two indexes, because there are two questions. The first is "what has this company done" —
the log's read. The second is "what has this rule done" — the trace of one policy, which is
what an HR officer asks when a driver disputes a letter.

The **letters** table already has `IX_Letters_Company_Created` on `(ClientCompanyId,
CreatedAtUtc)`, which is the log's ordering. The log's filters narrow the result set, so the
ordering index does the sorting and the filter is applied on the rows that survive.

### Why no index on the letter's filters

The log filters by `driverId`, `ruleId` and `status`. An index on each of them, plus the
company, would be three more indexes to maintain on every send, for a table that is written
far less often than it is read in the bulk case. The company's letters are the small set —
three companies, and the log is scoped to one of them — so the existing index finds the rows
and the filters narrow them in memory.

This is a deliberate choice, and the one that would change first if the log grew. A company
with a hundred thousand letters would want `(ClientCompanyId, DriverId)` as well. Recording
the reasoning is the point; the index can be added when the measurement says so.

## The orchestration

The dry run is the **same method** with a mode parameter. The shape:

```csharp
public async Task<LetterRunResult> RunAsync(
    TenantScope scope,
    int ruleId,
    RunMode mode,
    CancellationToken cancellationToken)
{
    // 1. Read the rule in scope. A rule of another company is a 404, before anything else.
    // 2. A rule that is not active is a 409.
    // 3. Read the template in scope. A missing template is a 422.
    // 4. Load the drivers, the trucks and the documents.
    // 5. Match. The same evaluator, the same Dhaka date.

    // 6. Write the trace row. Both modes.
    var run = await StartTraceAsync(scope, ruleId, mode);

    // 7. For each match:
    //      a. Read the cool-down. The same guard, the same decision.
    //      b. A dry run stops here — it reports what would happen and writes nothing.
    //      c. A live run renders, writes the letter and sends it.

    // 8. Complete the trace with the counts.
}
```

The branch is at **step 7b**, and it is the only branch. The evaluator, the guard and the
renderer are called identically in both modes.

### The cool-down in a dry run

The guard is called with the same arguments as a live run. The **last successful send** is read
from the same query, and the same `Suppressed` decision comes back. The dry run reports it and
moves on.

Nothing writes. The letter row is not created, the send time is not set, and the
`LastSuccessfulSendAsync` query is a read like any other.

### The transport in a dry run

`TrySendAsync` is **never reached**. The branch at 7b returns before it. The transport is not
called, not disabled, not stubbed — it is simply not on the path. The test that proves it
asserts the transport's call count is zero.

## The trace writes

Two writes, both short transactions:

```csharp
// At the start.
db.RuleRuns.Add(new RuleRun { ... });
await db.SaveChangesAsync();

// At the end.
run.CompletedAtUtc = clock.UtcNow;
run.MatchedCount = matched;
run.SentCount = sent;
run.SuppressedCount = suppressed;
run.FailedCount = failed;
await db.SaveChangesAsync();
```

No transaction is held across the run. A run over fifty drivers may take a second or two, and
a transaction held across that is a transaction held across a stall. The trace's two writes are
the recovery path: a row with a start and no end is a run that did not finish.

### What is written for a dry run

| Field | Dry run |
|---|---|
| `Mode` | `dry` |
| `MatchedCount` | the number of drivers the rule matched |
| `SentCount` | **0** — nothing was sent |
| `SuppressedCount` | the number the cool-down would have held back |
| `FailedCount` | **0** — the transport was never called |

The counts are honest. A dry run's `SentCount` is zero because it is zero, not because the
transport failed — and `FailedCount` is zero for the same reason.

## The security

| Concern | How it is handled |
|---|---|
| Tenant scope | applied in the data-access layer, on every read and write |
| The rule | read in scope, so another company's rule is a `404` |
| The trace | written with the scope, so a trace cannot be written for another company |
| Who may run a rule | HR officer, as the live run already requires |
| Who may read the log | HR officer, operations director, fleet manager |
| A cross-tenant read | `404`, never `403` — the response must not reveal that the record exists |
| The log's content | no subject, no body, no driver name, no phone number |
| The dry run's content | the subject and the body, because the requester asked to read them |

The last row is the one worth stating twice: **the dry run returns a letter's text and the log
does not**, and that is a deliberate asymmetry, not an oversight. The dry run's text goes to
the person who asked for a preview. The log is a list of two hundred lines that a passer-by
can read over a shoulder.

## The error handling

| Situation | Status | Body |
|---|---|---|
| No or bad token | `401` | the error contract |
| The caller's role does not allow it | `403` | the error contract |
| A rule of another company, or none | `404` | the error contract — never `403` |
| A rule that is not active | `409` | naming the field `status` |
| A template that does not exist | `422` | naming the field `templateId` |
| An unknown `mode` | `422` | naming the field `mode` |
| An unknown `status` filter | `422` | naming the field `status` |
| A bad `page` or `pageSize` | `422` | naming the field |

A run where one letter failed is a **successful run** — `200` with a summary, as bolt 006
established. Answering `500` would tell HR that nothing was sent.

## The non-functional requirements

| Requirement | How it is met |
|---|---|
| A run over fifty drivers completes within two seconds | the run is a query plus a render per match; the fifty-driver test measures the wall clock |
| The log's query is indexed | `IX_Letters_Company_Created` carries the scope and the ordering |
| The trace's query is indexed | two new indexes, one for the company's runs and one for a rule's runs |
| No personal data in the logs | the trace holds counts; the dispatch's log lines carry identifiers only |
| No letter body in the logs | the log lines carry ids and statuses, never the text |
| The clock is injected | the trace's timestamps come from `IClock` |
| Timestamps are stored in UTC | every column is UTC; the display converts to Dhaka |

## The external dependencies

None new. The dry run needs no transport at all — which is the point.

## The migration and the seed

### The migration

One migration, `AddRuleRuns`, creating the table and its two indexes. It is **generated**, not
hand-written, so it cannot describe a different table from the model.

The letters table is untouched. The dry run writes no letter rows, so no column is added for
"was this a dry run" — a letter that exists was sent.

### The seed

The seed gains two rule runs, one per mode:

| Id | Company | Rule | Mode | Matched | Sent | Suppressed |
|---|---|---|---|---|---|---|
| 1 | Acme | 1 | live | 3 | 2 | 1 |
| 2 | Acme | 1 | dry | 3 | 0 | 1 |

Run 2 is the point of the seed: **the same rule, the same counts, and nothing sent.** HR can
see in the running system that a dry run was traced and did not send.

The seed's existing three letters are unchanged. The failed letter still has no send time, so
the cool-down is still untouched by it.

## The test plan

### The acceptance criteria

| Criterion | Test |
|---|---|
| AC19.1 | `a_dry_run_returns_the_rendered_letters` |
| AC19.2 | `a_dry_run_sends_nothing` |
| AC19.3 | `a_dry_run_is_recorded_in_the_log` |
| AC20.1 | `the_log_shows_sent_and_suppressed_letters` |
| AC20.2 | `the_log_is_paged` |
| AC20.3 | `the_log_is_filtered_by_driver_rule_and_outcome` |

### The behavioural tests

- `a_dry_run_does_not_consume_the_cool_down` — the window is where it was.
- `a_dry_run_shows_the_letters_the_cool_down_would_suppress` — the preview is not a lie.
- `a_dry_run_renders_the_real_driver_details` — the letter carries the driver's own name.
- `a_dry_run_over_fifty_drivers_completes_within_two_seconds` — the performance requirement.
- `an_unknown_mode_is_refused_and_named` — a typo does not send letters.
- `the_log_does_not_show_another_companys_letters` — the scope.
- `a_suppressed_letter_in_the_log_carries_its_reason` — no reason is an unanswered question.
- `the_log_does_not_carry_the_letter_text` — the log is read over a shoulder.
- `a_live_run_is_still_traced` — both modes write a trace.

### The domain tests

The bolt adds no new decision logic, so the domain test project gains little. What is worth
testing without a database:

- The `RunMode` parsing — the two values and the refusal of an unknown one.
- The dry run's status vocabulary — `wouldSend` and `wouldSuppress`, and that neither is a
  `LetterStatus`.

That is enough to justify the unit project here; the rest of the bolt is integration.
