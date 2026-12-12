---
last_updated: 2026-12-13T00:00:00Z
total_decisions: 11
---

# Decision Index

The architecture decisions taken before Construction began. Each has its own file in
`docs/adr/` with the context, the alternatives that were rejected, and the consequences. New
decisions taken during a Construction bolt are appended here, newest first.

**For agents**: before implementing anything, scan the "Read when" fields for a decision that
constrains your approach, and read the full ADR. The five below are the ones that shape how
every slice is built.

---

## Decisions

### ADR-0011: A conflict is a conflict and a fault is a fault
- **Status**: accepted
- **Date**: 2026-12-13
- **Path**: `docs/adr/0011-a-conflict-is-a-conflict-and-a-fault-is-a-fault.md`
- **Summary**: A unique-index violation is a `409`; **every other** database failure is a `500`
  with the internal body. The distinction is made by the existing `IUniqueViolationDetector`
  seam, not by inspecting exception numbers inline — so it stays correct across providers and
  stays proven by the trip-replay and rule-clash tests. `409` is the one code that asks the
  client to act differently, so telling a client to reload when the database is down sends
  the operator after a phantom concurrency problem. The error body's content type is
  `application/json`, not `application/problem+json` — the body is the `{errors: [...]}`
  shape, not a problem document. The documented status code set is `400`, `401`, `403`, `404`,
  `409`, `422` and `500`.
- **Read when**: changing the error handler, the status codes, the unique-violation
  detection, the error body's content type, or any endpoint that can write and fail.

### ADR-0010: The dry run is a mode on the run route, and it gets its own status vocabulary
- **Status**: accepted
- **Date**: 2026-12-13
- **Path**: `docs/adr/0010-the-dry-run-is-a-mode-on-the-run-route.md`
- **Summary**: The dry run is a `mode` query parameter on the existing run route
  (`POST /api/v1/letter-rules/{ruleId:int}/run?mode=dry`, default `live`, unknown value → `422`),
  not a separate path — so the preview and the real run are one implementation and cannot drift.
  A dry run writes **no** letter row and moves **no** cool-down window, but it **does** read the
  cool-down and report what a live run would suppress. Its letters carry a separate vocabulary —
  `wouldSend` and `wouldSuppress` — because no letter row exists and `sent` would be a lie. The
  dry run's text is returned; the log carries none, because a log is read over a shoulder.
- **Read when**: implementing or changing the rule run, the dry-run mode, the cool-down's
  behaviour under a preview, the letter log, or the `RuleRuns` trace.

### ADR-0009: The cool-down is measured from the last successful send
- **Status**: accepted
- **Date**: 2026-12-13
- **Path**: `docs/adr/0009-measure-the-cool-down-from-the-last-successful-send.md`
- **Summary**: The cool-down window opens only when the transport confirms a delivery. A letter's
  send time is set only on success, and the cool-down query reads **only the successful sends** —
  so a failed send consumes nothing, and a mail outage costs a warning letter's timeliness
  rather than its existence. Measuring from the attempt, or from the hand-over to the transport,
  would consume the window for every driver in the company during an outage, and nothing would
  look wrong: the letters would exist, marked sent, and none of them would have arrived.
- **Read when**: implementing or changing letter dispatch, the cool-down check, the letter's
  status, the delivery-attempt history, or the `Letters` indexes.

### ADR-0008: One active rule per company and trigger, enforced by a filtered unique index
- **Status**: accepted
- **Date**: 2026-12-13
- **Path**: `docs/adr/0008-one-active-rule-per-company-and-trigger.md`
- **Summary**: The clash key is `(ClientCompanyId, TriggerType)` — the threshold is **not** part
  of it, so changing a threshold means activating a replacement, which retires the previous
  rule in the same transaction with a retirement date. The guarantee is a filtered unique index
  over the active rows, not an application check, because an application check has a race window
  between the check and the write. `PROJECT.md` D2 was corrected: it had carried the threshold in
  the key, which contradicted story 015 and would have let two rules for one trigger both stay
  active.
