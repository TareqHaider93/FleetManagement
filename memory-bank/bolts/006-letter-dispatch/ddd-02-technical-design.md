---
bolt: 006-letter-dispatch
stage: design
stage_number: 2
created: '2026-12-13T00:00:00Z'
---

# Bolt 006 — Letter Dispatch: Technical Design

## Architecture pattern

The bolt follows the pattern the earlier bolts established: **the decision is pure, the
orchestration is a service, the endpoint maps routes.**

| Layer | Type | Holds |
|---|---|---|
| Domain | `Letter`, `LetterDeliveryAttempt`, `LetterStatus`, `DeliveryOutcome` | The entities and their states. |
| Domain (pure) | `RuleEvaluator`, `CoolDownGuard`, `LetterPlaceholders` | The decisions. No database, no clock, no I/O. |
| Application | `LetterDispatchService` | The orchestration and the transaction. |
| Application (port) | `IMailer`, `MailMessage`, `MailResult` | The transport seam. |
| Adapter | `ConsoleMailer` | The development transport. |
| Presentation | `LetterDispatchEndpoints` | Routes and response shaping only. |

The rule from the earlier bolts holds: **an endpoint never touches the database and never
decides anything.** The scope comes from the token, the decisions come from the pure services,
and the writes come from the application service.

## Layer structure

```text
src/api/FleetManagement/
  Domain/Letters/
    Letter.cs                  ← the entity
    LetterDeliveryAttempt.cs   ← the entity
    LetterStatus.cs            ← the enumeration
    DeliveryOutcome.cs         ← the enumeration
  Letters/
    IMailer.cs                 ← the transport seam, with MailMessage and MailResult
    ConsoleMailer.cs           ← the development transport
    RuleEvaluator.cs           ← pure: which drivers a rule matches
    CoolDownGuard.cs           ← pure: inside the window or not
    LetterPlaceholders.cs      ← pure: the known placeholder names and the values
    LetterDispatchService.cs   ← the orchestration
    LetterDispatchEndpoints.cs ← the routes
  Contracts/
    LetterDispatchContracts.cs ← request and response DTOs
  Data/Configurations/
    LetterConfiguration.cs
    LetterDeliveryAttemptConfiguration.cs
```

## The transport seam

```csharp
public sealed record MailMessage
{
    public required int LetterId { get; init; }
    public required string RecipientName { get; init; }
    public required string RecipientAddress { get; init; }
    public required string Subject { get; init; }
    public required string Body { get; init; }
    public required PreferredLanguage Language { get; init; }
}

public sealed record MailResult
{
    public required bool Succeeded { get; init; }
    public string? ErrorMessage { get; init; }

    public static MailResult Success() => new() { Succeeded = true };
    public static MailResult Failure(string error) => new() { Succeeded = false, ErrorMessage = error };
}

public interface IMailer
{
    Task<MailResult> SendAsync(MailMessage message, CancellationToken cancellationToken);
}
```

**The console transport writes nothing personal.** It logs the letter id, the language and the
outcome — not the recipient, not the subject, not the body. The console is a development
convenience, and a developer who pastes a console into a ticket should not paste a driver's name
into it.

The transport is registered as `IMailer` → `ConsoleMailer`, and the test project replaces it
with one that can be told to fail on demand.

## The pure services

### `RuleEvaluator`

```csharp
public static class RuleEvaluator
{
    public static IReadOnlyList<DriverMatch> Match(
        LetterRule rule,
        IReadOnlyList<Driver> drivers,
        IReadOnlyList<Truck> trucks,
        IReadOnlyList<TruckDocument> documents,
        DateOnly dhakaToday);
}
```

`DriverMatch` carries the driver, the truck and the document that triggered the match — the
letter needs all three, and the document supplies the placeholder values.

The evaluator is pure. The date is passed in, so the midnight boundary is testable at a fixed
instant without a frozen clock and without a database.

### `CoolDownGuard`

```csharp
public static class CoolDownGuard
{
    public static CoolDownDecision Check(
        int coolDownDays,
        DateTime? lastSuccessfulSendUtc,
        DateTime nowUtc);
}
```

`CoolDownDecision` is either "send" or "suppress, with this reason". Pure, and therefore
testable without a fixture — which is where most of the cool-down's cases live.

### `LetterPlaceholders`

```csharp
public static class LetterPlaceholders
{
    public static IReadOnlySet<string> Known { get; }
    public static IReadOnlyDictionary<string, string> ValuesFor(
        Driver driver, Truck truck, TruckDocument document);
}
```

