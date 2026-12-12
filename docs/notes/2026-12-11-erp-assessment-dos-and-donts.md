---
title: "ERP domain project assessment — dos and don'ts"
description: "Transcript of an assessment briefing setting out what decides pass or fail: keep the repo public, plan before code, answer every aidlc-docs question, name the BMAD agent, draw architecture and ERD, test every rule, never commit secrets, and only the last pre-deadline commit counts."
template: meeting
ingested: 2026-12-11
source: ../raw/2026-12-11-erp-assessment-dos-and-donts.srt
---

# ERP domain project assessment — dos and don'ts

## Summary

A recorded briefing of 39 subtitle captions running 2 min 48 s (first timestamp 00:00:00,700, last 00:02:48,112) on what decides pass or fail in an ERP domain project, "in any stack" (caption 2). A single presenter speaks throughout; the recording is structured around three headings — "Always." (caption 3), "Never." (caption 21) and "Yours to decide." (caption 32) — each a single-word or short caption introducing a run of rules. The substance is a compressed restatement of process rules: keep the repo public, plan before code, put requirements, design and stories in `aidlc-docs/`, answer every question there, name the BMAD agent, draw the architecture and the ERD into `aidlc-docs/inception/application-design/`, give every rule a test, keep the linters silent, write the README, prefix commit messages with their type. The Never section covers secrets, copying another learner's work, relying on a late push, pushing unread code, and AI co-authorship. The recording closes with "Yours to decide" (caption 32) — write the choice and the reason in the SRS — advice to cut scope when short of time (captions 34–36), and four closing imperatives: "Plan first. Test every rule. Push before the deadline." (captions 37–39).

## Decisions

Stated in the recording as fixed rules, not proposals.

- **The repository stays public until the results are out.** (caption 4, under "Always")
- **The plan is written before the code.** (caption 5) — "Requirements, design and stories go in aidlc-docs/." (caption 6)
- **Every question in `aidlc-docs/` gets an answer; "A blank answer counts as missing."** (captions 7–8)
- **Each business document names the BMAD agent that wrote it.** (caption 9)
- **The architecture is drawn** — "the parts of your app and how they talk" (caption 10) — and "Put it in aidlc-docs/inception/application-design/." (caption 11)
- **The database is drawn as an ERD** — "tables, keys and links (an ERD)" (caption 12) — "Put it in the same folder." (caption 13)
- **"Every rule and edge case gets a test, named after the case."** (caption 14)
- **"Your linters report nothing."** (caption 15)
- **"The README says how to set up, run and test the project."** (caption 16)
- **Commit messages start with their type: feat, fix, refactor, docs, test or chore.** (caption 17)
- **The starter's `.gitignore` is kept** (caption 18), because "It keeps secrets and AI tool folders (skills, settings, caches) out of git." (caption 19)
- **A `.dockerignore` sits beside each Dockerfile**, "so the image holds no git history or secrets." (caption 20)
- **"Never commit a password, key or token."** (caption 22) — "Old commits are checked too." (caption 23)
- **"Don't copy another learner's repo or documents."** (caption 24)
- **"Don't count on a push after the deadline."** (caption 25) — "Only the last commit before it is checked." (caption 26)
- **"Don't push code you haven't read."** (caption 27) — "AI helps; you answer for every line." (caption 28)
- **"No AI tool as co-author in your commits."** (caption 29) — "You are the author." (caption 30)
- **"Never commit an AI tool folder, its skills or its settings."** (caption 31)
- **"Anything the brief leaves open: choose, then write the choice and the reason in the SRS."** (caption 33)
- **If short on time, cut scope.** (captions 34–35) — "A small story that works beats a big one that doesn't." (caption 36)
- **"Plan first. Test every rule. Push before the deadline."** (captions 37–39)

## Action items

