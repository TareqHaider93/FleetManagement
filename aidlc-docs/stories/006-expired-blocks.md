# An expired document blocks assignment and names the document

BMAD agent: Sofia, the Product Owner

**Story 6.** As a fleet manager, I want an expired document to block assignment and trip start, so that no unsafe trip begins.

**Epic.** E2, E3 &nbsp;·&nbsp; **Slice.** V2, V3 &nbsp;·&nbsp; **Requirements.** R1

## Acceptance criteria

- **AC6.1** — Given a truck with an expired licence, when I try to assign it to a trip, then the assignment is refused and the response names the expired licence.
- **AC6.2** — Given a truck with expired insurance, when I try to start its trip, then the start is refused and the response names the expired insurance.
- **AC6.3** — Given a truck whose documents are all valid, when I assign it and start its trip, then both are allowed.
- **AC6.4** — Given an assignment refused for an expired document, when the response is returned, then the status is 409 and the body names each expired document.

## Proven by

- **QA-16** — AC6.1
- **QA-15** — AC6.2
- **QA-16** — AC6.3
- **QA-29** — AC6.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
