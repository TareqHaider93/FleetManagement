# Audit log

<!--
Reconstructed placeholder. Append-only record of what AI-DLC and BMAD did, in order: which stage
ran, which agent produced which document, and which approval gates were passed. The module
instructions require this to be current from the first prompt.
-->

| # | Date | Stage | Actor | Action | Gate |
|---|---|---|---|---|---|
| 1 | 2026-12-11 | — | Learner | Read the project-3 brief, the module instructions and the assessment dos/don'ts. Ingested them into `docs/notes/`. | — |
| 2 | 2026-12-11 | — | Learner | Recorded decisions, guardrails and the vertical slice plan in `PROJECT.md`. | — |
| 3 | 2026-12-11 | Setup | Learner | Chose the stack (.NET 10 minimal API, EF Core, SQL Server, Docker) and recorded the rationale in `docs/adr/`. | — |
| 4 | 2026-12-11 | Setup | Learner | Scaffolded the solution, Docker files, `aidlc-docs/` skeleton and the reconstructed AI-DLC rules. | — |
| 5 | 2026-12-11 | Requirements | Mary, the Business Analyst | Wrote the BRD (`aidlc-docs/brd.md`) from the brief: business context, goals, stakeholders, scope, constraints, open questions. | — |
| 6 | 2026-12-11 | Requirements | John, the Product Manager | Wrote the PRD (`aidlc-docs/prd.md`): personas' needs, functional and non-functional requirements, success measures. | — |
| 7 | 2026-12-11 | Design | Winston, the System Architect | Wrote the SRS (`aidlc-docs/srs.md`) including the stack rationale the module rules require, the four open decisions with their reasons, the functional requirements and the data model. | — |
| 8 | 2026-12-11 | Design | Winston, the System Architect | Drew the architecture diagram and the ERD as Mermaid in `aidlc-docs/inception/application-design/`. | — |
| 9 | 2026-12-11 | Requirements | Sally, the UX Designer | Wrote the personas (`aidlc-docs/personas.md`) — the people who use the API, with their goals and their pain. | — |
| 10 | 2026-12-11 | Stories | Sofia, the Product Owner | Wrote the epics (`aidlc-docs/epics.md`) and 23 user stories with Given/When/Then acceptance criteria (`aidlc-docs/stories/`), each traced to a requirement. | — |
| 11 | 2026-12-11 | Verification | Sofia, the Product Owner | Wrote the QA checkpoints (`aidlc-docs/qa-checkpoints.md`) — each names the test that proves it, so the suite becomes the regression suite. | — |
| 12 | 2026-12-11 | Setup | Learner | Set BMAD up in the project: `_bmad/` created and committed, `core.output_folder` pointed at `aidlc-docs/`. Named the BMAD agent on every business document. | — |
| 13 | 2026-12-11 | Requirements | Learner | Ratified O1 — the mobile API version prefix `/api/v1/mobile/v1/...` — and recorded the reason in `PROJECT.md` §6 and `srs.md` §4.4. | — |
| 14 | 2026-12-11 | Setup | Learner | Fixed the container test path: added a `test` stage to the Dockerfile and a `test` service to the compose file, so `make test` runs the whole suite in a container and the coverage report survives on the host. | — |
| 15 | 2026-12-11 | Stories | Sofia, the Product Owner | Wrote the 23 user-story files in `aidlc-docs/stories/`, with 80 acceptance criteria in Given/When/Then form, each naming the QA checkpoint that proves it. Linked the epics to their stories. |
| 16 | 2026-12-11 | Build | Learner | Upgraded the packages carrying known advisories (Identity.EntityFrameworkCore 10.0.16, Extensions.Identity.Core 10.0.16, System.Security.Cryptography.Pkcs 10.0.13, Bcl.Cryptography 10.0.16) so the build carries no high or critical security holes. The build is clean with zero warnings. |
| 17 | 2026-12-11 | Build | Learner | Generated the committed OpenAPI document `docs/api/openapi.yaml` from the running application, so the contract in the repository is the contract the code serves. |
| 18 | 2026-12-11 | Build | Learner | Made a fresh clone runnable with no setup: every compose variable now has a dev-only default, and `make test` was verified green on a reset volume with no `.env` present. |
| 19 | 2026-12-11 | Verification | Learner | Added `coverlet.collector` to both test projects — `--collect:"XPlat Code Coverage"` had been failing with "Could not find data collector" — and confirmed the containerised run writes a valid cobertura report to the host `coverage/` directory. |
| 20 | 2026-12-11 | Verification | Learner | Swept all 95 tracked files for secrets. Only variable references and labelled placeholders were found; no `.env`, no throwaway development password and no credential in the OpenAPI document. | — |
| 21 | 2026-12-11 | Setup | Learner | **Deviation from S2 rule 2 — the Excel companions dropped.** The module instructions ask for the seven business documents "in `.md` files **and in Excel files**". On the learner's instruction the seven `.xlsx` files and the generator `tools/make_xlsx.py` were removed, so the documents exist only as `.md`. The `.md` files carry the same content the workbooks held, so nothing was lost but the Excel format. Recorded in `PROJECT.md` §3.2 and §10 so a reviewer sees a deliberate decision rather than an omission. | — |
| 22 | 2026-12-11 | Design | Winston, the System Architect | Added the UML diagrams in `aidlc-docs/inception/application-design/uml.md`: the class diagram of the domain and its abstractions, three state machines (trip, letter, letter rule), and three sequence diagrams (sign-in with the tenant scope, idempotent trip creation, letter dispatch with its cool-down). All seven Mermaid blocks in that folder and in `architecture.md` were rendered with mermaid-cli and confirmed to parse. | — |
| 23 | 2026-12-11 | Setup | Learner | **The spec.md AI-DLC project was initialised.** `memory-bank/` now holds `project.yaml` (project type `backend-api`), the three required standards — `standards/tech-stack.md`, `standards/data-stack.md`, `standards/coding-standards.md` — the decision index of the five ADRs, the project context (`project/project-brief.md`, `conventions.md`, `team.md`), the story index cross-referencing all 23 stories and their 80 acceptance criteria, and the operations context. The spec.md artifact validator reports zero issues. | — |
| 24 | 2026-12-12 | Inception | Learner | **The spec.md AI-DLC intent was created and elaborated.** `memory-bank/intents/001-fleet-and-hr-letters/` holds `requirements.md` (7 FRs, 5 NFR groups, 5 assumptions, 6 open questions all resolved), `system-context.md` (the C4 context diagram, validated with mermaid-cli), `units.md` (8 units in risk order, with the dependency graph and the coverage check mapping all 23 stories to a unit and an FR), and `inception-log.md`. | — |
| 25 | 2026-12-12 | Inception | Learner | **The 8 unit briefs were written** — `units/*/unit-brief.md`, each with its purpose, in and out of scope, assigned requirements, domain concepts, dependencies, technical context, constraints, success criteria and notes. The unit of work stays the vertical slice: one unit in flight at a time. | — |
| 26 | 2026-12-12 | Inception | Learner | **The 23 story files were created** — `units/*/stories/*.md`, with the acceptance criteria copied unchanged from `aidlc-docs/stories/`, plus the technical notes, dependencies, edge cases and out-of-scope each story needs to be built from. The BMAD stories stay the single source, so the two cannot drift. | — |
| 27 | 2026-12-12 | Inception | Learner | **The 8 bolts were planned** — `memory-bank/bolts/{unit}/bolt.md`, one DDD construction bolt per unit, with the stories each covers, its dependencies and its success criteria. The bolt ids follow the framework's `{BBB}-{unit-name}` pattern so the artifact validator passes. The validator reports zero issues. | — |

## Pending

- The inception is complete but **not yet confirmed by the human reviewer** — the last open
  item on the checklist in `memory-bank/intents/001-fleet-and-hr-letters/inception-log.md`.
- No vertical slice has been implemented. The API serves `/health` and Swagger only.
- The real test suite has not been written; the test projects hold smoke tests only.
- The GitHub repository does not exist yet; nothing has been pushed.
