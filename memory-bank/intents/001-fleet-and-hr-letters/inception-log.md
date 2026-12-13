---
intent: 001-fleet-and-hr-letters
created: 2026-12-11T00:00:00Z
completed: '2026-12-13T00:00:00Z'
status: complete
---

# Inception Log: fleet-and-hr-letters

## Overview

**Intent**: The backend for Acme Logistics' fleet and HR letters — safe trips, reliable trips on
a bad network, HR-editable letter rules, and no data crossing between client companies.

**Type**: green-field

**Created**: 2026-12-11

The intent is elaborated from the BMAD documents in `aidlc-docs/`, which are the source of truth.
Nothing here contradicts them; where this file is terser, `aidlc-docs/` has the detail.

## Artifacts Created

| Artifact | Status | File |
|----------|--------|------|
| Requirements | ✅ | requirements.md |
| System Context | ✅ | system-context.md |
| Units | ✅ | units.md |
| Unit Briefs | ✅ | units/*/unit-brief.md |
| Stories | ✅ | units/*/stories/*.md |
| Bolt Plan | ✅ | memory-bank/bolts/*/bolt.md |

## Summary

| Metric | Count |
|--------|-------|
| Functional Requirements | 7 |
| Non-Functional Requirement groups | 5 (performance, scalability, security, reliability, compliance) |
| Units | 8 |
| Stories | 23 |
| Acceptance Criteria | 80 |
| Bolts Planned | 8 |

## Units Breakdown

| Unit | Slice | Stories | Bolt | Priority |
|------|-------|---------|------|----------|
| 001-access-and-tenancy | V1 | 3 | 001-access-and-tenancy | Must |
| 002-fleet-documents-and-expiry | V2 | 3 | 002-fleet-documents-and-expiry | Must |
| 003-trips | V3 | 3 | 003-trips | Must |
| 004-letter-templates | V4 | 3 | 004-letter-templates | Must |
| 005-letter-rules | V5 | 3 | 005-letter-rules | Must |
| 006-letter-dispatch | V6 | 3 | 006-letter-dispatch | Must |
| 007-dry-run-and-log | V7 | 2 | 007-dry-run-and-log | Must |
| 008-api-contract | V8 | 3 | 008-api-contract | Must |

## Decision Log

| Date | Decision | Rationale | Approved |
|------|----------|-----------|----------|
| 2026-12-11 | The intent is one intent, decomposed into 8 units rather than 8 separate intents | The eight slices share one data model and one tenant boundary; splitting them into intents would duplicate the tenancy and the expiry rules across eight trees. The vertical slice remains the unit of *work* — one unit in flight at a time | Yes |
| 2026-12-11 | Unit 001 is access and tenancy, and nothing else | It retires the worst failure — a cross-company leak — so it must be proven first. Mixing in fleet work would hide the boundary inside a larger change | Yes |
| 2026-12-11 | Every unit is a DDD construction bolt | These are business rules, not UI. The DDD bolt has the domain-model stage, which is where the expiry and cool-down rules belong | Yes |
| 2026-12-11 | One bolt per unit | Each unit is one vertical slice and fits in a single bolt. A second bolt inside a unit would mean the slice was too big | Yes |
| 2026-12-11 | The units follow the slice order V1–V8 exactly | The slice order is the risk order: the riskiest assumption is proven first. Reordering the units would reorder the risk | Yes |
| 2026-12-11 | The story files are elaborated from `aidlc-docs/stories/`, and the acceptance criteria are copied unchanged | The BMAD stories are the graded artefact and already carry the QA checkpoints. Rewriting them in the memory bank would create a second source that could drift | Yes |
| 2026-12-11 | The bolt ids are `bolt-{unit-name}-1` — the unit name with its three-digit prefix, then the sequence | The template's `{BBB}-{unit-name}` format keeps the bolt id traceable to its unit without a second lookup table | Yes |
| 2026-12-11 | The `blocks` flag on each bolt is set to `true` for every bolt after the first | The units are strictly sequential — one unit in flight at a time — so each bolt has an incomplete `requires_bolts` entry and is therefore blocked | Yes |

## Scope Changes

| Date | Change | Reason | Impact |
|------|--------|--------|--------|
| 2026-12-11 | The Excel companions to the BMAD documents were dropped | The learner's instruction. S2 rule 2 asks for them; the deviation is recorded in `PROJECT.md` §3.2 and §10 | No impact on this intent — the `.md` documents carry everything |

## Ready for Construction

**Checklist**:
- [x] All requirements documented
- [x] System context defined
- [x] Units decomposed
- [x] Stories created for all units
- [x] Bolts planned
- [x] Human review complete

## Next Steps

1. Human review of the inception is complete — the checklist above is fully ticked.
2. Construction is complete — all eight bolts are built, tested and closed. The build log for
   each is in `memory-bank/bolts/`, and the state file carries the current position.

## Dependencies

The units are strictly sequential. Each one assumes the previous one's tables, tenant scope and
error contract already exist, because a slice is complete end to end — data to service to
endpoint to test.

```text
001-access-and-tenancy
   └─> 002-fleet-documents-and-expiry
          └─> 003-trips
                 └─> 004-letter-templates
                        └─> 005-letter-rules
                               └─> 006-letter-dispatch
                                      └─> 007-dry-run-and-log
                                             └─> 008-api-contract
```

Two units could technically run in parallel, because 002 depends on 001 and 004 depends on
neither of them:

- **004-letter-templates** needs the tenant scope from 001, but not the fleet or trip work. It
  could be built alongside 002 or 003.
- **008-api-contract** audits every endpoint, so it can only run last — it would have nothing to
  audit otherwise.

That is an optimisation, not a plan. **One unit in flight at a time**, because the risk ordering
matters more than the calendar: if the tenancy boundary turns out to be wrong, every unit after
001 has to be redone.
