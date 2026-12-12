---
id: 019-dry-run
unit: 007-dry-run-and-log
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 007-dry-run-and-log
implemented: true
---

# Story: 019-dry-run

## User Story

**As an** HR officer
**I want** a dry run that renders the letters and sends nothing
**So that** I can act on a rule before it goes out

## Acceptance Criteria

- [ ] **AC19.1** — Given an active rule, when I dry run it for a set of drivers, then the rendered letters, in both languages, are returned.
- [ ] **AC19.2** — Given the same dry run, when I check what was sent, then nothing was sent.
- [ ] **AC19.3** — Given a dry run, when I inspect the log, then it is recorded as a dry run, so HR can act on the output.

## Technical Notes

- The dry run is a **mode flag on the run path**, not a second implementation. The same
  evaluator and the same renderer run; the difference is that the transport is never called
  and the rendered letters are returned in the response instead of being written as sent.
  A second implementation would be a second thing to keep in step.
- The dry run renders the **real** letters — the driver's actual name, the actual expiry
  date, the actual sentence. A preview with placeholders in it tells HR nothing about whether
  the letter reads correctly for *this* driver.
- The dry run **does** evaluate the cool-down, and shows what it would suppress, but it does
  **not consume** the window. It has to read it, or the preview would be a lie.
- The run is recorded in a `RuleRun` row with its mode and its counts, so "we only tested it"
  is an evidenced claim rather than an assertion.
- The endpoint is `POST /api/v1/letter-rules/{id}/run?mode=dry`.

## Dependencies

### Requires
- 006-letter-dispatch — the matching, the cool-down check and the rendering all come from there

### Enables
- 020-letter-log (List sent letters and suppressions)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Dry run over 50 drivers | 50 rendered letters returned, nothing sent |
| Driver inside the cool-down | Shown as would-be-suppressed; the window is unchanged |
| Rule with no matching driver | An empty result, and the run is still recorded |
| Dry run twice | Two run records, neither of which sent anything |
| The transport is instrumented | It is never called during a dry run |

## Out of Scope

- Editing a rule from the dry-run output
- The letter log's paging and filtering — story 020 and unit 008
