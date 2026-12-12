---
unit: 006-letter-dispatch
intent: 001-fleet-and-hr-letters
created: '2026-12-13T00:00:00Z'
last_updated: '2026-12-13T00:00:00Z'
---

# Construction Log: letter-dispatch

## Original Plan

**From Inception**: 1 bolt planned
**Planned Date**: 2026-12-11

| Bolt ID | Stories | Type |
|---------|---------|------|
| 006-letter-dispatch | 016-send-letter, 017-cool-down-suppression, 018-retry-failed-send | ddd-construction-bolt |

## Replanning History

| Date | Action | Change | Reason | Approved |
|------|--------|--------|--------|----------|
| 2026-12-13 | Decision recorded | The cool-down is measured from the last **successful** send, not from the last attempt | The brief says "retried if mail fails", so a failed send has to be distinguishable from a successful one. The mail-outage scenario decides it: if the transport was down for an hour, an hour's worth of failed sends must not consume a month's cool-down | Learner, via ADR 0009 |

No bolt was split, appended, reordered or rescoped. The unit was small enough for one bolt,
and the three stories are one rule seen from three sides: a letter goes out, a second one
inside the window does not, and a failure neither stops the retry nor consumes the window.

## Current Bolt Structure

| Bolt ID | Stories | Status | Changed |
|---------|---------|--------|---------|
| 006-letter-dispatch | 016-send-letter, 017-cool-down-suppression, 018-retry-failed-send | completed | - |

## Execution History

| Date | Bolt | Event | Details |
|------|------|-------|---------|
| 2026-12-13 | 006-letter-dispatch | started | Stage 1: model |
| 2026-12-13 | 006-letter-dispatch | stage-complete | model → design — `ddd-01-domain-model.md` |
| 2026-12-13 | 006-letter-dispatch | stage-complete | design → implement — `ddd-02-technical-design.md` |
| 2026-12-13 | 006-letter-dispatch | stage-complete | implement → test — Stage 3 (adr) produced ADR 0009. The moment the cool-down is measured from is a genuinely new decision: not covered by ADR 0001–0008 |
| 2026-12-13 | 006-letter-dispatch | completed | All stages done — 282 tests, 0 failures, 89.3% line coverage |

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

**The bolt's real decision is where the window opens.**
There were two moments a send could be recorded: when the letter was handed to the transport,
and when the transport confirmed. The mail-outage scenario decides it. If the transport was
down for an hour and forty drivers' letters failed, an hour's worth of failures must not
consume a month's cool-down — so the window opens only on a **successful** send. A failed
send consumes nothing, and the letter is still due on the next run.

**The failed send is therefore still due, and the test says so.**
`a_failed_send_does_not_consume_the_cool_down` runs the rule twice: the first run fails all
three attempts and the second sends. The failed letter has **no send time**, which is the
mechanism — the cool-down reads the send time, and a letter that was never sent has none.

**The filter is written against the ordinal, again.**
`IX_Letters_Company_CoolDown` filters on `Status = 2`, the ordinal of `Sent`, because the
column holds an integer. This is the same pattern ADR 0008 established for the rule's clash
key, and it carries the same risk: a filter written against the wrong ordinal matches nothing
and silently lets the guarantee through. The mitigation is the same — a behavioural test that
asserts the **suppression**, not the index's existence.

**The letter stores the rendered text, not a reference.**
A letter that stored only the template id could be re-rendered later against a template that
had since changed, and the history would show a warning nobody actually sent. The letter
carries the subject and body as they went out.

**The transport and the wait are both seams.**
`IMailer` is the transport; `IDelayProvider` is the wait. With both behind a seam, the retry
path is exercised in milliseconds rather than in seconds — the backoff is asserted as one
second, then two, without the suite waiting three seconds for it. The production path is the
one that reads the clock.

**No transaction is held across the transport call.**
Each write is its own short transaction. A transaction held across a network call is a
transaction held across a stall, and the letter's own record — pending, then sent or failed —
is the recovery path if the process dies mid-send. The attempt row is written **before** the
transport is called, so a send that crashes the process is visible as a
started-but-not-completed attempt.

**A transport that throws is a failed send, not a crash.**
The transport is outside the application's control. `TrySendAsync` catches everything except
`OperationCanceledException` and turns it into a failed attempt, so an outage is visible in
the letter log rather than in a stack trace.

**A run where one letter failed is a successful run.**
The run answers `200` with a summary, not `500`. Telling HR that nothing was sent when forty
letters did go out is the worst possible lie.

**The clash key bit the first arrangement, and the fix belonged in the fixture.**
Every test seeded an active rule for one company and trigger, so the second violated the
filtered unique index from ADR 0008. The index was right; the fixture now retires the
previous rule before seeding a new one, the same way HR replaces a policy.

**Each test now gets its own company.**
The fixture — and therefore the database — is shared by the whole test class, so the second
test's rule matched the first test's driver. A rule only sees its own company's drivers, so
each test's own company isolates it. The company is also why the clash key does not bite a
second time.

**The transport's state leaked between tests.**
A test that told the transport to fail left it failing for the next one. Both the transport
and the delay provider now reset at the start of each arrangement.

**The expression tree restriction bit for the third time.**
`attempt.ErrorMessage is not null` does not compile inside a `OnlyContain` projection: an
expression tree may not contain an `is` pattern-matching operator. It was written as
`!= null`.

**One test was wrong rather than the code.**
`the_last_instant_of_the_window_is_still_inside_it` asserted that a send twenty-nine days
and twenty-three hours ago was inside a thirty-day window. The window closes at the send
time plus thirty days, so that send's window had already closed. The guard was right; the
test was backwards.
