# Submission

Fill this in, commit it, and send your repo link to the trainer. The trainer copies the YAML block
below into the module's learner list.

## About you and the project

| | |
|---|---|
| Name | Tareq Haider |
| Repo | TareqHaider93/FleetManagement |
| Project | project-3 |
| Track | code |
| Stack | .NET 10 minimal API in src/api/, tests in src/tests/ |

The project is an API — no screens, so there is no UI-test part to list.

## For the learner list

Keep two spaces of indentation. Use `stack` for one app at the repo root, or `parts` for apps in
folders.

```yaml
  - name: Tareq Haider
    repo: TareqHaider93/FleetManagement
    project: project-3
    track: code
    parts:
      - { path: src/api, stack: dotnet }
      - { path: src/tests, stack: dotnet }
```

## Permitted stack names (short list)

| Kind | Names |
|---|---|
| Back end | node (express, nestjs), dotnet (asp.net, c#), php (laravel, symfony), go, rust, python (django, flask, fastapi), java (spring-boot), kotlin |
| Web | react (nextjs), vue (nuxt), angular, static (html) |
| Mobile | react-native (expo), flutter, android, ios (swift) |
| QA automation | playwright, cypress |

Back-end stacks must commit an OpenAPI document, for example docs/api/openapi.yaml.

## Before you send it

- [x] The repo is public and the last commit is before the deadline.
- [x] `_bmad/` is committed and every business document names its BMAD agent.
- [x] No `<...>` template line is left in `aidlc-docs/` or README.md.
- [x] README.md explains setup, usage and tests.
- [x] Tests pass locally; no .env or secret is committed.

The repo is public at https://github.com/TareqHaider93/FleetManagement and `main` is pushed.

**The trainer runs it with one command.** Docker is the only prerequisite — no .NET SDK, no
setup file, no secret on the command line:

```bash
git clone https://github.com/TareqHaider93/FleetManagement.git
cd FleetManagement
docker compose up -d --wait
```

It returns only once the API answers `/health`, so the service is ready to be called when it
returns. The API is on `http://localhost:8080` and Swagger is at `http://localhost:8080/swagger`.
Four environment variables are optional — the published ports, the local database password and
the token signing key — and each has a development-only default; they are named in `README.md`
and `.env.example`.

`make test` was verified green in Docker on a clean volume with no `.env` present, and every
tracked file was swept for secrets — only variable references and labelled placeholders remain.

The end-to-end path was verified against real SQL Server from an empty volume: the migrations
apply, the seed lands every table, `/health` and Swagger answer, the list endpoints return one
paging shape, a cross-tenant read is a `404`, an expired document is refused with a `409`
naming the document and its date, a retried trip creation replays as a `200`, and a dry run
renders the real Bangla letter and sends nothing. 352 tests green on the host and in the
container.
