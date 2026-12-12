---
id: 007-dry-run-and-log
unit: 007-dry-run-and-log
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 019-dry-run
  - 020-letter-log
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T20:27:02Z'
current_stage: null
stages_completed:
  - model
  - design
  - adr
requires_bolts:
  - 006-letter-dispatch
enables_bolts:
  - 008-api-contract
requires_units:
  - 006-letter-dispatch
blocks: true
complexity:
  avg_complexity: 1
  avg_uncertainty: 1
  max_dependencies: 1
  testing_scope: 2
---

# Bolt: 007-dry-run-and-log

## Overview

The visibility layer over the dispatch. The dispatch already knows every decision it made;
this bolt makes those decisions readable by the person who has to defend them.

## Objective

Deliver the dry-run mode on the rule run — real letters rendered, nothing sent, the run
traced — and the letter log endpoint with its filters and its suppression reasons — with a
test for each of the 6 acceptance criteria.

## Stories Included

- **019-dry-run**: Dry run renders letters and sends nothing (Must)
- **020-letter-log**: List sent letters and suppressions (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. adr**: Complete → ADR 0010
- [x] **4. implement**: Complete → src/api/
- [x] **5. test**: Complete → ddd-03-test-report.md

## Dependencies

### Requires
- 006-letter-dispatch (the matching, the cool-down check and the rendering)

### Enables
- 008-api-contract (the letter log's paging is audited there)

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 6 criteria, one test each, named after the criterion
- [x] Tests passing — 303 (115 domain, 188 API), 0 failures
- [x] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] A test proving the transport is never called during a dry run
- [x] A test proving a dry run does not consume the cool-down
- [x] The dry run over 50 drivers returns within 2 seconds

## Notes

**A dry run renders the real letter, not a placeholder.** This is the difference between a
dry run and a template preview. HR needs to see the driver's actual name and the actual
expiry date, because the question is "does this letter read correctly for *this* driver", not
"does the template have a name in it".

**A dry run does not consume the cool-down, but it does read it.** It has to, or the preview
would be a lie — HR would see a letter queued for a driver who was already chased, and would
fix the wrong thing.

**The dry run is the same code path with a flag.** A second implementation is a second thing
to keep in step, and this system already has enough places where a letter could be produced
two slightly different ways.

**The log reads the table, it does not reconstruct.** The `Letter` row holds the subject and
body as they were sent. Re-rendering from the current template would be wrong the moment HR
edits a template — the log would show a letter that was never sent.
