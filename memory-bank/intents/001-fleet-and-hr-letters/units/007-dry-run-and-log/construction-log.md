---
unit: 007-dry-run-and-log
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: dry-run-and-log

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 007-dry-run-and-log | 019-dry-run, 020-letter-log | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| 2026-12-13 | Decision recorded | The dry run is a **mode flag on the run route** (`POST /api/v1/letter-rules/{id}/run?mode=dry`), not a separate `POST /letter-rules/{id}/dry-run` route | One route with one branch cannot drift from itself. A second route is a second implementation to keep in step, and this system already has too many places a letter could be produced two slightly different ways | Learner, via ADR 0010 |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the two stories are one subject seen from two sides: a run that shows what it would do,
and the log that shows what it did.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 007-dry-run-and-log | 019-dry-run, 020-letter-log | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 007-dry-run-and-log | started | Stage 1: model |
| 2026-12-13 | 007-dry-run-and-log | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 007-dry-run-and-log | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 007-dry-run-and-log | stage-complete | implement → test — Stage 3 (adr) produced ADR 0010. The dry run's route and its second vocabulary are genuinely new decisions, not covered by ADR 0001–0009 |
| 2026-12-13 | 007-dry-run-and-log | completed | All stages done — 303 tests, 0 failures, 89.7% merged line coverage |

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

**The dry run is a mode, not a second implementation.**
`RunAsync` and `DryRunAsync` both call `PrepareAsync`, which does the reading, the matching
and the trace. The branch is in one place. A second implementation would be a second thing to
keep in step — and this system already has too many places where a letter could be produced
two slightly different ways.

**The route changed, and the change was recorded rather than made silently.**
`PROJECT.md` O3 said `POST /letter-rules/{id}/dry-run`. The design uses
`POST /letter-rules/{id}/run?mode=dry`. ADR 0010 records the divergence, the reason, the four
rejected alternatives and the consequences; O3 was corrected in place with the reason, and
`srs.md` §4.10 now states what a dry run is.

**The dry run has its own vocabulary, and it is deliberately not a letter status.**
`DryRunStatus` is `WouldSend` or `WouldSuppress`. Reusing `LetterStatus.Sent` for a letter
that was not sent would be a lie in the field name, and a dry run writes no letter row — so
there is no letter whose status could be reported.

**A dry run renders the real letter.**
The driver's actual name, the actual expiry date, the actual sentence. A preview with
placeholders in it tells HR nothing about whether the letter reads correctly for *this*
driver. `a_dry_run_renders_the_real_driver_details` is the test that says so.

**A dry run reads the cool-down but does not consume it.**
It has to read it, or the preview would be a lie — HR would see a letter queued for a driver
who was already chased and would fix the wrong thing. But the window opens only on a
successful send, and a preview is not a send. ADR 0009's mechanism carries over unchanged:
the cool-down reads the last letter's send time, and a dry run writes no letter.

**The trace is written at the start, in both modes.**
`RuleRun` carries the mode and the four counts, so "we only tested it" is an evidenced claim
rather than an assertion. The seed carries one live run and one dry run over the same three
drivers: the live one sent two, the dry one sent none. That is the difference visible in the
running system.

**The log reads the table, it does not reconstruct.**
The `Letter` row holds the subject and body as they were sent. Re-rendering from the current
template would be wrong the moment HR edits a template — the log would show a letter that was
never sent.

**A suppressed letter appears with its reason.**
A log entry with no reason is an unanswered question. The fixture gained a
`suppressionReason` parameter so the seed could carry one, and the assertion failed loudly
before that: *"Expected suppressed.SuppressionReason not to be <null> or empty"*.

**The trace was stamped with the wrong mode, and the test caught it.**
`PrepareAsync` was written for the live run and then reused for the dry run, so it wrote
`RunMode.Live` on both traces. The dry run's trace claimed it was live. The mode is now
threaded through `PrepareAsync` into `StartTraceAsync`. This was a code bug, and the test
that found it is a behavioural test rather than an acceptance criterion.

**The log's response carries the outcome, never the text.**
Same rule the application log follows: no subject, no body, no driver's name, no phone
number. `the_log_does_not_carry_the_letter_text` is the test that says so.

**The scope is applied in the data-access layer, not in the endpoint.**
`the_log_does_not_show_another_companys_letters` proves it, and the rule is the same one that
has held since bolt 001: a cross-tenant read is a 404, never a 403, and the tenant filter
lives in the scoped query rather than in a `WHERE` clause the endpoint writes.

**One assembly, two reports.**
Both test projects reference the same production assembly, so both coverage reports
instrument the same 3550 lines. The project's real coverage is the **union** of the lines each
project reached — 89.7% merged. The API-only figure, 87.8%, is what the integration suite
reaches on its own. Reporting one without saying which it is would be a number that says
nothing.
