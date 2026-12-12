# The OpenAPI document matches the code

BMAD agent: Sofia, the Product Owner

**Story 23.** As a developer, I want the committed OpenAPI document to match the code, so that the API can be called from its own description.

**Epic.** E8 &nbsp;·&nbsp; **Slice.** V8 &nbsp;·&nbsp; **Requirements.** R7

## Acceptance criteria

- **AC23.1** — Given the API, when the OpenAPI document is regenerated, then the diff against the committed document is empty.
- **AC23.2** — Given the committed OpenAPI document, when its location is checked, then it is named openapi, swagger or api-docs, and sits at most four folders deep.
- **AC23.3** — Given the OpenAPI document, when it is read, then it describes every endpoint the code exposes, with examples.

## Proven by

- **QA-38** — AC23.1
- **QA-38** — AC23.2
- **QA-38** — AC23.3

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
