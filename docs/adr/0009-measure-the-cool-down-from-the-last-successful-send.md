# ADR 0009 — The cool-down is measured from the last successful send

**Status:** Accepted

## Context

A letter that is due again inside the rule's cool-down is **suppressed** — the driver has been
warned already and is not chased every day. The cool-down is therefore a promise: *one letter
per driver per rule per template per language per cool-down period*.

The promise is easy to state and easy to break. There are two moments in a send where the
system could record "this letter was sent":

1. **When the letter is handed to the transport** — the application has queued it, and the
   transport has accepted it.
2. **When the transport confirms** — the mail server says it accepted the message.

The difference between those two moments is the whole difference between a promise kept and a
promise broken, because the transport is outside the system's control. A mail server is down
for two hours. Under the first reading, every letter the application produced in those two hours
would be recorded as sent, the cool-down would be consumed, and **no driver would be warned
again for thirty days**.

And nothing would look wrong. The letters exist. Their status is `sent`. Their send time is
set. The rule log would show a busy afternoon of warnings, and every one of them would be a
letter that never arrived. Nobody notices, because the letters look like they were sent.

The failure is worst exactly when it is most likely. A mail outage hits every driver in the
company at once — the outage is the failure, and it fails *everyone*. The scenario from the
brief — a truck leaving the depot with an expired licence — is precisely the situation where a
warning letter is the only thing standing between the company and a lost client.

Two other things have to be decided at the same time, because they are the same rule seen from
different sides:

- **What is in the cool-down key?** Story 017 fixes it as (client company, driver, rule,
  template, language). The last two parts mean a Bangla letter does not consume the English
  window, and a different template is a different letter.
- **What happens to a letter whose send failed?** It consumed nothing, because there was no
  successful send to measure from. Story 018.

## Options considered

### A. Measure from the last attempt, successful or not

**For:** the simplest possible rule — the letter has an attempt row, so the window opens at the
first attempt. No status filter needed.
**Against:** this is the failure above, made explicit. A transport that is down means every
driver's warning is consumed by a message that was never delivered.

### B. Measure from when the letter was handed to the transport

**For:** one moment, one field, no status to inspect. The letter's status becomes `sent` as
part of the write that hands it over.
**Against:** the same failure. "Handed to the transport" is an intention, not an outcome. A
transport that accepts a message and then fails to deliver it is indistinguishable from one
that delivered it, and the letter is marked sent either way.

### C. Measure from the last **successful** send

**For:** the window opens only when something confirmed the delivery. A failed send consumes
nothing, so the letter is still due on the next run — and the run that follows a successful
send is the one that is suppressed, which is the correct behaviour in both directions.
**Against:** it needs a success to be recorded separately from the attempt, so the letter's
status and its attempt history have to be two things rather than one.

### D. Do not measure at all — send on every run and let HR decide

**For:** no state, no window, no concept of "already warned".
**Against:** this deletes the feature. Story 017 exists because HR asked for it. A driver who is
warned on every daily run stops reading the letters, and then stops reading them on the day
they matter.

### E. Measure from the last send, but let a failed send reopen the window

**For:** the failed letter is visible as a failure, and the next run sends again.
**Against:** "reopen the window" is a second concept layered on the first. The window's opening
moment becomes "the last success, unless a later attempt failed" — two sources of truth for one
fact, and a rule that is harder to state than the thing it replaces.

## Decision

**The cool-down is measured from the last successful send. A letter's `SentAtUtc` is set only
when the transport confirms, and only a letter in the `sent` state is visible to the cool-down
query.**

The three consequences, which are the whole design:

1. **A failed send consumes nothing.** The letter is recorded as `failed`, its `SentAtUtc` stays
   null, and the next run finds no successful send for that key — so the letter is still due.
2. **A suppressed letter consumes nothing.** The window measures sends, not decisions.
3. **A successful send opens the window, and only then.**

The cool-down query filters on the sent rows, over a filtered index on
`(ClientCompanyId, DriverId, RuleId, TemplateId, Language)` where the status is the `sent`
ordinal. One indexed query per matched driver.

### The consequence that decides everything

The letter's status is no longer a single field with two meanings. `SentAtUtc` is null until a
send succeeds, and the cool-down reads *only* the successful sends. The naive implementation —
one `SentAtUtc` set at the moment the letter is handed over — is not a simplification of this
design; it is a different design with a worse failure mode, and it looks identical until the
mail server is down.

The test that proves this is not a happy-path test. It is the one that asserts that after a
failed send the letter is **still due** — that is, that the cool-down query returns nothing for
a key whose only letter failed.

### The filter is written against the ordinal

The index's filter names the status by its **ordinal**, because the column stores an integer. A
filter written against the wrong ordinal matches nothing, and the failure is silent and in the
dangerous direction: the cool-down would never suppress anything, and every driver would be
warned on every run. The mitigation is the same one the rule bolt used — a test that asserts
the **suppression**, not the index's existence. A filter that matched nothing would let the
second letter through, and the test would fail.

## Consequences

### Positive

- A mail outage costs a warning letter's *timeliness*, not its existence. The next run sends
  it.
- The suppression is provable: the cool-down query is over successful sends, and the success is
  a fact the transport confirmed.
- The letter's history tells the truth. A failed letter is `failed`, with its attempts, and no
  send time — and an operator reading the log can tell the difference between "we warned him"
  and "we tried".
- The three stories — 016, 017 and 018 — are one rule seen from three sides, and the design
  makes that visible rather than accidental.

### Negative

- The letter needs two facts, not one: a status and a send time. They are kept consistent by
  being written together, in the same save, only on success.
- The suppression query filters on the status, so the status ordinal is load-bearing. A
  reordered enum would silently break the cool-down — which is why the mitigation is a
  behavioural test rather than a convention.
- A send that succeeds at the transport but fails at the mailbox is still a success as far as
  this system is concerned. The application cannot know the difference, and pretending otherwise
  would mean holding the window open on a delivery receipt — which the brief does not ask for
  and no console transport could provide.

### Risks

- **The filter matches nothing.** The dangerous direction, because the cool-down would stop
  suppressing. Mitigated by a test that asserts the suppression.
- **A letter is marked sent before the transport is called.** A future change that reorders the
  writes could reintroduce the original bug. Mitigated by the failed-send test, which fails if
  the send time is set before the confirmation.
- **The enum ordinal is renumbered.** The `sent` ordinal would move and the filter would stop
  matching. Mitigated by the same behavioural test, and by the ordinals being written down in
  the domain model.

## Related

- **Stories**: 016-send-letter, 017-cool-down-suppression, 018-retry-failed-send
- **Standards**: `memory-bank/standards/coding-standards.md` — the clock is injected, and the
  transport is an interface, so a failed send is simulated rather than waited for
- **Previous ADRs**: ADR-0007 (the renderer has no interpreter — the letter's text is data all
  the way to the transport)
- **SRS**: §4.9
