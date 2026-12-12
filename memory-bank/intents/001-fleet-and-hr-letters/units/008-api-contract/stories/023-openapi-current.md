---
id: 023-openapi-current
unit: 008-api-contract
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 008-api-contract
implemented: true
---

# Story: 023-openapi-current

## User Story

**As a** developer
**I want** the committed OpenAPI document to match the code
**So that** the API can be called from its own description

## Acceptance Criteria

- [ ] **AC23.1** — Given the API, when the OpenAPI document is regenerated, then the diff against the committed document is empty.
- [ ] **AC23.2** — Given the committed OpenAPI document, when its location is checked, then it is named openapi, swagger or api-docs, and sits at most four folders deep.
- [ ] **AC23.3** — Given the OpenAPI document, when it is read, then it describes every endpoint the code exposes, with examples.

## Technical Notes

- The document is **generated from the running application** by Swashbuckle, not hand-written.
  A hand-written document drifts the first time an endpoint changes.
- The document is **committed in the same change as the code** that produced it.
- A **contract test** compares the generated document against the committed one and fails the
  build on a difference. Without that comparison, the document is regenerated whenever
  someone remembers — which is not a rule.
- The mobile surface's version segment (`/api/v1/mobile/v1`) appears in the document, as a
  separate path group from the public `/api/v1` group.
- The document includes the typed error responses, so a consumer can see the error contract
  without reading the code.
- Every endpoint carries **examples** — a request and a response — because the document is
  the product's user interface here; there is no other UI.

## Dependencies

### Requires
- 021-paged-lists (Lists are paged, sortable and filterable)
- 022-error-contract (Errors are typed and name the bad fields)

### Enables
- Nothing — this is the last unit before verification

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| The document is regenerated with no code change | The diff is empty |
| An endpoint was added and the document was not regenerated | The contract test fails the build |
| The mobile surface is present | Its version segment appears in the document |
| An endpoint has an error response | The typed error shape is documented |
| The document is read by a consumer | Every exposed endpoint is described, with examples |

## Out of Scope

- A hosted API portal or a developer portal
- A published SDK
