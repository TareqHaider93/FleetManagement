# AI-DLC state

<!--
Reconstructed placeholder. The starter supplies this file's structure; the real one records the
current stage, the decisions taken and what is next. Update it from the first prompt onward — the
module instructions require it to stay current.
-->

**Project:** FleetManagement — HR module, project-3 (Fleet and HR letters)
**Repo:** TareqHaider93/FleetManagement (recorded in `SUBMISSION.md`; not yet created or pushed)
**Current stage:** Inception — complete, awaiting human review. The spec.md AI-DLC project is
initialised and the intent `001-fleet-and-hr-letters` is elaborated: requirements, system
context, 8 units with their briefs, 23 stories and 8 planned bolts, all under `memory-bank/`.
No code beyond the scaffold has been written.

## Stages

| Stage | Status | Notes |
|---|---|---|
| Requirements | Done | BRD, PRD, SRS, personas, epics, stories with acceptance criteria and QA checkpoints, as `.md` under `aidlc-docs/`. Each names its BMAD agent. The Excel companions S2 rule 2 asks for were dropped on the learner's instruction — see §10 of `PROJECT.md`. |
| Design | Done | Architecture diagram and ERD as Mermaid in `aidlc-docs/inception/application-design/`, with the class diagram, three state machines and three sequence diagrams in `uml.md` beside them. Stack and its rationale in `docs/adr/0001`–`0005`. |
| Stories | Done | 23 stories with Given/When/Then criteria in `aidlc-docs/stories/`, each traced to a requirement. Cross-referenced from `memory-bank/story-index.md`. |
| Inception | Awaiting review | The intent `001-fleet-and-hr-letters` is elaborated in `memory-bank/intents/001-fleet-and-hr-letters/`: `requirements.md` (7 FRs, 5 NFR groups), `system-context.md` (C4 diagram), `units.md` (8 units), 8 unit briefs, 23 story files and 8 planned bolts under `memory-bank/bolts/`. The spec.md artifact validator reports zero issues. The last open item is human review. |
| Implementation | Not started | Scaffold only: solution, one API project, two test projects, Dockerfile, compose, Makefile. The API serves `/health` and Swagger. |
| Verification | Not started | The test projects hold smoke tests only. The real suite arrives with the vertical slices (V1–V8 in `PROJECT.md` §8.4). |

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

## Open decisions

O2–O7 in `PROJECT.md` §6 remain open. Each is settled with its reason in the SRS before the slice
that depends on it is written.

## Next

1. **Confirm the inception** — the human review gate on
   `memory-bank/intents/001-fleet-and-hr-letters/inception-log.md`.
2. **Start vertical slice V1** — sign-in and tenant scoping — test first, then the minimum code.
   The bolt is planned at `memory-bank/bolts/001-access-and-tenancy/bolt.md`.
3. Each slice updates this file as it lands.
