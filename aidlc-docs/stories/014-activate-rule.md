# Activate a rule and retire the previous one atomically

BMAD agent: Sofia, the Product Owner

**Story 14.** As an HR officer, I want to activate a rule and have the previous one retired in the same step, so that two rules never fight.

**Epic.** E5 &nbsp;·&nbsp; **Slice.** V5 &nbsp;·&nbsp; **Requirements.** R4

## Acceptance criteria

- **AC14.1** — Given a validated draft rule, when I activate it, then the rule becomes active.
- **AC14.2** — Given an active rule for the same trigger, when I activate a new one for that trigger, then the old rule is retired in the same operation, so exactly one is active.
- **AC14.3** — Given an activation that would leave two active rules, when the write is attempted, then the database constraint refuses it, so the state can never be reached.
- **AC14.4** — Given a draft rule, when it is inactive, then it sends nothing.

## Proven by

- **QA-10** — AC14.1
- **QA-10** — AC14.2
- **QA-10** — AC14.3
- **QA-17** — AC14.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
