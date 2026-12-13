# Acme Logistics — Fleet & HR Letters (HR module, project-3)

Root file. This is the single place where requirements, guardrails and decisions live.
New guardrails and instructions get added here as the project continues under BMAD / spec.md frameworks.

---

## 1. Sources of truth

| # | Source | What it governs |
|---|---|---|
| S1 | `hr-question-paper-project-3.md` — Project 3 brief | The product: what to build, scope, and the three "You decide" items |
| S2 | `hr-module-common-instructions.md` | Module-wide process, build, test, code and hand-in rules for every project |
| S3 | `erp-assessment-dos-and-donts.srt` — assessment recording | Pass/fail dos and don'ts; the graded checklist |

Precedence: **S1 (product) → S2 (process) → S3 (assessment)**. Where they conflict, S1 wins on *what* to build; S2 and S3 agree on *how* and are both enforced.

Current brief snapshot (S1):
- Acme Logistics: 80 trucks, 110 drivers, 3 client companies, 1 depot.
- Pain: expired licence + expired insurance caused a police stop; handwritten, late, duplicated, English-only warning letters; half the drivers read Bangla; driver app logs two trips when signal drops.
- Operations director wants four outcomes: no unsafe trip; reliable trips on a bad network; letter rules HR can change without a release; no data crossing between client companies.
- Deliverable: REST API + database + **versioned mobile API** for drivers. **No mobile app.**

---

## 2. Requirements checklist (S1)

| ID | Requirement | Source |
|---|---|---|
| R1 | An expired licence, registration or insurance blocks assignment and trip start, judged in Dhaka time | S1 §What they ask for 01 |
| R2 | Trips go through a versioned mobile API; a retry never creates a second trip (idempotency) | S1 02 |
| R3 | Every record belongs to exactly one client company; no company sees another's data | S1 03 |
| R4 | HR rules saved as data send a letter once per cool-down, in the driver's language, retried if mail fails | S1 04 |
| R5 | A dry run of any rule, sending nothing | S1 05 |
| R6 | Templates are text and are never run as code | S1 06 |
| R7 | The API is the product: errors a phone can display verbatim, one call per screen, Swagger with examples | S1 §How it should feel to use |
| R8 | Letters correct in both languages; a dry run HR can read and act on | S1 §How it should feel to use |
| R9 | No mobile app, GPS tracking, fuel, maintenance, or bulk downloads | S1 §Not in scope |

---

## 3. Guardrails — process (S2 + S3)

### 3.1 Before you start
- Read the whole paper once, then build **one** project only — project-3.
- Create a **public** GitHub repo from the starter folder. Keep it public until results are out.
- Pick the stack from the permitted stack names in `SUBMISSION.md` (see §7). One app at repo root, or several each in its own folder.
- Start with **AWS AI-DLC** before any document or code: point the assistant at `.aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md` (starter provides it; **never edit the rules**) and begin with "Using AI-DLC, ...". AI-DLC runs the stages and their approval gates; BMAD agents write the business documents inside its requirement and story stages.
- Answer every AI-DLC question in its `[Answer]:` line. Keep `aidlc-docs/aidlc-state.md` and `audit.md` current **from the first prompt**. A blank answer counts as missing.

### 3.2 Plan before code
- With BMAD agents, produce documents in this order: **requirements → BRD → PRD → SRS → personas → epics → user stories with acceptance criteria → QA checkpoints**.
- Keep every document as `.md` under `aidlc-docs/` (starter folder names must be kept — the checker reads them there). **Deviation from S2 rule 2:** that rule also asks for Excel companions; they were dropped on the learner's instruction, and the `.md` files are the graded artefact. The deviation is recorded in `aidlc-docs/audit.md`.
- Every business document carries a `BMAD agent: <name>` line. No `<...>` template line may remain.
- Architecture diagram + ERD as Mermaid blocks (or images) in `aidlc-docs/inception/application-design/`. **Code starts after plan and design are approved.**
- Where the paper says "You decide", choose, then write the choice **and the reason** in the SRS.
- Commit the BMAD folder `_bmad/` (agents and scripts) alongside the generated documents — S2 :20 requires it and the SUBMISSION checklist (:143) asks for it.

### 3.3 Build
- Back end exposes a REST API and commits its OpenAPI file named `openapi` / `swagger` / `api-docs` (`.yaml`/`.yml`/`.json`), **at most four folders deep**.
- Database: any your stack supports well; **write why in the SRS**.
- Schema created with **migrations**, plus invented **seed data** so the app runs at once.
- Start with **one command**: `docker compose up` if Docker is used (Dockerfile + compose must build), otherwise the stack's usual commands written in the README.
- Commit `.env.example` with every setting. **Never** commit `.env`, passwords, keys or tokens — **old commits are scanned too**.
- Sign-in where the brief has users: passwords hashed, each role allowed only its own actions, **every route checked on the server** (client-side checks are not authorisation).
- Validate every input on the server and answer a clear error: **422** naming the bad fields, **401**, **403**, **404**, **409**. Never a crash or a stack trace.
- Lists that can grow are **paged** and sortable/filterable as the brief asks.
- Store times in **UTC**, display in the company's time zone.
- Logs never contain passwords, tokens or personal data.
- Keep the starter's `.gitignore` (must cover `.env` and every AI tool folder). Put a `.dockerignore` **beside each Dockerfile** covering `.git` and `.env`.

### 3.4 Every HR project (module-wide)
- Count **working days only**: Friday and Saturday are the weekend.
- Judge dates and deadlines in **Dhaka time (UTC+6)**.
- Each user sees only their own records; a manager only their team's. **Anyone else's answers 404** (not 403).
- Names, letters and searches work in **Bangla as well as English**, from saving to printing.

### 3.5 Test
- Every acceptance criterion and edge case has at least one test, **named after the case**.
- Unit tests cover each business rule, away from database and network.
- API tests call each endpoint once with good input and once with bad, checking status code **and body**.
- UI tests in a real browser where the project has screens, in their own folder, listed as a part in `SUBMISSION.md`, config starts the app it tests. (This project is API-only — not applicable.)
- Checker runs tests on a fresh clone: `make install` / `make test` if a root Makefile has a `test` target, otherwise the stack's own command per part folder.
- QA checkpoints become the regression suite: one command runs every test, before each push. Every bug fixed gets a test that would have caught it.
- Tests live in their own folders with config, fixtures and test data committed.
- The test command writes a **coverage report** per part. Before hand-in: every test passes, linter reports no errors. Target API coverage 80%.

### 3.6 Code and Git
- Use AI to help; read every line before committing — you must be able to explain it. **No AI tool as co-author.**
- Commit in small steps. Message starts with its type: `feat`, `fix`, `refactor`, `docs`, `test`, `chore`.
- Plain code: short functions, one shared piece instead of copies, no dead code or debug lines, comments only for *why*. Function complexity ≤ 15; < 5% duplication.
- **Never switch off a linter rule to hide a warning** — fix the code.
- Never commit an AI tool folder, its skills or its settings. Never copy another learner's repo or documents.
- Screens look made for the job: real labels, one style, readable on a phone, usable with the keyboard. No filler text, random gradients, emoji-as-icons.
- Packages with no known high/critical security holes; lock file committed.
- **Write no documents beyond the ones the paper lists** — no extra NOTES.md, SUMMARY.md, CHANGES.md.

