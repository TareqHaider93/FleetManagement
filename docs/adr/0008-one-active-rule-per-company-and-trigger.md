# ADR 0008 — One active rule per company and trigger, enforced by a filtered unique index

**Status:** Accepted

## Context

HR's warning policy is **data**: a rule is a row the system reads, not code the system runs.
That is what makes "HR can change the policy without a release" true. But a policy expressed as
data has an obvious failure mode — two rules for the same thing, both switched on, both sending
letters. The driver receives "your licence expires on the 20th" and "your licence expires in 30
days" in the same week, and neither letter can explain the other.

The brief names this as one of the three decisions the learner must make: *"how a rule is
written, validated and kept from clashing with another"*.

Two questions have to be settled together:

1. **What is the clash key?** Is a clash "same company, same trigger" — or is it "same company,
   same trigger, same threshold"?
2. **Which layer refuses the clash?** An application check, or the database?

The second question has a settled answer already: ADR-0006 established that uniqueness in this
system is enforced by a unique index, because an application check has a race window between
the check and the write. Two activation requests arriving at the same instant both read "no
active rule for this trigger" and both activate. The index has no such window — the insert is
the test and the database decides.

The first question was open, and `PROJECT.md` D2 had it wrong.

## Options considered

### A. One active rule per (company, trigger)

The clash key is the company and the trigger. A company holds exactly one active
`licenceExpiring` rule, whatever its threshold.

**For:** it is what the domain says. The trigger names *what* is being warned about; the
threshold, severity and cool-down are *how* that warning is tuned. A company that wants to warn
at 30 days and also at 45 days has two policies for one thing, and the driver cannot tell
which one is the real one.

**For:** the threshold becomes a *change* rather than an addition. HR adjusts the policy by
creating a draft and activating it, and the old rule is retired with its date. The rule table
then records the whole history of the policy — "we warned at 60 days until the 3rd, at 30 days
since" — which is exactly what an HR officer is asked for when a driver disputes a letter.

**For:** the evaluator reads one rule per trigger per company. One query, one row, no ambiguity
about which rule applies.

**Against:** a company that genuinely wants two different warning cadences for one document
type cannot have them. It must fold them into one rule, which means the condition object has
to carry the distinction.

### B. One active rule per (company, trigger, threshold)

The threshold is part of the key, so "warn at 30 days" and "warn at 45 days" can both be active
for one company and one trigger.

**For:** it allows two cadences at once. A company might want a gentle nudge at 45 days and an
urgent one at 7 days, and both are legitimately different letters.

**Against:** it makes the clash almost never happen, which defeats the point of the
guarantee. Two rules for the same trigger would only clash if they also happened to share a
threshold — so the guarantee would fire rarely, and the common case (HR activates a new rule
with a slightly different threshold) would leave **both** active and both sending. The
"exactly one active rule" property would hold only by accident.

**Against:** it directly contradicts story 015, whose AC15.1 says *"only one active rule per
company and trigger"*, and the unit brief, which says the same. `PROJECT.md` D2 carried the
threshold in the key; the stories do not. The stories are the requirements source, and the
brief itself does not state the key at all — it asks the learner to decide it.

**Against:** with two active rules for one trigger, the cool-down in D3 becomes ambiguous.
"Same letter" is keyed on `(company, driver, rule_id, template_id, language)`, so two rules
for one trigger would each consume their own cool-down and a driver could receive both. The
suppression rule stops being a guarantee and becomes a race between two rules.

### C. No uniqueness at all — the last activated rule wins

The evaluator reads the most recently activated active rule for a trigger.

**For:** the simplest code. No index, no transaction, no conflict handling.

**Against:** "the most recently activated" is not a rule the database can enforce, so two
concurrent activations produce two rows and the reader picks one arbitrarily. The state "two
active rules for one trigger" becomes reachable, which is the state the whole mechanism exists
to prevent.

**Against:** it makes the outcome depend on which request finished last, which is not
something an HR officer can reason about.

### D. One active rule per company, whatever the trigger

The clash key is the company alone.

**For:** the simplest possible reading of "one policy at a time".

**Against:** it forbids a company from having a licence warning and an insurance warning at
once. Those are different warnings about different documents, and the brief's six trigger
types all exist to be used together. A company with all six triggers would need six rules, so
this option makes the system unusable for its main case.

## Decision

**A: one active rule per (company, trigger), enforced by a filtered unique index.**

