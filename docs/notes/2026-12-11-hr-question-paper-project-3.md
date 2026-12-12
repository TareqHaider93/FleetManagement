---
title: "HR module · Project 3 brief — Fleet and HR letters"
description: "The project-3 brief: build the backend for Acme Logistics, a multi-tenant fleet and warning-letter system, with six numbered asks, three open decisions and an explicit out-of-scope list."
template: document
ingested: 2026-12-11
source: ../raw/2026-12-11-hr-question-paper-project-3.md
---

# HR module · Project 3 brief — Fleet and HR letters

## Summary

A question-paper brief for project-3 of the HR module, aimed at "Fleet managers, HR officers and drivers" (raw, line 9). It sets out a scenario at **Acme Logistics** — 80 trucks, 110 drivers, three client companies, one depot — and asks the learner to build the backend for it: "a REST API with a database and a versioned mobile API for drivers. No mobile app." (raw, line 19). The problem the brief describes is a specific incident: "a truck left with an expired licence and expired insurance; the police stopped it and the client threatened to leave." (raw, line 13). The document names four outcomes the operations director wants, six numbered requirements, three decisions the learner must make and record in their SRS, and an explicit out-of-scope list. It closes by pointing to a fuller spec at a `file:///Users/bs01616/...` URL (raw, line 46).

## Key points

**The scenario and its pain points** (raw, line 13)
- 80 trucks, 110 drivers, three client companies, one depot.
- "Last month a truck left with an expired licence and expired insurance; the police stopped it and the client threatened to leave."
- "Warning letters are handwritten, late, sometimes doubled, and English only, though half the drivers read Bangla."
- "The drivers' phone app logs two trips when the signal drops."

**The four outcomes the operations director asks for** (raw, line 15)
1. No unsafe trip.
2. Reliable trips on a bad network.
3. Letter rules HR can change without a release.
4. No data crossing between client companies.

**The deliverable** (raw, line 19)
- "Build the backend for Acme Logistics: a REST API with a database and a versioned mobile API for drivers. No mobile app."

**The feel to use** (raw, lines 30–33)
- "The API is the product. Errors a phone can show as they are, one call per screen, Swagger with examples."
- "Letters correct in both languages; a dry run HR can read and act on."

**The six numbered asks** (raw, lines 23–29)
1. "An expired licence, registration or insurance blocks assignment and trip start, in Dhaka time."
2. "Trips through a versioned mobile API; a retry never makes a second trip."
3. "Every record belongs to one client company, and no company sees another's."
4. "HR rules saved as data send a letter once per cool-down, in the driver's language, retried if mail fails."
5. "A dry run of any rule, sending nothing."
6. "Templates are text and never run as code."

**The three decisions the learner must make** (raw, lines 36–40) — each to be written up "in your SRS" with "the choice and the reason":
- What "expires today" means.
- How a rule is written, validated and kept from clashing with another.
- How long the cool-down is, and what counts as the same letter.

**Out of scope** (raw, line 44)
- "A mobile app, GPS tracking, fuel, maintenance, bulk downloads."

**Further reading referenced** (raw, line 46)
- "Read the detailed spec: file:///Users/bs01616/app/docker/www/bs23/lnd-gh-actions-checker/docs/read.html?doc=modules-hr-projects-project-3-brief"

## Asks and obligations

The brief binds the reader to:

- Build the project identified as "project-3", titled "Fleet and HR letters", for "Fleet managers, HR officers and drivers" (raw, lines 5–9). The brief itself does not state a one-project-only rule; that constraint comes from the module instructions (raw line 7 of `hr-module-common-instructions.md`).
- Produce a backend consisting of a REST API, a database and a versioned mobile API; build no mobile app (raw, line 19, and line 44).
- Meet all six numbered asks (raw, lines 23–29).
- Deliver the "feel to use" qualities: phone-displayable errors, one call per screen, Swagger with examples, letters correct in both languages, a dry run HR can read and act on (raw, lines 30–33).
- Make and document three decisions — expires-today meaning, rule authoring/validation/clash prevention, and cool-down length plus sameness of a letter — "in your SRS" (raw, lines 36–40).
- Stay inside the stated scope; exclude a mobile app, GPS tracking, fuel, maintenance and bulk downloads (raw, line 44).
- Read the detailed spec at the referenced `file:///` URL (raw, line 46) — a pointer to further reading; the URL is a `file:///` path on another machine and was not supplied with the brief, so its content is not in scope of this note.

No dates, deadlines or named owners appear anywhere in the brief.

## Terms

- **Expires today** — listed as an open decision, not defined; the brief leaves its meaning to the learner (raw, line 37).
- **Cool-down** — the window within which a letter is not re-sent; its length and its sameness test are the learner's to decide (raw, line 39). The brief itself only says "send a letter once per cool-down" (raw, line 26).
- **Versioned mobile API** — the mobile-facing surface for drivers; the brief requires trips to go through it and a retry never to make a second trip (raw, lines 24, 19).
- **Dry run** — "A dry run of any rule, sending nothing." (raw, line 27); the feel-to-use section adds that it must be something "HR can read and act on" (raw, line 33).
- **Bangla** — the script half the drivers read; letters must be "correct in both languages" (raw, lines 13, 33).
- **Dhaka time** — the timezone in which expiry is judged (raw, line 23).
- **Client company** — one of the three client companies; "Every record belongs to one client company, and no company sees another's." (raw, line 25).
- **Release** — what HR rule changes must not require: "letter rules HR can change without a release" (raw, line 15).

## Unclear in the source

- The "detailed spec" the brief points at (raw, line 46) is a `file:///` URL on an absolute macOS path (`/Users/bs01616/...`), unreachable from this environment and not supplied with the brief. What it contains beyond the brief is unknown.
- The brief does not define who the three client companies are, nor the relationship between the fleet, the drivers and the clients (whether each driver or truck belongs to one client, or is shared across them).
- "Blocks assignment" (raw, line 23) implies an assignment concept distinct from a trip; the brief never defines an assignment or states how it differs from a trip.
- The brief names four outcomes but six numbered asks; it does not say how the asks map onto the outcomes, nor which outcome is primary when they conflict.
- Whether "registration" (raw, line 23) means a vehicle registration document and, if so, how it differs from the insurance policy, is not stated.
- The drivers' phone app is referenced as an existing thing that "logs two trips when the signal drops" (raw, line 13), but the brief gives no detail of its behaviour, and the app itself is out of scope to build.
- "HR rules saved as data" (raw, line 26) does not state what may appear in a rule's conditions, nor who is authorised to change one.
- The number of language versions required is stated as "both languages" (raw, line 33) and "the driver's language" (raw, line 26); the brief implies English and Bangla (raw, line 13) but never names them as the required set.
