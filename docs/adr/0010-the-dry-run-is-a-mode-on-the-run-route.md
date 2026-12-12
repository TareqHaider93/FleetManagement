# ADR 0010 — The dry run is a mode on the run route, and it gets its own status vocabulary

**Status:** Accepted

## Context

Bolt 006 made the dispatch: a rule run matches drivers, renders a letter per driver, writes a
`Letter` row and hands it to the transport. Bolt 007 adds the two things HR asked for around it
— a preview before it goes out, and a record of what went out.

Three questions have to be settled together, because they are the same decision seen from three
sides:

1. **What is the dry run's HTTP shape?** `PROJECT.md` O3 says
   `POST /letter-rules/{id}/dry-run` — a separate path. The design settled on a
   `mode` **query parameter** on the existing run route: `POST /letter-rules/{id}/run?mode=dry`.
2. **What does a dry run write?** The domain model says it writes no `Letter` row, because a
   letter row is a statement that a letter exists — it was rendered, addressed and handed to the
   transport. A dry run produces no such letter.
3. **What status does a dry-run letter carry?** If it writes no letter row, then the letters in
   its response cannot carry `LetterStatus` values. A dry run's letter was never sent and never
   suppressed — it *would* be sent, or it *would* be suppressed.

These are not three small decisions. They are one decision about **what a dry run is**, and the
wrong answer to any of them produces the same failure: a system where the preview and the real
run can disagree, and where the log cannot tell the truth about what went out.

The stakes are asymmetric in a way worth stating. A live run that goes wrong sends letters nobody
read, or swallows warnings nobody received. A dry run that goes wrong is worse in one specific
way: **HR trusts it.** The whole point of the preview is that a human reads the letters it
returns and decides whether to send them. If the preview shows a letter the real run would not
send, or hides a letter the real run would send, then the human's decision was made on false
information, and the system has quietly taken the decision away from them.

That is the risk this ADR is about. Everything else follows from closing it.

### The one thing the dry run must not do

The cool-down. A letter is suppressed when the same letter went out recently. A dry run has to
answer that question — "would this driver get a letter today?" — because a preview that ignores
the cool-down is a lie: HR sees a letter queued for a driver who was already chased last week,
goes and fixes the wrong thing, and the real run then suppresses it.

But the preview must not *move* the window. A dry run is not a send, and a preview that consumed
the cool-down would silently disable the next real run — the driver would be due, the preview
would show them due, and then the real run would suppress them because the preview got there
first. That failure is invisible: every response looks correct, and the letter simply never
goes out.

So the asymmetry is fixed and it is the whole of the dry run's discipline:

> **Read the cool-down, report the suppression, do not move the window.**

ADR 0009 established that the window opens only on a successful send. A dry run has no
successful send, so the window does not open. That is not a new rule — it is ADR 0009 applied
consistently — but the design states it explicitly because it is the rule most likely to be
broken by a well-meaning future change.

## Options considered

### A. A separate route — `POST /letter-rules/{id}/dry-run`

**For:** it is what `PROJECT.md` O3 says. It is explicit in the URL, and an access log line
reads `dry-run` without needing the query string parsed.

**Against:** two routes means two operations that must be kept in step, and the OpenAPI document
carries two operations where the contract has one. The preview and the real run would drift
whenever one of them was changed and the other was not — and the preview is exactly the thing
that must not drift.

**Against:** a separate route is a *different request* to the same *operation*, and the
difference between them is one boolean. Expressing a boolean as a route segment means every
future mode needs a route: `?mode=dry` becomes `/dry-run`, and then `/live-run`, and then
`/preview`, and the path stops saying what is being run.

### B. A mode query parameter on the existing route — `POST /letter-rules/{id}/run?mode=dry`

**For:** one operation, one parameter. The path says *what* is being run; the mode says *how*. The
OpenAPI document carries one operation, so there is nothing to drift.

**For:** the mode is *data*, so it can be extended, validated and refused in one place. An
unknown value is a `422` naming the parameter — a client that types `mode=diry` has asked for
something that does not exist, and answering with a live run would send letters it did not mean
to send.

**For:** the implementation is literally the same method with a mode parameter and one branch.
The evaluator, the cool-down guard and the renderer are called identically in both modes, so the
preview *is* the real run's logic, not a copy of it.

**Against:** a query parameter is less visible than a path segment in an access log.

**Against:** it diverges from `PROJECT.md` O3, which named a separate path.

### C. A request body — `POST /letter-rules/{id}/run` with `{"mode": "dry"}`

**For:** the same one-parameter argument as B, and it is visible in the request log the way a
body is.

**Against:** a `POST` that sends nothing must still carry a body, and a body on a POST that
changes nothing is noise. It also makes the mode a *required* part of the request document for
every client, including the ones that only ever want a live run.

**Against:** it invites the mode to grow into a bag of options — "include bodies", "skip
suppressed" — each of which becomes a second preview that can drift from the first.

### D. A header — `X-Run-Mode: dry`

**For:** the mode is transport-level metadata, which is what a header is for.

**Against:** headers are not discoverable. The OpenAPI document describes it as a header, and
every caller has to know it exists; nothing in the URL says the request is a preview. A header
that changes what a POST *does* is a header that changes what the POST *means*, and that belongs
in the path or the query.

### E. Reuse the `LetterStatus` values for a dry run — `sent` and `suppressed`

**For:** one vocabulary. The response shape is the same as the live run's, and a client that
already parses `sent` needs no new case.

