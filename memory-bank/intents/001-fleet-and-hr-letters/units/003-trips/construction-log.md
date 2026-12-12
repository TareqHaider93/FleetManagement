---
unit: 003-trips
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: trips

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 003-trips | 007-assign-trip, 008-idempotent-trip, 009-start-trip-mobile | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| 2026-12-13 | split of an open decision | O2 and O6 ratified in the SRS before the slice that depends on them | The module rules require open decisions to be settled before the dependent slice is written, and both decisions are load-bearing here | yes |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the three stories share one data model and one idempotency rule.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 003-trips | 007-assign-trip, 008-idempotent-trip, 009-start-trip-mobile | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 003-trips | started | Stage 1: model |
| 2026-12-13 | 003-trips | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 003-trips | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 003-trips | stage-complete | implement → test — Stage 3 (adr) produced ADR 0006. The idempotency mechanism was a genuinely new decision: it is not covered by ADR 0001–0005 or by D1–D3/O1–O7 |
| 2026-12-13 | 003-trips | completed | All stages done — 139 tests, 0 failures, 86.3% line coverage |

## Execution Summary

| Metric | Value |
|--------|-------|
| Original bolts planned | 1 |
| Current bolt count | 1 |
| Bolts completed | 1 |
| Bolts in progress | 0 |
| Bolts remaining | 0 |
| Replanning events | 1 |

## Notes

**The idempotency key is the bolt's real subject.**
The trip itself is routine; the guarantee that a retry cannot create a second trip is the
hard part, because it has to hold under concurrency and across a process restart. That is
why the unique index is on `(ClientCompanyId, IdempotencyKey)` and not on the trip's own id.

**The uniqueness lives in the database, and the insert comes first.**
A unique index on `(ClientCompanyId, IdempotencyKey)`, not an application check — a check can
be raced. The insert-then-catch order is deliberate: the check-then-insert order has a race
window between the two statements, and the window is exactly where a driver with a dropping
signal would land.

**The in-memory provider ignores unique indexes, so the guarantee was not being tested.**
The API test project moved to SQLite for this bolt. Under the in-memory provider the replay
test was green and proving nothing — the provider never raised the violation the guarantee
rests on. The move fixed that, and immediately exposed a second defect: the provider-specific
answer to "was that a uniqueness violation?".

**The violation detector became a seam rather than a second implementation.**
The application ships the SQL Server answer (2601 for a unique index, 2627 for a unique
constraint). SQLite reports the same fact as base code 19 with extended code 2067, and base
code 19 covers every constraint, so it cannot tell a replay from a real failure. The API
project must not reference SQLite and the test project must not pretend to be SQL Server, so
`IUniqueViolationDetector` is the seam: the application catches only the unique violation and
lets every other database failure through as a failure.

**The failed entity has to be detached.**
The context is scoped per request, and a `DbUpdateException` leaves the failed entity tracked
in a broken state. Without detaching it, the replay lookup that follows the catch sees the
failed insert as still pending and throws again. The catch is three lines in a fixed order:
catch the unique violation, detach the failed entity, read the original.

**A replay returns 200, never a second 201.**
The phone cannot tell a new trip from a replay unless the status code says so. The test
asserts `201` then `200` and the row count, so a change that made the replay a `201` fails
the test rather than passing quietly.

**The expiry check runs twice.**
A document can expire between the assignment and the start, so the start re-checks rather than
trusting the assignment. The test moves the clock two days rather than one, because one day
would land on the expiry date — and the expiry date itself is still valid for the whole of
that day under the inclusive rule. It signs in again after moving the clock, because the
bearer token's lifetime is judged against the same clock.

**A driver's own trip is 404, not 403.**
Telling a driver that a trip exists but is not theirs is a small leak. The narrowing happens
in the data-access layer — `ForDriver(scope)` filters the query — so the endpoint never sees
another driver's trip to reject it specially.

**The seed links the driver to the user on both sides.**
The first version set only `user.DriverId`, and the test that proves the link failed with a
null `UserId`. The domain model says the link is unique and two-way, so the seed now writes
both sides. Seeded driver 3 has no login, so the optional link is exercised in both
directions.

**`Completed` is modelled but not reachable.**
The entity describes the domain honestly, but no endpoint moves a trip into that state. The
brief asks for assignment and start; a completion endpoint with no stated requirement would
be inventing scope.
