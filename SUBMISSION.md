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

- [ ] The repo is public and the last commit is before the deadline.
- [x] `_bmad/` is committed and every business document names its BMAD agent.
- [x] No `<...>` template line is left in `aidlc-docs/` or README.md.
- [x] README.md explains setup, usage and tests.
- [x] Tests pass locally; no .env or secret is committed.

Still to do before hand-in: create the public repo `TareqHaider93/FleetManagement`, push, and
confirm the last commit lands before the deadline.

`make test` was verified green in Docker on a clean volume with no `.env` present, and every
tracked file was swept for secrets — only variable references and labelled placeholders remain.