```sql
CREATE UNIQUE INDEX UX_LetterRules_Active_Company_Trigger
    ON LetterRules (ClientCompanyId, TriggerType)
    WHERE Status = 1;
```

The threshold is **not** part of the key. Changing the threshold is a policy change, and a
policy change is made by activating a replacement — which retires the previous rule, in the
same transaction, with a retirement date.

Three consequences follow from that choice, and they are the reason it is the right one:

**The threshold becomes a version, not a dimension.** Two rules for one trigger differ only by
the threshold, and only one of them is active. The other is retired. The rule table is
therefore a history of the policy rather than a set of concurrent policies, and "what did we
warn at last month" is answerable.

**The evaluator reads exactly one rule.** One indexed query, one row, no rule-selection
ambiguity. This is the query the brief's "one letter per cool-down" depends on: if two rules
could both be active, each would consume its own cool-down and the guarantee would evaporate.

**The clash is a real, common event.** "HR activates a new rule for a trigger" is the ordinary
way the policy changes, so the guarantee fires on the ordinary path — which is what makes it
worth having. Under option B the guarantee would almost never fire.

`PROJECT.md` D2 was corrected to match. It had read
`(client_company_id, trigger_type, threshold_days)`.

### The filter is on the ordinal, not the name

The filter is `Status = 1`, because the column holds the ordinal of `active`. Writing the name
in the filter would mean the filter and the column disagreeing, and the index would silently
match nothing.

### The company's place in the key

`ClientCompanyId` is part of the key, so two companies can each hold an active rule for the
same trigger. That is the per-company scoping working as intended — the same trigger means
different things to different clients, because their fleets and their policies differ — and it
falls out of the key rather than needing a rule about it.

### Activation retires, in one transaction

Activating a draft retires the previous active rule for the same trigger and activates the new
one, in one transaction. A half-done activation is not a state the system can be in.

The filtered index is the **safety net**, not the primary mechanism. The primary mechanism is
the transaction that retires first and activates second. The index catches the case where two
activations arrive at the same instant and both retire before either activates: the second
insert violates the index, the transaction rolls back, and the endpoint answers `409`.

The same `IUniqueViolationDetector` seam from ADR-0006 does the detection, so the application
still knows only one provider's error numbers.

## Consequences

### Positive

- The guarantee is structural. Two active rules for one company and one trigger are not a
  state the database can be in, whatever the application does.
- The evaluator's lookup is unambiguous, so the cool-down means what D3 says it means.
- The policy history is preserved. A retired rule keeps its row and its retirement date.
- The per-company scoping is automatic — it is the key, not a rule about the key.
- The refusal is a `409`, which is the right answer for "somebody else got there first".

### Negative

- A company cannot run two warning cadences for the same trigger at the same time. It must fold
  them into one rule, and the condition object carries the distinction.
- The activation has to be a transaction, and it has to retire before it activates. A failure
  part-way leaves the old rule active rather than none — which is the right failure, but it is
  a failure to handle rather than one to ignore.
- The index's filter is a string in the configuration. If the ordinal of `active` ever changed,
  the filter would have to change with it, and a filter that matched nothing would let the
  clash through silently. The mitigation is the API test that activates two rules for one
  trigger and asserts exactly one active.

### Risks

- **The index is missing from the schema.** The guarantee would be nothing, and no application
  code would notice. The mitigation is the migration, which creates the index, and the API test
  that asserts the second activation is refused.
- **The filter matches nothing.** A filter written against the wrong ordinal, or against a
  renamed status, would let two active rules coexist while the index reported uniqueness. The
  same API test covers this: it asserts the refusal, not merely the index's existence.
- **The `Status` column is written as an ordinal.** A hand-written insert with the wrong
  ordinal would put a rule in a state nobody expected. The column is mapped to the enumeration,
  so the application cannot write a value outside the set.

## Related

- **Stories**: 013-create-rule, 014-activate-rule, 015-no-rule-clash
- **Standards**: `memory-bank/standards/coding-standards.md` — "Rules are data. No `eval`, no
  expression language; a rule holds a whitelisted condition object, and template text is never
  executed"
- **Previous ADRs**: ADR-0002 (SQL Server with EF Core) — the reason partial unique indexes are
  available and the reason the database is where uniqueness is enforced; ADR-0005 (tenant
  isolation) — the reason the company is part of the key; ADR-0006 (idempotency by unique
  index) — the reason the detection is a seam and the order is insert-then-catch
- **SRS**: §4.8