- **Read when**: implementing or changing rule creation, activation or the rule evaluator,
  adding a trigger type, or touching the `LetterRules` indexes.

### ADR-0007: Template rendering without an interpreter
- **Status**: accepted
- **Date**: 2026-12-13
- **Path**: `docs/adr/0007-template-rendering-without-an-interpreter.md`
- **Summary**: A letter template is rendered by a literal scan for `{{name}}` — no templating
  engine, no `string.Format`, no Razor, no regular expression, no expression parser. There is
  no interpreter in the path, so there is nothing for stored text to escape into: `{{7*7}}`
  renders as `{{7*7}}` because the renderer has no arithmetic, not because a blocklist caught
  it. The caller supplies the known placeholder names separately from the values, so a known
  name with no value renders as an empty string while an unknown name is left as written.
- **Read when**: implementing or changing the renderer, adding a placeholder, or deciding
  whether a template feature can be supported.

### ADR-0006: Idempotency by a unique index, with insert-then-catch
- **Status**: accepted
- **Date**: 2026-12-13
- **Path**: `docs/adr/0006-idempotency-by-unique-index-with-insert-then-catch.md`
- **Summary**: A retry never creates a second trip because the uniqueness lives in a database
  index on `(ClientCompanyId, IdempotencyKey)`, and the insert itself is the test — the
  application catches the unique violation and returns the original trip with `200`. The failed
  entity is detached, so the replay works inside the request that produced it.
- **Read when**: implementing or changing trip creation, adding an idempotent endpoint, or
  touching the `Trips` unique index.

### ADR-0005: Tenant isolation by a `ClientCompanyId` column
- **Status**: accepted
- **Date**: 2026-12-11
- **Path**: `docs/adr/0005-tenant-scoped-rows.md`
- **Summary**: Every tenant-owned table carries a `ClientCompanyId`, and the scope is applied in
  the data-access layer rather than per endpoint, so a forgotten filter becomes a type error
  rather than a leak.
- **Read when**: writing any query, repository method, endpoint that reads or writes records, or
  test that involves two client companies.

### ADR-0004: One API project, two test projects
- **Status**: accepted
- **Date**: 2026-12-11
- **Path**: `docs/adr/0004-single-api-project.md`
- **Summary**: A single deployable API project keeps a vertical slice a single focused change;
  unit and API tests sit in their own projects, as the module rules require.
- **Read when**: adding a file to the solution, deciding where a new test belongs, or splitting
  a class across projects.

### ADR-0003: ASP.NET Core Identity with JWT bearer tokens
- **Status**: accepted
- **Date**: 2026-12-11
- **Path**: `docs/adr/0003-identity-and-jwt.md`
- **Summary**: Identity handles password hashing and roles on the same EF Core model, and JWT
  bearer suits the mobile surface, where a phone holds a token and attaches it per request.
- **Read when**: adding an endpoint that needs authentication, adding a role, or changing how a
  token is issued or validated.

### ADR-0002: SQL Server with EF Core
- **Status**: accepted
- **Date**: 2026-12-11
- **Path**: `docs/adr/0002-sql-server-with-ef-core.md`
- **Summary**: The domain is relational, and SQL Server gives first-class date typing and
  filtered unique indexes, which is how the idempotency key and the one-active-rule-per-trigger
  rule are enforced by the database.
- **Read when**: writing a migration, adding a unique constraint, storing a date or a
  timestamp, or choosing how a rule is enforced.

### ADR-0001: .NET 10 minimal API
- **Status**: accepted
- **Date**: 2026-12-11
- **Path**: `docs/adr/0001-dotnet-minimal-api.md`
- **Summary**: Minimal API maps endpoints to resources with the fewest layers and produces the
  OpenAPI document directly through Swashbuckle, so the committed contract cannot drift from the
  code.
- **Read when**: adding an endpoint, changing the request or response shape, or regenerating
  the OpenAPI document.
