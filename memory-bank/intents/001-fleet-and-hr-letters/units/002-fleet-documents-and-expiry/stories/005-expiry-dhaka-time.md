---
id: 005-expiry-dhaka-time
unit: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 002-fleet-documents-and-expiry
implemented: true
---

# Story: 005-expiry-dhaka-time

## User Story

**As an** HR officer
**I want** expiry status computed in Dhaka time
**So that** it matches the working day the office sees

## Acceptance Criteria

- [x] **AC5.1** — Given a document whose expiry date is today in Dhaka, when its status is computed, then it is valid for the whole of that day.
- [x] **AC5.2** — Given a document that expired yesterday in Dhaka, when its status is computed, then it is expired, and the status names it.
- [x] **AC5.3** — Given a moment where the UTC date and the Dhaka date differ, when its status is computed, then the comparison uses the server's Dhaka date, never a client clock and never UTC.
- [x] **AC5.4** — Given any document, when its status is returned, then the status says which document expired, not just that something did.

## Technical Notes

- The rule is `expiry_date < today_in_dhaka`. The expiry date **itself is still valid** — a
  document expiring today is good for the whole of today, and expires from the first instant
  of the next Dhaka day. Decision D1.
- The clock is injected through an `IClock` abstraction. Nothing calls `DateTime.UtcNow`
  directly — this is the one place the system clock is read.
- The conversion goes through `TimeZoneInfo` for `Asia/Dhaka`, not a hardcoded `+06:00`.
  Dhaka has no daylight saving, but the conversion still has to go through the zone so the
  answer stays right if the question changes.
- The status is **per document type**, and each expired document is named — licence,
  registration or insurance.
- The boundary is pinned by a test at 23:59 and at 00:01 the next Dhaka day, on the same
  document.

## Dependencies

### Requires
- 004-record-documents (Record a truck's licence, registration and insurance)

### Enables
- 006-expired-blocks (An expired document blocks assignment and names the document)
- 005-letter-rules — a rule matches drivers by an expiring or expired document

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Expiry date is today in Dhaka | Valid for the whole day |
| Expiry date was yesterday in Dhaka | Expired, and the document is named |
| 23:59 and 00:01 across the Dhaka midnight | Valid, then expired — same document |
| UTC date is 2026-12-12, Dhaka date is 2026-12-13 | The Dhaka date is used |
| A client's own clock is wrong | Irrelevant — the server's clock decides |

## Out of Scope

- Blocking assignment and start — story 006
- A document expiry notification — units 006 and 007 cover the letters
