# A rule sends a letter in the driver's language

BMAD agent: Sofia, the Product Owner

**Story 16.** As an HR officer, I want an active rule to send a warning letter in the driver's language, so that the driver knows what to fix.

**Epic.** E6 &nbsp;·&nbsp; **Slice.** V6 &nbsp;·&nbsp; **Requirements.** R4

## Acceptance criteria

- **AC16.1** — Given an active rule and a driver who breaks it, when the rule runs, then a letter is sent in that driver's language.
- **AC16.2** — Given a driver who does not break the rule, when the rule runs, then no letter is sent.
- **AC16.3** — Given a sent letter, when it is stored, then it records the company, the driver, the rule, the template, the language and the send time.

## Proven by

- **QA-13** — AC16.1
- **QA-17** — AC16.2
- **QA-17** — AC16.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
