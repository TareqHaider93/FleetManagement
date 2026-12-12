# A retried trip creation returns the original trip

BMAD agent: Sofia, the Product Owner

**Story 8.** As a driver app, I want a retried trip creation to return the original trip, so that a dropped signal does not log two trips.

**Epic.** E3 &nbsp;·&nbsp; **Slice.** V3 &nbsp;·&nbsp; **Requirements.** R2

## Acceptance criteria

- **AC8.1** — Given a trip created with an idempotency key, when the same key is sent again, then the original trip is returned, not a second one.
- **AC8.2** — Given two requests carrying the same idempotency key, when they race, then exactly one trip exists, enforced by the database.
- **AC8.3** — Given a request with no idempotency key, when it creates a trip, then the request is rejected with 422 and names the missing header.

## Proven by

- **QA-14** — AC8.1
- **QA-14** — AC8.2
- **QA-26** — AC8.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
