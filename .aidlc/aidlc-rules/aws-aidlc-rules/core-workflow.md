# AWS AI-DLC core workflow

> **Reconstructed, not the original.** The module instructions say the starter folder provides
> `.aidlc/aidlc-rules/aws-aidlc-rules/core-workflow.md` and that its rules must never be edited.
> The original was not supplied with this repository, so this file is a reconstruction from the
> published instructions — it preserves the *intent* of the AI-DLC stages, not the exact wording
> of the trainer's rules. Replace it with the trainer's original as soon as it is available, and
> do not edit it thereafter.
>
> **Never edit the rules.** The module instructions require this file to be read, not modified.

---

## Purpose

AI-DLC (AI-Driven Development Lifecycle) runs the project from intent to running software through
staged work with human approval gates. Business documents are written inside its requirement and
story stages — not before it.

## Stages

| Stage | Produces | Gate before moving on |
|---|---|---|
| **Requirements** | Requirement documents, clarified with the user | User approves the requirements |
| **Design** | Architecture, data model, technical design | User approves the design |
| **Stories** | User stories with acceptance criteria | User approves the stories |
| **Implementation** | Working code, built in thin vertical slices | User reviews each slice |
| **Verification** | Tests proving every acceptance criterion | Tests pass and cover the criteria |

## Rules

1. **Start here, before any document or code.** Begin with "Using AI-DLC, ..." and name the project.
2. **Answer every question in its `[Answer]:` line.** A blank answer counts as missing.
3. **Keep `aidlc-docs/aidlc-state.md` and `aidlc-docs/audit.md` current from the first prompt.**
4. **Plan before code.** Requirements, design and stories are written and approved before
   implementation begins.
5. **BMAD agents write the business documents** inside the requirement and story stages. Each
   business document carries a `BMAD agent: <name>` line.
6. **No `<...>` template line may remain** in any document under `aidlc-docs/` or in `README.md`.
7. **Build vertically.** One user-visible capability complete from data to service to endpoint to
   test, finished before the next one starts.
8. **Test first.** Write the failing test, then the minimum code that makes it pass.
9. **Draw the architecture and the ERD** into `aidlc-docs/inception/application-design/` as Mermaid
   blocks, before implementation.
10. **Where the brief says "You decide", choose, then write the choice and the reason in the SRS.**

## Relationship to the other tools in this repository

- **BMAD** writes the business documents into `aidlc-docs/`: requirements, BRD, PRD, SRS, personas,
  epics, user stories with acceptance criteria, and QA checkpoints — each in `.md` and `.xlsx`.
- **spec.md AI-DLC** consumes those documents to populate `memory-bank/`: standards, intents,
  units, stories and bolts. The Inception phase is not skipped — it runs, reading the BMAD
  documents and copying or processing them into the memory-bank tree.
- **PROJECT.md** holds the decisions, guardrails and slice plan that both of the above refer to.

The flow is one way: `aidlc-docs/` → `memory-bank/` → code. `memory-bank/` is generated; do not
hand-edit it.
