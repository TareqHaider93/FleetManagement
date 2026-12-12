---
id: 018-retry-failed-send
unit: 006-letter-dispatch
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 006-letter-dispatch
implemented: true
---

# Story: 018-retry-failed-send

## User Story

**As an** HR officer
**I want** a failed send retried and not counted
**So that** a mail outage neither loses a letter nor burns the cool-down

## Acceptance Criteria

- [ ] **AC18.1** — Given a send that fails, when it is retried, then the retry happens with backoff and the letter is eventually sent.
- [ ] **AC18.2** — Given a failed send, when the cool-down is checked, then the failed send did not consume the window, so the letter is still due.
- [ ] **AC18.3** — Given a failed send, when the transport is a console or file in development, then the failure is visible, and the app runs with no external dependency.

## Technical Notes

- The cool-down is measured from the last **successful** send. This is the rule that stops a
  mail outage from silently skipping every driver in the company for thirty days — nobody
  would notice, because the letters look like they were sent.
- Each attempt gets its own `LetterDeliveryAttempt` row: attempt number, start, completion,
  outcome and error message. A letter that failed twice and succeeded on the third has three
  attempt rows and one successful send date.
- The retry is **in-process with exponential backoff**, capped at a small number of attempts.
  The backoff does not hold a database transaction open.
- The retry path is **synchronous** — it happens inside the run request. The brief does not ask
  for a queue or a background worker, and adding one would mean the retry outlives the
  request, which is a different design with a different operational story.
- A send that fails every attempt is recorded as **failed**, not left pending.
- The transport is an interface, so a test substitutes one that fails on demand. The console
  transport is the development default.

## Dependencies

### Requires
- 016-send-letter (A rule sends a letter in the driver's language)
- 017-cool-down-suppression (A second send inside the cool-down is suppressed)

### Enables
- 020-letter-log (List sent letters and suppressions) — the attempt history is part of the log

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| First attempt fails, second succeeds | Two attempt rows, one successful send, the letter is sent |
| Every attempt fails | The letter is recorded as failed; the cool-down is untouched |
| Failure on the first run, success on the next run | The letter is still due — the failed send consumed nothing |
| The transport throws rather than returning an error | Treated as a failed attempt, not a crash |
| Backoff between attempts | No database transaction is held open |

## Out of Scope

- A background queue or worker
- SMS or WhatsApp delivery
- The dry run — unit 007
