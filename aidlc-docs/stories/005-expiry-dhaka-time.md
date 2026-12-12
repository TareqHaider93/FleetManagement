# Expiry status is computed in Dhaka time

BMAD agent: Sofia, the Product Owner

**Story 5.** As an HR officer, I want expiry status computed in Dhaka time, so that it matches the working day the office sees.

**Epic.** E2 &nbsp;·&nbsp; **Slice.** V2 &nbsp;·&nbsp; **Requirements.** R1

## Acceptance criteria

- **AC5.1** — Given a document whose expiry date is today in Dhaka, when its status is computed, then it is valid for the whole of that day.
- **AC5.2** — Given a document that expired yesterday in Dhaka, when its status is computed, then it is expired, and the status names it.
- **AC5.3** — Given a moment where the UTC date and the Dhaka date differ, when its status is computed, then the comparison uses the server's Dhaka date, never a client clock and never UTC.
- **AC5.4** — Given any document, when its status is returned, then the status says which document expired, not just that something did.

## Proven by

- **QA-01** — AC5.1
- **QA-02** — AC5.2
- **QA-03** — AC5.3
- **QA-02** — AC5.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
