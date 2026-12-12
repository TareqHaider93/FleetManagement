# Test report — bolt 003-trips

**Bolt.** 003-trips — the trip, the mobile surface, and the database constraint that makes a
retry safe.
**Stories.** 007-assign-trip, 008-idempotent-trip, 009-start-trip-mobile.
**Date.** 2026-12-13.

## The numbers

| Measure | Value |
|---|---|
| Build | succeeded — 0 warnings, 0 errors, with `--warnaserror` |
| Tests | 139 passed, 0 failed, 0 skipped |
| Unit project | 21 passed |
| API project | 118 passed |
| Line coverage, API project | **86.3%** (1338 of 1551 lines) |
| Branch coverage, API project | 71.8% (168 of 234 branches) |
| Acceptance criteria in this bolt | 10 |
| Acceptance criteria with a test named after them | 10 |
| `dotnet format --verify-no-changes` | clean |

Commands:

```bash
dotnet build FleetManagement.slnx --warnaserror --nologo -v q
dotnet test FleetManagement.slnx --nologo -v q
dotnet test FleetManagement.slnx --nologo -v q --collect:"XPlat Code Coverage" --results-directory coverage
```

## The criteria, and the test that proves each

Every criterion has one test, named after the criterion in the snake_case the QA checkpoints
use.

| Criterion | Rule | Test |
|---|---|---|
| AC7.1 | A valid truck and driver are assigned to a trip with origin and destination | `assigning_a_truck_and_a_driver_creates_the_trip` |
| AC7.2 | A truck with an expired document is refused, and the refusal names it | `assigning_a_truck_with_an_expired_document_is_refused_and_names_it` |
| AC7.3 | A missing required field answers 422 and names the field | `a_missing_origin_is_a_422_that_names_the_field`, `a_missing_destination_is_a_422_that_names_the_field` |
| AC8.1 | The same idempotency key sent again returns the original trip | `the_same_key_sent_again_returns_the_original_trip` |
| AC8.2 | Two racing requests with the same key leave exactly one trip, enforced by the database | `two_racing_requests_with_the_same_key_leave_exactly_one_trip` |
| AC8.3 | A request with no idempotency key is rejected with 422 naming the header | `a_request_with_no_idempotency_key_is_a_422_that_names_the_header`, `a_blank_idempotency_key_is_a_422_that_names_the_header` |
| AC9.1 | A driver with a valid token starts their assigned trip | `a_driver_starts_their_own_assigned_trip` |
| AC9.2 | A truck with an expired document is refused at the start, and the refusal names it | `starting_with_an_expired_document_is_refused_and_names_it` |
| AC9.3 | A trip assigned to another driver answers 404 | `starting_another_drivers_trip_answers_404` |
| AC9.4 | The mobile surface is versioned under /api/v1/mobile/v1 and the version is in the OpenAPI document | `the_mobile_surface_is_versioned_and_the_version_is_in_the_openapi_document` |

Eight further tests cover the rules the criteria depend on but do not state: the expiry date
itself is still valid for the whole of that day, a trip of another company is a 404, a trip
that has already started cannot start again, the trip is filed under the caller's own company,
a driver with no login can be assigned, a different key creates a second distinct trip, two
companies may use the same key, and the expiry check runs at the start and not only at the
assignment.

## The rules that were harder than they looked

**The in-memory provider ignores unique indexes, so the guarantee was not being tested.**
This bolt exists for one thing: a retried trip creation must not create a second trip. The
mechanism is a unique index on `(ClientCompanyId, IdempotencyKey)` — and EF Core's in-memory
provider does not enforce unique indexes. The suite was green and proving nothing: the replay
test inserted a second row and the assertion that followed happened to pass anyway, because
the replay path was taken on the *application's* check rather than the database's.

The API test project now runs on SQLite, with a shared in-memory database held open by the
fixture for the life of the test class. SQLite enforces unique indexes natively and still
needs no server. The schema is built from the model with `EnsureCreated()`, not from the
migrations, because the migrations are SQL Server's and SQLite does not read them — but the
schema is built from the same model the migrations are built from, so the two cannot describe
different tables.

**The violation detector had to become a seam.**
The application ships the SQL Server answer to "was that a uniqueness violation?" — error
2601 for a unique index, 2627 for a unique constraint. SQLite reports the same fact
differently: base code 19 (`SQLITE_CONSTRAINT`, which covers every constraint and so cannot
tell a replay from a real failure) with extended code 2067 (`SQLITE_CONSTRAINT_UNIQUE`).

