---
id: 006-letter-dispatch
unit: 006-letter-dispatch
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 016-send-letter
  - 017-cool-down-suppression
  - 018-retry-failed-send
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T20:04:38Z'
current_stage: null
stages_completed:
  - model
  - design
  - adr
requires_bolts:
  - 001-access-and-tenancy
  - 004-letter-templates
  - 005-letter-rules
enables_bolts:
  - 007-dry-run-and-log
requires_units:
  - 001-access-and-tenancy
  - 004-letter-templates
  - 005-letter-rules
blocks: true
complexity:
  avg_complexity: 3
  avg_uncertainty: 3
  max_dependencies: 3
  testing_scope: 3
---

# Bolt: 006-letter-dispatch

## Overview

The largest bolt. The evaluator, the cool-down guard, the language choice and the retry path
together. Each of them is a way to get the wrong number of letters into the world — which is
the failure HR actually notices.

## Objective

Deliver the `Letter` and `LetterDeliveryAttempt` entities, the row-reading evaluator, the
cool-down guard keyed on (company, driver, rule, template, language) and measured from the
last **successful** send, the `IMailer` interface with its console transport, and the
retry-with-backoff path — with a test for each of the 13 acceptance criteria.

## Stories Included

- **016-send-letter**: A rule sends a letter in the driver's language (Must)
- **017-cool-down-suppression**: A second send inside the cool-down is suppressed (Must)
- **018-retry-failed-send**: A failed send is retried and does not consume the cool-down (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. implement**: Complete → src/api/ (ADR 0009 recorded the cool-down's measurement point)
- [ ] **4. test**: Pending → ddd-03-test-report.md

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope — the cool-down is keyed on the company)
- 004-letter-templates (the renderer)
- 005-letter-rules (the rule to run)

### Enables
- 007-dry-run-and-log (the dry run is a dispatch that stops before sending)

## Success Criteria

- [ ] All stories implemented
- [ ] All acceptance criteria met — 13 criteria, one test each, named after the criterion
- [ ] Tests passing
- [ ] Code reviewed
- [ ] The OpenAPI document regenerated and committed in the same change
- [ ] The migration and seed committed — sent, suppressed and failed letters
- [ ] A test proving a failed send leaves the cool-down untouched
- [ ] A test proving the language is part of the cool-down key
- [ ] The run over 50 drivers completes within 2 seconds

## Notes

**The cool-down is measured from the last successful send, and that is the whole bolt.** The
naive implementation marks the letter as sent when it is handed to the transport, and a mail
outage then means every driver silently loses their warning letter for thirty days. Nobody
notices, because the letters look like they were sent.

**The language is part of the cool-down key — a real trade-off.** A driver who switches from
English to Bangla gets the Bangla letter immediately, rather than going silent for a month.
The alternative — one window per driver per rule — is worse.

**The evaluator reads rows and never evaluates stored text.** The rule's conditions are
structured fields compared with `>=` and `<=`; no expression is parsed and no condition is
compiled.

**The run is synchronous.** The brief does not ask for a queue or a worker, and adding one
would mean the retry outlives the request — a different design with a different operational
story.

**A suppressed letter is recorded, not dropped.** HR asking "why did driver X not get the
licence letter?" must have an answer, and the answer is a row.
