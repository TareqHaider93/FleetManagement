# A failed send is retried and does not consume the cool-down

BMAD agent: Sofia, the Product Owner

**Story 18.** As an HR officer, I want a failed send retried and not counted, so that a mail outage neither loses a letter nor burns the cool-down.

**Epic.** E6 &nbsp;·&nbsp; **Slice.** V6 &nbsp;·&nbsp; **Requirements.** R4

## Acceptance criteria

- **AC18.1** — Given a send that fails, when it is retried, then the retry happens with backoff and the letter is eventually sent.
- **AC18.2** — Given a failed send, when the cool-down is checked, then the failed send did not consume the window, so the letter is still due.
- **AC18.3** — Given a failed send, when the transport is a console or file in development, then the failure is visible, and the app runs with no external dependency.

## Proven by

- **QA-07** — AC18.1
- **QA-07** — AC18.2
- **QA-07** — AC18.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
