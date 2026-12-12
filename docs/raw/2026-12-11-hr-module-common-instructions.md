# HR module · Instructions for every project

---

## Before you start

1. Read the whole paper once. Then build one project only, the one your trainer gave you.
2. Create a public GitHub repo from the starter folder. Keep it public until the results are out.
3. Pick your stack from the permitted stack names in the SUBMISSION.md sample under Hand in. One app at the repo root, or several, each in its own folder.
   *For example: A Laravel API in api/ and a Vue app in web/.*
4. Start the project with AWS AI-DLC, before any document or code: point your AI assistant at .aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md (the starter has it; never edit the rules) and begin with "Using AI-DLC, ...". AI-DLC runs the stages and their approval gates; BMAD agents write the business documents inside its requirement and story stages.
   *For example: Using AI-DLC, start the Leave Management project from the brief in this paper.*
5. Answer every AI-DLC question in its \[Answer\]: line, and keep aidlc-docs/aidlc-state.md and audit.md current from the first prompt.
## Plan before code

1. With BMAD agents, turn the brief into documents, in this order: requirements, BRD, PRD, SRS, personas, epics, user stories with acceptance criteria, and QA checkpoints.
   *For example: Need: the balance never goes below zero. Story: as an employee, I want a request longer than my balance refused, so that... AC: given 3 days left, when I ask for 4, then it is refused. QA: 3 passes, 4 fails.*
2. Keep the BRD, PRD, SRS, personas, epics, user stories and QA checkpoints in .md files and in Excel files in aidlc-docs/. The starter already has each .md file in its place; fill them in and keep their names and folders, because the checker reads them there.
   *For example: aidlc-docs/inception/requirements/brd.md and aidlc-docs/brd.xlsx; at least 5 stories, each with a Given / When / Then criterion.*
3. Commit BMAD's \_bmad/ folder. Each business document (requirements to stories) carries the line BMAD agent: and the agent's name. Leave no \<...\> template line; a blank answer counts as missing.
   *For example: BMAD agent: Analyst*
4. Draw the architecture diagram and the ERD as a Mermaid block or an image in inception/application-design/. Code starts after the plan and design are approved.
   *For example: A Mermaid flowchart of web page, API and database; a Mermaid erDiagram of the tables.*
5. Where the paper says "You decide", choose, then write the choice and the reason in your SRS.
## Build

1. A back end (node, dotnet, php, go, rust, python, java, kotlin) exposes a REST API and commits its OpenAPI file, named openapi, swagger or api-docs (.yaml, .yml or .json), at most four folders deep.
   *For example: docs/api/openapi.yaml, matching every endpoint the code has.*
2. Use any database your stack supports well, and write why in the SRS.
3. Create the database schema with migrations, and load invented seed data, so the app can be tried at once.
   *For example: After the first start there is a manager, two employees and three leave requests.*
4. Start it with one command: docker compose up if you use Docker, and then the Dockerfile and compose file must build; otherwise the stack's usual commands, written in the README.
   *For example: composer install, php artisan migrate --seed, php artisan serve*
5. Commit .env.example with every setting. Never commit .env, a password, a key or a token; old commits are scanned too.
6. Sign-in where the brief has users: passwords stored hashed, each role allowed only its own actions, and every route checked on the server.
   *For example: An employee calling a manager's approve endpoint gets 403.*
7. Check every input on the server and answer a clear error: 422 naming the bad fields, 401, 403, 404 or 409. Never a crash or a stack trace.
   *For example: No end date: 422, naming end\_date.*
8. Lists that can grow are paged and can be sorted or filtered as the brief asks.
   *For example: GET /leave-requests?page=2&status=pending*
9. Store times in UTC and show them in the company's time zone.
10. Logs never hold passwords, tokens or personal data.
11. Keep the starter's .gitignore; it must cover .env and every AI tool folder. Put a .dockerignore beside each Dockerfile that covers .git and .env.
## Every HR project

1. Count working days only: Friday and Saturday are the weekend.
2. Judge dates and deadlines in Dhaka time (UTC+6).
3. Each user sees only their own records, and a manager only their team's. Anyone else's answers 404.
4. Names, letters and searches work in Bangla as well as English, from saving to printing.
## Test

1. Every acceptance criterion and edge case has at least one test, named after it.
   *For example: rejects leave longer than the balance*
2. Unit tests cover each business rule in the code, away from the database and the network.
3. API tests call each endpoint once with good input and once with bad, and check the status code and the body.
   *For example: Create a leave request: 201; again with no end date: 422 naming end\_date; as another user: 404.*
