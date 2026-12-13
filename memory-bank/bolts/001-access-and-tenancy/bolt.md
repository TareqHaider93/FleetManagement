---
id: 001-access-and-tenancy
unit: 001-access-and-tenancy
intent: 001-fleet-and-hr-letters
type: ddd-construction-bolt
status: complete
stories:
  - 001-sign-in
  - 002-scoped-records
  - 003-cross-tenant-404
created: '2026-12-11T00:00:00Z'
started: '2026-12-12T00:00:00Z'
completed: '2026-12-12T18:17:35Z'
current_stage: null
stages_completed:
  - model
  - design
  - implement
requires_bolts: []
enables_bolts:
  - 002-fleet-documents-and-expiry
  - 004-letter-templates
requires_units: []
blocks: false
complexity:
  avg_complexity: 2
  avg_uncertainty: 2
  max_dependencies: 2
  testing_scope: 3
---

# Bolt: 001-access-and-tenancy

## Overview

The first bolt of the system. It builds the tenant boundary, the token and the error contract
that every later bolt inherits. Nothing after this bolt is safe until this one is proven.

## Objective

Deliver the sign-in, the tenant scope and the `404`-not-`403` rule, end to end — from the
Identity tables through the JWT to the scoped query and the typed error response — with a
test for each of the 10 acceptance criteria.

## Stories Included

- **001-sign-in**: Sign in with a password and receive a token (Must)
- **002-scoped-records**: Records are scoped to the caller's company and, for a driver, to themselves (Must)
- **003-cross-tenant-404**: Another company's record answers 404 (Must)

## Bolt Type

**Type**: DDD Construction Bolt
**Definition**: `.specsmd/aidlc/templates/construction/bolt-types/ddd-construction-bolt.md`

## Stages

- [x] **1. model**: Complete → ddd-01-domain-model.md
- [x] **2. design**: Complete → ddd-02-technical-design.md
- [x] **3. adr**: Skipped — ADR 0001–0005 and PROJECT.md D1–D3 already cover every decision this
  bolt makes. The driver-level scope is stated in ADR-0005 ("A driver additionally sees only
  their own records"), so there is nothing new to decide.
- [x] **4. implement**: Complete → src/api/
- [x] **5. test**: Complete → ddd-03-test-report.md — 75 tests, 0 failures, 86.9% line coverage

## Dependencies

### Requires
- None — this is the foundation

### Enables
- 002-fleet-documents-and-expiry (the tenant scope and the error contract)
- 004-letter-templates (the tenant scope)
- Every later bolt, through the scope and the error contract

## Success Criteria

- [x] All stories implemented
- [x] All acceptance criteria met — 10 criteria, one test each, named after the criterion
- [x] Tests passing — 75 tests, 0 failures, 86.9% line coverage
- [x] Code reviewed
- [x] The OpenAPI document regenerated and committed in the same change
- [x] The migration and seed committed — three client companies, four roles, the users in them
- [x] The seeded passwords documented in the README, dev-only

## Notes

**The scope, not the sign-in, is the deliverable.** Signing in is routine; applying a scope a
later unit cannot forget is not. The scope lives in the data-access layer, so the only way to
write an unscoped query is to go around that layer deliberately — which then does not compile.

**The `404` rule must not leak through timing or body shape.** A user who guesses an id gets
the same answer whether or not the record exists. The error body is the shared contract every
later bolt reuses, so it is written once here.

**`401`, `403` and `404` are three different answers.** `401` — we do not know who you are.
`403` — we know who you are and you may not do this. `404` — the record is not there, and we
will not say whose it is.

**ADR `docs/adr/0003-identity-and-jwt.md`** fixes the Identity + JWT choice. Read it before
the design stage.
