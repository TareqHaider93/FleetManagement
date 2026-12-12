---
unit: 007-dry-run-and-log
bolt: 007-dry-run-and-log
stage: model
stage_number: 1
created: '2026-12-13T00:00:00Z'
---

# Bolt 007 — Dry Run and Letter Log: Domain Model

## The problem this model solves

Bolt 006 made the dispatch. It knows every decision it made — who matched, who was
suppressed and why, who was sent — but those decisions are only visible in the response of the
request that made them. HR needs two more things:

1. **Before** a rule goes out: to see the real letters, and send nothing.
2. **After**: to read the log and answer "did driver X get the licence letter, and when".

The model is small because it adds almost nothing new. The evaluator, the cool-down guard and
the renderer are all already written and tested. What is new is a **mode**, a **trace**, and a
**filtered read**.

## The one new concept: the run mode

A rule run is either **live** or **dry**. The mode decides two things and nothing else:

| | Live | Dry |
|---|---|---|
| The transport is called | yes | **no** |
| A `Letter` row is written | yes | **no** |
| The rendered letters go | into the transport | into the response |

That is the whole difference. Everything else — the matching, the cool-down check, the
rendering — is the same code, called the same way.

### Why there is no second implementation

A dry run that had its own evaluator, its own cool-down check and its own renderer would be a
second thing to keep in step. The moment a rule's matching changed, the preview would show
something the real run would not do — and the preview is exactly what HR trusts. So the dry run
is **the same code path with a flag**, and the flag is read at the two points where the paths
actually differ.

### Why the dry run writes no letter rows

A letter row is a statement that a letter exists — it was rendered, addressed and handed to
the transport. A dry run produces no such letter. Writing the row would put a "sent" letter in
the log that nobody received, and the log is the record of what went out.

The dry run therefore leaves **no** trace in the letter table, and the cool-down is untouched
for the same reason: a dry run is not a send, so it does not move the window.

### Why the dry run still reads the cool-down

The preview has to show what the real run would do, including the letters the real run would
suppress. If the dry run ignored the cool-down, HR would see a letter queued for a driver who
was already chased last week, and would go and fix the wrong thing. So the dry run **evaluates**
the cool-down and reports the suppression — and then changes nothing.

The asymmetry is the whole point of the mode: **read the cool-down, report the suppression, do
not move the window.**

## The second new concept: the run trace

A dry run that leaves no trace is a claim; a dry run that leaves a trace is evidence. "We only
tested it" has to be an evidenced statement, not an assertion.

### The entity

```
RuleRun
  Id                 int        the identity
  ClientCompanyId    int        the tenant
  RuleId             int        the rule that was run
  Mode               RunMode    live or dry
  StartedAtUtc       DateTime   when the run began
  CompletedAtUtc     DateTime?  when it ended; null while it is still going
  MatchedCount       int        how many drivers the rule matched
  SentCount          int        how many letters went out
  SuppressedCount    int        how many the cool-down held back
  FailedCount        int        how many failed every attempt
```

### Why a trace and not a flag on the rule

A flag on the rule would say "the last run of this rule was a dry run". It would not say
**when**, **how many** drivers matched, or **what** would have been suppressed. A trace answers
all three, and it is the record HR is actually asking for: not "was it tested" but "what
happened when it was tested".

The trace is written in **both** modes. A live run is traced too — otherwise the log would
say a letter was sent with no run behind it, and a run that sent forty letters would leave
no single row to point at.

### Why `CompletedAtUtc` is nullable

A run that is still going has no end. The row is written when the run **starts**, so a run
that crashes the process leaves a row with a start and no end — which is exactly the evidence
that something went wrong. The alternative, writing the row only at the end, loses precisely
the run you most want to know about.

### What the trace does not hold

It holds no driver names, no subjects and no bodies. It is a count. The detail lives in the
letters, and the letters belong to the driver.

## The third piece: the filtered read

The log is a **read**, not a write. It reads the `Letter` table through the same tenant-scoped
data access as every other endpoint — the scope is applied in the data layer, not by a filter
in the endpoint, so a query that forgot its scope could not be written outside it.

### The filters

Three filters, and each one answers a question HR actually asks:

| Filter | The question it answers |
|---|---|
| `driverId` | "What did we send driver X, and when?" |
| `ruleId` | "What did this rule send?" |
| `status` | "Which ones were suppressed, and why?" |

### The status filter is the interesting one

The status is a closed set of five values — pending, sending, sent, suppressed, failed. The
filter accepts the API's own spelling, lower case: `sent`, `suppressed`, `failed`. A value
outside the set is a `422` naming the field, not a silently empty list: a client that typos a
status deserves to be told, not to be handed an answer that looks like "there were none".

### The pagination

The log is paged — a company's letter history grows without bound, and an unbounded list is
an endpoint that eventually times out. The paging shape is settled in bolt 008, which audits
every list at once; this bolt builds the log so that audit has something to audit.

The **ordering** is decided here, because the log's usefulness depends on it: newest first,
then by id descending. A log that returned letters in insertion order would put today's letter
last, which is the opposite of what a reader wants.

## The dry run's response

The dry run's response is the live run's response **plus the rendered text**. The counts are
the same shape — matched, sent, suppressed, failed — with one honest difference: in a dry run
"sent" is zero, because nothing was sent.

So the dry run reports the counts it can honestly report:

| Count | In a dry run | Why |
|---|---|---|
| matched | the same | the matching is the same |
| sent | **0** | nothing was sent |
| suppressed | the same | the cool-down was read, so the same letters would be held back |
| failed | **0** | the transport was never called, so nothing could fail |

