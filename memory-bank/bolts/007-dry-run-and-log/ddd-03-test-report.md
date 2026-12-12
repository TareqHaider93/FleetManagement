---
unit: 007-dry-run-and-log
bolt: 007-dry-run-and-log
stage: test
stage_number: 5
status: complete
created: '2026-12-13T00:00:00Z'
---

# Bolt 007 — Dry Run and Letter Log: Test Report

## The result

| Measure | Value |
|---|---|
| Tests | **303** — 115 domain, 188 API |
| Failures | **0** |
| Line coverage, API project alone | **87.8%** (3117 of 3550 lines) |
| Branch coverage, API project alone | **71.1%** (378 of 528 branches) |
| Line coverage, both projects merged | **89.7%** (3183 of 3550 lines) |
| Branch coverage, both projects merged | **79.9%** (422 of 528 branches) |
| Build warnings | **0** |
| `dotnet format --verify-no-changes` | clean |

There is **one** production assembly — `FleetManagement` — and both test projects reference
it, so both coverage reports instrument the same 49 files and the same 3550 lines. The merged
figure is the union of the lines each project reached: a line covered by either project
counts once. The merged number is the project's real coverage; the API-only number is what
the integration suite reaches on its own.

The prior bolt reported 89.3% merged line and 69.9% API-only branch. Both moved up: the new
dry-run and log code is well covered (`LetterDispatchService` at 95.2%,
`LetterDispatchEndpoints` at 88.7%, `RuleRunConfiguration` at 100%), and the domain project's
four extra cases reach the pure vocabulary the API tests only touch indirectly.

## The six acceptance criteria

| Criterion | Test | Where |
|---|---|---|
| AC19.1 — the rendered letters, in both languages, are returned | `a_dry_run_returns_the_rendered_letters` | `Letters/DryRunAndLetterLogEndpointTests.cs` |
| AC19.2 — nothing was sent | `a_dry_run_sends_nothing` | `Letters/DryRunAndLetterLogEndpointTests.cs` |
| AC19.3 — the dry run is recorded in the log | `a_dry_run_is_recorded_in_the_log` | `Letters/DryRunAndLetterLogEndpointTests.cs` |
| AC20.1 — sent and suppressed letters both appear, each with its company, driver, rule, template, language and outcome | `the_log_shows_sent_and_suppressed_letters` | `Letters/DryRunAndLetterLogEndpointTests.cs` |
| AC20.2 — the list is paged | `the_log_is_paged` | `Letters/DryRunAndLetterLogEndpointTests.cs` |
| AC20.3 — the list is filterable by driver, rule and outcome | `the_log_is_filtered_by_driver_rule_and_outcome` | `Letters/DryRunAndLetterLogEndpointTests.cs` |

Stories 019 and 020 are complete. All six criteria are proved.

## The domain tests

The dry run introduces **two vocabularies**, and both are closed sets — a set that grows by
accident is a set the API would have to spell, and a spelling that grows is a contract that
grows. Four cases carry that:

| File | Cases | What it fixes |
|---|---|---|
| `Domain/Letters/RunModeTests.cs` | 4 | the mode set is closed (`live`, `dry`); the dry-run status set is closed (`wouldSend`, `wouldSuppress`); the dry-run status is **not** a letter status, because a dry run writes no letter row and reusing `sent` would be a lie in the field name; the live run is the default and holds ordinal zero |

## The behavioural tests

Eleven more cases in the API project carry what the criteria do not say:

| Test | What it fixes |
|---|---|
| `a_dry_run_does_not_consume_the_cool_down` | the dry run reads the cool-down but does not move it — ADR 0009's window opens only on a successful send, and a preview is not a send |
| `a_dry_run_shows_the_letters_the_cool_down_would_suppress` | the preview names what it would suppress and why, rather than silently dropping the driver |
| `a_dry_run_renders_the_real_driver_details` | the preview carries the driver's actual name and the actual expiry date, not the placeholders — a preview with placeholders in it tells HR nothing |
| `an_unknown_mode_is_refused_and_named` | an unknown mode is a 422 that names the `mode` field, not a silent default |
| `the_log_does_not_show_another_companys_letters` | the log is scoped to the caller's company, applied in the data-access layer |
| `the_log_does_not_carry_the_letter_text` | the log's response carries the outcome and the reason, never the subject or the body — the same rule the application log follows |
| `a_live_run_is_still_traced` | the trace is written in both modes, so "we only tested it" is an evidenced claim |
| `the_run_defaults_to_a_live_run` | an absent or blank mode is a live run, so the old call still sends |
| `an_unknown_status_filter_is_refused_and_named` | an unknown status is a 422 that names the `status` field |
| `a_bad_page_is_refused_and_named` | a bad `page` or `pageSize` is a 422 that names the offending field |
| `a_dry_run_over_fifty_drivers_completes_within_two_seconds` | the performance requirement |

## The performance test

| Metric | Target | Actual | Status |
|---|---|---|---|
| A dry run over fifty drivers | under two seconds | under two seconds | ✅ |
| Letters sent during that dry run | none | none | ✅ |

The dry run is measured against the wall clock, not the injected clock — the requirement is
about real elapsed time.

