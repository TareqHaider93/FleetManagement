---
id: 006-expired-blocks
unit: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 002-fleet-documents-and-expiry
implemented: true
---

# Story: 006-expired-blocks

## User Story

**As a** fleet manager
**I want** an expired document to block assignment and trip start
**So that** no unsafe trip begins

## Acceptance Criteria

- [x] **AC6.1** — Given a truck with an expired licence, when I try to assign it to a trip, then the assignment is refused and the response names the expired licence.
- [x] **AC6.2** — Given a truck with expired insurance, when I try to start its trip, then the start is refused and the response names the expired insurance.
- [x] **AC6.3** — Given a truck whose documents are all valid, when I assign it and start its trip, then both are allowed.
- [x] **AC6.4** — Given an assignment refused for an expired document, when the response is returned, then the status is 409 and the body names each expired document.

## Technical Notes

- This story proves the **refusal shape**. The blocking itself lands in unit 003, where the
  assignment and the start endpoints live. The rule is proven here, before anything depends
  on it.
- The status is `409` — the request is valid but it conflicts with the current state of the
  truck.
- The body names **each** expired document, not the first one. A truck with an expired licence
  and an expired insurance must not have to be fixed twice over.
- The check is one comparison against the injected Dhaka date, not a query per document.
- The expiry check runs twice — once at assignment, once at start — because a document can
  expire between the two. The start does not trust the assignment.

## Dependencies

### Requires
- 004-record-documents (Record a truck's licence, registration and insurance)
- 005-expiry-dhaka-time (Expiry status is computed in Dhaka time)

### Enables
- 007-assign-trip (Assign a truck and a driver to a trip)
- 009-start-trip-mobile (Start a trip through the versioned mobile API)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| One expired document | `409`, naming that one |
| Two expired documents | `409`, naming both |
| All documents valid | The check passes |
| Document with no expiry date | Non-expiring — the check passes |
| A document expires between assignment and start | The start refuses it |

## Out of Scope

- The assignment and start endpoints — unit 003
- A letter telling the driver their document expired — unit 006, the dispatch
