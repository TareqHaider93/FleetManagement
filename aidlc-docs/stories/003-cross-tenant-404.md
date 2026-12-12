# Another company's record answers 404

BMAD agent: Sofia, the Product Owner

**Story 3.** As a user, I want another company's record to answer 404, so that the API never reveals that it exists.

**Epic.** E1 &nbsp;·&nbsp; **Slice.** V1 &nbsp;·&nbsp; **Requirements.** R3

## Acceptance criteria

- **AC3.1** — Given a record belonging to another client company, when the caller reads it by id, then the response is 404, never 403, and the body names no such record.
- **AC3.2** — Given a record belonging to another client company, when the caller lists the collection it belongs to, then the record is absent from the result.

## Proven by

- **QA-22** — AC3.1
- **QA-22** — AC3.2

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
