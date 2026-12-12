# Create a rule as data and validate it

BMAD agent: Sofia, the Product Owner

**Story 13.** As an HR officer, I want to create a rule as data and have it validated on save, so that a broken rule never sends a letter.

**Epic.** E5 &nbsp;·&nbsp; **Slice.** V5 &nbsp;·&nbsp; **Requirements.** R4

## Acceptance criteria

- **AC13.1** — Given a rule naming a known template, a known trigger and a valid threshold, when I save it, then the rule is stored as a draft and validated.
- **AC13.2** — Given a rule naming a template that does not exist, when I save it, then the save is rejected and names the unknown template.
- **AC13.3** — Given a rule with an out-of-range threshold or a negative cool-down, when I save it, then the save is rejected and names the bad field.
- **AC13.4** — Given a saved rule, when I inspect it, then it is data — a trigger, a threshold, a template, a cool-down and a whitelisted condition object — not code.

## Proven by

- **QA-11** — AC13.1
- **QA-11** — AC13.2
- **QA-27** — AC13.3
- **QA-13** — AC13.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
