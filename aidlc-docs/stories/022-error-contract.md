# Errors are typed and name the bad fields

BMAD agent: Sofia, the Product Owner

**Story 22.** As a phone client, I want errors typed and naming the bad field, so that I can display them as they are.

**Epic.** E8 &nbsp;·&nbsp; **Slice.** V8 &nbsp;·&nbsp; **Requirements.** R7

## Acceptance criteria

- **AC22.1** — Given a request with a missing required field, when it is rejected, then the response is 422 and names the field.
- **AC22.2** — Given a request with an invalid value, when it is rejected, then the response is 422 and names the field.
- **AC22.3** — Given a request for a record that does not exist, when it is rejected, then the response is 404.
- **AC22.4** — Given a write that conflicts with the current state, when it is rejected, then the response is 409.
- **AC22.5** — Given any endpoint that fails, when it returns an error, then the response carries no stack trace and no internal detail.
- **AC22.6** — Given a timestamp, when it is returned, then it is shown in Dhaka time.

## Proven by

- **QA-26** — AC22.1
- **QA-27** — AC22.2
- **QA-28** — AC22.3
- **QA-29** — AC22.4
- **QA-30** — AC22.5
- **QA-34** — AC22.6

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
