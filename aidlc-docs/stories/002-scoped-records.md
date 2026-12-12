# Records are scoped to the caller's company and, for a driver, to themselves

BMAD agent: Sofia, the Product Owner

**Story 2.** As a user, I want my records scoped to my company, and a driver to their own records only, so that I never see another's.

**Epic.** E1 &nbsp;·&nbsp; **Slice.** V1 &nbsp;·&nbsp; **Requirements.** R3

## Acceptance criteria

- **AC2.1** — Given a driver, when they list their records, then only records belonging to them are returned.
- **AC2.2** — Given a manager, when they list their team's records, then only records belonging to their own team are returned.
- **AC2.3** — Given a user of one client company, when they read any record, then the company filter is applied in the data-access layer, not in the endpoint.

## Proven by

- **QA-23** — AC2.1
- **QA-24** — AC2.2
- **QA-23** — AC2.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
