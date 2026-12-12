# Sign in with a password and receive a token

BMAD agent: Sofia, the Product Owner

**Story 1.** As a user, I want to sign in with my password and receive a token, so that I can call the API.

**Epic.** E1 &nbsp;·&nbsp; **Slice.** V1 &nbsp;·&nbsp; **Requirements.** R3, R7

## Acceptance criteria

- **AC1.1** — Given a registered user with the right password, when they sign in, then a signed token carrying the user id, the client-company scope and the role is returned.
- **AC1.2** — Given a registered user with the wrong password, when they sign in, then the request is rejected with 401 and no token is returned.
- **AC1.3** — Given a request with no token or a malformed token, when it calls a protected endpoint, then the request is rejected with 401.
- **AC1.4** — Given a stored password, when the database is inspected, then it is stored as a hash, never as plain text.
- **AC1.5** — Given a user holding a token, when they call an endpoint reserved for another role, then the call is refused, because the role is checked on the server and not in the client.

## Proven by

- **QA-18** — AC1.1
- **QA-19** — AC1.2
- **QA-20** — AC1.3
- **QA-21** — AC1.4
- **QA-25** — AC1.5

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
