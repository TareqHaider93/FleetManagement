---
unit: 007-dry-run-and-log
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Dry Run and Letter Log

## Purpose

Two things HR needs before and after a run: a **dry run** that renders the real letters and
sends nothing, and a **letter log** that shows what was sent and what was suppressed, and why.

It comes seventh because it is the visibility layer over the dispatch. The dispatch already
knows every decision it made; this unit makes those decisions readable by the person who has
to defend them.

## Scope

### In Scope
- The dry-run mode on the rule run: the letters are rendered with the real driver details and
  returned, and nothing is sent
- The auditable trace that a dry run happened
- The letter log endpoint, listing sent letters and the suppression reason for each one
- The filter on the log — by driver, by rule, by status

### Out of Scope
- The matching, the cool-down check and the rendering — unit 006. A dry run is a dispatch that
  stops before sending, so it reuses all of it
- The rule and its validation — unit 005
- Paging, sorting and filtering applied to *every* list — unit 008, which audits the lists this
  unit adds
- Editing a letter after it is sent — the sent text is the record

---

## Assigned Requirements

| FR | Requirement | Priority |
|----|-------------|----------|
| FR-5 | A rule can be run as a dry run — the letters are rendered with the real details and nothing is sent | Must |

---

## Domain Concepts

### Key Entities
| Entity | Description | Attributes |
|--------|-------------|------------|
| `Letter` | The row the log reads. Created in unit 006. | `Id`, `ClientCompanyId`, `DriverId`, `RuleId`, `TemplateId`, `Language`, `Subject`, `Body`, `Status`, `SuppressionReason?`, `SentAtUtc?`, `CreatedAtUtc` |
| `RuleRun` | One execution of a rule — real or dry. The trace that a dry run happened. | `Id`, `ClientCompanyId`, `RuleId`, `Mode`, `StartedAtUtc`, `CompletedAtUtc?`, `MatchedCount`, `SentCount`, `SuppressedCount` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `RunDry` | Execute a rule without sending | The rule id | The rendered letters, and a dry-run trace |
| `ListLetters` | Read the letter log | The scope, the filters | The letters with their status and suppression reason |
| `RecordRun` | Record that a run happened, and how it went | The rule, the mode, the counts | The run trace |

---

## Story Summary

| Metric | Count |
|--------|-------|
| Total Stories | 2 |
| Must Have | 2 |
| Should Have | 0 |
| Could Have | 0 |

### Stories
| Story ID | Title | Priority | Status |
|----------|-------|----------|--------|
| 019-dry-run | Dry run renders letters and sends nothing | Must | Complete |
| 020-letter-log | List sent letters and suppressions | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| 001-access-and-tenancy | The tenant scope — the letter log is scoped to a client company |
| 006-letter-dispatch | The matching, the cool-down check and the rendering all come from there |

### Depended By
| Unit | Reason |
|------|--------|
| 008-api-contract | It audits the letter log's paging, sorting and filtering |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| None | The dry run sends nothing, so it needs no transport | Low |

---

## Technical Context

### Suggested Technology
The dry run is a mode flag on the run path, not a second implementation. The same evaluator
and the same renderer run; the difference is that the transport is never called and the letters
are returned in the response instead of being written as sent. The `RuleRun` row is written in
both modes, with the mode recorded, so the trace of a dry run exists.

The letter log reads the `Letter` table through the same tenant-scoped data access as every
other endpoint — the scope is applied in the data layer, not by a filter in the endpoint.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| `FleetDbContext` | DB | EF Core |
| `POST /api/v1/letter-rules/{id}/run?mode=dry` | API | REST |
| `GET /api/v1/letters` | API | REST |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Rule runs | SQL | One per run — small | Permanent — the trace |
| Letters | SQL | Read by the log; written in unit 006 | Permanent |

---

## Constraints

- **A dry run sends nothing.** Not "sends to a sandbox" — nothing leaves the process. The
  mail transport is not called at all.
- **A dry run renders the real letters.** Real driver names, real document dates, the real
  text. A preview with placeholders in it tells HR nothing about whether the letter is right.
- **A dry run is traced.** The run is recorded with its mode and its counts, so "we only
  tested it" is an evidenced claim rather than an assertion.
- **A dry run does not consume the cool-down.** It evaluates the cool-down to show what would
  be suppressed, but a dry run is not a send, so it does not move the window.
- **The log shows the suppression reason.** A suppressed letter is in the log with the reason
  it was suppressed; a log entry with no reason is an unanswered question.
- **The log is scoped.** Only the caller's own company's letters appear.
- **The sent text is the record.** A sent letter's subject and body are kept as they were
  sent, and are not recomputed from a template that may have changed since.

---

## Success Criteria

### Functional
- [x] A dry run returns a rendered letter for each matching driver
- [x] The rendered letter carries the driver's real name and details
- [x] A dry run sends nothing — the transport is never called
- [x] A dry run does not consume the cool-down
- [x] A dry run shows which letters *would* be suppressed by the cool-down
- [x] The dry run is recorded, with its mode and its counts
- [x] The letter log lists the sent letters for the caller's company
- [x] The letter log lists the suppressed letters with the reason for each
- [x] The letter log can be filtered by driver, by rule and by status
- [x] The letter log does not show another company's letters
- [x] A letter's subject and body in the log are the ones that were sent, not a re-rendering
      of a template edited since

### Non-Functional
- [x] A dry run over 50 drivers returns within 2 seconds
- [ ] The letter log query is indexed on the scope and the filters — *not test-enforced: the suite has no query counter, so this is true by inspection of the code rather than by a test.*
- [ ] No letter body or driver phone number is written to the application log — *not test-enforced: the suite has no log capture, so this is true by inspection of the code rather than by a test.*

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 007-dry-run-and-log | DDD | 019-dry-run, 020-letter-log | The dry-run mode and the letter log — the evidence that a run happened and what it decided |

---

## Notes

**A dry run renders the real letter, not a placeholder.** This is the difference between a
dry run and a template preview. HR needs to see the driver's actual name, the actual expiry
date and the actual sentence — because the question they are trying to answer is "does this
letter read correctly for *this* driver", not "does the template have a name in it".

**A dry run does not consume the cool-down, but it does read it.** It has to, or the preview
would be a lie — HR would see a letter queued for a driver who was already chased, and would
fix the wrong thing. So the dry run evaluates the cool-down and shows what it would suppress,
and then changes nothing.

**The dry run is the same code path with a flag.** Not a parallel implementation. A second
implementation is a second thing to keep in step, and this system already has enough places
where a letter could be produced two slightly different ways. The mode decides whether the
transport is called and where the rendered letters go — that is the whole difference.

**The log reads the table, it does not reconstruct.** The `Letter` row holds the subject and
body as they were sent. Re-rendering from the current template would be wrong the moment HR
edits a template — the log would show a letter that was never sent.
