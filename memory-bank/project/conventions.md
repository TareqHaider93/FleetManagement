---
created: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

# Conventions

The project-level rules that differ from a stock .NET habit. The coding style itself lives in
`memory-bank/standards/coding-standards.md`; this file holds the rules a reader would get wrong
without being told.

## Time

- Timestamps are stored in **UTC** and converted to `Asia/Dhaka` only for display and comparison.
- **Nothing calls `DateTime.UtcNow` directly.** One injected clock owns UTC storage and the
  Dhaka conversion, so a boundary case is tested at a fixed instant.
- Expiry is **inclusive of the expiry date**: a document whose expiry date is today is valid for
  the whole of that day. It expires from the first instant of the next Dhaka day.
- The expiry date is a civil `date`, not a timestamp.
- The weekend is **Friday and Saturday**; working days are counted excluding them.

## Tenancy

- Every tenant-owned table carries `ClientCompanyId`, and the scope is applied in the
  data-access layer — never per endpoint.
- Cross-tenant and cross-user access returns **`404`, not `403`**, so a response never reveals
  that another company's record exists.
- A driver sees only their own records; a manager sees only their team's.

## Language

- Names, letters and searches work in **Bangla as well as English**, from saving to printing.
- A driver's `PreferredLanguage` decides the language a letter is written in.

## The API

- The public surface is `/api/v1`; the mobile surface is `/api/v1/mobile/v1`. The two versions
  move independently.
- Errors are typed: **422** naming the bad fields, **401**, **403**, **404**, **409**. Never a
  crash or a stack trace.
- Lists that can grow are paged, sortable and filterable.
- The committed OpenAPI document (`docs/api/openapi.yaml`) is generated from the running
  application and regenerated in the same change as any endpoint edit.

## Business rules

- **Idempotency is enforced in the database** — a unique index on
  `(ClientCompanyId, IdempotencyKey)`, not an application check.
- **At most one active letter rule per (client company, trigger type)** — a filtered unique
  index, so two rules cannot clash.
- **Rules are data rows, never code.** No `eval`, no expression language. A rule holds a
  whitelisted condition object; template text is never executed.
- A letter's **cool-down is 30 days**, keyed on (client company, driver, rule, template,
  language), and measured from the last **successful** send — a failed send does not consume the
  window.
- A rule is edited as a **draft**; activation retires the previous active rule of that trigger
  atomically. A draft never sends.

## Working agreements

- Build **vertically**: one user-visible capability end to end — data, service, endpoint, test —
  finished before the next begins.
- **Test first (red → green)**, then the minimum code to pass.
- Comment only *why*.
- Business logic depends on abstractions, not on EF Core or the mail transport, so the rules
  unit-test without a database.
- Commits carry a conventional prefix (`feat:`, `fix:`, `refactor:`, `docs:`, `test:`,
  `chore:`), in small steps, with no AI tool as co-author.

## Where the full rules live

| Rule | Source |
|---|---|
| The module's build, code, test and hand-in rules | `PROJECT.md` §3 |
| The stack decisions and their reasons | `PROJECT.md` §7, `docs/adr/` |
| The vertical slice order and the definition of done | `PROJECT.md` §8.4 |
| The domain decisions D1–D3 and the open decisions O1–O7 | `PROJECT.md` §4 and §6 |
| The business documents the checker reads | `aidlc-docs/` |
| The generated specification | `memory-bank/` |
