---
title: "HR module · Instructions for every project"
description: "The module-wide rulebook every HR project must follow: starting with AWS AI-DLC and BMAD, planning before code, build rules, HR-wide conventions, test obligations, code and Git standards, and the hand-in checklist for SUBMISSION.md."
template: document
ingested: 2026-12-11
source: ../raw/2026-12-11-hr-module-common-instructions.md
---

# HR module · Instructions for every project

## Summary

The rulebook that applies to every project in the HR module, from starting the work through to handing it in. It is organised in seven sections: **Before you start** (lines 5–13), **Plan before code** (lines 14–24), **Build** (lines 25–43), **Every HR project** (lines 44–49), **Test** (lines 50–65), **Code and Git** (lines 66–79) and **Hand in** (lines 80–151). It is a prescriptive checklist rather than an argument: each item states a rule, usually with an illustrative example drawn from a leave-management project. The document is written to be executed in order, and it binds the reader to a specific toolchain — AWS AI-DLC for the workflow, BMAD agents for the business documents, and an LLM-assisted but human-authored approach to the code itself. It ends with the `SUBMISSION.md` format, the permitted stack names, and a pre-send checklist (lines 140–146).

## Key points

**Starting conditions** (raw, lines 7–13)
- Read the whole paper once. Then build one project only, "the one your trainer gave you" (line 7).
- "Create a public GitHub repo from the starter folder. Keep it public until the results are out." (line 8).
- Pick the stack from the permitted stack names in the SUBMISSION.md sample under Hand in; one app at the repo root, or several, each in its own folder (line 9). Example given: "A Laravel API in api/ and a Vue app in web/." (line 10).
- "Start the project with AWS AI-DLC, before any document or code": point the assistant at `.aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md` (the starter has it; **never edit the rules**) and begin with "Using AI-DLC, ...". AI-DLC runs the stages and their approval gates; BMAD agents write the business documents inside its requirement and story stages (line 11). Example given: "Using AI-DLC, start the Leave Management project from the brief in this paper." (line 12).
- "Answer every AI-DLC question in its \[Answer\]: line, and keep aidlc-docs/aidlc-state.md and audit.md current from the first prompt." (line 13).

**Document order and format** (raw, lines 16–24)
- "With BMAD agents, turn the brief into documents, in this order: requirements, BRD, PRD, SRS, personas, epics, user stories with acceptance criteria, and QA checkpoints." (line 16).
- "Keep the BRD, PRD, SRS, personas, epics, user stories and QA checkpoints in .md files and in Excel files in aidlc-docs/. The starter already has each .md file in its place; fill them in and keep their names and folders, because the checker reads them there." (line 18).
- "Commit BMAD's \_bmad/ folder. Each business document (requirements to stories) carries the line BMAD agent: and the agent's name. Leave no \<...\> template line; a blank answer counts as missing." (line 20). Example given: "BMAD agent: Analyst" (line 21).
- "Draw the architecture diagram and the ERD as a Mermaid block or an image in inception/application-design/. Code starts after the plan and design are approved." (line 22).
- "Where the paper says 'You decide', choose, then write the choice and the reason in your SRS." (line 24).

**Build rules** (raw, lines 26–43)
- "A back end (node, dotnet, php, go, rust, python, java, kotlin) exposes a REST API and commits its OpenAPI file, named openapi, swagger or api-docs (.yaml, .yml or .json), at most four folders deep." (line 27).
- "Use any database your stack supports well, and write why in the SRS." (line 28).
- "Create the database schema with migrations, and load invented seed data, so the app can be tried at once." (line 29).
- "Start it with one command: docker compose up if you use Docker, and then the Dockerfile and compose file must build; otherwise the stack's usual commands, written in the README." (line 32).
- "Commit .env.example with every setting. Never commit .env, a password, a key or a token; old commits are scanned too." (line 34).
- "Sign-in where the brief has users: passwords stored hashed, each role allowed only its own actions, and every route checked on the server." (line 35). Example: "An employee calling a manager's approve endpoint gets 403." (line 36).
- "Check every input on the server and answer a clear error: 422 naming the bad fields, 401, 403, 404 or 409. Never a crash or a stack trace." (line 37). Example: "No end date: 422, naming end_date." (line 38).
- "Lists that can grow are paged and can be sorted or filtered as the brief asks." (line 39). Example: `GET /leave-requests?page=2&status=pending` (line 40).
- "Store times in UTC and show them in the company's time zone." (line 41).
- "Logs never hold passwords, tokens or personal data." (line 42).
- "Keep the starter's .gitignore; it must cover .env and every AI tool folder. Put a .dockerignore beside each Dockerfile that covers .git and .env." (line 43).

