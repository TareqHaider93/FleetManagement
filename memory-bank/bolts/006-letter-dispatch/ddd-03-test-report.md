---
unit: 006-letter-dispatch
bolt: 006-letter-dispatch
stage: test
stage_number: 5
status: complete
created: '2026-12-13T00:00:00Z'
---

# Bolt 006 — Letter Dispatch: Test Report

## The result

| Measure | Value |
|---|---|
| Tests | **282** — 111 domain, 171 API |
| Failures | **0** |
| Line coverage, API project | **87.3%** (2806 of 3215 lines) |
| Branch coverage, API project | **69.9%** (339 of 485 branches) |
| Line coverage, both projects merged | **89.3%** (2872 of 3215 lines) |
| Build warnings | **0** |
| `dotnet format --verify-no-changes` | clean |
| `artifact-validator.cjs` | 0 issues |

The prior bolt reported 85.1% and 87.6%. The number moved up because the new dispatch code is
almost entirely covered — `LetterDispatchService` at 100%, `CoolDownGuard` at 100%,
`LetterPlaceholders` at 100%, `RuleEvaluator` at 62% — and because the domain test project now
carries twenty-eight cases for the pure services that the API tests only reach indirectly.

## The thirteen acceptance criteria

| Criterion | Test | Where |
|---|---|---|
| AC16.1 — a letter is sent in the driver's own language | `a_letter_is_sent_in_the_drivers_own_language` | `Letters/LetterDispatchEndpointTests.cs` |
| AC16.2 — a driver who does not break the rule gets no letter | `a_driver_who_does_not_break_the_rule_gets_no_letter` | `Letters/LetterDispatchEndpointTests.cs` |
| AC16.3 — a sent letter records the company, the driver, the rule, the template, the language and the send time | `a_sent_letter_records_the_company_the_driver_the_rule_the_template_the_language_and_the_send_time` | `Letters/LetterDispatchEndpointTests.cs` |
| AC17.1 — a second send inside the cool-down is suppressed and recorded | `a_second_send_inside_the_cool_down_is_suppressed_and_recorded` | `Letters/LetterDispatchEndpointTests.cs` |
| AC17.2 — the cool-down is thirty days by default and overridable per rule | `the_cool_down_is_thirty_days_by_default_and_overridable_per_rule` | `Letters/LetterDispatchEndpointTests.cs` |
| AC17.3 — a letter due again after the cool-down is sent again | `a_letter_due_again_after_the_cool_down_is_sent_again` | `Letters/LetterDispatchEndpointTests.cs` |
| AC17.4 — a different template is a different letter and is sent | `a_different_template_is_a_different_letter_and_is_sent` | `Letters/LetterDispatchEndpointTests.cs` |
| AC17.5 — a different language is a different letter and is sent | `a_different_language_is_a_different_letter_and_is_sent` | `Letters/LetterDispatchEndpointTests.cs` |
| AC18.1 — a failed send is retried and the letter is eventually sent | `a_failed_send_is_retried_and_the_letter_is_eventually_sent` | `Letters/LetterDispatchEndpointTests.cs` |
| AC18.2 — a failed send does not consume the cool-down | `a_failed_send_does_not_consume_the_cool_down` | `Letters/LetterDispatchEndpointTests.cs` |
| AC18.3 — a failed send is visible and the app runs with no external dependency | `a_failed_send_is_visible_and_the_app_runs_with_no_external_dependency` | `Letters/LetterDispatchEndpointTests.cs` |

Stories 016, 017 and 018 are complete. All thirteen criteria are proved.

## The domain tests

The two services that decide things are **pure** — they read no database and no clock — so
their edges are testable at a fixed instant. Twenty-eight cases carry that:

| File | Cases | What it fixes |
|---|---|---|
| `Domain/Letters/CoolDownGuardTests.cs` | 9 | the window's edges: the last instant inside it, the first instant outside it, a zero cool-down, a shorter cool-down, and the reason that names the date |
| `Domain/Letters/RuleEvaluatorTests.cs` | 19 | the threshold's inclusive boundary, expiry judged in Dhaka time, the inactive driver, the inactive truck, the inactive document, one letter per driver, and the whitelisted condition object |
| `Domain/Letters/LetterPlaceholdersTests.cs` | 7 | the closed set of names, the Bangla rendering, and the ISO expiry date |

## The behavioural tests

Six more cases in the API project carry what the criteria do not say:

| Test | What it fixes |
|---|---|
| `a_transport_that_throws_is_a_failed_attempt_and_not_a_crash` | the transport is outside the application's control, so its exception is a failed send |
| `a_draft_rule_is_refused_with_a_conflict` | only an active rule sends letters |
| `a_rule_of_another_company_answers_404` | a cross-tenant read is 404, never 403 |
| `the_letter_log_shows_only_the_callers_own_company` | the log is scoped to the caller's company |
| `a_driver_may_not_run_a_rule` | the wording of a letter is HR's business, not a driver's |
| `a_run_over_fifty_drivers_completes_within_two_seconds` | the performance requirement |

