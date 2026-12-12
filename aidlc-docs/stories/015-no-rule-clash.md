# Two rules for one trigger cannot both be active

BMAD agent: Sofia, the Product Owner

**Story 15.** As the operations director, I want only one active rule per company and trigger, so that two warnings never contradict each other.

**Epic.** E5 &nbsp;·&nbsp; **Slice.** V5 &nbsp;·&nbsp; **Requirements.** R4

## Acceptance criteria

- **AC15.1** — Given two rules for one company and one trigger, when both are activated, then the second activation is refused, leaving one active rule.
- **AC15.2** — Given the same trigger in two different client companies, when both are activated, then both are active, because the rule is scoped per company.

## Proven by

- **QA-10** — AC15.1
- **QA-10** — AC15.2

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
