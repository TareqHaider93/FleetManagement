---
created: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

# Team

## The people building it

One developer, Tareq Haider, working through the module's assessment with the AI-DLC process:
BMAD writes the business documents, spec.md AI-DLC turns them into an ordered specification,
and the vertical slices turn that into working code.

## The agents that produce the documents

The business documents in `aidlc-docs/` are written by BMAD agents, and each document names the
agent that wrote it. An agent is not a co-author and never appears in a commit — the commits
carry the learner's name only.

| Agent | Writes | Document |
|---|---|---|
| Mary, the Business Analyst | The BRD | `aidlc-docs/brd.md` |
| John, the Product Manager | The PRD | `aidlc-docs/prd.md` |
| Winston, the System Architect | The SRS, the architecture, the ERD, the UML diagrams | `aidlc-docs/srs.md`, `aidlc-docs/inception/application-design/` |
| Sally, the UX Designer | The personas | `aidlc-docs/personas.md` |
| Sofia, the Product Owner | The epics, the user stories, the QA checkpoints | `aidlc-docs/epics.md`, `aidlc-docs/stories/`, `aidlc-docs/qa-checkpoints.md` |

## The people who use the system

The personas in `aidlc-docs/personas.md` are the users of the API, not the people who build it:
Priya the operations director, Rahim the fleet manager, Nasrin the HR officer, Karim the driver,
and Farhana the client company representative.

## The approval gates

The AI-DLC stages each end in a human approval, and those approvals are recorded in
`aidlc-docs/audit.md`:

| Stage | Gate | Status |
|---|---|---|
| Requirements | The user approves the requirements | Passed |
| Design | The user approves the architecture and the data model | Passed |
| Stories | The user approves the stories and their acceptance criteria | Passed |
| Implementation | The user reviews each slice | V1 next |
| Verification | The tests pass and cover the acceptance criteria | Not started |

## Roles the system enforces

The API checks a role on every route — a client-side check is not authorisation. The roles are:

| Role | May do |
|---|---|
| Driver | Start and view their own trips; read their own letters |
| Fleet manager | Manage trucks, documents and trip assignment for their company |
| HR officer | Manage letter templates and rules; run and read letters for their company |
| Operations director | Read across their company; see the letters and trips |

A role may not call another role's endpoint: it gets `403`.