**HR-wide conventions** (raw, lines 46–49)
- "Count working days only: Friday and Saturday are the weekend." (line 46).
- "Judge dates and deadlines in Dhaka time (UTC+6)." (line 47).
- "Each user sees only their own records, and a manager only their team's. Anyone else's answers 404." (line 48).
- "Names, letters and searches work in Bangla as well as English, from saving to printing." (line 49).

**Test rules** (raw, lines 51–65)
- "Every acceptance criterion and edge case has at least one test, named after it." (line 52). Example: "rejects leave longer than the balance" (line 53).
- "Unit tests cover each business rule in the code, away from the database and the network." (line 54).
- "API tests call each endpoint once with good input and once with bad, and check the status code and the body." (line 55). Example: "Create a leave request: 201; again with no end date: 422 naming end_date; as another user: 404." (line 56).
- "UI tests run the main flows in a real browser, when the project has screens. Put them in their own folder, list it as a part in SUBMISSION.md, and let their config start the app they test." (line 57). Example: "Part: { path: e2e, stack: playwright }" (line 58).
- "The checker runs your tests on a fresh clone: make install and make test if a Makefile at the repo root has a test target (the starter has Makefile.example); otherwise the stack's own command in each part's folder." (line 59).
- "Your QA checkpoints become the regression suite: that one command runs every test, before each push. Every bug you fix gets a test that would have caught it." (line 60).
- "Keep tests in their own folders, with their config, fixtures and test data committed." (line 61). Example: "tests/unit, tests/api and e2e/, each with its test config and fixtures." (line 62).
- "The test command writes a coverage report for each part. Before you hand in, every test passes and the linter reports no errors." (line 63). Example: "API 80%, web 65%." (line 64).

**Code and Git rules** (raw, lines 67–79)
- "Use AI to help, and read every line before you commit. You must be able to explain it. No AI tool as co-author." (line 68).
- "Commit in small steps. Start each message with its type: feat, fix, refactor, docs, test or chore." (line 69). Example: "feat: add leave balance check" (line 70).
- "Keep the code plain: short functions, one shared piece instead of copies, no dead code or debug lines, comments only for why." (line 71). Example: "Each function's complexity 15 or less; under 5% of the code duplicated." (line 72).
- "Never switch off a linter rule to hide a warning. Fix the code." (line 73).
- "Never commit an AI tool folder, its skills or its settings. Never copy another learner's repo or documents." (line 74).
- "Screens look made for the job: real labels, one style, readable on a phone, usable with the keyboard. No filler text, random gradients or emoji for icons." (line 75).
- "Use packages with no known high or critical security holes, and keep the lock file committed." (line 76). Example: "Update the library the scan marks CRITICAL." (line 77).
- "Write no documents beyond the ones the paper lists." (line 78). Example: "No extra NOTES.md, SUMMARY.md or CHANGES.md." (line 79).

**Hand-in requirements** (raw, lines 81–151)
- "README.md has at least 150 words and three headings: Setup, Usage (or Run) and Test, each with its exact commands." (line 82).
- "Fill in SUBMISSION.md at the root of your repo, beside README.md (the starter has it). Replace every \<...\>. What to write in each field of its YAML block:" (line 83), followed by the field table at lines 87–95: `name`, `repo`, `project`, `track`, `stack`, `parts`, `path`, `ref`, `install / test`.
- "A filled-in SUBMISSION.md looks like this. Its stack table lists every name you may write; every other accepted spelling is in SUBMISSION-FORMAT.md." (line 97), followed by the worked example at lines 99–137.
- "Keep two spaces before '- name' in the YAML block; the trainer copies it into the learner list as it is." (line 149).
- "Tick the checklist, commit SUBMISSION.md, and send the repo link to your trainer." (line 150).
- "Only the last commit before the deadline is checked. A push after it is not read." (line 151).

