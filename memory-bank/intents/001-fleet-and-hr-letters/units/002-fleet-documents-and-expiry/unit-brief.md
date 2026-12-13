---
unit: 002-fleet-documents-and-expiry
intent: 001-fleet-and-hr-letters
phase: inception
status: complete
created: '2026-12-11T00:00:00Z'
updated: '2026-12-11T00:00:00Z'
---

# Unit Brief: Fleet Documents and Expiry

## Purpose

The system knows, at any moment, which truck documents are valid. This unit records a truck's
licence, registration and insurance, and computes whether each one has expired — judged in
**Dhaka time**, with the expiry date inclusive of its whole final day.

It comes second because it retires the incident that started this project: a truck on the road
with an expired licence and expired insurance.

## Scope

### In Scope
- The `Truck` entity, owned by a client company
- The `TruckDocument` entity — licence, registration or insurance — with the expiry date stored
  as a civil `date`
- Recording and editing a document
- The expiry status, computed on read against the server's Dhaka date
- The injected clock, and the one place the system clock is read
- The error that names each expired document
- The migration and the seed: trucks, with documents that are valid, expiring and expired

### Out of Scope
- Assigning a truck to a trip, and starting a trip — unit 003. This unit computes expiry; it does
  not block anything yet
- Driver records — a driver belongs to unit 003, where the trip needs them
- Maintenance, fuel and servicing — out of scope in the brief
- Document file attachments — the brief asks for the record and its expiry date, not a scan
- A document expiry notification — the letters in units 006 and 007 cover that

---

## Assigned Requirements

| FR | Requirement | Priority |
|----|-------------|----------|
| FR-1 | An expired licence, registration or insurance blocks assignment and trip start, judged in Dhaka time | Must |

---

## Domain Concepts

### Key Entities
| Entity | Description | Attributes |
|--------|-------------|------------|
| `Truck` | A vehicle in the fleet, owned by a client company. | `Id`, `ClientCompanyId`, `PlateNumber`, `PlateNumberBn`, `Model` |
| `TruckDocument` | One of a truck's three legal documents. | `Id`, `ClientCompanyId`, `TruckId`, `DocumentType`, `Number`, `ExpiryDate`, `IssuedBy` |

### Key Operations
| Operation | Description | Inputs | Outputs |
|-----------|-------------|--------|---------|
| `TodayInDhaka` | The current civil date in `Asia/Dhaka` | Nothing — the injected clock | The date the expiry is judged against |
| `IsExpiredOn` | Whether a document has expired on a given Dhaka date | The document, the Dhaka date | `expiry_date < dhakaToday` |
| `GetExpiryStatus` | The expiry status of a truck's documents | A truck, the Dhaka date | Each document with its status, and the list of the expired ones |
| `RecordDocument` | Record or replace one of a truck's documents | The document details | The stored document |

---

## Story Summary

| Metric | Count |
|--------|-------|
| Total Stories | 3 |
| Must Have | 3 |
| Should Have | 0 |
| Could Have | 0 |

### Stories
| Story ID | Title | Priority | Status |
|----------|-------|----------|--------|
| 004-record-documents | Record a truck's licence, registration and insurance | Must | Complete |
| 005-expiry-dhaka-time | Expiry status is computed in Dhaka time | Must | Complete |
| 006-expired-blocks | An expired document blocks assignment and names the document | Must | Complete |

---

## Dependencies

### Depends On
| Unit | Reason |
|------|--------|
| 001-access-and-tenancy | The tenant scope — a document belongs to a client company — and the error contract the expiry error uses |

### Depended By
| Unit | Reason |
|------|--------|
| 003-trips | Assignment and trip start check the expiry |
| 005-letter-rules | A rule matches drivers by an expiring or expired document |
| 006-letter-dispatch | A licence-expiry warning needs the expiry status |
| 008-api-contract | Its lists include trucks and documents |

### External Dependencies
| System | Purpose | Risk |
|--------|---------|------|
| None | The clock is in-process and injected | Low |

---

## Technical Context

