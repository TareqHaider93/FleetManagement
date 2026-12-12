# ADR 0006 — Idempotency by a unique index, with insert-then-catch

**Status:** Accepted

## Context

A driver app on a bad network retries. The brief requires that a retry never create a second
trip — the failure mode is a driver dispatched twice, or a trip that appears twice in the fleet
manager's list and cannot be reconciled.

The mechanism has to hold in three situations that an ordinary "check then insert" does not:

1. **Two requests in flight at once.** The phone retries before the first response arrives, so
   the same key is inserted twice, concurrently.
2. **A restart between the two.** The phone retries after the process bounced; the first trip is
   already committed.
3. **A failure mid-transaction.** The insert fails for a reason that has nothing to do with the
   key — a foreign key violation, a not-null violation — and that failure must not be answered
   with somebody else's trip.

There is also a question of what the caller is told. The phone's app needs to distinguish "your
trip was created" from "your trip already existed", because the second is a different screen
state, not a success screen with a different id.

## Options considered

### A. Application check, then insert

**For:** the simplest code — one `SELECT`, and if nothing, an `INSERT`.
**Against:** the `SELECT` and the `INSERT` are two statements with a window between them. Two
concurrent requests both read "no trip with this key", both insert, and both succeed. The race
is not rare: it is exactly the case the mechanism exists for, because a retry means the phone
gave up waiting, so the first request is usually still running.

### B. A unique index, with insert-then-catch

**For:** the index is the decision. The insert is the test, and there is no window between a
check and a write. It holds across a restart, because the index is on disk. It holds under
concurrency, because the database serialises the two inserts. The catch is narrow: only the
unique-violation error is caught, so a foreign key failure still surfaces as a failure.
**Against:** the failed entity stays tracked on the `DbContext` after the exception, and a
later `SaveChanges` in the same scope tries to insert it again. The context has to be cleaned
up explicitly.

### C. A distributed lock or a Redis-held key

**For:** it works across more than one application instance.
**Against:** it adds an infrastructure dependency to a module whose whole point is that a fresh
clone runs with one `docker compose up`. The brief's failure is a dropped signal from one
phone, not a distributed write storm across instances. A lock that is released by a timeout is
also a lock that can be lost, which is a worse failure than the one it prevents.

### D. Compare-and-swap on a version column

**For:** optimistic concurrency without a unique index.
**Against:** it protects against a lost update, not against a duplicate insert. Two requests
with the same key still both insert, because there is no row to compare against on the first
attempt.

## Decision

**A unique index on `(ClientCompanyId, IdempotencyKey)`, with insert-then-catch.**

The key is unique **per client company**, not globally. Two companies may use the same key
without colliding, because a key is only ever compared within the caller's own company — and a
globally unique index would leak the fact that another company used a given key through a
conflict message.

The order is:

```csharp
db.Trips.Add(trip);

try
{
    await db.SaveChangesAsync(cancellationToken);
    return (trip, IsNew: true);
}
catch (DbUpdateException exception) when (IsUniqueViolation(exception))
{
    db.Entry(trip).State = EntityState.Detached;
    var original = await db.Trips.InScope(scope)
        .FirstAsync(row => row.IdempotencyKey == key, cancellationToken);
    return (original, IsNew: false);
}
```

Three details are load-bearing:

**The catch is for the unique violation only.** SQL Server reports it as error `2601` (unique
index) or `2627` (unique constraint). A foreign key violation, a not-null violation or a
connection failure is a real failure and must not be answered with the original trip — that
would tell the phone "your trip is fine" about a trip that was never created.

**The failed entity is detached.** After a `DbUpdateException` the `DbContext` still holds the
trip it tried to insert, in the `Added` state. The context is scoped per request, so the next
`SaveChanges` in the same request would try to insert it again and fail again. Detaching is
what makes the replay path work inside the request that produced it.

**The replay answers `200`, not a second `201`.** The bodies of a new trip and a replay are the
same trip. Without the status code the phone cannot tell a first submission from a repeat, and
would show the driver a "trip created" confirmation for something it had already recorded. The
common case adds no extra query: the insert's outcome already says whether it was new.

## Consequences

### Positive

- The guarantee is structural. Two concurrent requests with the same key produce exactly one
  trip, and the database — not the application — is what says so.
- The guarantee survives a restart, because the index is on disk.
- A real failure is not masked: only the unique violation is caught.
- The common path is one insert. There is no "does it exist?" read.

### Negative

- The insert is attempted even when the trip is a duplicate, so the duplicate case costs one
  failed insert. That is cheaper than the extra query the alternative pays on every request.
- The handler must know SQL Server's error numbers. `IsUniqueViolation` reads `2601` and `2627`
  out of the inner `SqlException`, which ties the code to the provider.
- The `DbContext` has to be cleaned up on the failure path, and forgetting the detach is a bug
  that surfaces as a `500` on the replay rather than as a wrong answer.

### Risks

- **The unique index is missing from the schema.** The guarantee would then be nothing at all,
  and no application code would notice. The mitigation is the migration, which creates the
  index, and the API test that asserts two concurrent requests with the same key leave exactly
  one trip row.
- **A provider other than SQL Server.** `IsUniqueViolation` recognises SQL Server's error
  numbers, so a move to another database would need that predicate rewritten. The predicate is
  a single method for exactly this reason.
- **A key that is reused by mistake for a different trip.** The replay returns the *original*
  trip, not the new one — the new trip is discarded. This is the intended behaviour: the key is
  the phone's promise that the request is the same request.

## Related

- **Stories**: 008-idempotent-trip
- **Standards**: `memory-bank/standards/coding-standards.md` — "Idempotency is enforced in the
  database, with a unique index — not by an application check"
- **Previous ADRs**: ADR-0002 (SQL Server with EF Core) — the reason the database is the place
  where uniqueness is enforced; ADR-0005 (tenant isolation) — the reason the key is scoped per
  company
- **SRS**: §4.5