- **Owners:** the recording names no individual — it addresses the learner generically ("you"). No due dates are stated in the recording.
- Keep the repository public until the results are out. (caption 4)
- Write the requirements, design and stories into `aidlc-docs/`, and answer every question there. (captions 6–8)
- Add the `BMAD agent:` line to each business document. (caption 9)
- Draw the architecture and the ERD into `aidlc-docs/inception/application-design/`. (captions 11, 13)
- Write a test for every rule and edge case, named after the case. (caption 14)
- Get the linters reporting nothing. (caption 15)
- Write the README covering setup, run and test. (caption 16)
- Prefix every commit message with its type. (caption 17)
- Keep the starter's `.gitignore`; add a `.dockerignore` beside each Dockerfile. (captions 18–20)
- Do not commit a password, key or token — including in old commits. (captions 22–23)
- Do not copy another learner's repo or documents. (caption 24)
- Push before the deadline. (captions 25–26, 39)

## Open questions

- "Anything the brief leaves open: choose, then write the choice and the reason in the SRS." (caption 33) — the recording names no specific open items; which decisions are left to the learner depends on the brief, which is not quoted in the recording.
- No deadline date is given in the recording; only the rule that "Only the last commit before it is checked." (caption 26).
- The recording refers to "the brief" (caption 33) and to "the starter" (captions 18, 20) without describing either.
- Whether "Your linters report nothing" (caption 15) means zero warnings as well as zero errors is not distinguished.

## Discussion

**What decides pass or fail** (captions 1–2)
- "ERP domain project assessment." (caption 1)
- "The dos and don'ts that decide pass or fail, in any stack." (caption 2) — the rules are stack-independent.

**Always** (caption 3)
- The section opens with "Always." (caption 3) and runs to caption 20.
- Contents, in order: keep the repo public until the results are out (4); write the plan before the code, with requirements, design and stories in `aidlc-docs/` (5–6); answer every question there, a blank answer counting as missing (7–8); name the BMAD agent in each business document (9); draw the architecture — the parts of the app and how they talk — in `aidlc-docs/inception/application-design/` (10–11); draw the database as an ERD of tables, keys and links in the same folder (12–13); give every rule and edge case a test, named after the case (14); have the linters report nothing (15); write the README for setup, run and test (16); start each commit message with its type (17); keep the starter's `.gitignore`, which keeps secrets and AI tool folders — skills, settings, caches — out of git (18–19); put a `.dockerignore` beside each Dockerfile so the image holds no git history or secrets (20).

**Never** (caption 21)
- The section opens with "Never." (caption 21) and runs to caption 31.
- "Never commit a password, key or token." (22) — "Old commits are checked too." (23)
- "Don't copy another learner's repo or documents." (24)
- "Don't count on a push after the deadline." (25) — "Only the last commit before it is checked." (26)
- "Don't push code you haven't read." (27) — "AI helps; you answer for every line." (28)
- "No AI tool as co-author in your commits." (29) — "You are the author." (30)
- "Never commit an AI tool folder, its skills or its settings." (31)

**Yours to decide** (caption 32)
- "Anything the brief leaves open: choose, then write the choice and the reason in the SRS." (caption 33)

**Short on time** (captions 34–36)
- "Short on time?" (34) — "Cut scope." (35) — "A small story that works beats a big one that doesn't." (36)

**The closing four** (captions 37–39)
- "Plan first." (37) — "Test every rule." (38) — "Push before the deadline." (39)

## Unclear in the source

- The recording states no speaker name and no date; nothing in the raw places the assessment on a calendar.
- "in any stack" (caption 2) implies the rules apply unchanged across stacks, but the recording gives no list of which stacks are meant.
- Whether the "brief" referenced at caption 33 is the same paper as the one the module instructions cover is not stated — the recording contains no reference to module instructions.
- "Every rule and edge case gets a test, named after the case" (caption 14) does not say where the tests must live or how they are run.
- "Push before the deadline" (caption 39) is stated as advice, and the deadline itself is never given.
- The recording gives no detail on the `aidlc-docs/` folder structure beyond the two paths it names (`aidlc-docs/`, `aidlc-docs/inception/application-design/`).
