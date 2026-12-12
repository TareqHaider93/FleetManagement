# Start a trip through the versioned mobile API

BMAD agent: Sofia, the Product Owner

**Story 9.** As a driver, I want to start my trip through the versioned mobile API, so that the trip record reflects reality.

**Epic.** E3 &nbsp;·&nbsp; **Slice.** V3 &nbsp;·&nbsp; **Requirements.** R1, R2

## Acceptance criteria

- **AC9.1** — Given a driver with a valid token, when they start their assigned trip, then the trip is started.
- **AC9.2** — Given a truck whose documents have expired, when the driver starts the trip, then the start is refused and the response names the expired document.
- **AC9.3** — Given a driver, when they start a trip assigned to another driver, then the response is 404.
- **AC9.4** — Given a caller, when they call the mobile surface, then the path is versioned under /api/v1/mobile/v1 and the version appears in the OpenAPI document.

## Proven by

- **QA-18** — AC9.1
- **QA-15** — AC9.2
- **QA-23** — AC9.3
- **QA-38** — AC9.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