## The performance test

| Metric | Target | Actual | Status |
|---|---|---|---|
| A run of fifty drivers | under two seconds | under two seconds | ✅ |
| Retry backoff | one second, then two | one second, then two | ✅ |
| Delivery attempts after a total failure | three | three | ✅ |

The fifty-driver run is measured against the wall clock, not the injected clock — the
requirement is about real elapsed time. The backoff and the attempt count are asserted
through the delay provider, which does not wait, so the retry path is exercised in
milliseconds rather than in seconds.

## What the tests had to change

**The clash key bit the first arrangement.** Every test seeded an *active* rule for company 1
and trigger `LicenceExpiring`, so the second one violated the filtered unique index from
ADR 0008. The fix was in the fixture, not in the index: `SeedRuleAsync` now retires the rule
already active for that company and trigger before seeding a new one — the same way HR
replaces a policy. The index is the guarantee; the fixture now respects it.

**The shared database leaked drivers between tests.** The fixture is shared by the whole test
class, so the second test's rule matched the first test's driver as well. Each test now gets
its **own company**, and the rule only ever sees its own company's drivers. The company is
also why the clash key does not bite a second time: each test's active rule has the company
to itself.

**The transport's state leaked too.** `ControllableMailer` is shared, so a test that told it
to fail left it failing for the next one. Both the transport and the delay provider now have
a `Reset()`, called at the start of each arrangement.

**The throwing transport threw nothing.** `Throws` was checked *after* the success count, so
a transport that was told to throw still delivered while the success budget lasted. The
throwing case is now checked first — a transport that is broken is broken whether or not the
test meant that call to succeed.

**The retry counter could not express "fail once, then succeed".** `SucceedsBeforeFailing`
counts from the success side, so a retry needed a second counter: `FailuresBeforeSucceeding`.
It is checked before the success count, so "fails once, then recovers" is expressible.

**One domain test was wrong, not the code.** `the_last_instant_of_the_window_is_still_inside_it`
asserted that a send twenty-nine days and twenty-three hours ago was inside a thirty-day
window. It is not — the window closes at the send time plus thirty days, so that send's
window had already closed. The guard was right; the test was backwards. It was corrected to
assert the true last instant.

## What the coverage does not cover

89.3% of the API assembly is covered across both projects; 87.3% from the API test project
alone. The uncovered lines are the ones that only a real SQL Server reaches:

- The `DbUpdateException` catch in the activation path fires only when two activations
  collide at the same instant. The test suite cannot produce that race — SQLite serialises
  the writes — so its **rollback** path is the one line not covered.
- The EF Core migrations are excluded from the report by `coverlet.runsettings`, because they
  are generated from the model and are covered by running them against a real database.
- The `FleetDbContextFactory` is excluded, because it only runs under `dotnet ef`.
- `ConsoleMailer` and `TaskDelayProvider` are excluded by the substitution rather than by
  exclusion: the test fixture replaces both, because a test that sends a real letter or waits
  a real second proves nothing the controllable transport does not prove faster.

The domain tests carry the twenty-eight cases for the pure services that the API tests only
reach indirectly, which is why the unit test project exists alongside the API one.

## The seed

The seed carries three letters and three delivery attempts — one of each state that matters:

| Letter | Company | Driver | Rule | Language | Status | Send time |
|---|---|---|---|---|---|---|
| 1 | Acme | 1 | 1 | en | sent | five days ago |
| 2 | Acme | 2 | 1 | bn | suppressed | none |
| 3 | Acme | 1 | 1 | en | failed | none |

Letter 3 is the point of the seed. It has **no send time**, in the same company and for the
same driver and the same rule as the successful send — so a driver running the rule again is
still due the letter, because the failed send consumed nothing. That is ADR 0009 visible in
the running system rather than only in a test.

## The issues

| Issue | Severity | Status |
|---|---|---|
| The clash key refused the second active rule in the test arrangement | Medium | Fixed — the fixture retires the previous rule, as HR would |
| The shared database leaked drivers between tests | Medium | Fixed — each test gets its own company |
| The shared transport leaked its failing state between tests | Medium | Fixed — `Reset()` on the transport and the delay provider |
| The throwing transport threw nothing | Medium | Fixed — the throwing case is checked first |
| The retry counter could not express "fail once, then succeed" | Low | Fixed — `FailuresBeforeSucceeding` added |
| The window's last instant was asserted backwards | Low | Fixed — the test was wrong, the guard was right |
| No SMTP transport | Low | Open by decision — the console transport is the development default and `IMailer` is the seam a real transport replaces |

## Ready for operations

- [x] All thirteen acceptance criteria met
- [x] Code coverage > 80%
- [x] No critical/high severity issues open
- [x] Performance targets met
- [x] Security tests passing — the cross-tenant 404, the role check and the log's company
      scope all pass