The known names are a closed set: `DriverName`, `PlateNumber`, `DocumentNumber`, `ExpiryDate`.
The renderer needs the two arguments separately — the known names and the values — because a
known name with no value renders as an empty string while an unknown name is left as written.
That is ADR 0007's decision, and this bolt is its first real caller.

`ExpiryDate` is formatted as an ISO date (`yyyy-MM-dd`) in Dhaka time, so the letter says the
same day the system judges.

## The API design

### `POST /api/v1/letter-rules/{ruleId}/run`

Runs a rule. HR-only.

**Request** — optional body:

```json
{
  "dryRun": false
}
```

The `dryRun` flag is **not** in this bolt. Unit 007 owns it, and the flag is added there. This
bolt's endpoint takes no body.

**Response** — `200 OK`:

```json
{
  "ruleId": 1,
  "matchedDrivers": 2,
  "sent": 1,
  "suppressed": 1,
  "failed": 0,
  "letters": [
    {
      "id": 12,
      "driverId": 1,
      "driverName": "Rahim Uddin",
      "templateId": 1,
      "language": "en",
      "status": "sent",
      "suppressionReason": null,
      "sentAtUtc": "2026-12-13T06:00:00Z"
    }
  ]
}
```

**Failures**:

| Situation | Status | Body |
|---|---|---|
| No token | 401 | the error shape |
| Not an HR officer | 403 | the error shape |
| The rule is not in the caller's company, or does not exist | **404** | the error shape — never 403, so the response cannot reveal that the rule exists elsewhere |
| The rule is not active | 409 | the error shape, naming `status` |

A rule that is a draft cannot be run, and a retired rule cannot be run. Both answer `409`,
because the rule exists and the caller may see it; the state is what is wrong.

A run that matches no drivers is a **`200` with zero letters**, not an error. "Nothing is due" is
a normal answer to "run this rule", and an operator pressing the button should not be told
something went wrong.

### `GET /api/v1/letters`

The sent letters and the suppressions of the caller's own company. This is the letter log the
unit brief names, and it exists here because the dispatch writes the rows it reads. Unit 007
adds the filtering and unit 008 adds the paging; this bolt's list is the whole set, ordered by
id, so the endpoint exists and the contract is stable before the two later bolts refine it.

**Response** — `200 OK`:

```json
{
  "letters": [
    {
      "id": 12,
      "driverId": 1,
      "ruleId": 1,
      "templateId": 1,
      "language": "en",
      "status": "sent",
      "suppressionReason": null,
      "sentAtUtc": "2026-12-13T06:00:00Z",
      "createdAtUtc": "2026-12-13T06:00:00Z"
    }
  ]
}
```

The response carries **no subject and no body**. The letter log is read over a shoulder, and a
letter's text is the driver's business. Unit 007 decides whether the log can show the text; this
bolt does not put it there.

## The data model

### `Letters`

| Column | Type | Notes |
|---|---|---|
| `Id` | `int` | Identity. |
| `ClientCompanyId` | `int` | The tenant. Indexed. |
| `DriverId` | `int` | |
| `RuleId` | `int` | |
| `TemplateId` | `int` | |
| `Language` | `int` | The `PreferredLanguage` ordinal. |
| `Subject` | `nvarchar(max)` | The rendered subject. |
| `Body` | `nvarchar(max)` | The rendered body. |
| `Status` | `int` | The `LetterStatus` ordinal. |
| `SuppressionReason` | `nvarchar(max)` | Null unless suppressed. |
| `SentAtUtc` | `datetime2` | Null until a send succeeds. |
| `CreatedAtUtc` | `datetime2` | |

### `LetterDeliveryAttempts`

| Column | Type | Notes |
|---|---|---|
| `Id` | `int` | Identity. |
| `LetterId` | `int` | The foreign key. `Cascade` on delete — an attempt has no meaning without its letter. |
| `AttemptNumber` | `int` | 1, 2, 3. |
| `StartedAtUtc` | `datetime2` | |
| `CompletedAtUtc` | `datetime2` | Null while in flight. |
| `Outcome` | `int` | The `DeliveryOutcome` ordinal. |
| `ErrorMessage` | `nvarchar(max)` | Null unless failed. |

### The indexes

