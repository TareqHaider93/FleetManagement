# AI-DLC state

<!--
Reconstructed placeholder. The starter supplies this file's structure; the real one records the
current stage, the decisions taken and what is next. Update it from the first prompt onward — the
module instructions require it to stay current.
-->

**Project:** FleetManagement — HR module, project-3 (Fleet and HR letters)
**Repo:** TareqHaider93/FleetManagement (recorded in `SUBMISSION.md`; not yet created or pushed)
**Current stage:** Construction — in progress. Seven of the eight planned bolts are built and
complete: V1 (access and tenancy), V2 (fleet documents and expiry), V3 (trips), V4 (letter
templates), V5 (letter rules), V6 (letter dispatch) and V7 (dry run and letter log). The
intent `001-fleet-and-hr-letters` remains open because one unit is still to be built.

## Stages

| Stage | Status | Notes |
|---|---|---|
| Requirements | Done | BRD, PRD, SRS, personas, epics, stories with acceptance criteria and QA checkpoints, as `.md` under `aidlc-docs/`. Each names its BMAD agent. The Excel companions S2 rule 2 asks for were dropped on the learner's instruction — see §10 of `PROJECT.md`. |
| Design | Done | Architecture diagram and ERD as Mermaid in `aidlc-docs/inception/application-design/`, with the class diagram, three state machines and three sequence diagrams in `uml.md` beside them. Stack and its rationale in `docs/adr/0001`–`0005`. |
| Stories | Done | 23 stories with Given/When/Then criteria in `aidlc-docs/stories/`, each traced to a requirement. Cross-referenced from `memory-bank/story-index.md`. |
| Inception | Awaiting review | The intent `001-fleet-and-hr-letters` is elaborated in `memory-bank/intents/001-fleet-and-hr-letters/`: `requirements.md` (7 FRs, 5 NFR groups), `system-context.md` (C4 diagram), `units.md` (8 units), 8 unit briefs, 23 story files and 8 planned bolts under `memory-bank/bolts/`. The spec.md artifact validator reports zero issues. The last open item is human review. |
| Implementation | In progress | V1, V2, V3, V4, V5, V6 and V7 are built. The API serves `/health`, sign-in, the company and user endpoints, the truck-document endpoints, the versioned mobile trip surface, the letter-template endpoints, the letter-rule endpoints, the letter-dispatch endpoints and the letter log, with Swagger. One bolt remains. |
| Verification | In progress | 303 tests green across the two test projects — 115 domain-invariant tests and 188 API tests. Line coverage on the API project is 87.8%, 89.7% across both; branch coverage 71.1% and 79.9%. |

## The bolts

| Bolt | Unit | Stories | Status |
|---|---|---|---|
| 001-access-and-tenancy | 001-access-and-tenancy | 001, 002, 003 | complete |
| 002-fleet-documents-and-expiry | 002-fleet-documents-and-expiry | 004, 005, 006 | complete |
| 003-trips | 003-trips | 007, 008, 009 | complete |
| 004-letter-templates | 004-letter-templates | 010, 011, 012 | complete |
| 005-letter-rules | 005-letter-rules | 013, 014, 015 | complete |
| 006-letter-dispatch | 006-letter-dispatch | 016, 017, 018 | complete |
| 007-dry-run-and-log | 007-dry-run-and-log | 019, 020 | complete |
| 008-api-contract | 008-api-contract | 021, 022, 023 | planned |

## Decisions taken

| Date | Decision | Where recorded |
|---|---|---|
| 2026-12-11 | Stack: .NET 10 minimal API, EF Core, SQL Server, Docker | `docs/adr/0001`, `0002`; summarised in `aidlc-docs/srs.md` |
| 2026-12-11 | Auth: ASP.NET Core Identity with JWT bearer tokens | `docs/adr/0003` |
| 2026-12-11 | Project layout: one API project, two test projects | `docs/adr/0004` |
| 2026-12-11 | Tenant isolation: `ClientCompanyId` column, scoped in the data-access layer | `docs/adr/0005` |
| 2026-12-11 | Expiry: valid through the end of the expiry date, Dhaka time | `PROJECT.md` D1 |
| 2026-12-11 | Rules are data rows, never code | `PROJECT.md` D2 |
| 2026-12-11 | Cool-down 30 days, keyed and measured from the last successful send | `PROJECT.md` D3 |
| 2026-12-11 | Mobile API version prefix `/api/v1/mobile/v1/...`, the public REST version and the mobile contract version moving independently | `PROJECT.md` O1; `aidlc-docs/srs.md` §4.4 |
| 2026-12-11 | Docker for both the API and the database — a choice, not a module rule | `PROJECT.md` M6 |
| 2026-12-11 | BMAD set up in the project: `_bmad/` created and committed, `core.output_folder` pointed at `aidlc-docs/` | `_bmad/config.toml` |
| 2026-12-13 | The bearer token's lifetime is judged against the injected clock, not the system clock | `src/api/FleetManagement/Auth/ClockLifetimeValidator.cs`; `memory-bank/bolts/002-fleet-documents-and-expiry/ddd-03-test-report.md` |
| 2026-12-13 | A retried trip creation is made harmless by a unique index and an insert-then-catch, not by an application check; a replay answers `200` | `docs/adr/0006`; `aidlc-docs/srs.md` §4.5; `PROJECT.md` O2 |
| 2026-12-13 | All three documents block a trip, and the check runs at the assignment **and again at the start** | `aidlc-docs/srs.md` §4.6; `PROJECT.md` O6 |
| 2026-12-13 | The API test project runs on SQLite, because EF Core's in-memory provider ignores unique indexes | `src/tests/FleetManagement.Api.Tests/Infrastructure/ApiFactory.cs`; `memory-bank/bolts/003-trips/ddd-03-test-report.md` |
| 2026-12-13 | A letter template is rendered by a literal scan for `{{name}}` with no interpreter in the path; the caller supplies the known placeholder names separately from the values | `docs/adr/0007`; `aidlc-docs/srs.md` §4.7 |
| 2026-12-13 | The rule clash key is `(ClientCompanyId, TriggerType)` — the threshold is **not** part of it; the guarantee is a filtered unique index over the active rows | `docs/adr/0008`; `aidlc-docs/srs.md` §4.8; `PROJECT.md` D2 (corrected) |
| 2026-12-13 | The cool-down window opens at the last **successful** send; a failed send consumes nothing, so the letter is still due on the next run | `docs/adr/0009`; `aidlc-docs/srs.md` §4.9; `PROJECT.md` D3 |
| 2026-12-13 | The dry run is a **mode flag on the run route** (`POST /api/v1/letter-rules/{id}/run?mode=dry`), not a separate route; it renders the real letters, sends nothing, does not consume the cool-down, and is traced in both modes | `docs/adr/0010`; `aidlc-docs/srs.md` §4.10; `PROJECT.md` O3 (corrected) |

## Open decisions

O3–O7 in `PROJECT.md` §6 remain open. Each is settled with its reason in the SRS before the slice
that depends on it is written.

## Next

1. **Confirm the inception** — the human review gate on
   `memory-bank/intents/001-fleet-and-hr-letters/inception-log.md`.
2. **Bolt 008 — API contract** — the audit that every list is paged, sortable and filterable
   under one contract, that every error is typed and names the bad field, and that the
   committed OpenAPI document matches the running application.
   The bolt is planned at `memory-bank/bolts/008-api-contract/bolt.md`.
3. Each bolt updates this file as it lands.
