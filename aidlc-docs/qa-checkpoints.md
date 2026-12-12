# QA checkpoints — Fleet and HR Letters

BMAD agent: Sofia, the Product Owner

These checkpoints become the regression suite. One command runs all of them — `make test` — before
each push. Every bug fixed afterwards gets a test that would have caught it.

Each checkpoint names the test that proves it. The test name is the checkpoint name, so a failure
says which rule broke.

---

## Domain rules

| # | Checkpoint | Test name |
|---|---|---|
| QA-01 | A document whose expiry date is today is still valid | `document_expiring_today_is_still_valid` |
| QA-02 | A document expired yesterday is expired | `document_expired_yesterday_is_expired` |
| QA-03 | Expiry is judged in Dhaka time, not UTC | `expiry_judged_in_dhaka_time` |
| QA-04 | A letter's cool-down is 30 days | `letter_cool_down_is_30_days` |
| QA-05 | A second letter inside the cool-down is suppressed | `letter_suppressed_inside_cool_down` |
| QA-06 | A letter after the cool-down is sent again | `letter_sent_again_after_cool_down` |
| QA-07 | A failed send does not consume the cool-down | `failed_send_does_not_consume_cool_down` |
| QA-08 | A different template is a different letter | `different_template_is_a_different_letter` |
| QA-09 | A different language is a different letter | `different_language_is_a_different_letter` |
| QA-10 | Only one rule per trigger can be active | `only_one_active_rule_per_trigger` |
| QA-11 | A rule with an unknown template is rejected | `rule_with_unknown_template_is_rejected` |
| QA-12 | A rule that cannot render in both languages is rejected | `rule_without_bilingual_template_is_rejected` |
| QA-13 | Template text is never executed | `template_text_is_never_executed` |
| QA-14 | A retried trip creation returns the original trip | `retried_trip_creation_returns_original_trip` |
| QA-15 | An expired document blocks trip start | `expired_document_blocks_trip_start` |
| QA-16 | An expired document blocks assignment | `expired_document_blocks_assignment` |
| QA-17 | A dry run sends nothing | `dry_run_sends_nothing` |

## Access and tenancy

| # | Checkpoint | Test name |
|---|---|---|
| QA-18 | A valid password returns a token | `valid_password_returns_token` |
| QA-19 | A wrong password is rejected with 401 | `wrong_password_is_rejected` |
| QA-20 | A missing or malformed token is rejected with 401 | `missing_token_is_rejected` |
| QA-21 | Passwords are stored hashed | `password_is_stored_hashed` |
| QA-22 | Another company's record answers 404 | `other_company_record_answers_404` |
| QA-23 | A driver sees only their own records | `driver_sees_only_own_records` |
| QA-24 | A manager sees only their own team's records | `manager_sees_only_own_team_records` |
| QA-25 | A role may not call another role's endpoint | `role_cannot_call_another_roles_endpoint` |

## API contract

| # | Checkpoint | Test name |
|---|---|---|
| QA-26 | A missing required field is 422 and names the field | `missing_required_field_is_422_naming_the_field` |
| QA-27 | A bad value is 422 and names the field | `invalid_value_is_422_naming_the_field` |
| QA-28 | An unknown record is 404 | `unknown_record_is_404` |
| QA-29 | A conflicting write is 409 | `conflicting_write_is_409` |
| QA-30 | No endpoint returns a stack trace | `no_endpoint_returns_a_stack_trace` |
| QA-31 | A list is paged | `list_is_paged` |
| QA-32 | A list is sortable | `list_is_sortable` |
| QA-33 | A list is filterable | `list_is_filterable` |
| QA-34 | Timestamps are returned in Dhaka time | `timestamps_returned_in_dhaka_time` |

## Delivery

| # | Checkpoint | Test name |
|---|---|---|
| QA-35 | The whole suite passes on a fresh clone | `make test` on a fresh clone |
| QA-36 | The linter reports no errors | linter exit code 0 |
| QA-37 | A coverage report is written per test project | coverage artefact present |
| QA-38 | The OpenAPI document is committed and matches the code | OpenAPI regeneration is clean |