4. UI tests run the main flows in a real browser, when the project has screens. Put them in their own folder, list it as a part in SUBMISSION.md, and let their config start the app they test.
   *For example: Open the page, apply for leave, see the request in My requests. Part: { path: e2e, stack: playwright }*
5. The checker runs your tests on a fresh clone: make install and make test if a Makefile at the repo root has a test target (the starter has Makefile.example); otherwise the stack's own command in each part's folder.
   *For example: npm test -- --coverage, pytest --cov, vendor/bin/phpunit, dotnet test, go test ./..., npx playwright test*
6. Your QA checkpoints become the regression suite: that one command runs every test, before each push. Every bug you fix gets a test that would have caught it.
7. Keep tests in their own folders, with their config, fixtures and test data committed.
   *For example: tests/unit, tests/api and e2e/, each with its test config and fixtures.*
8. The test command writes a coverage report for each part. Before you hand in, every test passes and the linter reports no errors.
   *For example: API 80%, web 65%.*
## Code and Git

1. Use AI to help, and read every line before you commit. You must be able to explain it. No AI tool as co-author.
2. Commit in small steps. Start each message with its type: feat, fix, refactor, docs, test or chore.
   *For example: feat: add leave balance check*
3. Keep the code plain: short functions, one shared piece instead of copies, no dead code or debug lines, comments only for why.
   *For example: Each function's complexity 15 or less; under 5% of the code duplicated.*
4. Never switch off a linter rule to hide a warning. Fix the code.
5. Never commit an AI tool folder, its skills or its settings. Never copy another learner's repo or documents.
6. Screens look made for the job: real labels, one style, readable on a phone, usable with the keyboard. No filler text, random gradients or emoji for icons.
7. Use packages with no known high or critical security holes, and keep the lock file committed.
   *For example: Update the library the scan marks CRITICAL.*
8. Write no documents beyond the ones the paper lists.
   *For example: No extra NOTES.md, SUMMARY.md or CHANGES.md.*
## Hand in

1. README.md has at least 150 words and three headings: Setup, Usage (or Run) and Test, each with its exact commands.
2. Fill in SUBMISSION.md at the root of your repo, beside README.md (the starter has it). Replace every \<...\>. What to write in each field of its YAML block:

| Field | What to write | Example |
|---|---|---|
| name | Your name, as it should appear on the scoreboard | Learner One |
| repo | owner/name of your public repo, or its github.com link | learner-1/acme-leave |
| project | project-1, project-2 or project-3: the one your trainer gave you | project-1 |
| track | code; design (with stack: static and a design/ folder) or service-desk only if your trainer says so | code |
| stack | One app at the repo root: one permitted stack name | node |
| parts | Several apps instead of stack: one line per folder | - { path: api, stack: laravel } |
| path | In a part: the folder from the repo root, or . for the root | api |
| ref | Optional: a branch or tag, if not the default branch | submission |
| install / test | Optional: your own commands; they replace the Makefile and the stack's commands | test: cd api && npm run test:coverage |

3. A filled-in SUBMISSION.md looks like this. Its stack table lists every name you may write; every other accepted spelling is in SUBMISSION-FORMAT.md.

~~~~markdown
# Submission

Fill this in, commit it, and send your repo link to the trainer. The trainer copies the YAML block below into the module's learner list.

## About you and the project

| | |
|---|---|
| Name | Learner One |
| Repo | https://github.com/learner-1/acme-leave (public) |
| Project | project-1 |
| Track | code |
| Stack | Laravel API in api/, Vue in web/, UI tests in e2e/ |

## For the learner list

Keep two spaces of indentation. Use `stack` for one app at the repo root, or `parts` for apps in folders.

```yaml
  - name: Learner One
    repo: learner-1/acme-leave
    project: project-1
    track: code
    parts:
      - { path: api, stack: laravel }
      - { path: web, stack: vue }
      - { path: e2e, stack: playwright }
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
- [x] _bmad/ is committed and every business document names its BMAD agent.
- [x] No <...> template line is left in aidlc-docs/ or README.md.
- [x] README.md explains setup, usage and tests.
- [x] Tests pass locally; no .env or secret is committed.
~~~~

4. Keep two spaces before "- name" in the YAML block; the trainer copies it into the learner list as it is.
5. Tick the checklist, commit SUBMISSION.md, and send the repo link to your trainer.
6. Only the last commit before the deadline is checked. A push after it is not read.
