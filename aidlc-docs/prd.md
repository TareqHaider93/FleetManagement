# Product Requirements Document — Fleet and HR Letters

BMAD agent: John, the Product Manager

## Product overview

A back end for Acme Logistics: a REST API with a database and a versioned mobile API for drivers.
No mobile app is built.

## Users and jobs

| Persona | Job to be done | Success looks like |
|---|---|---|
| Fleet manager | Assign a truck and a driver to a trip | Assignment is refused when a document is expired, and the refusal names it |
| Driver | Start a trip from a phone, often with poor signal | A retried start returns the same trip, never a second one |
| HR officer | Change when and how warning letters are sent | A rule is edited and activated through the API, with no release |
| HR officer | Check what a rule would do before it does it | A dry run shows the rendered letters and sends nothing |
| Client company | Keep their operations to themselves | Another company's data is invisible and answers 404 |

## Requirements

| ID | Requirement | Source |
|---|---|---|
| R1 | An expired licence, registration or insurance blocks assignment and trip start, in Dhaka time | Brief 01 |
| R2 | Trips go through a versioned mobile API; a retry never makes a second trip | Brief 02 |
| R3 | Every record belongs to one client company; no company sees another's | Brief 03 |
| R4 | HR rules saved as data send a letter once per cool-down, in the driver's language, retried if mail fails | Brief 04 |
| R5 | A dry run of any rule sends nothing | Brief 05 |
| R6 | Templates are text and never run as code | Brief 06 |
| R7 | Errors a phone can show as they are; one call per screen; Swagger with examples | Brief, feel |
| R8 | Letters correct in both languages; a dry run HR can read and act on | Brief, feel |

## User stories

| ID | Story | Requirements |
|---|---|---|
| US1 | As a fleet manager, I want an expired document to block assignment, so that no unsafe trip leaves the depot | R1 |
| US2 | As a driver, I want a retried trip start to be safe, so that one trip is never counted twice | R2 |
| US3 | As an HR officer, I want to see only my company, so that no client's data is mixed with another | R3 |
| US4 | As an HR officer, I want to edit a rule without a release, so that letter policy is mine to set | R4, R6 |
| US5 | As an HR officer, I want a dry run, so that I can act on a rule before it sends anything | R5 |
| US6 | As a driver, I want letters in my language, so that I understand what is wrong | R4, R8 |

## Non-functional requirements

| ID | Requirement | Measured by |
|---|---|---|
| NFR1 | Versioned mobile API | `/api/v1/mobile/v1/...`; the version appears in the OpenAPI document |
| NFR2 | Typed errors | 422 naming the bad fields; 401, 403, 404, 409; never a stack trace |
| NFR3 | Pagination and filtering on growing lists | Page, sort and filter parameters on list endpoints |
| NFR4 | UTC storage, Dhaka display | Timestamps stored UTC, compared and shown in Asia/Dhaka |
| NFR5 | One command to start | `docker compose up` builds and starts the API and the database |
| NFR6 | Tests for every rule and edge case | A test named after each acceptance criterion; coverage report written |
| NFR7 | Secrets never committed | `.env` gitignored; `.env.example` carries placeholders only |

## Release criteria

Every acceptance criterion has a passing test; the linter reports no errors; the OpenAPI document
is committed and current; `make test` is green on a fresh clone.
