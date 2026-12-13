---
id: 008-api-contract
unit: 008-api-contract
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 021-paged-lists
  - 022-error-contract
  - 023-openapi-current
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T21:16:50Z'
current_stage: null
stages_completed:
  - model
  - design
  - adr
requires_bolts:
  - 001-access-and-tenancy
  - 002-fleet-documents-and-expiry
  - 003-trips
  - 004-letter-templates
  - 005-letter-rules
  - 006-letter-dispatch
  - 007-dry-run-and-log
enables_bolts: []
requires_units:
  - 001-access-and-tenancy
  - 002-fleet-documents-and-expiry
  - 003-trips
  - 004-letter-templates
  - 005-letter-rules
  - 006-letter-dispatch
  - 007-dry-run-and-log
blocks: true
complexity:
  avg_complexity: 2
  avg_uncertainty: 2
  max_dependencies: 3
  testing_scope: 3
---

# Bolt: 008-api-contract

## Overview

The contract audit. Every list paged, sortable and filterable; every error typed and naming
the bad fields; and the OpenAPI document that matches the code. The last bolt, because it
audits what the other seven built.

## Objective

Deliver the shared paging/sorting/filtering helper and apply it to every list endpoint,
audit and enforce the typed error contract across every endpoint, and commit a regenerated
OpenAPI document with a drift test that fails the build — with a test for each of the 12
acceptance criteria.

## Stories Included

- **021-paged-lists**: Lists are paged, sortable and filterable (Must)
- **022-error-contract**: Errors are typed and name the bad fields (Must)
- **023-openapi-current**: The OpenAPI document matches the code (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. adr**: Complete → ADR 0011
- [x] **4. implement**: Complete → src/api/
- [x] **5. test**: Complete → ddd-03-test-report.md

## Dependencies

### Requires
- 001-access-and-tenancy
- 002-fleet-documents-and-expiry
- 003-trips
- 004-letter-templates
- 005-letter-rules
- 006-letter-dispatch
- 007-dry-run-and-log

### Enables
- Nothing — this is the last bolt before verification

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 12 criteria, one test each, named after the criterion
- [x] Tests passing — 347 tests (136 domain, 211 API), 0 failures, 89.19% line coverage on the API project
- [x] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] A drift test that fails the build when the committed document does not match the code
- [x] Every list endpoint paged, with the sort and filter columns allow-listed
- [x] The cross-tenant `404` rule re-checked on every endpoint, not only on unit 001's

## Notes

**This bolt is an audit, so the risk is finding something.** The honest expectation is that
it surfaces at least one endpoint that does not follow the contract, because seven units built
independently. That is the point of doing it last and as its own unit rather than as a
"cleanup" at the end.

**The shared helper is opt-in, not magic.** A middleware cannot add paging to a handler that
returns a list — the handler has to call the helper. The way to make that reliable is to have
exactly one list shape in the system, so a handler that returns the wrong type does not
compile.

**The sort allow-list is not optional.** Sorting on an arbitrary column is an unindexed scan
at best, and at worst a way to order by a column the caller guessed. Each endpoint declares
its sortable columns; anything else is a `422` naming the field.

**The OpenAPI drift test is the cheapest insurance in the system.** Generating the document
from the running application is only half of it — the other half is comparing that output
against the committed file and failing the build on a difference.

**Cross-tenant `404` is checked everywhere, not once.** Unit 001 proves it for the records
that existed then. By this unit there are seven more endpoints that could each have forgotten
the rule.
