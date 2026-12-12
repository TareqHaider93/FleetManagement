---
created: 2026-12-11T00:00:00Z
updated: 2026-12-13T00:00:00Z
---

# Story Index

The 23 user stories, traced from the business requirement to the acceptance criterion to the
vertical slice that delivers it and the test that proves it.

**The stories themselves live in `aidlc-docs/stories/`** — one file per story, written by Sofia
the Product Owner, each with its Given/When/Then acceptance criteria and the QA checkpoint that
proves it. This index is the cross-reference; the story files are the source.

When a story is elaborated into the memory bank during a Construction bolt, its memory-bank
file is created under `memory-bank/intents/{intent}/units/{unit}/stories/` and listed here with
its `aidlc-docs/stories/` counterpart.

---

## The stories

| # | Story | Epic | Slice | Requirements | Criteria | Status | BMAD story file |
|---|---|---|---|---|---|---|---|
| 001 | Sign in with a password and receive a token | E1 | V1 | R3, R7 | 5 | complete | `aidlc-docs/stories/001-sign-in.md` |
| 002 | Records are scoped to the caller's company and, for a driver, to themselves | E1 | V1 | R3 | 3 | complete | `aidlc-docs/stories/002-scoped-records.md` |
| 003 | Another company's record answers 404 | E1 | V1 | R3 | 2 | complete | `aidlc-docs/stories/003-cross-tenant-404.md` |
| 004 | Record a truck's licence, registration and insurance | E2 | V2 | R1 | 4 | complete | `aidlc-docs/stories/004-record-documents.md` |
| 005 | Expiry status is computed in Dhaka time | E2 | V2 | R1 | 4 | complete | `aidlc-docs/stories/005-expiry-dhaka-time.md` |
| 006 | An expired document blocks assignment and names the document | E2, E3 | V2, V3 | R1 | 4 | complete | `aidlc-docs/stories/006-expired-blocks.md` |
| 007 | Assign a truck and a driver to a trip | E3 | V3 | R1, R2 | 3 | complete | `aidlc-docs/stories/007-assign-trip.md` |
| 008 | A retried trip creation returns the original trip | E3 | V3 | R2 | 3 | complete | `aidlc-docs/stories/008-idempotent-trip.md` |
| 009 | Start a trip through the versioned mobile API | E3 | V3 | R1, R2 | 4 | complete | `aidlc-docs/stories/009-start-trip-mobile.md` |
| 010 | Create and edit a template as plain text | E4 | V4 | R6, R8 | 3 | complete | `aidlc-docs/stories/010-templates.md` |
| 011 | A template renders in the driver's language | E4 | V4 | R8 | 4 | complete | `aidlc-docs/stories/011-render-bilingual.md` |
| 012 | Template text is never executed | E4 | V4 | R6 | 2 | complete | `aidlc-docs/stories/012-templates-never-execute.md` |
| 013 | Create a rule as data and validate it | E5 | V5 | R4 | 4 | complete | `aidlc-docs/stories/013-create-rule.md` |
| 014 | Activate a rule and retire the previous one atomically | E5 | V5 | R4 | 4 | complete | `aidlc-docs/stories/014-activate-rule.md` |
| 015 | Two rules for one trigger cannot both be active | E5 | V5 | R4 | 2 | complete | `aidlc-docs/stories/015-no-rule-clash.md` |
| 016 | A rule sends a letter in the driver's language | E6 | V6 | R4 | 3 | complete | `aidlc-docs/stories/016-send-letter.md` |
| 017 | A second send inside the cool-down is suppressed | E6 | V6 | R4 | 5 | complete | `aidlc-docs/stories/017-cool-down-suppression.md` |
| 018 | A failed send is retried and does not consume the cool-down | E6 | V6 | R4 | 3 | complete | `aidlc-docs/stories/018-retry-failed-send.md` |
| 019 | Dry run renders letters and sends nothing | E7 | V7 | R5 | 3 | complete | `aidlc-docs/stories/019-dry-run.md` |
| 020 | List sent letters and suppressions | E7 | V7 | R5 | 3 | complete | `aidlc-docs/stories/020-letter-log.md` |
| 021 | Lists are paged, sortable and filterable | E8 | V8 | R7 | 3 | complete | `aidlc-docs/stories/021-paged-lists.md` |
| 022 | Errors are typed and name the bad fields | E8 | V8 | R7 | 6 | complete | `aidlc-docs/stories/022-error-contract.md` |
| 023 | The OpenAPI document matches the code | E8 | V8 | R7 | 3 | complete | `aidlc-docs/stories/023-openapi-current.md` |

80 acceptance criteria across the 23 stories. 17 stories complete, 6 planned.

The status is the memory-bank story's own, set by the framework's `bolt-complete.cjs` when the
bolt that carries the story lands. The BMAD story files stay the requirements source and carry
no status — the criteria they hold are the criteria the suite is written against.

---

## Requirements to slices

| Requirement | Stories | Slices |
|---|---|---|
| R1 — An expired document blocks assignment and trip start, in Dhaka time | 004, 005, 006, 007, 009 | V2, V3 |
| R2 — A versioned mobile API, and a retry never makes a second trip | 007, 008, 009 | V3 |
| R3 — Every record belongs to one client company | 001, 002, 003 | V1 |
| R4 — HR rules as data, one letter per cool-down, in the driver's language, retried on failure | 013, 014, 015, 016, 017, 018 | V5, V6 |
| R5 — A dry run sends nothing | 019, 020 | V7 |
| R6 — Templates are text and are never run as code | 010, 012 | V4 |
| R7 — The API is the product: typed errors, paged lists, a current OpenAPI document | 001, 021, 022, 023 | V8 |
| R8 — Letters correct in both languages | 010, 011 | V4 |

## The slice order

Ordered by the risk each slice retires, riskiest first. One slice in flight at a time; a slice
is finished before the next begins. The full definition of done is in `PROJECT.md` §8.4.

| Slice | Retires |
|---|---|
| V1 | A cross-company leak, and unauthenticated access |
| V2 | The police-stop scenario: an expired licence and insurance on the road |
| V3 | An unsafe trip at trip start, and a duplicate trip from a dropped signal |
| V4 | Bilingual correctness, and template text that could be executed |
| V5 | The "rules clash" ambiguity, and rules HR cannot change without a release |
| V6 | Duplicate and missing letters |
| V7 | A dry run HR cannot read and act on |
| V8 | The "API is the product" feel |