**The permitted stack names** (raw, lines 131–138) — the short list the sample says it lists every name you may write:
- Back end: `node` (express, nestjs), `dotnet` (asp.net, c#), `php` (laravel, symfony), `go`, `rust`, `python` (django, flask, fastapi), `java` (spring-boot), `kotlin`
- Web: `react` (nextjs), `vue` (nuxt), `angular`, `static` (html)
- Mobile: `react-native` (expo), `flutter`, `android`, `ios` (swift)
- QA automation: `playwright`, `cypress`
- "Back-end stacks must commit an OpenAPI document, for example docs/api/openapi.yaml." (line 138)

**The SUBMISSION.md YAML field table** (raw, lines 87–95)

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

**The pre-send checklist** (raw, lines 140–146)
- "The repo is public and the last commit is before the deadline."
- "_bmad/ is committed and every business document names its BMAD agent."
- "No <...> template line is left in aidlc-docs/ or README.md."
- "README.md explains setup, usage and tests."
- "Tests pass locally; no .env or secret is committed."

## Asks and obligations

Every obligation the document places on the learner, with the section it comes from. **No dates or deadlines are stated anywhere in the document** — the only deadline reference is the general rule that "Only the last commit before the deadline is checked" (line 151).

**Before you start** (lines 7–13)
1. Read the whole paper once; then build one project only, the one your trainer gave you (line 7).
2. Create a public GitHub repo from the starter folder; keep it public until results are out (line 8).
3. Pick the stack from the permitted stack names; one app at root or several in their own folders (line 9).
4. Start with AWS AI-DLC before any document or code; point the assistant at `.aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md`; never edit the rules (line 11).
5. Answer every AI-DLC question in its `[Answer]:` line; keep `aidlc-docs/aidlc-state.md` and `audit.md` current from the first prompt (line 13).

**Plan before code** (lines 16–24)
6. Produce, with BMAD agents, in this order: requirements, BRD, PRD, SRS, personas, epics, user stories with acceptance criteria, QA checkpoints (line 16).
7. Keep each of those in both `.md` and `.xlsx` under `aidlc-docs/`, keeping the starter's names and folders (line 18). The raw illustrates the expected volume with "at least 5 stories, each with a Given / When / Then criterion" (line 19) — an example, not a stated minimum.
8. Commit BMAD's `_bmad/` folder; each business document carries the `BMAD agent:` line with the agent's name; leave no `<...>` template line (line 20).
9. Draw the architecture diagram and the ERD as Mermaid or an image in `inception/application-design/`; code starts only after plan and design are approved (line 22).
10. Where the paper says "You decide", choose, then write the choice and the reason in the SRS (line 24).

**Build** (lines 27–43)
11. Expose a REST API from a back end in the permitted set — node, dotnet, php, go, rust, python, java or kotlin — and commit the OpenAPI file named `openapi`, `swagger` or `api-docs` (.yaml/.yml/.json), at most four folders deep (line 27).
12. Use any database the stack supports well; write why in the SRS (line 28).
13. Create the schema with migrations; load invented seed data so the app can be tried at once (line 29).
14. Start with one command — `docker compose up` if Docker is used, and then the Dockerfile and compose file must build; otherwise the stack's usual commands, written in the README (line 32).
15. Commit `.env.example` with every setting; never commit `.env`, a password, a key or a token, in old commits either (line 34).
16. Implement sign-in where the brief has users: hashed passwords, each role allowed only its own actions, every route checked on the server (line 35).
17. Validate every input on the server; answer with 422 naming bad fields, 401, 403, 404 or 409; never a crash or a stack trace (line 37).
18. Page lists that can grow; support sorting or filtering as the brief asks (line 39).
19. Store times in UTC; display in the company's time zone (line 41).
20. Keep passwords, tokens and personal data out of logs (line 42).
21. Keep the starter's `.gitignore` covering `.env` and every AI tool folder; put a `.dockerignore` beside each Dockerfile covering `.git` and `.env` (line 43).

**Every HR project** (lines 46–49)
22. Count working days only — Friday and Saturday are the weekend (line 46).
23. Judge dates and deadlines in Dhaka time, UTC+6 (line 47).
24. Scope visibility — each user sees only their own records, a manager only their team's; anyone else's answers 404 (line 48).
25. Make names, letters and searches work in Bangla as well as English, from saving to printing (line 49).

**Test** (lines 52–65)
26. Give every acceptance criterion and edge case at least one test, named after it (line 52).
27. Cover each business rule with unit tests, away from the database and the network (line 54).
28. Call each endpoint once with good input and once with bad, checking status code and body (line 55).
29. Where the project has screens, run UI tests in a real browser, in their own folder, listed as a part in SUBMISSION.md, with a config that starts the app they test (line 57).
30. Make the tests run on a fresh clone — `make install` and `make test` if a root Makefile has a `test` target, otherwise the stack's own command in each part's folder (line 59).
31. Turn the QA checkpoints into the regression suite; run that one command before each push; give every fixed bug a test that would have caught it (line 60).
32. Keep tests in their own folders with their config, fixtures and test data committed (line 61).
33. Have the test command write a coverage report per part; before hand-in every test passes and the linter reports no errors (line 63).

**Code and Git** (lines 68–79)
34. Read every line before committing; be able to explain it; no AI tool as co-author (line 68).
35. Commit in small steps; start each message with `feat`, `fix`, `refactor`, `docs`, `test` or `chore` (line 69).
36. Keep the code plain — short functions, one shared piece instead of copies, no dead code or debug lines, comments only for why (line 71). The raw illustrates this with "Each function's complexity 15 or less; under 5% of the code duplicated." (line 72) — an example, not a stated threshold.
37. Never switch off a linter rule to hide a warning (line 73).
38. Never commit an AI tool folder, its skills or its settings; never copy another learner's repo or documents (line 74).
39. Make screens look made for the job — real labels, one style, readable on a phone, usable with the keyboard; no filler text, random gradients or emoji for icons (line 75).
40. Use packages with no known high or critical security holes; keep the lock file committed (line 76).
41. Write no documents beyond the ones the paper lists (line 78).

**Hand in** (lines 82–151)
42. README.md: at least 150 words, three headings — Setup, Usage (or Run), Test — each with its exact commands (line 82).
43. Fill in SUBMISSION.md at the repo root beside README.md; replace every `<...>`, and supply the content for each field of its YAML block as the raw's field table specifies (line 83).
44. Keep two spaces before `- name` in the YAML block (line 149).
45. Tick the checklist, commit SUBMISSION.md, send the repo link to the trainer (line 150).
46. Ensure the last commit lands before the deadline; a push after it is not read (line 151).

## Terms

- **Working days** — "Count working days only: Friday and Saturday are the weekend." (line 46)
- **Dhaka time** — "Judge dates and deadlines in Dhaka time (UTC+6)." (line 47)
- **Parts** — one app per folder, listed in SUBMISSION.md instead of a single `stack` (lines 10, 57, 92).
- **Track** — "code; design (with stack: static and a design/ folder) or service-desk only if your trainer says so" (line 90).
- **QA checkpoints** — one of the required business documents (line 16), which become the regression suite (line 60).
- **BMAD agent** — the agent credited on each business document via the line `BMAD agent: <name>` (line 20).
- **The starter** — the provided starting folder containing `.aidlc/`, `aidlc-docs/`, `SUBMISSION.md` and `Makefile.example` (lines 9, 11, 18, 59, 83).
- **Checker** — whatever reads the repo: "the checker reads them there" (line 18), "The checker runs your tests on a fresh clone" (line 59).
- **CI/CD** — not used anywhere in the document; the equivalent obligation is the one-command regression run before each push (line 60).

## Unclear in the source

- The "starter folder" (lines 9, 11, 18, 59, 83) is referred to as containing `.aidlc/`, `aidlc-docs/`, `SUBMISSION.md` and `Makefile.example`, but it was not supplied with this document and its full contents are unknown.
- The deadline referred to at lines 151 and 142 is never given a date or time in this document.
- The trainer's name and contact (lines 8, 150) are not stated.
- The `SUBMISSION-FORMAT.md` referenced at line 97 as holding "every other accepted spelling" is not supplied with this document.
- The full contents of `.aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md` are not shown, so the stages and their approval gates are named only in passing (line 11).
- Line 57 contains a typo in the source ("the app they tests"); it is reproduced above as written.
- Whether the `track: design` option's required "design/ folder" has a specified structure is not stated.
- The coverage examples "API 80%, web 65%" (line 64) are given as examples, not stated as required thresholds, and no minimum is stated for an API-only project.
