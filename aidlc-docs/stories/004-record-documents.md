# Record a truck's licence, registration and insurance

BMAD agent: Sofia, the Product Owner

**Story 4.** As an HR officer, I want to record a truck's licence, registration and insurance, so that the system knows what the truck holds.

**Epic.** E2 &nbsp;·&nbsp; **Slice.** V2 &nbsp;·&nbsp; **Requirements.** R1

## Acceptance criteria

- **AC4.1** — Given a truck, when I record a licence with an expiry date, then the licence is stored against the truck and its expiry date is kept as a civil date.
- **AC4.2** — Given a truck, when I record a registration and an insurance, then both are stored against the same truck.
- **AC4.3** — Given a truck, when I record a document with no expiry date, then the document is stored as non-expiring, not as expired.
- **AC4.4** — Given a document with a missing required field, when I save it, then the response is 422 and names the missing field.

## Proven by

- **QA-01** — AC4.1
- **QA-01** — AC4.2
- **QA-01** — AC4.3
- **QA-26** — AC4.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
