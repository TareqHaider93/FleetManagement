# Dry run renders letters and sends nothing

BMAD agent: Sofia, the Product Owner

**Story 19.** As an HR officer, I want a dry run that renders the letters and sends nothing, so that I can act on a rule before it goes out.

**Epic.** E7 &nbsp;·&nbsp; **Slice.** V7 &nbsp;·&nbsp; **Requirements.** R5

## Acceptance criteria

- **AC19.1** — Given an active rule, when I dry run it for a set of drivers, then the rendered letters, in both languages, are returned.
- **AC19.2** — Given the same dry run, when I check what was sent, then nothing was sent.
- **AC19.3** — Given a dry run, when I inspect the log, then it is recorded as a dry run, so HR can act on the output.

## Proven by

- **QA-17** — AC19.1
- **QA-17** — AC19.2
- **QA-17** — AC19.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
