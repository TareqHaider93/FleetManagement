# Test report — bolt 002-fleet-documents-and-expiry

**Bolt.** 002-fleet-documents-and-expiry — trucks, their documents, and the expiry rule that
judges them in Dhaka time.
**Stories.** 004-record-documents, 005-expiry-dhaka-time, 006-expired-blocks.
**Date.** 2026-12-13.

## The numbers

| Measure | Value |
|---|---|
| Build | succeeded — 0 warnings, 0 errors, with `--warnaserror` |
| Tests | 112 passed, 0 failed, 0 skipped |
| Unit project | 21 passed |
| API project | 91 passed |
| Line coverage, API project | **87.4%** (951 of 1088 lines) |
| Branch coverage, API project | 72.4% (126 of 174 branches) |
| Acceptance criteria in this bolt | 12 |
| Acceptance criteria with a test named after them | 12 |
| `dotnet format --verify-no-changes` | clean |
| `artifact-validator.cjs` | 0 issues |

Commands:

```bash
dotnet build FleetManagement.slnx --warnaserror --nologo -v q
dotnet test FleetManagement.slnx --nologo -v q --settings coverlet.runsettings
dotnet format FleetManagement.slnx --verify-no-changes --no-restore
node .specsmd/aidlc/scripts/artifact-validator.cjs
```

## The criteria, and the test that proves each

Every criterion has one test, named after the criterion in the snake_case the QA checkpoints
use.

| Criterion | Rule | Test |
|---|---|---|
| AC4.1 | A licence is stored against the truck, its expiry date kept as a civil date | `recording_a_licence_stores_it_against_the_truck_with_its_expiry_date` |
| AC4.2 | A registration and an insurance are both stored against the same truck | `a_registration_and_an_insurance_are_both_stored_against_the_same_truck` |
| AC4.3 | A document with no expiry date is non-expiring, not expired | `a_document_with_no_expiry_date_is_stored_as_non_expiring`, `a_document_with_no_expiry_date_is_non_expiring_and_not_expired` |
| AC4.4 | A missing required field answers 422 and names the field | `a_document_with_a_missing_number_answers_422_and_names_the_field`, `a_document_with_a_missing_issuing_authority_answers_422_and_names_the_field` |
| AC5.1 | A document expiring today is valid for the whole of that day | `a_document_expiring_today_is_valid_for_the_whole_of_that_day`, `the_expiry_date_itself_is_still_valid_for_the_whole_of_that_day` |
| AC5.2 | A document that expired yesterday is expired, and the status names it | `a_document_that_expired_yesterday_is_expired_and_the_response_names_it`, `a_document_that_expired_yesterday_is_expired_and_the_status_names_it` |
| AC5.3 | The comparison uses the server's Dhaka date, never UTC and never a client clock | `the_same_document_is_valid_at_2359_and_expired_at_0001_the_next_dhaka_day`, `the_dhaka_date_is_used_even_when_the_utc_date_differs`, `the_comparison_uses_the_dhaka_date_it_is_given_and_not_any_clock` |
| AC5.4 | The status names which document expired, not just that something did | `the_response_names_each_expired_document`, `the_expired_list_names_each_expired_document` |
| AC6.1 | An expired licence blocks the assignment and the refusal names it | `an_expired_licence_blocks_and_the_refusal_names_the_licence` |
| AC6.2 | An expired insurance blocks the start and the refusal names it | `an_expired_insurance_blocks_and_the_refusal_names_the_insurance` |
| AC6.3 | A truck whose documents are all valid is allowed | `a_truck_whose_documents_are_all_valid_is_not_blocked` |
| AC6.4 | The status is 409 and the body names each expired document | `the_refusal_answers_409`, `the_body_names_each_expired_document` |

## The rules that were harder than they looked

**The expiry date itself is valid for the whole of that day.**
The whole unit exists for this one edge. The rule is `expiry_date < today_in_dhaka`, so a
document expiring today is good until the first instant of the next Dhaka day. The naive
reading — "expired when the expiry date is in the past" — blocks a truck at 00:01 on the
expiry date, stopping a fleet that was fully compliant the previous minute.
`the_same_document_is_valid_at_2359_and_expired_at_0001_the_next_dhaka_day` pins it at both
sides of the midnight on the same document, and
`the_expiry_date_itself_is_still_valid_for_the_whole_of_that_day` proves the rule on its own,
with no server involved.

