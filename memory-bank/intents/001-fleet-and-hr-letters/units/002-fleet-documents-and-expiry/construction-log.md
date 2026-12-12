---
unit: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: fleet-documents-and-expiry

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 002-fleet-documents-and-expiry | 004-record-documents, 005-expiry-dhaka-time, 006-expired-blocks | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| — | — | — | — | — |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the three stories share one data model and one expiry rule.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 002-fleet-documents-and-expiry | 004-record-documents, 005-expiry-dhaka-time, 006-expired-blocks | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 002-fleet-documents-and-expiry | started | Stage 1: model |
| 2026-12-13 | 002-fleet-documents-and-expiry | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 002-fleet-documents-and-expiry | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 002-fleet-documents-and-expiry | stage-complete | implement → test — Stage 3 (adr) was skipped; no decision in this bolt is new. The expiry rule is decision D1 in `PROJECT.md`, and the tenant scope, the error contract and the `404` rule are ADR 0001–0005 |
| 2026-12-13 | 002-fleet-documents-and-expiry | completed | All stages done — 112 tests, 0 failures, 87.4% line coverage |

## Execution Summary

| Metric | Value |
|--------|-------|
| Original bolts planned | 1 |
| Current bolt count | 1 |
| Bolts completed | 1 |
| Bolts in progress | 0 |
| Bolts remaining | 0 |
| Replanning events | 0 |

## Notes

**The expiry rule is a pure function, and that is what makes it testable.**
`ExpiryPolicy` takes the Dhaka date as an argument and never reads a clock, a database or
the configuration. The midnight-boundary test therefore needs no server and no frozen clock —
the same document, judged at 23:59 and at 00:01 the next Dhaka day, with nothing but two
dates.

**The expiry date itself is valid for the whole of that day.**
The rule is `expiry_date < today_in_dhaka`. The naive reading blocks a truck at 00:01 on
the expiry date, stopping a fleet that was compliant the previous minute, and producing an
unexplainable call to the HR officer. This is decision D1, and the test pins both sides of
the midnight on the same document.

**The bearer token's lifetime now follows the injected clock.**
The token handler judged a token's lifetime against the system clock while the token was
issued against the injected one. A token minted against a pinned clock was already expired
when it arrived, and the request was answered `401` for a reason that had nothing to do with
the test. `ClockLifetimeValidator` replaces the framework's own check with one that reads the
injected clock, so a token is valid for exactly as long as the application says it is — and
an expired token is now testable for the right reason.

**The scope is in the data-access layer, and the endpoint never sees another company's row.**
`db.Trucks.InScope(scope)` is the only way either endpoint reads a truck. Another company's
truck is simply not found, so the `404` needs no special case in the endpoint and the body
cannot leak that the record exists elsewhere.

**A replaced document is a new row, and the old one is deactivated.**
The unique index is filtered on `IsActive = 1`, so one active document of each type per
truck is a rule the database enforces. The renewal is a new row rather than an overwrite,
so the letter history in unit 006 keeps the fact that the driver was once out of date.

**The seed's expiry dates are offsets, not absolute dates.**
An absolute date in the seed would rot the day after the seed: "expires today" would mean
something else. The offsets are resolved against the seeded day and stored as absolute dates,
so the three cases that matter — valid, expiring and expired — stay true however long after
the seed the database is read.

**One defect found by the tests, in the test.**
`the_body_names_the_date_each_document_expired_on` asserted `2025-10-13` for a document that
expired sixty days before 2026-12-12. The date is `2026-10-13`. The code was right, so the
test was corrected and the reason recorded in `ddd-03-test-report.md`.

**The seeded rows made the seeder's clock adapter wider than it was.**
`IClockAdapter` gained `DhakaToday`, because the seeder now resolves the expiry offsets
against the seeded day. It reads the same injected `IClock` as everything else, so the
seeded dates follow the same clock the expiry rule is judged against.
