---
id: 002-fleet-documents-and-expiry
unit: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 004-record-documents
  - 005-expiry-dhaka-time
  - 006-expired-blocks
created: '2026-12-11T00:00:00Z'
started: '2026-12-13T00:00:00Z'
completed: '2026-12-12T18:48:32Z'
current_stage: null
stages_completed:
  - model
requires_bolts:
  - 001-access-and-tenancy
enables_bolts:
  - 003-trips
requires_units:
  - 001-access-and-tenancy
blocks: true
complexity:
  avg_complexity: 2
  avg_uncertainty: 1
  max_dependencies: 1
  testing_scope: 2
---

# Bolt: 002-fleet-documents-and-expiry

## Overview

The trucks, their three legal documents, and the expiry rule that judges them in Dhaka time.
This bolt retires the police-stop scenario: the truck on the road with an expired licence.

## Objective

Deliver the `Truck` and `TruckDocument` entities, the injected clock, the expiry policy
(`expiry_date < today_in_dhaka`) and the refusal that names the expired document — with a test
for each of the 10 acceptance criteria, and a test pinned at the midnight boundary.

## Stories Included

- **004-record-documents**: Record a truck's licence, registration and insurance (Must)
- **005-expiry-dhaka-time**: Expiry status is computed in Dhaka time (Must)
- **006-expired-blocks**: An expired document blocks assignment and names the document (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. implement**: Complete → src/api/
- [x] **4. test**: Complete → ddd-03-test-report.md — 112 tests, 0 failures, 87.4% line coverage

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope and the error contract)

### Enables
- 003-trips (the expiry check that blocks assignment and start)

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 10 criteria, one test each, named after the criterion
- [x] Tests passing — 112 tests, 0 failures, 87.4% line coverage
- [x] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] The migration and seed committed — trucks with documents that are valid, expiring and expired
- [x] A test pinned at the boundary: the same document, judged at 23:59 and at 00:01 the next Dhaka day
- [x] Nothing calls `DateTime.UtcNow` directly — the application reads time through `Common/Clock.cs`, and the only call in the production code is the seam itself

## Notes

**The inclusive-expiry edge is the whole point of this bolt.** The naive reading blocks a
truck at 00:01 on the expiry date, stopping a fleet that was compliant the previous minute,
and producing an unexplainable call to the HR officer. The rule is
`expiry_date < today_in_dhaka`, so the expiry date itself is still valid.

**This bolt computes expiry but blocks nothing.** Story 006 proves the refusal shape; the
blocking itself lands in the next bolt, where the assignment and the start live. That split
keeps this bolt small and proves the rule before anything depends on it.

**Dhaka has no daylight saving**, so UTC+6 all year — but the conversion still goes through
`TimeZoneInfo`, because a hardcoded offset is a silent bug the first time anyone asks about a
different zone.

**`ExpiryDate` is a `date`, not a `datetime`.** A timestamp would drag a timezone into a
value that is a civil day, and the bug would only show up on the day of the expiry.
