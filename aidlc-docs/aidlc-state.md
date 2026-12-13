# AI-DLC state

<!--
Reconstructed placeholder. The starter supplies this file's structure; the real one records the
current stage, the decisions taken and what is next. Update it from the first prompt onward — the
module instructions require it to stay current.
-->

**Project:** FleetManagement — HR module, project-3 (Fleet and HR letters)
**Repo:** TareqHaider93/FleetManagement (public, recorded in `SUBMISSION.md`, `main` pushed)
**Current stage:** Construction — complete. All eight planned bolts are built and complete:
V1 (access and tenancy), V2 (fleet documents and expiry), V3 (trips), V4 (letter templates),
V5 (letter rules), V6 (letter dispatch), V7 (dry run and letter log) and V8 (API contract).
The intent `001-fleet-and-hr-letters` is complete, and the human review gate on the inception
is closed.

## Stages

| Stage | Status | Notes |
|---|---|---|
| Requirements | Done | BRD, PRD, SRS, personas, epics, stories with acceptance criteria and QA checkpoints, as `.md` under `aidlc-docs/`. Each names its BMAD agent. The Excel companions S2 rule 2 asks for were dropped on the learner's instruction — see §10 of `PROJECT.md`. |
| Design | Done | Architecture diagram and ERD as Mermaid in `aidlc-docs/inception/application-design/`, with the class diagram, three state machines and three sequence diagrams in `uml.md` beside them. Stack and its rationale in `docs/adr/0001`–`0005`. |
| Stories | Done | 23 stories with Given/When/Then criteria in `aidlc-docs/stories/`, each traced to a requirement. Cross-referenced from `memory-bank/story-index.md`. |
| Inception | Done | The intent `001-fleet-and-hr-letters` is elaborated in `memory-bank/intents/001-fleet-and-hr-letters/`: `requirements.md` (7 FRs, 5 NFR groups), `system-context.md` (C4 diagram), `units.md` (8 units), 8 unit briefs, 23 story files and 8 bolts under `memory-bank/bolts/`. The spec.md artifact validator and the status-integrity check both report zero issues. The human review gate is ticked and the intent's status is `complete`. |
| Implementation | Done | V1 through V8 are built. The API serves `/health`, sign-in, the company and user endpoints, the truck-document endpoints, the versioned mobile trip surface, the letter-template endpoints, the letter-rule endpoints, the letter-dispatch endpoints and the letter log, with Swagger. Every list is paged, sortable and filterable under one contract, and every error is typed. |
| Verification | Done | 352 tests green across the two test projects — 136 domain-invariant tests and 216 API tests. Line coverage on the API project is 88.56%, 90.15% across both. The end-to-end path has been run against real SQL Server from an empty volume with no `.env` present, and again from a fresh clone of the published repository. All 80 story acceptance criteria carry a matching test reference. |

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
| 008-api-contract | 008-api-contract | 021, 022, 023 | complete |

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
| 2026-12-13 | The list response body is `{items, page, pageSize, totalCount, totalPages}` everywhere, with no alias for the old per-resource names; the truck documents response is the one exception and carries its context alongside the same paging block | `memory-bank/bolts/008-api-contract/ddd-02-technical-design.md`; `memory-bank/intents/001-fleet-and-hr-letters/units/008-api-contract/construction-log.md` |
| 2026-12-13 | The failure content type is `application/json`, not `application/problem+json` — the body is the `{errors: [...]}` shape, not a problem document | `memory-bank/bolts/008-api-contract/ddd-02-technical-design.md` |
| 2026-12-13 | A unique-index violation is a `409`; every other database failure is a `500` | `docs/adr/0011`; `memory-bank/bolts/008-api-contract/ddd-02-technical-design.md` |
| 2026-12-13 | An undeclared query parameter is refused and named, not ignored — a caller must be able to tell a garbage filter from a filter that matched nothing | `src/api/FleetManagement/Common/PageQuery.cs`; `memory-bank/bolts/008-api-contract/ddd-03-test-report.md` |
| 2026-12-13 | The seed writes explicit identifiers into the eight tables it fixes an identifier for, and leaves `TruckDocuments` and `LetterDeliveryAttempts` to the database; the `IDENTITY_INSERT` switch is set on the same connection as the save and is always turned off again | `src/api/FleetManagement/Data/Seed/IdentityInsert.cs`; `src/api/FleetManagement/Data/Seed/Seeder.cs`; `src/tests/FleetManagement.Api.Tests/Data/SeedIdentityInsertTests.cs` |
| 2026-12-13 | The containerised test stage carries the committed OpenAPI document, because the drift test compares it against the document the running application generates | `Dockerfile`; `.dockerignore` |
| 2026-12-13 | The stack starts with `docker compose up -d --wait` and no setup file; the published ports and the two secrets are environment variables with development-only defaults, all four optional | `docker-compose.yml`; `README.md`; `.env.example` |
| 2026-12-13 | The API health check is written in bash's `/dev/tcp`, not with `curl` or `wget`, because the .NET 10 runtime image has neither — and it runs through `bash -c`, because `CMD-SHELL` is dash and dash has no `/dev/tcp` | `docker-compose.yml` |

