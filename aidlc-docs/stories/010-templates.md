# Create and edit a template as plain text

BMAD agent: Sofia, the Product Owner

**Story 10.** As an HR officer, I want to create and edit a letter template as plain text, so that I own the wording without a release.

**Epic.** E4 &nbsp;·&nbsp; **Slice.** V4 &nbsp;·&nbsp; **Requirements.** R6, R8

## Acceptance criteria

- **AC10.1** — Given an HR officer, when I save a template with placeholders and both language texts, then the template is stored as plain text with its placeholders.
- **AC10.2** — Given an HR officer, when I edit a template, then the edit is saved and no release is needed.
- **AC10.3** — Given a template, when it is stored, then its text is never evaluated, executed or interpolated beyond named placeholders.

## Proven by

- **QA-13** — AC10.1
- **QA-13** — AC10.2
- **QA-13** — AC10.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
