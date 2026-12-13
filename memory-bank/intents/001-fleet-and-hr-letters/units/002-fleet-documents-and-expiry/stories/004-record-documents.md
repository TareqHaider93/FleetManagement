---
id: 004-record-documents
unit: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 002-fleet-documents-and-expiry
implemented: true
---

# Story: 004-record-documents

## User Story

**As an** HR officer
**I want** to record a truck's licence, registration and insurance
**So that** the system knows what the truck holds

## Acceptance Criteria

- [x] **AC4.1** — Given a truck, when I record a licence with an expiry date, then the licence is stored against the truck and its expiry date is kept as a civil date.
- [x] **AC4.2** — Given a truck, when I record a registration and an insurance, then both are stored against the same truck.
- [x] **AC4.3** — Given a truck, when I record a document with no expiry date, then the document is stored as non-expiring, not as expired.
- [x] **AC4.4** — Given a document with a missing required field, when I save it, then the response is 422 and names the missing field.

## Technical Notes

- `ExpiryDate` maps to SQL Server's `date`, not `datetime`. A civil expiry date has no
  timezone, and a timestamp would drag one in and only break on the day of the expiry.
- A document with no expiry date is **non-expiring** — a distinct state from expired. It never
  expires, and it never blocks a trip.
- A replaced document is a **new row**, not an overwrite. A licence that expired and was
  renewed is two records, so the letter history keeps the fact that the driver was once out
  of date.
- The document type is a closed set: licence, registration, insurance. The status is computed
  per type, so one expired insurance does not hide a valid licence.
- The expiry status is computed on read, never cached in a column that can drift.

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope — a document belongs to a client company)

### Enables
- 005-expiry-dhaka-time (Expiry status is computed in Dhaka time)
- 006-expired-blocks (An expired document blocks assignment and names the document)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| Document with no expiry date | Stored as non-expiring; never blocks |
| Missing required field | `422`, naming the field |
| Licence renewed after expiry | Two rows; the old one keeps its expiry date |
| One document of each type on a truck | Three independent statuses |

## Out of Scope

- The expiry computation — story 005
- Blocking assignment and start — story 006
- Document file attachments and scans