And the letters carry their **subject and body**, which the live run's response does not. The
live run's letters are a list of outcomes; the dry run's letters are the text HR is about to
read.

### Why the dry run's letters carry the text and the log does not

The dry run is a **preview for one person** — the HR officer asking "does this letter read
correctly for *this* driver". They need the text, and they asked for it.

The log is a **record read over a shoulder**. A subject and a body in a list of two hundred
letters is a list of two hundred things a passer-by can read about a named driver. The log
carries the outcome and the reason, not the words.

## Ubiquitous language

| Term | Meaning |
|---|---|
| **Rule run** | One execution of a rule, live or dry |
| **Mode** | Which kind of run it is — live or dry. Two values, closed |
| **Live run** | A run that renders, records and sends |
| **Dry run** | A run that renders and reports, and sends nothing and records nothing |
| **Trace** | The `RuleRun` row — the evidence that a run happened |
| **Would send** | In a dry run, the letter that a live run would have sent |
| **Would suppress** | In a dry run, the letter a live run would have held back, with its reason |
| **The log** | The read over the letters of one company |
| **Outcome** | Where a letter ended up — sent, suppressed or failed |
| **Suppression reason** | Why a letter was not sent, recorded on the letter row |

## The domain rules

**R1** — A run has exactly one mode, and the mode is one of two values.
**R2** — A live run renders, records and sends. A dry run renders and reports.
**R3** — A dry run **never** calls the transport. The transport is not consulted, not
        configured, not reached.
**R4** — A dry run **never** writes a `Letter` row.
**R5** — A dry run **never** moves the cool-down window. The window opens only on a successful
        send, and a dry run is not a send. See ADR 0009.
**R6** — A dry run **does** evaluate the cool-down, and reports the letters a live run would
        have suppressed, with their reasons.
**R7** — A dry run's rendering is the **real** rendering: the driver's own name, the actual
        document number, the actual expiry date.
**R8** — A dry run's letters carry their subject and body. A live run's letters carry only
        their outcome.
**R9** — A run is traced in **both** modes. The trace holds the mode and the four counts.
**R10** — The trace row is written when the run **starts**, so a crashed run leaves a row with
         a start and no end.
**R11** — The trace holds no driver names, no subjects and no bodies.
**R12** — A letter's status is one of five values, and the API spells them in lower case.
**R13** — The log shows only the caller's own company's letters. The scope is applied in the
         data-access layer.
**R14** — The log is filterable by driver, by rule and by status.
**R15** — A status filter outside the closed set is a `422` naming the field.
**R16** — The log is ordered newest first, then by id descending.
**R17** — The log carries no subject and no body. The sent text is the driver's business.
**R18** — A suppressed letter carries the reason it was suppressed. A log entry with no reason
         is an unanswered question.
**R19** — The log reads the stored text. It never re-renders a letter from the current
         template, because the template may have changed since the letter went out.
**R20** — A run over fifty drivers completes within two seconds, in either mode.

## The aggregate

```
Rule (aggregate root)
  └── Letter (entity)
        └── LetterDeliveryAttempt (entity)

RuleRun (aggregate root)
  └── nothing — it is the trace, and it holds counts
```

The `RuleRun` is its own small aggregate. It does not own the letters a run produced, because
a letter outlives its run: the letter is the record of a letter, and it stays even if the run
that made it is only a trace.

## The domain services

The bolt adds no new decision logic. The two decisions it depends on already exist and are
already tested:

| Service | Decision | Where |
|---|---|---|
| `RuleEvaluator` | which drivers the rule matches | bolt 006 |
| `CoolDownGuard` | whether the letter is due or inside its window | bolt 006 |
| `LetterRenderer` | the text, with the driver's details in it | bolt 004 |

What is new is the **mode**, and the mode is a parameter, not a service.

## The repository interface

```csharp
public interface ILetterRunRepository
{
    Task<RuleRun> StartAsync(TenantScope scope, int ruleId, RunMode mode, DateTime startedAtUtc, CancellationToken cancellationToken);

    Task CompleteAsync(TenantScope scope, int runId, LetterRunCounts counts, DateTime completedAtUtc, CancellationToken cancellationToken);
}
```

Two methods, because the trace has exactly two moments: it starts, and it ends. The repository
is written against the scope, so a trace can never be written for another company by
accident.

The letter log does **not** need a repository interface. It reads through the scoped query
extensions, like every other read in the system — the scope is in the query, not in a
hand-written filter that could be forgotten.

## What the model settles

1. **The dry run is a mode, not a second implementation.** The flag is read at two points: the
   transport call and the letter write.
2. **A dry run sends nothing, records nothing, and moves nothing.** Three "not"s, and the
   third one — the cool-down — is the one that needed ADR 0009 to say.
3. **A dry run reads the cool-down anyway**, and reports what it would have suppressed.
4. **The trace is written at the start**, so a crashed run is visible.
5. **The trace holds counts, not content.**
6. **The dry run's letters carry the text; the log's do not.** One is a preview for the person
   who asked; the other is a record read over a shoulder.
7. **The log reads the stored text and never re-renders it.**
8. **The log is scoped in the data layer**, and filterable by driver, rule and status, with an
   invalid status refused rather than silently ignored.

## What the model does not settle

- **The paging shape.** Settled in bolt 008, which audits every list at once.
- **The transport for a live run.** The console transport is the development default; a real
  SMTP transport is one class and one registration away, and the seam is already there.
- **Whether the trace is ever purged.** It is not, and it should not be: it is the record.
