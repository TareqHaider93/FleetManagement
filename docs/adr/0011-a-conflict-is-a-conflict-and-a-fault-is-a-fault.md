# ADR 0011 — A conflict is a conflict and a fault is a fault

**Status:** Accepted

## Context

Bolt 008 audits the whole API surface: every list paged, sortable and filterable; every error
typed and naming the bad field; and the committed OpenAPI document that matches the code.

The audit found the error contract in good shape. One shape, one handler, every exception
through it, a validation failure that names its field, a cross-tenant read that answers 404.
Three things needed settling, and only one of them is a genuine decision.

The other two are corrections, and they are recorded here because the decision they belong to
would otherwise be invisible.

**The content type.** The handler writes `application/problem+json` while the body is the
`{errors: [{field, code, message}]}` shape. That body is not a problem document: it has no
`type`, no `title`, no `status`. A generated client that trusts the content type looks for
those fields and finds none. The unit brief puts RFC 9457 out of scope — *"the contract is
the `{errors: [...]}` shape"* — so the fix is to write `application/json`, the content type
the body actually is.

**The status code set.** The unit brief documents `400`, `401`, `403`, `404`, `409` and `422`.
The implementation also returns `500`, for the server's own faults. The brief's list is the
list of *client-visible failure kinds*; `500` is not a kind of client error, it is the absence
of one. Documenting it explicitly is better than leaving it implicit.

**The real decision.** The handler maps **every** `DbUpdateException` to `409 Conflict`.

That is wrong, and the reason it is wrong matters more than the fix. `DbUpdateException` is
raised by two very different things:

- A **unique index violation** — the client's write conflicted with the current state. Another
  rule for this trigger is already active. The client's answer is to reload and try again.
- **Every other database failure** — a deadlock, a foreign key violation, a broken connection,
  a disk that filled up. Nothing conflicted. The server is broken.

Both currently answer `409`, so a client that branches on 409 to display *"someone else changed
this, try again"* would display it when the database was down. The operator would chase a
phantom concurrency problem — reloading, retrying, blaming another user — while the actual
fault is a connection pool that is exhausted.

This is the class of bug where the error message is not merely imprecise but **actively
misleading**, and it is worth being precise about why. `409` is the one status code in the set
that asks the *client to act differently*. `400` says the request was wrong. `401` says log
in. `403` says you may not. `404` says there is nothing there. `422` says the body was wrong.
All of those put the fault on the client, and the client knows what to do.

`409` says: *your write was valid, but the world changed under you — look again.* That is a
correct and useful answer when a unique index refuses a write. It is a *lie* when the database
is unreachable, because nobody needs to look again: the write will fail again, identically,
until the database comes back.

The cost of getting this wrong is not a wrong status code in a log. It is an operations team
debugging a phantom problem for an afternoon while the real fault — a dead connection pool —
goes unreported because every symptom looks like a user conflict.

## Options considered

### A. Keep every `DbUpdateException` as 409

**For:** it is what the code does today, and it needs no change.

**For:** the `DbUpdateException` message is available and often carries the constraint name,
so it *could* be inspected to decide.

**Against:** "could be inspected" is the problem. The inspection is provider-specific — SQL
Server's 2601 and 2627, SQLite's 19 and 2067, PostgreSQL's 23505 — and a check written against
one provider's numbers silently does nothing on another. That is precisely the trap ADR 0004
and the `IUniqueViolationDetector` seam were built to avoid, and re-introducing it as an
inline check would undo work already done.

**Against:** it tells the client to act on a problem the client cannot act on.

### B. Distinguish by exception type — `DbUpdateConcurrencyException` is 409, every other `DbUpdateException` is 500

**For:** no provider-specific knowledge is needed. The type is in the framework.

**Against:** **it does not distinguish the case that matters.** A unique index violation raises
`DbUpdateException`, *not* `DbUpdateConcurrencyException`. The concurrency exception is
raised by EF Core's optimistic concurrency check — the row was modified by someone else between
the read and the write — which is a genuine 409 but a different one. Using it as the 409 test
would mean **every unique index violation becomes a 500**, which is worse than today: the rule
clash would answer "internal server error" and the client would not know to reload.

### C. Use the existing `IUniqueViolationDetector` seam — a unique violation is 409, every other database failure is 500

**For:** the seam already exists, and it already knows the answer for each provider. The
application ships SQL Server's 2601 and 2627; the test project ships SQLite's 19 and 2067.

**For:** the detection is **already proven by tests**. Bolt 003's trip replay and bolt 005's
rule clash both rely on this seam to tell a unique violation from any other failure, and both
have tests that fail if the detection stops working. This decision reuses a proven mechanism
rather than adding a new one.