## Open decisions

O3–O7 in `PROJECT.md` §6 remain open. Each is settled with its reason in the SRS before the slice
that depends on it is written.

**Open by decision, carried forward from bolt 008:**

| Item | Why it is open |
|---|---|
| `GET /api/v1/trips` does not exist | The story names trips in scope; the unit brief says this unit changes the shape of existing endpoints and does not add features. The trip list belongs to unit 003. The gap is recorded rather than filled. |
| No SMTP transport | The console transport is the development default. `IMailer` is the seam a real transport replaces. |
| Requirement 04's "retried if mail fails" | The retry runs in-request against the seam; a real transport is not built. |

**Open by instrumentation, carried forward from the 2026-12-13 gate sweep:**

Fourteen unit-brief success criteria are unticked because the suite cannot prove them yet. They
are true by inspection of the code; they are not enforced by a test.

| Kind | Count | What is missing |
|---|---|---|
| What reaches the log | 6 | A log-capture fixture — an `ILoggerProvider` that records what the application wrote, so a test can assert a password, a token, a driver's name or a letter body never appears. |
| How many queries an operation issues | 4 | A `DbCommandInterceptor` that counts commands, so a test can assert the active-rule lookup and the cool-down check are one query each rather than one per candidate. |
| Endpoint timing | 2 | A p95 timing test on sign-in and on trip creation. The 50-driver run, the dry run, the renderer and the list endpoint all have one; these two do not. |
| Paging reaches the database | 1 | An assertion on the generated SQL, so "the count ran as a query" becomes "Take and Skip were pushed down", rather than the current inferential proof. |
| A single indexed lookup | 1 | Covered by the query counter above. |

One instrumentation fixture — a log capture and a command counter — would close twelve of the
fourteen on its own.

## Next

1. **The inception is confirmed** — the human review gate on
   `memory-bank/intents/001-fleet-and-hr-letters/inception-log.md` is ticked, the intent's
   status is `complete`, and every unit and every story is `complete`.
2. Each bolt updates this file as it lands.

**Every gate is closed, and the boxes now mean something.** The 2026-12-13 sweep ticked the
unit briefs' success criteria, the story acceptance criteria and the bolts' stages — 122 unit
criteria, 80 acceptance criteria and 50 stage and criterion boxes. **Every box was checked
before it was ticked.** Fourteen criteria were not, and they stay unticked with a note saying
why: six are claims about what reaches the log, four are claims about how many queries an
operation issues, two are timing claims on endpoints with no timing test, one claims paging
reaches the database and one claims a lookup is a single indexed query. **The suite has no log
capture and no query counter**, so those fourteen are true by inspection of the code rather
than by a test, and ticking them would have made an unticked box mean "nobody checked"
instead of "not proven". The four timing criteria that *do* have tests — the 50-driver run, the
dry run, the renderer and the list endpoint — are ticked.

**The acceptance criteria are now traceable end to end.** All 80 story acceptance criteria
carry a matching `ACxx.y` reference in the test sources. Five of them did not: the four `AC22.x`
comments in `Contract/ErrorContractTests.cs` were off by one and repeated `AC22.1`, and
`AC11.3` and `AC11.4` carried no marker. The coverage was there — the labels were wrong — so
the comments were corrected and the two missing markers added rather than the criteria being
ticked on trust.

**The end-to-end verification is done.** `docker compose down -v` then `docker compose up` on an
empty volume, with no `.env` present: the seven migrations apply, the seed lands every table,
`/health` and Swagger answer, the list endpoints return the one paging shape, a cross-tenant
read is a 404, an expired document is refused with a 409 naming the document and its date, a
retried trip creation replays as a 200, and a dry run renders the real Bangla letter and sends
nothing. `docker compose run --rm test` is green in the container. Two defects came out of that
run and are fixed — the seed's identity insert, and the container's stale images and missing
OpenAPI document.

**The trainer's path is one command.** `docker compose up -d --wait` on a fresh clone, with no
`.env` and no `make`, brings the whole stack up and returns only once the API answers `/health`.
The published ports are environment variables, because a hard-published `1433` fails on any
machine that already has SQL Server; the two secrets have development-only defaults; all four
are optional and documented in `README.md` and `.env.example`. Verified from a genuinely fresh
clone, and the port and secret overrides were each exercised.

**The repository is public and pushed.** `TareqHaider93/FleetManagement` is public and `main` is
pushed, so the "repo is public" box in `SUBMISSION.md` is ticked. The submission checklist is
complete.
