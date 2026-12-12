# Test report — bolt 001-access-and-tenancy

**Bolt.** 001-access-and-tenancy — sign-in, tenant scope, the `404`-not-`403` rule, the error
contract.
**Stories.** 001-sign-in, 002-scoped-records, 003-cross-tenant-404.
**Date.** 2026-12-13.

## The numbers

| Measure | Value |
|---|---|
| Build | succeeded — 0 warnings, 0 errors |
| Tests | 75 passed, 0 failed, 0 skipped |
| Unit project | 4 passed |
| API project | 71 passed |
| Line coverage, API project | **86.9%** (643 of 740 lines) |
| Line coverage, unit project | 0% of the API assembly — the unit project holds the domain-invariant tests only |
| Acceptance criteria in this bolt | 10 |
| Acceptance criteria with a test named after them | 10 |

Commands:

```bash
dotnet build FleetManagement.slnx --nologo -v q
dotnet test FleetManagement.slnx --nologo -v q --settings coverlet.runsettings
```

## The criteria, and the test that proves each

Every criterion has one test, named after the criterion in the snake_case the QA checkpoints
use.

| Criterion | Rule | Test |
|---|---|---|
| AC1.1 | A signed token carries the user id, the company scope and the role | `valid_credentials_return_a_token_carrying_the_user_the_company_and_the_role` |
| AC1.2 | A wrong password is rejected with 401 and no token | `wrong_password_is_rejected_with_401_and_no_token` |
| AC1.3 | A missing or malformed token is rejected with 401 | `request_without_a_token_is_rejected_with_401`, `request_with_a_malformed_token_is_rejected_with_401` |
| AC1.4 | The stored password is a hash, never plain text | `stored_password_is_a_hash_and_never_the_plain_text`, `seeded_users_have_a_hashed_password_and_their_role` |
| AC1.5 | The role is checked on the server | `a_driver_calling_another_roles_endpoint_is_refused_with_403` |
| AC2.1 | A driver sees only their own records | `a_driver_sees_only_their_own_records`, `for_driver_returns_only_the_callers_own_rows` |
| AC2.2 | A manager sees only their own company's records | `in_scope_returns_only_the_callers_company_rows`, `another_companys_user_is_absent_from_the_list` |
| AC2.3 | The company filter lives in the data-access layer | `the_company_filter_is_applied_by_the_scope_and_not_by_the_endpoint`, `in_scope_excludes_every_row_of_another_company` |
| AC3.1 | Another company's record answers 404, never 403 | `reading_another_companys_user_answers_404_and_never_403`, `a_record_of_another_company_is_indistinguishable_from_one_that_does_not_exist` |
| AC3.2 | Another company's record is absent from the list | `another_companys_user_is_absent_from_the_list` |

## The rules that were harder than they looked

**`404` must be indistinguishable from "no such record".**
`a_record_of_another_company_is_indistinguishable_from_one_that_does_not_exist` compares the
two response bodies byte for byte. A guard that returned a different message, or a `403`
with a different code, would fail.

**The role claim was being rewritten.**
`JwtBearer` maps inbound claims by default, so the `role` claim arrived as a schema URI and
`RoleClaimType = "role"` matched nothing. Every role-protected endpoint answered `403` to a
legitimate caller. The fix is `options.MapInboundClaims = false`.

**A driver reading their own record must not be refused.**
The first implementation put the company-wide role requirement on `GET /api/v1/users/{id}`,
which refused a driver asking for their own record. The role requirement was removed and
replaced with the driver rule: a driver may read their own record, and anything else answers
`404`.

**The error contract must be the same shape everywhere.**
`every_failure_answers_with_the_typed_error_shape` walks the failure paths — `401`, `403`,
`404`, `409`, `422`, `500` — and asserts each body is an `ApiErrorResponse` with at least one
error. `internal_body_carries_no_stack_trace` checks the `500` path leaks nothing.

**The password must not be in the log.**
`unauthorized_body_does_not_reveal_which_part_of_the_sign_in_was_wrong` asserts the `401`
body is the same for an unknown user and a wrong password, so the response cannot be used
to enumerate accounts.

## The OpenAPI document

`docs/api/openapi.yaml` is generated from the running application by

```bash
dotnet run --project src/api/FleetManagement -- openapi
```

It is not hand-written. `the_committed_document_matches_the_running_application` regenerates
it and compares it with the committed file, so an endpoint that changes without the document
being regenerated fails the build. `the_document_describes_every_mapped_route` checks the
route list against the five routes the bolt maps.

## What the coverage does not cover

86.9% of the API assembly is covered by the suite. The uncovered lines are the ones that
only run outside the test host:

- `Program.cs` — the SQL Server branch of the `DbContext` registration and the migration and
  seed call. The suite runs the in-memory provider; the SQL Server path is proved by running
  the container, not by a unit test.
- `FleetDbContextFactory` — the design-time factory, which only runs under `dotnet ef`.
- `Clock.cs` — the two timezone-fallback branches, taken only when the platform has neither
  the IANA nor the Windows name for Dhaka.
- `OpenApiWriter.WriteAsync` — the file-writing half. The serialisation half is covered by
  the contract test.

The EF Core migrations and the design-time factory are excluded from the report by
`coverlet.runsettings`. They are machine-written from the model and are covered by running
them against a real database; counting them would report a number that says nothing about
the code a reviewer reads.

## Notes

**One test was wrong and was corrected, not the code.**
An assertion checked that the `401` body did not contain the word "password". The correct
message — "The user name or password is not correct." — contains it, and the assertion was
wrong about the rule. The test now asserts the exact message and checks that it does not
say "does not exist" or "is incorrect", which is what the rule is actually about.

**The OpenAPI writer needed the application to be running.**
The API explorer reads the endpoint data source, which the application only builds when it
starts. The writer starts the application, generates the document, and stops it, so the
document is generated from the running application and nothing is left serving.