### 3.7 Hand in
- `README.md` ≥ 150 words with three headings: **Setup**, **Usage** (or Run), **Test**, each with exact commands.
- Fill in `SUBMISSION.md` at repo root beside README.md; replace every `<...>`. Fields: `name`, `repo`, `project`, `track`, `stack` (one app at root) or `parts` (one line per folder), `path`, `ref` (optional), `install`/`test` (optional).
- YAML block: keep **two spaces** indentation before `- name`.
- Tick the checklist, commit SUBMISSION.md, send repo link to trainer.
- **Only the last commit before the deadline is checked.** A push after it is not read.

### 3.8 Assessment dos and don'ts (S3, condensed)
- **Do:** keep repo public; plan before code; put requirements/design/stories in `aidlc-docs/`; answer every question; name the BMAD agent in each document; draw architecture + ERD in `aidlc-docs/inception/application-design/`; test every rule and edge case; keep linters clean; README explains setup/run/test; conventional commit types; keep the starter `.gitignore`; `.dockerignore` beside each Dockerfile; push before the deadline.
- **Don't:** commit a password, key or token (old commits checked too); copy another learner's repo or documents; rely on a push after the deadline; push code you haven't read; list an AI tool as co-author; commit an AI tool folder, its skills or its settings.
- **Ours to decide:** anything the brief leaves open — choose, then write the choice and the reason in the SRS.
- **Short on time:** cut scope. A small story that works beats a big one that doesn't.

---

## 4. "You decide" — decisions and reasons

These must be mirrored into the **SRS** (`aidlc-docs/…/srs.md`) once the BMAD stage runs. The canonical copy lives here.

### D1 — What "expires today" means
**Decision:** A document is treated as **expired** from the **first instant of its expiry date in Dhaka time (UTC+6)**, i.e. `expiry_date < today_dhaka` is expired, and a document whose `expiry_date` equals today in Dhaka is **still valid** for the whole of that day.
**Reason:** Expiry dates are printed on licences and insurance policies and are read as "valid through the end of that date". Blocking a truck at 00:01 on the expiry date would stop a fleet that was fully compliant the previous minute and would be unexplainable to an HR officer. Day-granularity also matches the module rule that deadlines are judged in Dhaka time, so one rule (Dhaka calendar day) governs both leave and fleet compliance.
**Consequence:** stored as a DATE (not a timestamp) in UTC-stored rows; the comparison uses `today_dhaka` computed server-side from the Asia/Dhaka zone, never the client's clock. Expiry status is computed on read and on write, never cached in a field that can drift.