### Suggested Technology
EF Core entities over SQL Server. `ExpiryDate` maps to `date`, not `datetime` — SQL Server's
`date` type has no timezone, which is exactly right for a civil expiry date. The clock is an
`IClock` abstraction registered in DI, so a test injects a clock frozen on the expiry date
instead of mocking the system time.

### Integration Points
| Integration | Type | Protocol |
|-------------|------|----------|
| `FleetDbContext` | DB | EF Core |
| `IClock` | In-process | .NET interface |
| `GET /api/v1/trucks/{id}/documents` | API | REST |

### Data Storage
| Data | Type | Volume | Retention |
|------|------|--------|-----------|
| Trucks | SQL | 80 | Permanent |
| Truck documents | SQL | 240 — three per truck | Permanent — a replaced document keeps its history rather than being overwritten |

---

## Constraints

- **`ExpiryDate` is a `date`, not a `datetime`.** A timestamp would drag a timezone into a value
  that is a civil day, and the bug would only show up on the day of the expiry.
- **Expiry is inclusive of the expiry date.** `expiry_date < today_in_dhaka` is expired. A
  document whose expiry date is today is valid for the whole of that day, and expires from the
  first instant of the next Dhaka day. This is decision D1, and the reason is written in the SRS.
- **The comparison uses the server's Dhaka date**, never the client's clock. A phone in a
  different timezone, or with a wrong device clock, must not change the answer.
- **The clock is injected.** Nothing calls `DateTime.UtcNow` directly. This is the one place
  the system clock is read.
- **The expiry status is computed on read**, never cached in a column that can drift.
- **The error names the document** — licence, registration or insurance — so a fleet manager
  knows what to fix.

---

## Success Criteria

### Functional
- [x] A licence, a registration and an insurance can all be recorded for a truck
- [x] A document whose expiry date is today is still valid
- [x] A document that expired yesterday is expired
- [x] Expiry is judged in Dhaka time, not UTC — the same document is valid on one side of the
      midnight boundary and expired on the other
- [x] The refusal names the expired document
- [x] The status is computed per document type, so one expired insurance does not hide a valid
      licence

### Non-Functional
- [ ] The expiry check adds no measurable latency — it is one comparison against an injected
      date, not a query per document — *not test-enforced: the suite has no query counter, so the "one comparison, not a query per document" claim is true by inspection rather than by a test.*
- [ ] No personal data is logged when a document is read — *not test-enforced: the suite has no log capture, so this is true by inspection of the code rather than by a test.*

### Quality
- [x] Code coverage > 80% on the API project
- [x] All acceptance criteria met, each with a test named after it
- [x] The linter reports no errors
- [x] The OpenAPI document is regenerated and committed in the same change

---

## Bolt Suggestions

| Bolt | Type | Stories | Objective |
|------|------|---------|-----------|
| 002-fleet-documents-and-expiry | DDD | 004-record-documents, 005-expiry-dhaka-time, 006-expired-blocks | The trucks, their documents, and the expiry rule that judges them in Dhaka time |

---

## Notes

**The expiry rule has one subtle edge, and it is the whole point of this unit.** The naive
reading — "expired when the expiry date is in the past" — blocks a truck at 00:01 on the expiry
date, stopping a fleet that was fully compliant the previous minute, and producing an
unexplainable call to the HR officer. The rule is `expiry_date < today_in_dhaka`, so the
expiry date itself is still valid. The unit test must pin this at the boundary: the same
document, judged at 23:59 and at 00:01 the next Dhaka day.

**Dhaka has no daylight saving.** UTC+6 all year, which keeps the conversion simple — but the
conversion still has to go through `TimeZoneInfo` rather than a hardcoded offset, because a
hardcoded offset is a silent bug the first time anyone asks about a different zone.

**This unit computes expiry but blocks nothing.** Story 006 proves the refusal shape, and the
blocking itself lands in unit 003 where the assignment and the start live. That split keeps
this unit small; it also means the expiry rule is proven before anything depends on it.

**Replacing a document keeps the old one.** A licence that expired and was renewed is two
records, not one overwritten record. Otherwise the letter history in unit 006 loses the fact
that a driver was ever out of date.