## What the tests had to change

**Three failures, all in the test and not in the code.**

**The seeded driver's name was not the name the assertion expected.** The arrangement seeded
the driver as `$"Driver {driverId}"`, and the assertion looked for `Rahim Uddin`. The
arrangement was corrected to seed the driver the assertion names — the assertion was right
about what a dry run must prove, that the *real* driver's details appear.

**The suppressed letter had no reason.** `SeedLetterAsync` had no parameter for the
suppression reason, so the seeded suppressed letter carried a null reason and the log
assertion failed with *"Expected suppressed.SuppressionReason not to be <null> or empty"*. The
fixture gained the parameter, and the arrangement passes the reason. A log entry with no
reason is an unanswered question — the same rule the story states.

**The run's trace was written with the wrong mode.** `PrepareAsync` was written for the live
run and then reused for the dry run, and it stamped `RunMode.Live` on the trace in both
cases. This was a **code** bug, not a test bug: the trace row said the dry run was live. The
mode is now threaded through `PrepareAsync` into `StartTraceAsync`, and
`a_dry_run_is_recorded_in_the_log` proves it.

## The route correction

The design diverged from `PROJECT.md` O3's stated route (`POST /letter-rules/{id}/dry-run`)
and used a **mode flag on the run route** instead (`POST /letter-rules/{id}/run?mode=dry`).
The divergence was not made silently — ADR 0010 records it, with the rejected alternatives
(a separate route, a request body, a header, and reusing `LetterStatus`) and the reason: one
route with one branch cannot drift from itself, and a dry run is the *same* run with the
transport withheld.

O3 was corrected in place, and `srs.md` §4.10 now states what a dry run is.

## What the coverage does not cover

89.7% of the assembly is covered across both projects. The gaps, largest first:

| File | Covered | Why |
|---|---|---|
| `Trips/TripEndpoints.cs` | 34.3% (24/70) | built in bolt 003, not the subject of this bolt |
| `OpenApiWriter.cs` | 17.9% (7/39) | the writer runs once at startup to produce the committed document, not per request |
| `Trips/UniqueViolationDetector.cs` | 0% (0/19) | the API ships the SQL Server detector; the suite runs on SQLite and substitutes its own detector |
| `Letters/ConsoleMailer.cs` | 0% (0/7) | substituted by the fixture — a test that sends a real letter proves nothing the controllable transport does not prove faster |
| `Data/FleetDbContextFactory.cs` | 0% (0/8) | only runs under `dotnet ef`; excluded by `coverlet.runsettings` |
| `Data/DevelopmentConnectionString.cs` | 0% (0/9) | the development connection string, not exercised by the suite |
| `Auth/ClockLifetimeValidator.cs` | 66.7% (8/12) | the token-lifetime edge |
| `Common/Clock.cs` | 68.0% (17/25) | the clock's own conversions, which the suite reaches through the injected clock rather than directly |
| `Rules/LetterRuleService.cs` | 65.5% (133/203) | the activate/retire paths and their validation branches |
| `Trips/TripService.cs` | 76.7% (99/129) | built in bolt 003 |
| `Program.cs` | 84.2% (133/158) | the composition root and the migration-and-seed startup path |
| `Common/ExceptionHandling.cs` | 86.5% (90/104) | the error-contract branches |

The EF Core migrations are excluded from the report by `coverlet.runsettings`, because they
are generated from the model and are covered by running them against a real database.

`Letters/IDelayProvider.cs` shows 0% because it holds only the interface and no instrumented
body — the interface is satisfied by the test's non-waiting provider and by the application's
`TaskDelayProvider`.

## The seed

The seed carries two run records — one of each mode — so the log shows both kinds of run:

| Run | Company | Rule | Mode | Matched | Sent | Suppressed | Failed |
|---|---|---|---|---|---|---|---|
| 1 | Acme | 1 | live | 3 | 2 | 1 | 0 |
| 2 | Acme | 1 | dry | 3 | 0 | 1 | 0 |

Run 2 is the point of the seed. It matched the same three drivers as run 1 and **sent
nothing** — its sent count is zero while its matched count is not. A dry run that wrote
letters would make the two rows identical.

## The issues

| Issue | Severity | Status |
|---|---|---|
| The trace was written with `RunMode.Live` during a dry run | Medium | Fixed — the mode is threaded through `PrepareAsync` |
| The seeded driver's name did not match the assertion | Low | Fixed — the arrangement seeds the name the assertion expects |
| The seeded suppressed letter had no reason | Low | Fixed — the fixture gained the parameter |
| The committed OpenAPI document was stale after the endpoint change | Low | Fixed — regenerated with `dotnet run --project src/api/FleetManagement -- openapi` |
| No SMTP transport | Low | Open by decision — the console transport is the development default and `IMailer` is the seam a real transport replaces |

## Ready for operations

- [x] All six acceptance criteria met
- [x] Code coverage > 80% (89.7% merged line, 79.9% merged branch)
- [x] No critical/high severity issues open
- [x] Performance targets met
- [x] Security tests passing — the log's company scope, the cross-tenant 404 and the role
      check all pass
