# Assign a truck and a driver to a trip

BMAD agent: Sofia, the Product Owner

**Story 7.** As a fleet manager, I want to assign a truck and a driver to a trip, so that the trip is owned before it runs.

**Epic.** E3 &nbsp;·&nbsp; **Slice.** V3 &nbsp;·&nbsp; **Requirements.** R1, R2

## Acceptance criteria

- **AC7.1** — Given a valid truck and a valid driver, when I assign them to a trip, then the trip is created with the truck, the driver, the origin and the destination.
- **AC7.2** — Given a truck whose documents have expired, when I assign it, then the assignment is refused and names the expired document.
- **AC7.3** — Given an assignment with a missing required field, when I save it, then the response is 422 and names the field.

## Proven by

- **QA-14** — AC7.1
- **QA-16** — AC7.2
- **QA-26** — AC7.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
