# AI-DLC state

<!--
Reconstructed placeholder. The starter supplies this file's structure; the real one records the
current stage, the decisions taken and what is next. Update it from the first prompt onward — the
module instructions require it to stay current.
-->

**Project:** FleetManagement — HR module, project-3 (Fleet and HR letters)
**Repo:** TareqHaider93/FleetManagement (recorded in `SUBMISSION.md`; not yet created or pushed)
**Current stage:** Construction — in progress. Two of the eight planned bolts are built and
complete: V1 (access and tenancy) and V2 (fleet documents and expiry). The intent
`001-fleet-and-hr-letters` remains open because six units are still to be built.

## Stages

| Stage | Status | Notes |
|---|---|---|
| Requirements | Done | BRD, PRD, SRS, personas, epics, stories with acceptance criteria and QA checkpoints, as `.md` under `aidlc-docs/`. Each names its BMAD agent. The Excel companions S2 rule 2 asks for were dropped on the learner's instruction — see §10 of `PROJECT.md`. |
| Design | Done | Architecture diagram and ERD as Mermaid in `aidlc-docs/inception/application-design/`, with the class diagram, three state machines and three sequence diagrams in `uml.md` beside them. Stack and its rationale in `docs/adr/0001`–`0005`. |
| Stories | Done | 23 stories with Given/When/Then criteria in `aidlc-docs/stories/`, each traced to a requirement. Cross-referenced from `memory-bank/story-index.md`. |
| Inception | Awaiting review | The intent `001-fleet-and-hr-letters` is elaborated in `memory-bank/intents/001-fleet-and-hr-letters/`: `requirements.md` (7 FRs, 5 NFR groups), `system-context.md` (C4 diagram), `units.md` (8 units), 8 unit briefs, 23 story files and 8 planned bolts under `memory-bank/bolts/`. The spec.md artifact validator reports zero issues. The last open item is human review. |
| Implementation | In progress | V1 and V2 are built. The API serves `/health`, sign-in, the company and user endpoints, and the truck-document endpoints, with Swagger. Six bolts remain. |
| Verification | In progress | 112 tests green across the two test projects — 21 domain-invariant tests and 91 API tests. Line coverage on the API project is 87.4%. |

## The bolts

| Bolt | Unit | Stories | Status |
|---|---|---|---|
| 001-access-and-tenancy | 001-access-and-tenancy | 001, 002, 003 | complete |
| 002-fleet-documents-and-expiry | 002-fleet-documents-and-expiry | 004, 005, 006 | complete |
| 003-trips | 003-trips | 007, 008, 009 | planned |
| 004-letter-templates | 004-letter-templates | 010, 011, 012 | planned |
| 005-letter-rules | 005-letter-rules | 013, 014, 015 | planned |
| 006-letter-dispatch | 006-letter-dispatch | 016, 017, 018 | planned |
| 007-dry-run-and-log | 007-dry-run-and-log | 019, 020 | planned |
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

## Open decisions

O2–O7 in `PROJECT.md` §6 remain open. Each is settled with its reason in the SRS before the slice
that depends on it is written.

## Next

1. **Confirm the inception** — the human review gate on
   `memory-bank/intents/001-fleet-and-hr-letters/inception-log.md`.
2. **Bolt 003 — trips** — the `Trip` and `Driver` entities, the assignment and the start, and
   the versioned mobile API. This is where the expiry rule from bolt 002 starts blocking.
   The bolt is planned at `memory-bank/bolts/003-trips/bolt.md`.
3. Each bolt updates this file as it lands.