| Index | Columns | Filter | Why |
|---|---|---|---|
| `IX_Letters_Company_CoolDown` | `(ClientCompanyId, DriverId, RuleId, TemplateId, Language)` | `Status = 1` (sent) | **The cool-down query.** One indexed lookup per matched driver. |
| `IX_Letters_Company_Created` | `(ClientCompanyId, CreatedAtUtc)` | — | The log's ordering. |
| `IX_LetterDeliveryAttempts_Letter` | `(LetterId, AttemptNumber)` | — | The attempt history of one letter. |
| `UX_LetterDeliveryAttempts_Letter_Number` | `(LetterId, AttemptNumber)` | — | Unique. One row per attempt number, so a retry cannot write attempt 1 twice. |

The cool-down index is filtered to the **sent** rows, on the ordinal of `LetterStatus.Sent`.
A filter written against the wrong ordinal would match nothing, and the cool-down would then
never suppress anything — silently, and in the direction of sending too many letters. The
mitigation is a test that asserts the *suppression*, not the index's existence, exactly as the
rule bolt proved its own filtered index.

The attempt-number unique index is the same idea as the trip's idempotency index: the guarantee
is in the database, so a retry that races itself cannot write two rows claiming to be attempt 1.

## The orchestration

`LetterDispatchService.RunAsync(scope, ruleId, ct)`:

1. **Load the rule in scope.** Not found → `404`.
2. **Check the rule is active.** Not active → `409`.
3. **Load the template** the rule points at, in scope.
4. **Load the company's drivers, their trucks and the trucks' active documents** — three
   queries, one each, not one per driver. The evaluator needs them all to compare.
5. **Evaluate.** The pure evaluator returns the matching drivers.
6. **For each match, in order:**
   a. Build the **cool-down key** — (company, driver, rule, template, language).
   b. **Check the cool-down.** One indexed query for the last successful send of that key.
   c. If inside the window → **record a suppressed letter** with its reason, and continue.
   d. Else → **render** the letter in the driver's own language.
   e. **Record the letter** as pending, and save.
   f. **Send**, with the retry loop (below).
   g. **Update the letter** to sent or failed, and save.
7. **Return the summary.**

### The retry loop

```csharp
for (var attempt = 1; attempt <= MaxAttempts; attempt++)
{
    var row = new LetterDeliveryAttempt { LetterId = letter.Id, AttemptNumber = attempt, StartedAtUtc = now };
    db.LetterDeliveryAttempts.Add(row);
    await db.SaveChangesAsync(ct);          // the attempt row exists before the transport is called

    var result = await TrySendAsync(message, ct);

    row.CompletedAtUtc = clock.UtcNow;
    row.Outcome = result.Succeeded ? DeliveryOutcome.Succeeded : DeliveryOutcome.Failed;
    row.ErrorMessage = result.ErrorMessage;
    await db.SaveChangesAsync(ct);

    if (result.Succeeded) { letter.Status = LetterStatus.Sent; letter.SentAtUtc = row.CompletedAtUtc; return; }

    if (attempt < MaxAttempts) { await Task.Delay(backoff, ct); }
}
letter.Status = LetterStatus.Failed;
```

Three properties of this loop matter.

**The attempt row is written before the transport is called.** An attempt that crashes the
process is still visible as a started-but-not-completed attempt, so "we never tried" and "we
tried and the process died" are different facts.

**No transaction is held across the transport call or across the backoff.** Each save is its
own short write. A transaction held across a sleep is a transaction held across a slow external
call, which is how a connection pool runs out. The unit brief names this as a non-functional
requirement, and it is a design constraint rather than a hope.

**The transport's exception is caught and recorded as a failed attempt.** The transport is
outside the application's control; an exception from it is a failed send, not a crash. The
retry continues.

**The backoff is injectable.** The tests must not actually sleep for seconds. A
`IDelayProvider` seam — or, simpler, an `IBackoffStrategy` that returns the delay — lets the
test drive the retry instantly. The delay is real in production and zero in the test, and the
production path is the one that reads the clock.

### The backoff

Three attempts, with the delay between them doubling: 1 second, then 2 seconds. The total wait
is three seconds, which is inside the request's patience and short enough that a transient
outage recovers inside the same run.

## The cool-down query

```csharp
var lastSend = await db.Letters
    .Where(letter => letter.ClientCompanyId == key.ClientCompanyId
        && letter.DriverId == key.DriverId
        && letter.RuleId == key.RuleId
        && letter.TemplateId == key.TemplateId
        && letter.Language == key.Language
        && letter.Status == LetterStatus.Sent)
    .OrderByDescending(letter => letter.SentAtUtc)
    .Select(letter => letter.SentAtUtc)
    .FirstOrDefaultAsync(ct);
```

One query per matched driver, over the filtered index. Not one per driver per candidate letter,
and not one that loads the whole company's letters and filters in memory.

