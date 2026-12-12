# Epics — Fleet and HR Letters

BMAD agent: Sofia, the Product Owner

Each epic lists the stories it contains. Stories carry acceptance criteria in
`aidlc-docs/stories/`; every acceptance criterion has a test named after it.

---

## E1 — Access and tenancy

**Goal.** Nobody reaches data they should not, and nobody is blocked from their own.
**Why it matters.** A leak between client companies is the worst failure this system can have.

| Story | Summary |
|---|---|
| US1 | [Sign in with a password and receive a token](stories/001-sign-in.md) |
| US2 | [A user's records are scoped to their company and, for a driver, to themselves](stories/002-scoped-records.md) |
| US3 | [Another company's record answers 404, not 403](stories/003-cross-tenant-404.md) |

---

## E2 — Fleet documents and expiry

**Goal.** The system knows, at any moment, which truck documents are valid.
**Why it matters.** An expired licence and expired insurance on the road is the incident that
started this.

| Story | Summary |
|---|---|
| US4 | [Record a licence, registration and insurance for a truck](stories/004-record-documents.md) |
| US5 | [Expiry status is computed in Dhaka time and says which document expired](stories/005-expiry-dhaka-time.md) |
| US6 | [An expired document blocks assignment and trip start, naming the document](stories/006-expired-blocks.md) |

---

## E3 — Trips

**Goal.** A trip is created once, started once, and only when it is safe.
**Why it matters.** "The drivers' phone app logs two trips when the signal drops."

| Story | Summary |
|---|---|
| US7 | [Assign a truck and a driver to a trip](stories/007-assign-trip.md) |
| US8 | [A retried trip creation returns the original trip, never a second one](stories/008-idempotent-trip.md) |
| US9 | [Start a trip through the versioned mobile API, blocked when a document is expired](stories/009-start-trip-mobile.md) |

---

## E4 — Letter templates

**Goal.** HR can say what a letter says, in both languages, without a developer.
**Why it matters.** Letters are currently handwritten, late, doubled and English only.

| Story | Summary |
|---|---|
| US10 | [Create and edit a template as plain text, in English and Bangla](stories/010-templates.md) |
| US11 | [A template renders with the driver's details substituted](stories/011-render-bilingual.md) |
| US12 | [Template text is never executed — it cannot run anything](stories/012-templates-never-execute.md) |

---

## E5 — HR rules

**Goal.** HR decides when a letter is sent, and the system guarantees only one rule per trigger.
**Why it matters.** "Letter rules HR can change without a release."

| Story | Summary |
|---|---|
| US13 | [Create a rule as data and validate it](stories/013-create-rule.md) |
| US14 | [Activate a rule; the previous rule of that type retires atomically](stories/014-activate-rule.md) |
| US15 | [Two rules for the same trigger cannot both be active](stories/015-no-rule-clash.md) |

---

## E6 — Sending letters

**Goal.** Each driver is chased once per cool-down, in their own language, and a failed send is
retried.
**Why it matters.** Letters are "late, sometimes doubled".

| Story | Summary |
|---|---|
| US16 | [A rule sends a letter to the drivers it matches, in the driver's language](stories/016-send-letter.md) |
| US17 | [A second send inside the cool-down is suppressed](stories/017-cool-down-suppression.md) |
| US18 | [A failed send is retried; a failed send does not consume the cool-down](stories/018-retry-failed-send.md) |

---

## E7 — Dry run and reporting

**Goal.** HR can see what a rule would do before it does it, and can see what has been sent.
**Why it matters.** "A dry run HR can read and act on."

| Story | Summary |
|---|---|
| US19 | [Run a rule in dry-run mode; letters are rendered and nothing is sent](stories/019-dry-run.md) |
| US20 | [List sent letters, with the reason a letter was suppressed](stories/020-letter-log.md) |

---

## E8 — API contract

**Goal.** The API is usable from a phone and documented well enough to trust.
**Why it matters.** "The API is the product."

| Story | Summary |
|---|---|
| US21 | [Every list is paged, sortable and filterable](stories/021-paged-lists.md) |
| US22 | [Every error is typed and names the bad fields; never a stack trace](stories/022-error-contract.md) |
| US23 | [The OpenAPI document is published, with examples, and matches the code](stories/023-openapi-current.md) |
