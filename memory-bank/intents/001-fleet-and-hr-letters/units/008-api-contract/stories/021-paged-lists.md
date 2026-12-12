---
id: 021-paged-lists
unit: 008-api-contract
intent: 001-fleet-and-hr-letters
status: complete
priority: must
created: '2026-12-11T00:00:00Z'
assigned_bolt: 008-api-contract
implemented: true
---

# Story: 021-paged-lists

## User Story

**As a** user
**I want** lists paged, sortable and filterable
**So that** a large collection stays usable

## Acceptance Criteria

- [ ] **AC21.1** — Given a list that can grow, when I request a page of it, then the response is paged and says the total.
- [ ] **AC21.2** — Given a list, when I ask for a sort order, then the results come back in that order.
- [ ] **AC21.3** — Given a list, when I ask to filter it, then only the matching records come back.

## Technical Notes

- There is **no endpoint that returns an unbounded collection**. A default page size applies
  when the caller does not give one.
- Paging, sorting and filtering are implemented **once**, in a shared query helper. There is
  one list shape in the system, so a handler that returns the wrong type does not compile.
- **Sorting is allow-listed.** Each endpoint declares its sortable columns; an unknown sort
  field is a `422` naming it — not a silent no-op, and not a query against an arbitrary
  column. The same argument applies to filters.
- Paging is applied in the **database**, not in memory. The response carries the page, the
  page size, the total count and the total page count.
- **Filtering never widens the tenant scope.** The scope is applied in the data-access layer
  and a filter cannot remove it.
- The endpoints in scope: trucks, truck documents, drivers, trips, letter templates, letter
  rules, letters, and the letter log.

## Dependencies

### Requires
- 001-access-and-tenancy (the tenant scope the lists are filtered by)
- 002-fleet-documents-and-expiry, 003-trips, 004-letter-templates, 005-letter-rules,
  006-letter-dispatch, 007-dry-run-and-log (the lists this story audits)

### Enables
- 022-error-contract (Errors are typed and name the bad fields)
- 023-openapi-current (The OpenAPI document matches the code)

## Edge Cases

| Scenario | Expected Behavior |
|----------|-------------------|
| No page parameters | The default page size applies |
| Page beyond the last page | An empty page with the correct total |
| Unknown sort field | `422`, naming the field |
| Unknown filter | `422`, naming the filter |
| A filter that would cross the tenant boundary | The scope still holds — the other company's rows never appear |
| A large result set | The total is counted in the database, and the page is small |

## Out of Scope

- Cursor pagination
- Full-text search
- The error body shape in detail — story 022