The `Status == Sent` filter is what makes a failed send consume nothing: a failed letter has no
`SentAtUtc` and is not `Sent`, so it is invisible to this query.

## The performance requirement

**A run over 50 drivers completes within 2 seconds.** The design reaches it:

- The drivers, trucks and documents are loaded in three queries, not one per driver.
- The cool-down is one indexed query per **matched** driver — and only matched drivers reach
  it.
- The rendering is pure and in-process.
- The transport is the console in development, which is a write to the log.

The retry path is the only slow part, and it is slow only when the transport is failing — which
is when the run should be slow, because it is doing three attempts per letter.

## Security

| Concern | How it is handled |
|---|---|
| Tenant scope | The scope comes from the token. Every read and write is scoped in the data-access layer. Another company's rule is a `404`. |
| Roles | Running a rule is HR-only. Reading the letters is HR, operations director and fleet manager. |
| Personal data in the logs | Never. The log carries the letter id, the rule id, the driver id, the language and the outcome — no name, no phone number, no subject, no body. |
| Personal data in the response | The run response carries the driver's **name**, because HR is about to see a list of people they are writing to. The list response carries no text and no name. |
| The transport | Holds the recipient's address, because a letter cannot be delivered without one. The address never reaches a log. |

## Error handling

| Situation | Status | Field |
|---|---|---|
| The rule does not exist, or is another company's | 404 | `ruleId` |
| The rule is a draft or retired | 409 | `status` |
| The rule's template has gone | 422 | `templateId` |
| The transport failed every attempt | **200** | — the letter is recorded as `failed` in the summary. A failed send is a business outcome, not a request failure: the other letters in the run went out. |

The last row is the interesting one. A run where one letter failed and forty succeeded is a
**successful run with one failure in it**. Answering `500` would tell HR that nothing was sent,
which is the worst possible lie.

## Non-functional requirements

| Requirement | How it is met |
|---|---|
| 50 drivers in 2 seconds | Three bulk queries and one indexed cool-down query per matched driver. |
| One indexed query per matched driver | The cool-down query is a single `WHERE` over the filtered index. |
| No transaction held across the backoff | Each write is its own short transaction. The transport call happens outside any transaction. |
| No personal data in the logs | The log statements name identifiers and outcomes only. |
| Coverage above 80% on the API project | The pure services are covered by the domain test project without a host; the endpoint is covered by the API test project. |

## The migration and the seed

**The migration** `AddLetterDispatch` creates the two tables, the four indexes and the foreign
keys:

- `FK_LetterDeliveryAttempts_Letters_LetterId`, `Cascade` on delete — an attempt has no
  meaning without its letter.
- `FK_Letters_LetterRules_LetterRuleId`, `Restrict` on delete — a rule that has sent letters is
  retired, not deleted.
- `FK_Letters_LetterTemplates_LetterTemplateId`, `Restrict` on delete — the same.

**The seed** carries three letters, one in each of the states that matter:

| Id | Company | Driver | Rule | Language | Status | Note |
|---|---|---|---|---|---|---|
| 1 | Acme | 1 | 1 | `en` | sent | The cool-down window is open. |
| 2 | Acme | 2 | 1 | `bn` | suppressed | A Bangla letter suppressed by the English letter's window? No — the language is part of the key, so this one is suppressed by an earlier Bangla send. |
| 3 | Acme | 1 | 1 | `en` | failed | Two attempts, both failed. The cool-down is untouched. |

Letter 3 is the important one: it is a **failed** letter with a `SentAtUtc` of null, in the
same company, for the same driver, as letter 1. A driver running the rule again is still due
the letter, and the seed makes that visible in the running system.

The attempts are seeded alongside: letter 1 has one succeeded attempt; letter 3 has two failed
attempts.

## External dependencies

| Dependency | Kind | Risk |
|---|---|---|
| The mail transport | In-process, behind `IMailer` | **None** for the demonstration — the console transport needs no service. The risk is entirely in the seam. |
| The clock | In-process, `IClock` | None. |
| The delay between retries | In-process, behind the backoff seam | None. |

Nothing in this bolt reaches the network. That is the point of the seams: the two things that
would be slow and unreliable in production — the mail server and the wait — are both behind
interfaces the test replaces.

## What this bolt does not build

- **The dry run** — unit 007. It is this pipeline with the transport call removed, and it
  arrives as a flag on the run request plus a `DryRun` field on the letter.
- **The letter log's filtering** — unit 007. This bolt's list returns the whole set.
- **Paging, sorting and filtering** — unit 008.
- **SMTP** — the transport is an interface. A real transport is one class and one registration.