**Against:** it lies in the field name. A dry run's letter was **not sent** — writing `sent`
against a letter that no transport ever received is a false statement in the API contract. And
`suppressed` suggests the letter existed and was held back, when in fact nothing was ever
recorded.

**Against:** a client that counts `status == "sent"` would count the dry run's letters as
sends. If the client is honest about what it wants, it would have to filter by mode anyway.

## Decision

**B: the dry run is a `mode` query parameter on the existing run route.** The default is
`live`. An unknown value is a `422` naming the field `mode`.

```http
POST /api/v1/letter-rules/{ruleId:int}/run?mode=dry
```

`PROJECT.md` O3 is **corrected** to match. Its intent — "returns the rendered letters, sends
nothing, and is logged as a dry run" — is kept in full; only the route changes, and the reason
is recorded here.

**A dry run gets its own status vocabulary**, and it is deliberately *not* `LetterStatus`:

| Status | Meaning |
|---|---|
| `wouldSend` | a live run would have sent this letter |
| `wouldSuppress` | a live run would have held this letter back, and the reason is given |

The two vocabularies are not merged, and a dry run's response is a **different contract** from
a live run's — not the same shape with a different value in one field. That is the honest
answer, because the two responses answer different questions: a live run answers "what happened",
and a dry run answers "what would happen, and here is the text you are about to send".

**A dry run writes no `Letter` row and moves no cool-down window.** It reads the cool-down,
reports the suppression with the same reason the live run would record, and moves nothing.

**A dry run is traced.** The `RuleRun` row is written in both modes, at the start of the run,
with the mode and the four counts. A dry run's counts are honest: `sent` is 0 and `failed` is 0,
because nothing was sent and the transport was never called — not because anything failed.

### The branch is at one point

The dry run is the same method with a mode parameter, and the mode is read at exactly one
branch in the loop over the matched drivers:

```csharp
// 7. For each match:
//      a. Read the cool-down. The same guard, the same decision.
//      b. A dry run stops here — it reports what would happen and writes nothing.
//      c. A live run renders, writes the letter and sends it.
```

One branch, in one place. The evaluator, the guard and the renderer are called identically in
both modes, so the preview is the real run's logic and cannot drift from it.

The transport is **never reached** in a dry run — not disabled, not stubbed, not called with a
null recipient. The branch at 7b returns before the send. The test that proves it asserts the
transport's call count is zero.

### The dry run's text and the log's silence

The dry run's letters carry their subject and body; the log's do not. This asymmetry is
deliberate and is the second half of the design:

- The **dry run** is a preview for **one person who asked for it**. They need the text, because
  the question is "does this letter read correctly for *this* driver".
- The **log** is a record **read over a shoulder**. A subject and a body in a list of two hundred
  letters is two hundred things a passer-by can read about a named driver.

The log carries the outcome and the reason. A suppressed letter carries the reason it was
suppressed, because a log entry with no reason is an unanswered question.

## Consequences

### Positive

- The preview and the real run cannot drift, because there is one implementation of the matching,
  the cool-down check and the rendering. The thing HR trusts is the thing that runs.
- The mode is refused rather than guessed. A typo is a `422`, and a typo cannot send letters.
- The dry run's statuses are honest. Nothing in the contract claims a letter was sent when it
  was not.
- The cool-down's behaviour in a dry run is fixed by ADR 0009, not by a new rule, so the two
  ADRs do not contradict each other.
- The trace makes "we only tested it" an evidenced statement. A dry run leaves a row with a
  start and an end and a count of what it would have done.

### Negative

- The dry run's response is a **different contract** from the live run's. A client that wants
  both handles two shapes. That is the cost of honesty, and the alternative was a contract that
  lies.
- The mode is less visible than a path segment in an access log. A request's mode is in the
  query string, not in the path.
- `PROJECT.md` O3 had to be corrected, and the SRS gains a section it did not have.
- The dry run's counts have a shape the live run's does not: `sent` is always 0 and `failed` is
  always 0, so the summary's two numbers carry no information in a dry run.

### Risks

- **The branch grows.** A second `if (mode == dry)` appears somewhere else in the loop, and the
  two branches disagree. Mitigated by the branch being in one place and by the behavioural
  tests — the transport's call count is zero, the letter table is unchanged, the cool-down
  window has not moved.
- **The cool-down is accidentally moved.** A future change writes the window from the guard's
  decision rather than from the successful send, and a dry run starts consuming it. Mitigated by
  ADR 0009's own test — the window is measured from the successful send, not the attempt — and by
  the dry-run test that asserts the window did not move.
- **The trace's write at the start is mistaken for a letter write.** Someone reads "the dry run
  writes a row" and assumes the `Letters` table. It does not: it writes a `RuleRuns` row, which
  holds counts and no content.
- **The log grows a subject or a body.** The asymmetry is the thing most likely to be eroded by
  a helpful feature. Mitigated by the test that asserts the log does not carry the text.

## Related

- **Stories**: 019-dry-run, 020-letter-log
- **Standards**: `memory-bank/standards/coding-standards.md` — the clock is injected and the
  transport is an interface, so a dry run is provable without a mail server
- **Previous ADRs**: ADR-0007 (the renderer has no interpreter — the dry run renders through the
  same renderer, so a preview cannot execute stored text either); ADR-0009 (the cool-down opens
  only on a successful send — a dry run has no successful send, so it does not open the window);
  ADR-0005 (tenant-scoped rows — the trace and the log are both scoped in the data-access layer)
- **SRS**: §4.10
- **Corrects**: `PROJECT.md` O3 (dry-run route)