The API project must not reference SQLite, and the test project must not pretend to be SQL
Server. So `UniqueViolationDetector.cs` became an interface `IUniqueViolationDetector` with
`SqlServerUniqueViolationDetector` as the shipped implementation, and the test project
supplies `SqliteUniqueViolationDetector`. The application now catches only the unique
violation and lets every other database failure through as a failure — which is what
`IUniqueViolationDetector` is for.

**The failed entity has to be detached.**
The context is scoped per request, and a `DbUpdateException` leaves the failed entity tracked
in a broken state. Without `db.Entry(trip).State = EntityState.Detached`, the replay lookup
that follows the catch sees the failed insert as still pending and throws again. The catch is
therefore three lines in a fixed order: catch the unique violation, detach the failed entity,
read the original.

**The replay returns 200, never a second 201.**
The phone cannot tell a new trip from a replay unless the status code says so. The first
creation answers `201 Created`; the replay answers `200 OK` with the original trip's body.
`the_same_key_sent_again_returns_the_original_trip` asserts both status codes and the row
count, so a change that made the replay a `201` would fail the test rather than pass quietly.

**The expiry check runs twice.**
A document can expire between the assignment and the start, so the start re-checks rather than
trusting the assignment. `the_expiry_check_runs_at_the_start_not_only_at_the_assignment`
proves it by assigning a trip while the licence is valid, moving the clock past the expiry,
and starting a second trip on the same truck.

Moving the clock forward two days rather than one was deliberate: one day would land on the
expiry date, and the expiry date itself is still valid for the whole of that day under the
inclusive rule. The test signs in again after moving the clock, because the bearer token's
lifetime is judged against the same clock — otherwise the request would be refused 401 for a
reason that has nothing to do with expiry.

**A driver's own trip is 404, not 403.**
`starting_another_drivers_trip_answers_404` asserts both `404` and *not* `403`. Telling a
driver that a trip exists but is not theirs is a small leak, and the rule for the whole
system is that a cross-tenant read is a 404. The narrowing happens in the data-access layer:
`ForDriver(scope)` filters the query, so the endpoint never sees another driver's trip to
reject it specially.

**The seed links the driver to the user on both sides.**
The link is what puts a driver id in the token, so it is written twice — the user carries the
driver id and the driver carries the user id. The first version set only the user side, and
`a_seeded_driver_user_is_linked_to_their_driver_record` failed with a null `UserId`. The
domain model says the link is unique and two-way; the seed now matches. Seeded driver 3 has no
login at all, so the optional link is exercised in both directions.

## What the coverage does not cover

86.3% of the API assembly is covered by the suite. The uncovered lines are the ones that only
run outside the test host:

- `Program.cs` — the SQL Server branch of the `DbContext` registration and the migration and
  seed call. The suite runs SQLite; the SQL Server path is proved by running the container,
  not by a unit test.
- `FleetDbContextFactory` — the design-time factory, which only runs under `dotnet ef`.
- `Clock.cs` — the two timezone-fallback branches, taken only when the platform has neither
  the IANA nor the Windows name for Dhaka.
- `OpenApiWriter.WriteAsync` — the file-writing half. The serialisation half is covered by
  the contract test.
- `DevelopmentConnectionString` — the environment-variable branch. The fallback is the one
  the suite exercises.
- `SqlServerUniqueViolationDetector` — the shipped detector walks a `SqlException` the suite
  never raises, because the suite runs SQLite. It is covered by running the API against SQL
  Server, where a duplicate insert fails and is caught as a replay.

The EF Core migrations and the design-time factory are excluded from the report by
`coverlet.runsettings`. They are machine-written from the model and are covered by running
them against a real database; counting them would report a number that says nothing about the
code a reviewer reads.

## Notes

**The unique index is now genuinely proved.** Bolt 002 recorded that the filtered unique index
on the active document of each type was not enforced by the suite, because the in-memory
provider ignores indexes. The move to SQLite in this bolt fixes that for every index in the
schema, not just this bolt's.

**The OpenAPI document is read from the generator, not over HTTP.**
Swagger is switched off in the testing environment, so `/openapi/v1.json` is not served.
`the_mobile_surface_is_versioned_and_the_version_is_in_the_openapi_document` reads the
document from the `SwaggerGenerator` service instead — the same document the application
serves, built from the same code path.

**The idempotency key is required, and its absence is a 422.**
A blank key is rejected as well as a missing one, and the error names the header
(`Idempotency-Key`) rather than a body field, because the key arrives in the header.

**`Completed` is modelled but not reachable.**
The entity describes the domain honestly, but no endpoint moves a trip into that state. The
brief asks for assignment and start; a completion endpoint with no stated requirement would
be inventing scope.
