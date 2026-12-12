# Template text is never executed

BMAD agent: Sofia, the Product Owner

**Story 12.** As the operations director, I want template text never executed, so that editing a template cannot run anything.

**Epic.** E4 &nbsp;·&nbsp; **Slice.** V4 &nbsp;·&nbsp; **Requirements.** R6

## Acceptance criteria

- **AC12.1** — Given a template whose text looks like code or a command, when it is saved, then it is stored as literal text and nothing is evaluated.
- **AC12.2** — Given a template with an unknown placeholder name, when it renders, then the placeholder is left as written, and the template is not evaluated.

## Proven by

- **QA-13** — AC12.1
- **QA-13** — AC12.2

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