**For:** it is the only option that gets the common case right *and* stays correct on a
provider nobody has run yet — because a provider that is not configured reports nothing as a
unique violation, so it falls to 500, which is the safe answer. A provider that *is* configured
gets the precise answer.

**Against:** it makes the error handler depend on a scoped service. The handler is registered
as a singleton by `AddExceptionHandler<T>`; the detector is scoped. The dependency has to be
resolved from the request's scope inside the handler, not injected as a constructor argument.
That is a small amount of plumbing, and the alternative — reading the exception's own numbers
inline — is the thing this option exists to avoid.

### D. Map every `DbUpdateException` to 500

**For:** simple, and safe — a client is never told to retry something that will not succeed.

**Against:** it loses the unique-violation case entirely. The rule clash and the trip replay
would both answer 500, and a client that hit the rule clash would see "internal server error"
for a condition that is entirely ordinary and entirely recoverable by reloading. The module's
own requirement is that the rule clash is a 409 — the story says so.

**Against:** it makes the system less useful to the client for the sake of being safe about the
server, which is the wrong way round. The 500 is the fallback; the 409 is the information.

## Decision

**C: the `IUniqueViolationDetector` seam decides.**

| Exception | Status | Code |
|---|---|---|
| `DbUpdateException` where the detector says **unique violation** | **409** | `conflict` |
| `DbUpdateException` where it says **anything else** | **500** | `internal` |
| `DbUpdateConcurrencyException` | **409** | `conflict` |
| `KeyNotFoundException` | 404 | `not_found` |
| `ApiException` | its own status | its own code |
| everything else | 500 | `internal` |

The detector is resolved from the request's scope inside the handler.

**The 500 body is the internal body** — `{"errors": [{"field": "body", "code": "internal",
"message": "The request could not be completed."}]}` — and it carries no detail about what
failed. The exception itself is logged server-side, at error level, with the request's method
and path. The client is told that the request could not be completed; the operator is told what
actually happened. **Neither learns anything from the other that it should not.**

**`500` is now part of the documented status code set.** The set is `400`, `401`, `403`, `404`,
`409`, `422` and `500`.

## Consequences

### Positive

- **A client can branch on 409 and be right.** 409 means the world changed under a valid
  write. Reload and retry is the correct response, and it is now always correct when the
  client does it.
- **A database outage is a 500 and reads as one.** The symptom is "the server is broken", so
  the operator looks at the server. Before this decision, the symptom was "someone else
  changed this record", so the operator looked at the user.
- **The detection mechanism is already proven.** Bolt 003's trip replay and bolt 005's rule
  clash depend on the seam working, and both have tests that fail if it stops. This decision
  adds no new mechanism to keep correct.
- **The content type now matches the body.** `application/json` for a body that is JSON, not
  a problem document wearing a problem document's content type.

### Negative

- **The error handler resolves a scoped service.** `IUniqueViolationDetector` is scoped, and
  `IExceptionHandler` is a singleton, so the handler resolves the detector from the request's
  scope inside `TryHandleAsync` rather than taking it as a constructor argument. That is one
  more moving part in the handler.
- **The status code set has seven members, not six.** The unit brief documented six. `500` is
  added, and the reason — that it is the absence of a client error rather than a kind of one —
  is recorded here and in `srs.md`.
- **The unique-violation detection is provider-specific, by design.** A provider that is not
  configured reports nothing as a unique violation, so its unique violations answer 500. That
  is the safe direction: the client is not told to retry something that will not succeed.

### Risks

| Risk | Mitigation |
|---|---|
| The detector is not registered, so every `DbUpdateException` becomes a 500 | The detector is registered in the composition root, and the rule-clash and trip-replay tests fail loudly if it is not |
| A provider's unique-violation numbers change | The detector is one class per provider, behind one interface — the change is one file, and the seam is where it was meant to live |
| The rule clash now answers 409 through a different path than before | The rule-clash test asserts the 409 and the body, so the change is covered |

## Corrects

`PROJECT.md` O3 is corrected elsewhere (ADR 0010). This ADR does not correct a `PROJECT.md`
row; it **adds** to the contract that `srs.md` §4.11 now states — the status code set and
what each code means.

## Related

- ADR 0008 — the rule clash key, whose filtered unique index is one of the 409s this
  decision preserves.
- ADR 0009 — the cool-down's window, whose failed sends are the "nothing conflicted" case.
- ADR 0004 — the project layout, whose decision to keep one API assembly is why the detector
  can be resolved from the request's scope rather than injected.