**The clock had to be pinned, and pinning it broke the bearer token.**
The test clock is the only way to prove the boundary, but the token handler judged a token's
lifetime against the **system** clock while the token was issued against the **injected**
one. A token minted against a pinned moment in the past was already expired when it arrived,
and the request was answered 401 for a reason that had nothing to do with the test. Two
followers of the same rule were found and fixed: the shared fixture leaked a pinned clock
from one test into the next, and a moment pinned in the future produced a token that was not
yet valid.

The fix is `ClockLifetimeValidator` — a `LifetimeValidator` that reads the injected clock,
wired in through `JwtBearerOptions`. The framework's own lifetime check is replaced, not
worked around, so a token is valid for exactly as long as the application says it is. The
same validator makes the token's lifetime testable: a test can now issue a token that has
already expired and be refused for the right reason.

**The seed's dates had to be relative to the seeded day.**
An absolute expiry date in the seed would rot: the day after the seed, "expires today" would
mean something else. The offsets in `SeedData.TruckDocuments` are resolved against the
seeded day and stored as absolute dates, so the three cases that matter — valid, expiring
and expired — stay true however long after the seed the database is read.
`the_seeded_documents_cover_the_valid_the_expiring_and_the_expired_case` proves it.

**A replaced document is a new row.**
`recording_a_new_document_of_the_same_type_deactivates_the_old_one` proves the old document
is deactivated and not deleted, so the history of a truck being out of date is never lost.
The list endpoint returns only the active document of each type.

**The scope is in the data-access layer, not the endpoint.**
`reading_another_companys_truck_documents_answers_404` proves another company's truck is a
`404`, never a `403`, and `recording_a_document_against_another_companys_truck_answers_404`
proves the write path does the same. The endpoint never sees the other company's truck to
reject it specially.

## What the coverage does not cover

87.4% of the API assembly is covered by the suite. The uncovered lines are the ones that only
run outside the test host:

- `Program.cs` — the SQL Server branch of the `DbContext` registration and the migration and
  seed call. The suite runs the in-memory provider; the SQL Server path is proved by running
  the container, not by a unit test.
- `FleetDbContextFactory` — the design-time factory, which only runs under `dotnet ef`.
- `Clock.cs` — the two timezone-fallback branches, taken only when the platform has neither
  the IANA nor the Windows name for Dhaka.
- `OpenApiWriter.WriteAsync` — the file-writing half. The serialisation half is covered by
  the contract test.
- `DevelopmentConnectionString` — the environment-variable branch. The fallback is the one
  the suite exercises.

The EF Core migrations and the design-time factory are excluded from the report by
`coverlet.runsettings`. They are machine-written from the model and are covered by running
them against a real database; counting them would report a number that says nothing about
the code a reviewer reads.

**The filtered unique index is not proved by the suite.** The in-memory provider does not
enforce indexes, so the rule "one active document of each type per truck" is proved by the
application's own deactivation of the superseded document and by
`recording_a_new_document_of_the_same_type_deactivates_the_old_one` — not by the database
refusing a second row. The index itself is proved by running the migration against SQL
Server, where a duplicate insert fails.

## Notes

**One test was wrong and was corrected, not the code.**
`the_body_names_the_date_each_document_expired_on` asserted `2025-10-13` for a document that
expired sixty days before 2026-12-12. The date is `2026-10-13`; the test had the year
wrong. The code was right and the test was corrected.

**Two hardcoded dates were replaced with relative ones.**
The midnight-boundary tests originally pinned the clock to 2026-12-12, which happened to be
"the past" on the day they were written and would have stopped being the past the next day.
Both now derive their moment from the real time, one day back, so they hold whenever the
suite runs.

**The `SettableClock` reads the real time until a test pins it.**
A test clock frozen at a fixed instant mints a token that is already expired by the time the
request arrives, and the failure looks like an authentication bug rather than a clock bug.
Reading the real time until a test says otherwise keeps the failure honest.

**The seed was made idempotent for the new rows.**
The seeder checks before it inserts, as it always did. The truck documents are matched on
`(TruckId, DocumentType, IsActive)`, so a second run neither duplicates a document nor
re-activates a superseded one. `seeding_twice_does_not_duplicate_anything` covers the
trucks and the documents along with the companies, the users and the roles.
