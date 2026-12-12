# A second send inside the cool-down is suppressed

BMAD agent: Sofia, the Product Owner

**Story 17.** As an HR officer, I want a second letter inside the cool-down suppressed, so that the same driver is not chased every day.

**Epic.** E6 &nbsp;·&nbsp; **Slice.** V6 &nbsp;·&nbsp; **Requirements.** R4

## Acceptance criteria

- **AC17.1** — Given a letter sent for a rule, template and language, when the same letter is due again inside 30 days, then it is suppressed and the suppression is recorded.
- **AC17.2** — Given a rule's cool-down, when it is read, then it is 30 days by default, overridable per rule.
- **AC17.3** — Given the same letter, when it is due again after 30 days, then it is sent again.
- **AC17.4** — Given the same rule and driver but a different template, when it is due, then it is sent, because a different template is a different letter.
- **AC17.5** — Given the same rule, template and driver but a different language, when it is due, then it is sent, because a different language is a different letter.

## Proven by

- **QA-05** — AC17.1
- **QA-04** — AC17.2
- **QA-06** — AC17.3
- **QA-08** — AC17.4
- **QA-09** — AC17.5

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
