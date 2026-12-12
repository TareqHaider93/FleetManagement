---
created: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

# Project Brief

## Project Name

FleetManagement — the HR module of Acme Logistics (project-3): fleet and HR letters.

## Overview

An ERP fleet management backend for Acme Logistics, a multi-tenant service covering trucks,
drivers, trips and HR warning letters. Acme runs 80 trucks and 110 drivers for three client
companies from a single depot.

Last month a truck left with an expired licence and expired insurance; the police stopped it and
the client threatened to leave. This service makes that impossible by blocking an unsafe trip at
the point of assignment, and it gives HR officers the ability to change when warning letters are
sent without waiting for a deployment.

**The API is the product.** There is no mobile app here — the driver-facing surface is a
versioned mobile API, designed to be called once per screen, with errors a phone can display as
they are.

## Business Goals

| # | Goal | Measured by |
|---|---|---|
| BG1 | No unsafe trip leaves the depot | No trip starts with an expired licence, registration or insurance |
| BG2 | Trips are reliable on a bad network | A retried trip start never creates a second trip |
| BG3 | HR changes letter rules without a release | A rule is edited through the API; no redeploy |
| BG4 | No data crosses between client companies | No client company can read another's records |
| BG5 | Letters reach every driver in their own language | Every letter is sent in the driver's language |

## Target Users

- **Operations director** — needs the four outcomes evidenced.
- **Fleet managers** — assign a truck and a driver; the assignment is refused when a document is
  expired, and the error names the document.
- **HR officers** — change when and how warning letters are sent, and preview them with a dry
  run before anything goes out.
- **Drivers** — start a trip from a phone, often with poor signal; read their letters in Bangla.
- **Client company representatives** — read their own company's operations and nothing else.

## Success Criteria

- Every expired licence, registration or insurance blocks assignment and trip start, judged in
  Dhaka time.
- A retried trip creation returns the original trip, never a second one.
- No client company can read another's records; another company's record answers `404`.
- A letter is sent once per cool-down, in the driver's language, and a failed send is retried.
- A dry run renders letters and sends nothing.
- Templates are plain text and are never executed.

## Timeline

- Inception: 2026-12-11 — the business documents are written; the memory bank is generated from
  them.
- Construction: the eight vertical slices V1–V8 in `PROJECT.md` §8.4, ordered by the risk they
  retire, one at a time.
- Launch: no date set — the module's hand-in deadline governs.

## Scope

**In**: REST API; a versioned mobile API; the database; expiring truck documents; trips; HR
letter rules; warning letters in English and Bangla; a dry run; templates stored as plain text.

**Out**: a mobile app; GPS tracking; fuel; maintenance; bulk downloads.