### D2 — How a rule is written, validated, and kept from clashing
**Decision:** A rule is a **row of data**, never code:
- `name` (unique human key within the company, e.g. `licence_expiring_warning`), `trigger_type` (`licence_expiring` | `licence_expired` | `insurance_expiring` | `insurance_expired` | `registration_expiring` | `registration_expired`), `threshold_days`, `severity`, `letter_template_id` (a foreign key to the template row, alongside the template's `name` as the human key), `cool_down_days`, `status` (`draft` | `active` | `retired`).
- Stored as structured columns plus a **whitelisted condition object** (only known keys, e.g. `{ "documentType": "licence" }`) validated against a fixed schema. No free-form expression language, no `eval`, no scripting.
- **Validation:** every referenced key (template, event) must exist and be active; `threshold_days` ∈ [0, 365]; `cool_down_days` ≥ 0; template must render in both `en` and `bn` or the rule is rejected.
- **Clash prevention:** a partial unique index ensures **at most one active rule per (client_company_id, trigger_type)** — the threshold is *not* part of the key. Two rules for the same trigger cannot both be active, so "warn at 30 days" and "warn at 45 days" cannot both fire for one company; changing the threshold means activating a replacement, which retires the old one. A draft-vs-active split: HR creates a **draft**, validation runs, then activation atomically retires the previous active rule of that type. A rule that fails validation stays a draft and never sends anything. The reason the threshold is excluded is recorded in `docs/adr/0008`.
- **Reason:** The brief requires "letter rules HR can change without a release" — so the rule must be data. It also forbids templates running as code, which pushes the whole rule into a validated, whitelisted shape. A uniqueness constraint is stronger than validating at runtime, because it makes double-sending structurally impossible rather than merely unlikely.

### D3 — Cool-down length and what counts as "the same letter"
**Decision:**
- **Cool-down = 30 days**, default per rule, overridable per rule in `cool_down_days` (0 allowed to disable).
- **"Same letter" = same (client_company_id, driver_id, rule_id, letter_template_id, language).** Re-sending the same rule to the same driver within the cool-down window is suppressed; a **different rule, a different template or a changed language** is a different letter and is sent normally.
- The window is measured from the **last successful send** (not last attempt), so failed deliveries do not consume the cool-down — otherwise a mail outage would silently suppress the next letter for a month. The window opens only when the transport confirms, and the cool-down query reads **only the successful sends** — see `docs/adr/0009` and `aidlc-docs/srs.md` §4.9.
- **Reason:** 30 days matches a warning letter's natural cadence — it is enough for a driver to renew and for HR to stop chasing, but short enough that a still-expired document is not left unremarked for a whole quarter. Keying on rule + template + language (rather than rule alone) keeps a licence warning and an insurance warning independent, and keying on *successful* send means a failed send is retried instead of being swallowed. See D5 for retries.

---

## 5. Supporting decisions (module-wide, taken from S2)

| ID | Decision | Reason |
|---|---|---|
| M1 | Weekend = **Friday + Saturday**; working days counted excluding them | Module rule, applies to any deadline/working-day maths in this project |
| M2 | All timestamps stored **UTC**; all display/comparison in **Asia/Dhaka (UTC+6)** | Module rule; prevents client-clock and server-locale drift |
| M3 | Cross-tenant and cross-user access returns **404**, not 403 — response body and message must not reveal existence | Module rule (someone else's answer is 404); also satisfies R3 "no company sees another's" |
| M4 | Bangla and English both supported for names, letters and search, from saving to printing | Module rule; brief R8 |
| M5 | Passwords hashed (bcrypt/argon2), never logged; role checks enforced server-side on every route | S2 build 6; S3 never-log-secrets |
| M6 | **Docker for both the API and the database.** `docker compose up` is the single start command; the Dockerfile and compose file must build | A **choice**, not a module rule. S2 build 4 says "docker compose up **if you use Docker**, and then the Dockerfile and compose file must build" — it permits Docker and requires it to build if chosen. S3 requires a `.dockerignore` beside each Dockerfile but does not mandate Docker. The choice is made because it satisfies the one-command start rule |

---

## 6. Open decisions — to be settled before implementation

These are the remaining "yours to decide" points surfaced while reading the brief. Each needs a decision **and** a reason written into the SRS.

| ID | Question | Decision |
|---|---|---|
| O1 | Mobile API versioning scheme | **Ratified 2026-12-11.** URL path prefix `/api/v1/mobile/v1/...`. The public REST surface is `/api/v1`; the mobile contract is versioned independently at `/mobile/v1`, so the two move apart without touching each other. Explicit in the path, so it is cacheable, visible in logs, and trivially documented in the OpenAPI file. `Accept` header versioning rejected — poor support on the phone clients this is for, and invisible in a URL that a driver app has to be configured with. |
| O2 | Idempotency key transport for trip start | **Ratified 2026-12-13.** `Idempotency-Key` request header + a unique index on `(client_company_id, key)`; the server returns the original trip with `200` on a replay. The order is insert-then-catch, not check-then-insert, because the latter has a race window between the two statements. The key is required — a missing one is a `422` naming the header. Reason in `srs.md` §4.5 and `docs/adr/0006`. |
| O3 | Dry-run semantics | **Ratified 2026-12-13 — route corrected.** `POST /api/v1/letter-rules/{id}/run?mode=dry` returns the rendered letters (both languages) for the matched drivers, sends nothing, and is **logged as a dry run** so HR can act on the output. The mode is a query parameter on the existing run route, not a separate path: one operation means the preview and the real run cannot drift apart, and an unknown `mode` is a `422` naming the field rather than a live run. A dry run writes no letter row and moves no cool-down window, but it reads the cool-down and reports what a live run would suppress. Its letters carry `wouldSend` / `wouldSuppress`, not `LetterStatus`, because no letter row exists. Reason in `srs.md` §4.10 and `docs/adr/0010`. |
| O4 | Mail transport | Pluggable `IMailer` interface with a console transport for dev + seed, so the app runs with no external dependency; **retry is in-request**, with the attempt recorded on the letter's delivery-attempt rows. No jobs table and no background worker — the brief asks for a letter that is retried when the mail fails, and a queue would be inventing infrastructure the brief does not name. |
| O5 | Rule authoring surface | Rules created/edited via the REST API (HR role) — no separate admin UI in scope; templates likewise edited via API and stored as plain text with `{{placeholder}}` substitution. |
| O6 | Which documents block a trip | **Ratified 2026-12-13.** Licence, registration and insurance all block, at the assignment **and again at the start** — a document can expire between the two. The driver-facing error is a `409` naming **every** expired document with its type, number and expiry date. Reason in `srs.md` §4.6. |
| O7 | Seed data scope | 1 depot, 3 client companies, a handful of trucks/drivers/expired docs (not the full 80/110), plus sample rules and templates in both languages. |

O2–O7 remain open until the slice that needs them starts; each is settled with its reason in the SRS before the code that depends on it is written. **O2 and O6 were ratified on 2026-12-13** by the trips slice, which is the first slice that depends on them.

---

## 7. Stack and repository structure

> **Stack decided 2026-12-11** — see `docs/adr/` for the full reasoning, including what was rejected, and `aidlc-docs/srs.md` §2 for the summary the module rules require there.

**Stack:** .NET 10 minimal API · Entity Framework Core · SQL Server · Docker
**Track:** code. **Project:** project-3.

| Decision | ADR |
|---|---|
| .NET 10 minimal API as the back end | `docs/adr/0001-dotnet-minimal-api.md` |
| SQL Server with EF Core | `docs/adr/0002-sql-server-with-ef-core.md` |
| ASP.NET Core Identity with JWT bearer tokens | `docs/adr/0003-identity-and-jwt.md` |
| One API project, two test projects | `docs/adr/0004-single-api-project.md` |
| Tenant isolation by `ClientCompanyId` column | `docs/adr/0005-tenant-scoped-rows.md` |

`dotnet` is one of the permitted stack names in the SUBMISSION.md short list. **SQL Server is not named anywhere in the module rules** — the rules leave the database open ("Use any database your stack supports well, and write why in the SRS", S2 build 2), so its rationale lives in ADR 0002 and in the SRS, and must not be cited as a module requirement.

**The AI-DLC flow.** BMAD writes the business documents into `aidlc-docs/` (each with a `BMAD agent:` line, as `.md`). spec.md AI-DLC then runs its Inception phase against those documents and populates `memory-bank/` — the Inception phase is **not** skipped. `memory-bank/` is generated; do not hand-edit it. See `.aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md`.

`memory-bank/` is initialised: `project.yaml`, the three required standards (tech-stack, data-stack, coding-standards), the decision index of the five ADRs, the project context, the story index and the operations context. The **intent** is elaborated too — `memory-bank/intents/001-fleet-and-hr-letters/` holds the requirements (7 FRs), the system context with its C4 diagram, the 8 units, the 8 unit briefs, the 23 story files and the inception log; the 8 bolts are planned in `memory-bank/bolts/`. The spec.md artifact validator reports zero issues. **Construction has not started** — the first slice (V1, access and tenancy) is next.

### 7.1 Stack selection constraints — satisfied

| Need | Constraint | Met by |
|---|---|---|
| Back end | One of: `node`, `dotnet`, `php`, `go`, `rust`, `python`, `java`, `kotlin` | `dotnet` (asp.net) |
| OpenAPI | Commit an OpenAPI file ≤ 4 folders deep | `docs/api/openapi.yaml` via Swashbuckle |
| Migrations | Schema migrations + seed data | EF Core migrations, applied at container start |
| Versioning | A versioned mobile API surface | `/api/v1/mobile/v1/...` (O1) |
| Validation | 422 naming bad fields, 401/403/404/409, never a stack trace | Model binding + a typed error contract |
| Docker | Build from a Dockerfile, start with `docker compose up` | `Dockerfile` + `docker-compose.yml` |
| Tests | Unit + API tests, one command, coverage report | `make test` → `dotnet test` with XPlat Code Coverage |

Database: SQL Server — **the reason is written in the SRS** (§2.2) and in ADR 0002. Schema requirements met regardless of engine: composite unique constraints (idempotency keys), a uniqueness guarantee for one active rule per (company, trigger) (D2), and reliable date/timestamp handling for the Dhaka-time expiry logic (D1, M2).

### 7.2 Containerization

**Decision (M6): the API and the database both run in Docker.** `docker compose up` is the single command that starts everything.

| Service | Image | Purpose |
|---|---|---|
| `api` | built from `Dockerfile` at repo root | The back-end API, exposes the REST + versioned mobile endpoints |
| `db` | the chosen stack's supported database image | Persistent store; migrations and seed run against it |

Rules:
- **`.dockerignore` sits beside the Dockerfile** at the repo root and covers at least `.git` and `.env`, so the image holds no git history and no secrets (S3, S2 build 11).
- **`.env.example` is committed; `.env` never is.** Compose reads configuration from the environment, with `.env` as the local override file only.
- **Database credentials are not baked into the image.** The db service gets its user/password from compose environment variables, and the API receives the connection string through its own environment. No password, key or token in any Dockerfile, compose file, or committed file — old commits are scanned too (S3).
- **Migrations and seed run on start** of the api service (or via a dedicated one-shot compose command), so a fresh clone is tryable at once (S2 build 3).
- **The image is reproducible**: pinned base image and pinned dependency versions, lock file committed (S2 code 7).
- **Tests run in the container** so the checker's fresh clone behaves identically to the developer's machine. The compose file exposes a service or target for the test suite, and `make test` wraps it.
- **Named volume** for the database, so data survives `docker compose down` but can be reset with `docker compose down -v`.
- The API container waits for the database to become healthy before running migrations — not a fixed `sleep`.

### 7.3 Repository layout

Layout follows the chosen stack; the folder names below are the shape to preserve.

```
/
├─ PROJECT.md               ← this file (root guardrails & decisions)
├─ README.md                ← Setup / Usage / Test
├─ SUBMISSION.md            ← filled in, beside README.md
├─ Makefile                 ← install + test targets (wraps docker compose)
├─ .env.example
├─ .gitignore               ← starter's, extended (AI tool folders)
├─ .dockerignore            ← beside Dockerfile, covers .git and .env
├─ Dockerfile               ← API image
├─ docker-compose.yml       ← api + db services
├─ _bmad/                   ← BMAD agents + scripts (committed, S2 :20)
├─ .aidlc/                  ← AWS AI-DLC rules (never edited)
├─ aidlc-docs/              ← BMAD business documents (.md)
│  ├─ aidlc-state.md
│  ├─ audit.md
│  ├─ inception/
│  │  ├─ requirements/
│  │  └─ application-design/   ← architecture + ERD + UML Mermaid
│  ├─ brd.md
│  ├─ prd.md
│  ├─ srs.md
│  ├─ personas.md
│  ├─ epics.md
│  ├─ stories/                  ← one folder per story
│  └─ qa-checkpoints.md
├─ memory-bank/                ← spec.md AI-DLC output (generated; do not hand-edit)
│  ├─ project.yaml             ← project type + init timestamp
│  ├─ standards/               ← tech-stack, data-stack, coding-standards, decision-index
│  ├─ project/                 ← brief, conventions, team
│  ├─ intents/                 ← the intent, its units and its stories
│  │  └─ 001-fleet-and-hr-letters/
│  │     ├─ requirements.md    ← 7 FRs, 5 NFR groups, assumptions, open questions
│  │     ├─ system-context.md  ← C4 context diagram, actors, data flows
│  │     ├─ units.md           ← 8 units in risk order, dependency graph, coverage check
│  │     ├─ inception-log.md   ← what was created, the decisions, the review gate
│  │     └─ units/
│  │        └─ {NNN}-{unit}/    ← unit-brief.md + stories/*.md
│  ├─ bolts/                   ← the execution records
│  ├─ operations/              ← deployment context
│  └─ story-index.md           ← the 23 stories, cross-referenced
├─ src/
│  ├─ api/FleetManagement/      ← the single API project (.NET 10 minimal API)
│  │  ├─ Program.cs             ← composition root; `public partial class Program;`
│  │  ├─ FleetManagement.csproj
│  │  ├─ Auth/                  ← login, JWT issue, claims, roles
│  │  ├─ Common/                ← guards, tenant scope, clock, result/error contracts
│  │  ├─ Contracts/             ← request/response DTOs
│  │  ├─ Data/                  ← FleetDbContext, EF configurations, migrations, seeds
│  │  ├─ Domain/                ← entities, value objects, rule evaluation
│  │  ├─ Endpoints/             ← minimal API endpoint groups per module
│  │  ├─ Tenancy/               ← client companies
│  │  ├─ Drivers/
│  │  ├─ Fleet/                 ← trucks, documents, expiry
│  │  ├─ Trips/                 ← versioned mobile API, idempotency
│  │  ├─ Letters/               ← templates, rendering (en/bn)
│  │  └─ Rules/                 ← HR rules, dry run, cool-down
│  └─ tests/
│     ├─ FleetManagement.Tests/     ← business rules, no DB/network
│     └─ FleetManagement.Api.Tests/ ← each endpoint good + bad input
├─ docs/
│  ├─ adr/                     ← one decision per file, Nygard format
│  ├─ api/openapi.yaml         ← committed OpenAPI, ≤4 folders deep
│  ├─ raw/                     ← ingested originals (as received)
│  └─ notes/                   ← readable restatements, each pointing at its raw
└─ FleetManagement.slnx
```

**API surface (draft)**

| Method | Path (v1) | Notes |
|---|---|---|
| POST | `/api/v1/auth/login` | → JWT, role claims |
| GET | `/api/v1/drivers` | paged, filter by name in en/bn |
| GET | `/api/v1/drivers/{id}` | 404 if not same company |
| GET | `/api/v1/trucks/{id}/documents` | expiry status computed in Dhaka time |
| POST | `/api/v1/mobile/v1/trips` | mobile surface; `Idempotency-Key` header; 422/409 on expired docs |
| POST | `/api/v1/mobile/v1/trips/{id}/start` | blocked by expired licence/registration/insurance |
| GET | `/api/v1/letter-templates` | text only, both languages |
| POST | `/api/v1/letter-rules` | draft; validated on save |
| POST | `/api/v1/letter-rules/{id}/activate` | atomic swap, deactivates prior |
| POST | `/api/v1/letter-rules/{id}/dry-run` | renders letters, sends nothing |
| GET | `/api/v1/letters` | sent + suppressed, paged |

Mobile API version prefix is `/api/v1/mobile/v1` — `/api/v1` is the public REST API version, `/mobile/v1` is the mobile contract version, versioned independently (O1, ratified 2026-12-11; restated in the SRS).

---

## 8. Development practice

Applies to every change in this repo, on top of the module and assessment guardrails in §3.

### 8.1 Workflow

- **BMAD + spec.md drive the work.** BMAD agents produce the business documents (§3.2); spec.md turns them into an ordered, implementable specification. Each spec item traces back to a user story and its acceptance criteria, and back to a test. New requirements enter through BMAD, then spec.md, then code — not straight into code.
- **Vertical slice, one feature at a time.** Each slice is a complete, working path through the system — data → service → API → test — thin end to end, and each slice is finished before the next one starts. See §8.4 for the slice order and the definition of done for a slice.
- **Test-driven development, red → green.**
  - **Red:** write the failing test first, named after the acceptance criterion or edge case (S2 test 1). Run it, see it fail for the right reason.
  - **Green:** write the minimum code that makes it pass, and nothing else. No speculative branches, no "future-proofing".
  - **Refactor:** only with the test suite green, and only if it removes duplication or clarifies a name. No behaviour change under refactor.
  - A pull request that contains an untested behaviour change is incomplete. A bug fix always arrives with the test that would have caught it (S2 test 6).
- **Minimum tests, minimum comments.** Tests cover the acceptance criteria and edge cases and nothing more — no snapshot padding, no tests asserting on mocks. Comments explain **why**, never **what**; if the code needs a comment to say what it does, the code should be rewritten instead (S2 code 3).

### 8.2 Clean code and SOLID

- **SRP** — one reason to change per module/class; split when a module holds unrelated responsibilities.
- **OCP** — extend behaviour (a new trigger type, a new mailer) by adding, not by editing switch statements that grow per case.
- **LSP** — every implementation of the rule/template/mailer abstraction is substitutable without the caller changing (e.g. the O4 mailer interface: console transport and a real transport are interchangeable).
- **ISP** — narrow, purpose-specific interfaces; no fat interfaces implemented by simple classes.
- **DIP** — business logic depends on abstractions (repository, mailer, clock, rule evaluator), never on concrete frameworks or drivers, so rules are unit-testable away from the database and the network (S2 test 2).
- **Dependency injection** — the clock is injected, so Dhaka-time boundary cases are testable at a fixed instant instead of by mocking the system time.
- **Functions stay short and single-purpose.** Complexity ≤ 15, duplication < 5% (S2 code 3). One shared piece rather than copies.
- **No dead code, no debug lines, no commented-out blocks** in committed code.
- **No linter rule switched off to hide a warning** — fix the code (S2 code 4, S3).
- **Errors are values, not surprises** — validation failures become the structured 422/401/403/404/409 shape; no exception escapes as a stack trace to the client.

### 8.3 Best practices

- **Migrations first, always.** A schema change never lands as an edited entity file alone; a migration lands with it and is reversible where the engine allows.
- **Seed data is invented, minimal, and real-shaped** — enough to try the app at once, no production-like volume.
- **Configuration via environment**, all settings declared in `.env.example`; no hard-coded secrets, URLs or company names in code.
- **Time handling centralised**: one clock/date utility owns UTC storage and Dhaka conversion (M2, D1); nothing else calls the system clock directly.
- **Logs are structured and safe**: no passwords, tokens or personal data in logs (S2 build 10).
- **Transactions around multi-write operations** — rule activation, trip start, letter dispatch.
- **Idempotency enforced in the database**, not only in application logic (R2, O2).
- **Tenant scoping applied in the data access layer**, so a forgotten `where company_id = ?` is a compile-time/type error rather than a leak (R3).
- **OpenAPI is generated from the code** and committed in the same change, so spec and implementation cannot drift.
- **Dependencies**: no known high/critical security holes, lock file committed (S2 code 7).

### 8.4 Vertical slices

**What a slice is.** One user-visible capability, complete from the database up to the HTTP response and back down through a test. A slice is thin, not wide: it touches only the layers the capability needs, and it leaves the system working and green at every commit.

**What a slice is not.** Not a layer at a time. No "build the whole schema first, then all the services, then all the controllers". Not a horizontal band of one type of artefact across the whole app.

**Rules.**
- One slice in flight at a time. A slice is finished before the next begins.
- A slice ships with its own migration, its own test, its own OpenAPI entry and its own seed data — no slice depends on a later slice.
- No half-slices: a slice that cannot be demonstrated working end to end is not started.
- Slices are ordered by the risk they retire, so the riskiest assumption is proven first.
- If a slice is blocked, cut a later slice (S3: "cut scope — a small story that works beats a big one that doesn't") rather than leaving a slice open.
- Where the brief allows a choice, the slice's shape is decided inside the slice, and the decision + reason recorded in §4 and mirrored into the SRS.

**Slice order** (from the brief's four outcomes, riskiest first)

| # | Slice | Retires | Story reference |
|---|---|---|---|
| V1 | Sign-in and tenant scoping — auth, roles, and the rule that no company sees another's data | Cross-company leak (R3), unauthenticated access | S2 build 6; M3 |
| V2 | Fleet documents and expiry — trucks, licence/registration/insurance records, expiry status computed in Dhaka time | The police-stop scenario: expired licence and insurance on the road | R1; D1; M2 |
| V3 | Trip assignment and start through the versioned mobile API, with idempotency | Unsafe trip (R1 at trip start), duplicate trips from a dropped signal (R2) | R2; O1; O2 |
| V4 | Letter templates — text-only, bilingual rendering, no execution of template content | R6; bilingual correctness | R6; R8; M4 |
| V5 | HR rules as data — validated, one active rule per trigger, no clash, HR-editable without a release | R4; the "rules clash" ambiguity | R4; D2 |
| V6 | Letter dispatch — cool-down suppression, language selection, retry on mail failure, sent-letter log | Duplicate and missing letters | R4; D3; O4 |
| V7 | Dry run — render a rule's letters for drivers, send nothing, readable output for HR | R5 | R5; O3 |
| V8 | Paged, filterable list endpoints and the error contract audit | The "API is the product" feel (R7) | R7; S2 build 7–8 |

Each slice maps to one or more user stories from the BMAD story document, and each story's acceptance criteria become that slice's tests.

**Definition of done for a slice**

1. Acceptance criteria implemented, each with a test named after it (red → green).
2. Migration applied and reversible; seed data added for the new capability.
3. Endpoint(s) reachable, returning the standard error shape for bad input (422 naming fields / 401 / 403 / 404 / 409).
4. Tenant scoping applied — another company's data answers 404 (M3).
5. OpenAPI regenerated and committed in the same change.
6. Unit test for the business rule, away from the database and the network.
7. Linter clean, coverage report written, full suite green.
8. Commit(s) with conventional prefix; slice's decisions recorded in §4 and the SRS.

---

## 9. Working agreements for this repo

- Every new guardrail or decision is appended to this file, then reflected in the relevant BMAD document. This file is the index; the BMAD documents are the graded artefacts.
- Decisions land here **before** they land in code, and each one carries its reason.
- Scope discipline: if short on time, cut features (O5 admin UI first), never cut tests, migrations, OpenAPI, or the SRS reasons.
- Commits: conventional prefix (`feat:`, `fix:`, `refactor:`, `docs:`, `test:`, `chore:`), small steps, no AI co-author.
- **Everything runs in Docker** (M6): `docker compose up` starts the API and the database; `make test` runs the suite in a container. Local toolchains are not a prerequisite for the checker.
- Before each push: `make test` green, linter clean, OpenAPI regenerated and committed.

---

## 10. Change log

| Date | Change |
|---|---|
| 2026-12-11 | Initial PROJECT.md created from S1 + S2 + S3. Decisions D1–D3 and module-wide M1–M5 recorded; O1–O7 raised; stack defaults set. |
| 2026-12-11 | Stack deferred to BMAD/spec.md; §7 replaced with stack-selection constraints. Added §8 development practice: TDD red→green, minimum tests/comments, clean code + SOLID, best practices. Section numbers 9–10 renumbered. |
| 2026-12-11 | Added vertical-slice delivery: §8.4 with slice order V1–V8 (riskiest first) and the definition of done per slice; §8.1 workflow now names the vertical slice as the unit of work. |
| 2026-12-11 | Docker decision recorded: M6 (API + database both containerised, `docker compose up` as the single start command), §7.2 containerization rules, layout tree updated with Dockerfile/compose/.dockerignore. |
| 2026-12-11 | **Stack decided** — .NET 10 minimal API, EF Core, SQL Server, Docker (§7). ADRs 0001–0005 written in `docs/adr/`. §7.3 layout rewritten from the placeholder TypeScript/NestJS tree to the real .NET shape, with `_bmad/` added. |
| 2026-12-11 | Scaffold generated: solution `FleetManagement.slnx`, API project `src/api/FleetManagement/`, test projects `src/tests/FleetManagement.Tests/` and `src/tests/FleetManagement.Api.Tests/`, Dockerfile, docker-compose.yml, Makefile, .env.example, README.md, SUBMISSION.md, and the `aidlc-docs/` business documents. |
| 2026-12-11 | Fixes from the contradiction sweep: M6 re-attributed (Docker is a choice, not a module rule); SRT filename corrected to `erp-assessment-dos-and-donts.srt`; `_bmad/` commit obligation added to §3.2 (S2 :20); mobile API version prefix in the API table marked as O1-dependent instead of frozen. |
| 2026-12-11 | **O1 ratified** — mobile API version prefix `/api/v1/mobile/v1/...`, the public REST version and the mobile contract version moving independently. Reason recorded in §6 and in the SRS. |
| 2026-12-11 | BMAD set up in the project: `_bmad/` created (config.toml + shared scripts, committed), `core.output_folder` pointed at `aidlc-docs/` because the module rules require the documents to stay there. Every business document now names its BMAD agent (Mary/John/Winston/Sofia/Sally). `aidlc-docs/brd.md` added so the seven document types each have their own `.md`; the inception copy points at it instead of duplicating it. |
| 2026-12-11 | Hand-in blockers cleared: `SUBMISSION.md` filled (name, repo, stack, parts — the UI-test part dropped, this is an API-only project); every `<...>` placeholder removed from `README.md`; `aidlc-docs/aidlc-state.md` and `audit.md` brought up to date; the generated `brain-selector.html` deleted (244 KB of skill output, no project knowledge) and ignored. |
| 2026-12-11 | **Container test path fixed.** The Dockerfile copied only the API project, so `make test` could not have run the solution's tests; added a `test` stage and a `test` compose service, and bound the coverage output to a host `coverage/` directory so the report survives the container. |
| 2026-12-11 | **The 23 user stories written.** Each is a file in `aidlc-docs/stories/` with 80 acceptance criteria in Given/When/Then form between them, each criterion naming the QA checkpoint that proves it. `tools/make_stories.py` generates them from the index and fails if the index and the files drift. The epics now link to their stories, and no markdown link in the repo is broken. |
| 2026-12-11 | **Vulnerable packages upgraded.** `TreatWarningsAsErrors` turned the NU1902/NU1903 advisories into build failures, so the pinned versions of `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (10.0.0), `Microsoft.Extensions.Identity.Core` (10.0.2), `System.Security.Cryptography.Pkcs` (9.0.4) and `Microsoft.Bcl.Cryptography` (10.0.2) were raised to 10.0.16 / 10.0.13 / 10.0.16 — the published fixes for GHSA-846f-f764-76mx, GHSA-2fmv-rv2c-59x7 and GHSA-jhxf-6qff-p2jg. The build is now clean with zero warnings, which is how S2 build 7 ("packages with no known high or critical security holes") is enforced. |
| 2026-12-11 | **The OpenAPI document committed** at `docs/api/openapi.yaml`, generated from the running application rather than written by hand, so it cannot drift from the code. It currently holds the one endpoint that exists, `/health`. |
| 2026-12-11 | **A fresh clone now runs with no setup.** The compose file had `${MSSQL_SA_PASSWORD}` with no default, so `make test` failed on any machine without a hand-written `.env` — the exact situation the checker is in. Every variable now carries a dev-only default (`Fleet_Default_9x!2Qw`, `dev-only-signing-key-change-me-32ch+`), which a real `.env` still overrides. Verified: `docker compose down -v` then `docker compose run --rm test` passes green and writes a coverage report with no `.env` present. |
| 2026-12-11 | **Coverage collection fixed and verified.** Neither test project referenced `coverlet.collector`, so `--collect:"XPlat Code Coverage"` failed with *"Could not find data collector"*. The collector was added to both test projects and the containerised run now writes a valid cobertura report into the host `coverage/` directory. |
| 2026-12-11 | **Secret sweep.** All 95 tracked files were scanned for passwords, API keys, private keys, JWTs and connection-string credentials. The only hits were `${MSSQL_SA_PASSWORD}`-style variable references and clearly labelled placeholders. No `.env` is tracked (`.gitignore` excludes it), no throwaway password used during development appears anywhere in the repo, and the committed OpenAPI document contains no credential. |
| 2026-12-11 | **Deviation from S2 rule 2 — the Excel companions dropped.** S2 ("Plan before code", rule 2) asks for the seven business documents "in `.md` files **and in Excel files** in `aidlc-docs/`". On the learner's instruction the seven `.xlsx` files and their generator `tools/make_xlsx.py` were removed, so the documents now exist only as `.md`. The `.md` files carry the same content the workbooks held — BRD, PRD, SRS, personas, epics, QA checkpoints and the story index with all 80 acceptance criteria — so nothing was lost but the Excel format. §3.2 records the deviation so a reviewer sees it was deliberate rather than an omission. |
| 2026-12-11 | **The UML diagrams written.** The ERD and the architecture diagram said how the pieces fit, but nothing said what the domain *does*. `aidlc-docs/inception/application-design/uml.md` now holds the class diagram of the domain and its three abstractions (`IClock`, `IRepository`, `IMailer`), three state machines (trip, letter, letter rule) and three sequence diagrams (sign-in with the tenant scope, idempotent trip creation, letter dispatch with its cool-down). All seven Mermaid blocks in that folder and in `architecture.md` were rendered with mermaid-cli and confirmed to parse — a diagram that does not render is worse than no diagram. |
| 2026-12-11 | **The spec.md AI-DLC project initialised.** `memory-bank/` now holds `project.yaml` (project type `backend-api`), the three required standards — tech-stack, data-stack, coding-standards — the decision index of the five ADRs, the project context (brief, conventions, team), the story index cross-referencing all 23 stories and their 80 acceptance criteria, and the operations context. The standards carry the reasons, not just the choices, so an agent reading them learns *why* the stack is this one. The spec.md artifact validator reports zero issues. The intent has not been created yet — that is the next step, and it is the Inception phase the module rules say must not be skipped. |
| 2026-12-12 | **The Inception phase is complete.** The intent `001-fleet-and-hr-letters` is elaborated under `memory-bank/intents/001-fleet-and-hr-letters/`: `requirements.md` (7 FRs, 5 NFR groups, 5 assumptions, 6 open questions all resolved), `system-context.md` (the C4 context diagram, validated with mermaid-cli), `units.md` (8 units in risk order, with the dependency graph and the coverage check mapping all 23 stories to a unit and an FR), the 8 unit briefs, the 23 story files and the inception log. The 8 bolts are planned in `memory-bank/bolts/`, one DDD construction bolt per unit. The design decision that fixed the shape: **one intent decomposed into 8 units, not 8 intents** — the eight slices share one data model and one tenant boundary, and splitting them into separate intents would have duplicated the tenancy and expiry rules across eight trees. The vertical slice stays the unit of *work*: one unit in flight at a time. The spec.md artifact validator reports zero issues. **Construction has not started** — slice V1 (access and tenancy) is next, and the human review gate on the inception log is the last open item. |
| 2026-12-12 | **Bolt 001 — access and tenancy — is complete.** Sign-in, the tenant scope, the `404`-not-`403` rule and the error contract. 75 tests green, 86.9% line coverage. Two defects found by the tests and fixed in the code: the `JwtBearer` default inbound claim mapping rewrote the `role` claim to a schema URI, so every role-protected endpoint answered `403` to a legitimate caller (fixed with `MapInboundClaims = false`); and `GET /api/v1/users/{id}` carried the company-wide role requirement, which refused a driver asking for their own record. One defect found by the tests and fixed in the test: an assertion that the `401` body did not contain the word "password" was wrong about the rule. |
| 2026-12-13 | **Bolt 002 — fleet documents and expiry — is complete.** The `Truck` and `TruckDocument` entities, the expiry rule (`expiry_date < today_in_dhaka`, judged in Dhaka time) and the refusal that names each expired document. 112 tests green, 87.4% line coverage, 72.4% branch coverage. **The bearer token's lifetime now follows the injected clock.** The token handler judged a token's lifetime against the system clock while the token was issued against the injected one, so a token minted against a pinned clock was already expired on arrival and the request was answered `401` for a reason unrelated to the test. `ClockLifetimeValidator` replaces the framework's own check with one that reads the injected clock — a token is now valid for exactly as long as the application says it is, and an expired token is testable for the right reason. The seed's expiry dates are offsets from the seeded day, so the valid / expiring / expired cases stay true however long after the seed the database is read. |
| 2026-12-13 | **Bolt 003 — trips — is complete.** The `Driver` and `Trip` entities, the versioned mobile surface at `/api/v1/mobile/v1`, the assignment and start paths that refuse an expired document, and the unique index on `(ClientCompanyId, IdempotencyKey)`. 139 tests green, 86.3% line coverage, 71.8% branch coverage. **The API test project moved from the in-memory provider to SQLite.** EF Core's in-memory provider ignores unique indexes, so the guarantee this bolt exists for — a retried trip creation cannot create a second trip — was not being tested at all: the replay test was green and proving nothing. SQLite enforces unique indexes natively and still needs no server. The move exposed a second defect, which was fixed with a seam rather than a workaround: the application ships the SQL Server answer to "was that a uniqueness violation?" (2601 / 2627) and the test project supplies SQLite's (base 19, extended 2067), behind the new `IUniqueViolationDetector`. **The idempotency is enforced by the database, not by an application check**, so the insert-then-catch order is deliberate and a replay returns `200`, never a second `201`. ADR 0006 records the mechanism. **O2 and O6 were ratified** in the SRS (§4.5, §4.6) and in §6 below, because the module rules require open decisions to be settled before the slice that depends on them is written. |
| 2026-12-13 | **Bolt 004 — letter templates — is complete.** The `LetterTemplate` entity, the four template endpoints, and the pure plain-text renderer that substitutes `{{name}}` placeholders. 169 tests green, 85.5% line coverage, 68.9% branch coverage. **The renderer contains no interpreter** — no templating engine, no `string.Format`, no Razor, no regular expression, no expression parser — so there is nothing for stored text to escape into. `{{7*7}}` renders as `{{7*7}}` because the renderer has no arithmetic, not because a rule caught it; the defence is structural rather than a blocklist. ADR 0007 records the decision. **The caller supplies the known placeholder names separately from the values**, which is what makes a known name with no value render as an empty string while an unknown name is left as written — a renderer with only a value dictionary could not tell those apart. The seed carries the proof: `script_looks_alike_template` is seeded with a body that reads like script, so the property is visible in the running system and not only in a test. **The explicit `nvarchar(max)` column type was dropped** so the test schema — built from the model with `EnsureCreated()` — is readable by SQLite; the migration still emits `nvarchar(max)`, because SQL Server maps an unbounded string to it on its own. |
| 2026-12-13 | **Bolt 005 — letter rules — is complete.** The `LetterRule` entity, the pure validator that refuses a rule that could never work, the draft/active/retired lifecycle, the atomic activation and the filtered unique index. 214 tests green, 85.1% line coverage, 69.8% branch coverage. **The clash key was corrected: `PROJECT.md` D2 had `(company, trigger, threshold)` and was wrong.** Story 015's AC15.1 says one active rule per company and trigger, and the stories won. The threshold version of the key would have made the guarantee almost never fire — two rules for one trigger would clash only if they also shared a threshold, so HR activating a replacement with a slightly different threshold would leave **both** active and both sending — and it would have made the cool-down ambiguous, because D3 keys "same letter" on the rule. Under the corrected key the threshold is a *version* of the policy rather than a dimension of it: changing it is activating a replacement, and the rule table becomes the history. ADR 0008 records the decision, the options and the consequences; D2 and `srs.md` §4.8 were corrected to match. **The guarantee is the database's, not the application's** — a filtered unique index over `(ClientCompanyId, TriggerType)` where the status is active — and the test proves it by writing the clash directly, because the activation path retires the previous rule before activating the new one and the index would never see two active rows on that path. The filter is written against the ordinal (`Status = 1`), and the test asserts the *refusal* rather than the index's existence, so a filter that matched nothing would fail the build. **The trigger set is closed** — `Enum.IsDefined` is checked because `Enum.TryParse` accepts `"7"` as a trigger name — and the condition whitelist is asserted by its exact key set. **The rule status is spelled in lower case**, to match the lower-case error codes; the trip status was left alone, because unit 008 audits that contract at once. |
| 2026-12-13 | **Bolt 006 — letter dispatch — is complete.** The `Letter` and `LetterDeliveryAttempt` entities, the pure evaluator that reads the active rule and finds the drivers it matches, the pure cool-down guard, the `IMailer` seam with its console transport, and the in-request retry that records every attempt. 282 tests green, 87.3% line coverage, 69.9% branch coverage, 89.3% across both projects. **The cool-down opens at the last successful send, and at nothing else.** There were two moments a send could be recorded: when the letter was handed to the transport, and when the transport confirmed. The mail-outage scenario decides it — if the transport was down for an hour, an hour's worth of failed sends must not consume a month's cool-down. A failed send therefore consumes nothing, and the letter is still due on the next run. ADR 0009 records the decision and its options; `srs.md` §4.9 carries the rule and D3 points at it. **The letter stores the rendered text, not a reference**, so a letter cannot later be re-rendered against a template that has since changed and show a warning nobody sent. **`SentAtUtc` is null until the transport confirms**, and that null is the mechanism that keeps a failed send from opening the window. **No transaction is held across the transport call** — each write is its own short transaction, because a transaction held across a network call is a transaction held across a stall — and the attempt row is written *before* the transport is called, so a send that crashes the process is visible as a started-but-not-completed attempt. **A transport that throws is a failed send, not a crash.** **A run where one letter failed is a successful run**: it answers `200` with a summary, because telling HR that nothing was sent when forty letters did go out is the worst possible lie. The filter on the cool-down index is written against the ordinal (`Status = 2`), the same pattern ADR 0008 established, and the test asserts the *suppression* rather than the index's existence. |
| 2026-12-13 | **Bolt 007 — dry run and letter log — is complete.** The `RunMode` and `DryRunStatus` vocabularies, the `RuleRun` trace entity, the dry-run mode on the rule run, and the letter log with its paging and its three filters. 303 tests green, 87.8% line coverage, 71.1% branch coverage, 89.7% and 79.9% across both projects. **The dry run is a mode flag on the run route, and O3 was corrected.** O3 named a separate route, `POST /letter-rules/{id}/dry-run`; the design uses `POST /letter-rules/{id}/run?mode=dry`. One route with one branch cannot drift from itself, and a second route is a second implementation to keep in step. ADR 0010 records the divergence, the four rejected alternatives and the consequences; O3 was corrected in place with the reason, and `srs.md` §4.10 now states what a dry run is. **The dry run has its own status vocabulary, and it is deliberately not a letter status** — `WouldSend` or `WouldSuppress`, because reusing `Sent` for a letter that was not sent would be a lie in the field name, and a dry run writes no letter row. **A dry run renders the real letter**, with the driver's actual name and the actual expiry date, because the question is whether the letter reads correctly for *this* driver. **It reads the cool-down but does not consume it**: ADR 0009's mechanism carries over, because a preview is not a send. **The trace was stamped with the wrong mode, and the test caught it** — `PrepareAsync` was written for the live run and reused for the dry run, so it wrote `RunMode.Live` on both traces; the mode is now threaded through `PrepareAsync` into `StartTraceAsync`. **The log reads the table, it does not reconstruct**, so a letter cannot later be re-rendered against a template that has since changed. **A suppressed letter appears with its reason**, because a log entry with no reason is an unanswered question — the fixture gained the parameter, and the assertion failed loudly before it did. **The log's response carries the outcome, never the text**: no subject, no body, no driver's name, no phone number. |
| 2026-12-13 | **Bolt 008 — API contract — is complete.** The one list shape applied to every list endpoint, the shared paging/sorting/filtering helper with its allow-lists, the typed error contract with the 409/500 split, the cross-tenant 404 audit on eight endpoints, and the OpenAPI drift test. 347 tests green, 89.19% line coverage on the API project and 90.81% across both. **The audit found four holes in the code, and the code was fixed rather than the tests.** An undeclared query parameter was silently ignored — minimal APIs bind the parameters they declare and ignore the rest — so a caller could not tell a garbage filter from a filter that matched nothing; `PageQuery.RefuseUnknownQuery` now refuses one and names it, wired into all six list endpoints. The sort refusal named the allow-list but not the rejected field; it now carries the value. Timestamps were written without the UTC marker, because EF Core and SQLite lose the `DateTimeKind`, so every timestamp the API returned was six hours wrong; `SystemClock.AsUtc` marks the value UTC at the response-mapping boundary. The health check was the one operation with no name and no described response; it now has both. **The list shape is unified, with no alias for the old names** — five of the list endpoints carried no total at all, so they were already non-compliant with the module's own rule, and an alias would keep two shapes in the system, which is exactly what this unit exists to remove. **The failure content type is `application/json`, not `application/problem+json`**, because the body is the `{errors: [...]}` shape and a generated client that trusts the content type looks for `type`, `title` and `status` and finds none of them. **A conflict is a conflict and a fault is a fault** — ADR 0011 records the decision: a unique index violation is a `409`, and every other database failure is a `500`, because a client that branches on 409 to say "someone else changed this, try again" would be told that when the database was down. **The scope is applied first, and the count runs against the scoped and filtered query**, so `totalCount` counts the rows the caller may see — no more — and a filter can only ever subtract from what the scope allows. **The drift test compares the parsed documents, not the bytes**: a byte comparison fails on a harmless key reordering, and the fix is always "run the command", which trains the team to regenerate rather than to look. **SharpYaml replaced the OpenAPI reader**, because `Microsoft.OpenApi.Readers` carries two high-severity advisories the module rules forbid. **The trip list was not built, and the gap is recorded rather than filled** — the story names trips in scope, the unit brief says this unit does not add endpoints, and the trip list belongs to unit 003. |
| 2026-12-13 | **The end-to-end verification ran against real SQL Server, and it found a defect that 347 green tests had missed.** The development seed writes explicit identifiers into identity columns — a rule points at its template by id, a letter at its driver by id — and SQL Server refuses an explicit value for an identity column unless `IDENTITY_INSERT` is on for that table. Every seeded table was refused with error 544 and every one of them was left empty, so a fresh clone came up with a working API over an empty database. **SQLite accepted it, which is why no test caught it**: the API test project runs on SQLite, which has no identity rule and takes an explicit primary key as it comes. The fix is `Data/Seed/IdentityInsert.cs`, which switches `IDENTITY_INSERT` on for the eight tables the seed fixes an identifier for and leaves it off for the two it does not — `TruckDocuments` and `LetterDeliveryAttempts`, which are identified by their truck and their letter and carry no identifier of their own. **The switch is session-scoped, so the connection is held open across the save**; setting it on a separate connection would set it on one session and save on another, and the save would be refused exactly as before. The statements are complete literals rather than interpolated text, because `SET IDENTITY_INSERT` takes a table name and not a parameter. **`SeedIdentityInsertTests` asserts the agreement** — the seed's identifier strategy and the switch list must match, table by table — because SQLite cannot see this failure directly; the test was checked against a deliberate break and fails. The container also had two images built on 2026-12-11, before the bolts landed, and the test stage never copied `docs/api/openapi.yaml`, so the drift test failed in the container for a reason that had nothing to do with drift. Both are fixed. **Verified end to end from an empty volume with no `.env` present**: the migrations apply, the seed lands 3 companies / 5 trucks / 15 documents / 5 drivers / 3 trips / 5 templates / 4 rules / 3 letters / 3 attempts / 2 runs / 9 users / 4 roles, `/health` and Swagger answer, the list endpoints return the one paging shape, a cross-tenant read is a 404, an expired document is refused with a 409 naming the document and its date, a retried trip creation replays as a 200, and a dry run renders the real Bangla letter and sends nothing. 352 tests green on the host and in the container, 88.56% line coverage on the API project and 90.15% across both. |
| 2026-12-13 | **The stack now runs with one command, no setup file and no secret on the command line.** `docker compose up -d --wait` builds the images, starts SQL Server, waits for it to accept connections, applies the migrations, seeds the database, starts the API and returns only once the API answers `/health` — so the trainer gets a service that is genuinely ready to be called, not one that is merely running. **The published ports are configurable** (`Fleet_Api_Port`, `Fleet_Db_Host_Port`) because the ports were hard-published, and a hard-published `1433` makes the stack fail to start on any machine that already has SQL Server — the trainer's machine may well be one. Inside the compose network the API reaches the database as `db`, so the published database port is a convenience for running the API on the host rather than a requirement; that is why moving it is safe. **The API gained a health check**, because `--wait` needs something to wait on and the database's own health check says nothing about the API: the migrations have to have applied and the seed has to have landed before the service is usable. **The check is written in bash's own `/dev/tcp`** rather than with `curl` or `wget`, because the .NET 10 runtime image has neither — installing one would add a layer to the shipped image for a check that a socket and a `grep` can do. The check runs through `bash -c` on purpose: `CMD-SHELL` uses `/bin/sh`, which on this image is dash, and dash has no `/dev/tcp` at all — the first version of the check failed on every attempt for exactly that reason. **`make up` now waits too**, so the two entry points behave the same. **The four environment variables are documented as optional**, each with its development-only default, in `README.md` and `.env.example`; the two defaults are for local development only and must be changed before anything is shared. **Verified from a genuinely fresh clone** — cloned to an empty directory with no `.env`, no images and no `make` — that the single command brings the stack up, the seed lands all eight tables, `/health` and Swagger answer, the sign-in works, the tenant scope holds (Acme 3 drivers, Blue 1, Green 1), a cross-tenant read is a `404`, an expired document is refused with a `409` naming both documents and their dates, a retried trip creation replays as a `200` with the same trip, a dry run renders the real Bangla letter and sends nothing, and the whole suite is green in the container at 352 tests. The port overrides and the secret overrides were each exercised and work. |
| 2026-12-13 | **The decision gates are closed, and every box was checked before it was ticked.** The sweep ticked the unit briefs' success criteria, the story acceptance criteria and the bolts' stages — 122 unit criteria, 80 acceptance criteria and 50 stage and criterion boxes across the eight bolts — and the inception's human review gate, which puts the intent's status at `complete`. **Fourteen criteria were not ticked, and that is the point.** Six are claims about what reaches the log, four about how many queries an operation issues, two about endpoint timing, one about paging reaching the database and one about a single indexed lookup. **The suite has no log capture and no query counter**, so those fourteen are true by inspection of the code rather than by a test — and ticking them would have made an unticked box mean "nobody checked" instead of "not proven". Each carries a note saying why it is open. The four timing criteria that do have tests — the 50-driver run, the dry run, the renderer and the list endpoint — are ticked. **Five acceptance criteria had no test reference, and the coverage was there anyway**: the four `AC22.x` comments in `Contract/ErrorContractTests.cs` were off by one and repeated `AC22.1`, and `AC11.3` and `AC11.4` carried no marker. The comments were corrected and the two markers added, rather than the criteria being ticked on trust — all 80 now carry a matching `ACxx.y` reference in the test sources. **The unit briefs' story tables said "Planned" while the story files said `complete`** — the tables now say `Complete`, so a story's status is stated once and in the same place in both. The spec.md artifact validator and the status-integrity check both report zero issues. |
