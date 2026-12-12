# Business Requirements Document — Fleet and HR Letters

<!--
Reconstructed placeholder. The starter supplies each document's path; BMAD fills them in.
Every business document carries a `BMAD agent:` line naming its agent — a blank answer counts
as missing. No template placeholder line may remain in this file before hand-in.
-->

BMAD agent: Mary, the Business Analyst

## Business context

Acme Logistics operates 80 trucks and 110 drivers for three client companies from a single depot.
Last month a truck left with an expired licence and expired insurance; the police stopped it and
the client threatened to leave.

Warning letters are handwritten, late, sometimes doubled, and English only, though half the
drivers read Bangla. The drivers' phone app logs two trips when the signal drops.

## Business goals

| # | Goal | Measured by |
|---|---|---|
| BG1 | No unsafe trip leaves the depot | No trip starts with an expired licence, registration or insurance |
| BG2 | Trips are reliable on a bad network | A retried trip start never creates a second trip |
| BG3 | HR changes letter rules without a release | A rule is edited through the API; no redeploy |
| BG4 | No data crosses between client companies | No client company can read another's records |
| BG5 | Letters reach every driver in their own language | Every letter is sent in the driver's language |

## Stakeholders

| Stakeholder | Needs |
|---|---|
| Operations director | The four outcomes above, evidenced |
| Fleet managers | Blocked assignment when a document is expired |
| HR officers | Edit rules and preview letters without sending them |
| Drivers | A mobile API that works when the signal drops |
| Client companies | Their operations stay their own |

## Scope

**In scope:** REST API; versioned mobile API; database; expiring documents; trips; HR rules;
warning letters in English and Bangla; dry run; templates stored as text.

**Out of scope:** a mobile app; GPS tracking; fuel; maintenance; bulk downloads.

## Constraints

- Dates and deadlines are judged in Dhaka time (UTC+6).
- Working days exclude Friday and Saturday.
- Templates are text and never run as code.
- The API is the product: errors a phone can display as they are, one call per screen, Swagger
  with examples.

## Open questions

| # | Question | Resolution |
|---|---|---|
| 1 | What "expires today" means | `PROJECT.md` D1 — valid through the end of the expiry date, Dhaka time |
| 2 | How a rule is written, validated, kept from clashing | `PROJECT.md` D2 — a validated data row, one active rule per trigger |
| 3 | Cool-down length and what counts as the same letter | `PROJECT.md` D3 — 30 days, keyed on company, driver, rule, template and language |
