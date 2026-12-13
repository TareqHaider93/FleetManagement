---
id: 022-error-contract
unit: 008-api-contract
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 008-api-contract
implemented: true
---

# Story: 022-error-contract

## User Story

**As a** phone client
**I want** errors typed and naming the bad field
**So that** I can display them as they are

## Acceptance Criteria

- [x] **AC22.1** — Given a request with a missing required field, when it is rejected, then the response is 422 and names the field.
- [x] **AC22.2** — Given a request with an invalid value, when it is rejected, then the response is 422 and names the field.
- [x] **AC22.3** — Given a request for a record that does not exist, when it is rejected, then the response is 404.
- [x] **AC22.4** — Given a write that conflicts with the current state, when it is rejected, then the response is 409.
- [x] **AC22.5** — Given any endpoint that fails, when it returns an error, then the response carries no stack trace and no internal detail.
- [x] **AC22.6** — Given a timestamp, when it is returned, then it is shown in Dhaka time.

## Technical Notes

- Every failure has the **same body shape**: `{errors: [{field, code, message}]}`. Never a bare
  string, never a stack trace, never an internal detail.
- The status codes are the documented set: `400`, `401`, `403`, `404`, `409`, `422`. Nothing
  else is returned.
- A validation error **names the field**: `{"field": "expiryDate", "code": "required",
  "message": "..."}`. "The request body is invalid" is not an error message.
- A cross-tenant record is `404`, not `403`. The rule from unit 001 holds across every
  endpoint, and this story checks it holds everywhere — not just on the endpoints that
  existed when unit 001 shipped.
- The error body is produced by a **single exception-handling middleware**, so the shape is
  the same whichever endpoint failed.
- Timestamps are stored in UTC and **displayed in Dhaka time**. The response is what the
  office sees.

## Dependencies

### Requires
- 001-access-and-tenancy (the typed error contract and the tenant scope)
- 002-fleet-documents-and-expiry, 003-trips, 004-letter-templates, 005-letter-rules,
  006-letter-dispatch, 007-dry-run-and-log (the endpoints this story audits)

### Enables
- 023-openapi-current (The OpenAPI document matches the code) — the error responses are
  described in it

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Missing body field | `422`, naming the field |
| Invalid body value | `422`, naming the field |
| Unknown record id | `404` |
| Another company's record | `404` — never `403` |
| A state conflict | `409` — the expired-document refusal and the rule-clash refusal |
| An unexpected exception | The typed body, with no stack trace and no internal detail |
| A timestamp in the response | Shown in Dhaka time |

## Out of Scope

- RFC 9457 `application/problem+json` — the contract is the `{errors: [...]}` shape
- Localised error messages
