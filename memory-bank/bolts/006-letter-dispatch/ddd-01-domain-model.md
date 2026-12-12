---
bolt: 006-letter-dispatch
stage: model
stage_number: 1
created: '2026-12-13T00:00:00Z'
---

# Bolt 006 — Letter Dispatch: Domain Model

## The problem this bolt solves

The rule bolt made HR's policy into validated data. This bolt makes that data *do something*:
match the drivers, render the letters, suppress the ones that are inside their cool-down, send
the rest, and retry a send that fails.

Every one of those five steps is a way to get the **wrong number of letters** into the world.
One too many and HR is chasing drivers who have already been warned; one too few and a driver
drives on a truck whose licence expired last week. The second one is the failure that ends a
client relationship.

## The entities

### `Letter`

One letter, addressed to one driver, produced by one rule run.

| Attribute | Type | Notes |
|---|---|---|
| `Id` | `int` | |
| `ClientCompanyId` | `int` | The tenant. Every letter belongs to exactly one company. |
| `DriverId` | `int` | Who the letter is for. |
| `RuleId` | `int` | Which rule produced it. |
| `TemplateId` | `int` | Which template it was rendered from. |
| `Language` | `PreferredLanguage` | The language it was rendered in — the **driver's**, never the caller's. |
| `Subject` | `string` | The rendered subject. The text that was sent. |
| `Body` | `string` | The rendered body. |
| `Status` | `LetterStatus` | See the state machine below. |
| `SuppressionReason` | `string?` | Why the letter was not sent, when it was suppressed. |
| `SentAtUtc` | `DateTime?` | Set **only** on a successful send. This is what the cool-down measures from. |
| `CreatedAtUtc` | `DateTime` | When the run produced it. |

Two decisions are load-bearing here.

**The letter stores the rendered text, not a reference to the template.** A template can be
edited tomorrow; the letter that was sent yesterday must still say what was sent. The letter log
in unit 007 reads this row, and a log that re-renders would show a letter nobody received.

**`SentAtUtc` is null until the send succeeds.** The naive implementation sets it when the
letter is handed to the transport. A mail outage then means every driver silently loses their
warning letter for thirty days, and nobody notices — because the letters look like they were
sent. The null is the whole point: the cool-down measures from a *success*, and a success is
something the transport confirmed.

### `LetterDeliveryAttempt`

One attempt to deliver one letter. A letter has many.

| Attribute | Type | Notes |
|---|---|---|
| `Id` | `int` | |
| `LetterId` | `int` | The letter this attempt belongs to. |
| `AttemptNumber` | `int` | 1, 2, 3. |
| `StartedAtUtc` | `DateTime` | |
| `CompletedAtUtc` | `DateTime?` | Null while the attempt is in flight. |
| `Outcome` | `DeliveryOutcome` | `Succeeded`, `Failed`, `Suppressed`. |
| `ErrorMessage` | `string?` | Why it failed. Never carries personal data. |

The attempt row is not a nicety. A letter that failed twice and succeeded on the third has three
attempt rows and **one** successful send date. The history survives the retry; that is the
difference between "we tried three times" and "we tried once and it worked".

An attempt row is written *before* the transport is called and updated afterwards, so an
attempt that crashes the process is still visible as a started-but-not-completed attempt.

## The state machines

### Letter

```
                    ┌──────────────────────────────┐
                    │                              │
      run ──► Pending ──► Suppressed               │
                    │                              │
                    ▼                              │
                 Sending ──► Sent                  │
                    │                              │
                    ▼                              │
                  Failed                          │
                    │                              │
                    ▼                              │
                 (retry) ──► Sending              │
                    │                              │
                    ▼                              │
                  Failed (attempts exhausted) ────┘
```

- **Pending** — the letter exists and has not been handed to the transport.
- **Sending** — an attempt is in flight.
- **Sent** — the transport confirmed. `SentAtUtc` is set. This is the only state the cool-down
  reads.
- **Suppressed** — the cool-down said no. The letter is recorded and never sent.
- **Failed** — every attempt failed. The letter is recorded, and the cool-down is untouched.

### Attempt

```
   start ──► InFlight ──► Succeeded
                   │
                   └──────► Failed
```

`Suppressed` is not an attempt. A suppressed letter was never handed to the transport, so
recording an attempt for it would be a lie about what the transport was asked to do.

## The cool-down

### The key

**(client company, driver, rule, template, language)**

Five parts, and each is there for a reason:

| Part | Why it is in the key |
|---|---|
| Client company | Two companies may share a driver id. Without the company, company B's letter would consume company A's window. |
| Driver | The obvious one. |
| Rule | A driver with two active rules gets two different letters, and each has its own window. |
| Template | A different template is a different letter. AC17.4. |
| Language | A Bangla letter does not consume the English window. AC17.5. |

The last two are the real trade-offs. A driver who switches from English to Bangla gets the
Bangla letter immediately, rather than going silent for a month. The alternative — one window per
driver per rule — means a driver who changes language stops hearing from HR. The first behaviour
is the more defensible one, and it falls out of the key rather than being a special case.

### The measurement

The window runs from the **last successful send** of the same key, and lasts `CoolDownDays`
days — 30 by default, overridable per rule.

```
lastSuccessfulSend + coolDownDays > now   →  inside the window  →  suppress
lastSuccessfulSend + coolDownDays <= now  →  outside the window →  send
```

Three consequences, and they are the ones the tests must hold:

1. **A rule's cool-down of zero days means every run sends.** The comparison is
   `now < lastSend + 0 days`, which is never true after the send itself.
2. **A failed send consumes nothing.** There is no successful send to measure from, so the
   letter is still due. This is story 018, and it is the same rule seen from the other side.
3. **A suppressed letter does not consume anything either.** The window measures sends, not
   decisions.

### The default

30 days. Where it lives is a decision the bolt makes: the rule carries `CoolDownDays`, and
**the default is applied when the rule is created**, not at send time. A rule that says "0" and a
rule that says nothing are different rules, and they are both visible in the rule table. AC17.2
says "30 days by default, overridable per rule", and a default applied at the boundary is a
default that can be seen.

## The evaluator

### The rule

The evaluator reads **rows** and never evaluates stored text. The rule's condition object is a
whitelisted set of structured fields, compared with `>=` and `<=`. There is no expression
parser, no condition compiler, and no interpreter — the same discipline the template bolt
established for text.

### The trigger

Six triggers, each paired with a document type:

| Trigger | Document type | Matches when |
|---|---|---|
| `licenceExpiring` | licence | the licence expires within `thresholdDays` |
| `licenceExpired` | licence | the licence has expired |
| `registrationExpiring` | registration | the registration expires within `thresholdDays` |
| `registrationExpired` | registration | the registration has expired |
| `insuranceExpiring` | insurance | the insurance expires within `thresholdDays` |
| `insuranceExpired` | insurance | the insurance has expired |

### The match

A driver matches when:

1. the driver is **active** — an inactive driver is not chased;
2. the driver has a **truck** — a letter needs a document to be about;
3. the truck has an **active** document of the trigger's type;
4. that document's expiry matches the trigger: expired is *before* today in Dhaka time;
   expiring is *within* `thresholdDays` of today, inclusive;
5. the rule's **condition** holds — the `documentType`, `truckId` and `driverId` keys, if
   present.

The expiry comparison is the one from the fleet bolt, unchanged: `expiry_date < dhakaToday`
for expired, and `expiry_date <= dhakaToday + thresholdDays` for expiring. Both boundaries are
inclusive, and the date is a Dhaka date.

### The condition

The condition object is compared, not interpreted:

| Key | Type | Comparison |
|---|---|---|
| `documentType` | text | the document's type name must equal it |
| `truckId` | number | the truck's id must equal it |
| `driverId` | number | the driver's id must equal it |

An absent key means "no restriction on this dimension". An empty object matches on the trigger
alone, which is the common case.

## The language

The driver's `PreferredLanguage` decides. Never the caller's, never the request's, never a
default that guesses. The rule is the same for every driver, and the letter is each driver's
own.

The renderer takes the language and picks the template's English or Bangla text. The template is
validated at activation to carry both languages, so the renderer never has to guess.

## The transport

### The seam

```csharp
public interface IMailer
{
    Task<MailResult> SendAsync(MailMessage message, CancellationToken cancellationToken);
}
```

`MailResult` is a success or a failure with a message. The transport is an interface so the
system runs and is testable with no external service, and so a test can substitute one that
fails on demand.

The console transport is the development default. It writes the letter to the console — and it
writes **nothing personal**: the letter id, the template name and the outcome, never the driver's
name, the phone number, the subject or the body. The console is not a log sink; it is a
development convenience, and a developer who pastes a console into a ticket should not paste a
driver's name into it.

### The retry

In-process, exponential backoff, capped at a small number of attempts. Three attempts, with the
delay between them doubling.

The backoff **does not hold a database transaction open**. A transaction held across a sleep is
a transaction held across a slow external call, which is how a pool runs out. Each attempt is
its own short write.

A transport that **throws** rather than returning a failure is caught and recorded as a failed
attempt, not a crash. The transport is outside the application's control, and an exception
from it is a failed send.

A send that fails every attempt is recorded as `failed`, not left `pending`. A letter stuck in
`pending` forever is a letter nobody can explain.

## The domain services

### `RuleEvaluator`

Pure. Takes the rule, the drivers, the trucks, the documents and the Dhaka date; returns the
matching drivers. No database, no clock — the date is passed in. That is what lets the domain
test project cover the matching rules without a fixture, exactly as the expiry policy is
tested.

### `CoolDownGuard`

Pure. Takes the key, the cool-down days, the last successful send and the current instant;
answers "send or suppress, and why". No database.

### `LetterDispatcher`

Orchestrates. Reads the rule, calls the evaluator, checks the cool-down per matched driver,
renders, hands to the transport, records the attempt, and retries. This is where the
transaction lives, because a transaction is the application's unit of work rather than the
entity's.

## The domain rules

| # | Rule |
|---|---|
| R1 | A letter belongs to exactly one client company, and every read and write is scoped to it. |
| R2 | A letter records the company, the driver, the rule, the template, the language and the send time. |
| R3 | The language of a letter is the driver's own `PreferredLanguage`. |
| R4 | A letter stores the rendered text that was sent, not a reference that could be re-rendered later. |
| R5 | The evaluator reads rows and compares values. It never parses or evaluates stored text. |
| R6 | A driver with no matching document is not sent a letter, and the run is not an error. |
| R7 | The cool-down key is (company, driver, rule, template, language). |
| R8 | The cool-down is measured from the last **successful** send. |
| R9 | A failed send does not consume the cool-down. |
| R10 | A suppressed letter does not consume the cool-down. |
| R11 | A suppressed letter is recorded with its reason, never silently dropped. |
| R12 | A letter inside its cool-down is not sent. |
| R13 | The default cool-down is 30 days, and the rule's own cool-down overrides it. |
| R14 | A letter outside its cool-down is sent again. |
| R15 | Every delivery attempt is recorded as its own row, with its outcome. |
| R16 | A failed send is retried with backoff, up to a capped number of attempts. |
| R17 | A send that fails every attempt is recorded as failed, never left pending. |
| R18 | A transport that throws is a failed attempt, not a crash. |
| R19 | The backoff between attempts does not hold a transaction open. |
| R20 | No log carries a driver's name, a phone number, a letter subject or a letter body. |

## The aggregate

`Letter` is the aggregate root. `LetterDeliveryAttempt` is its child — it has no meaning
without its letter, and it is reached only through it.

`LetterRule` is **not** part of this aggregate. The rule is separate, owned by HR, and a letter
holds a reference to the rule that produced it. The rule can be retired and a new one activated
without touching the letters that were sent under the old one — and it must be, because the
letters are the evidence of what HR told each driver at the time.

## The repositories

```csharp
public interface ILetterRepository
{
    Task<Letter?> GetAsync(TenantScope scope, int letterId, CancellationToken ct);
    Task AddAsync(Letter letter, CancellationToken ct);
    Task AddAttemptAsync(LetterDeliveryAttempt attempt, CancellationToken ct);
    Task<DateTime?> LastSuccessfulSendAsync(CoolDownKey key, CancellationToken ct);
    Task<IReadOnlyList<Letter>> ListAsync(TenantScope scope, CancellationToken ct);
}
```

`LastSuccessfulSendAsync` is the one that matters. It is a single indexed query over the
successful sends of the key, and it is the only place the cool-down touches the database. One
query per matched driver — not one per driver per candidate letter.

## Ubiquitous language

| Term | Meaning |
|---|---|
| **Run** | The execution of one rule against the fleet, producing letters. |
| **Match** | A driver the rule applies to. |
| **Letter** | One rendered warning, addressed to one driver. |
| **Attempt** | One try to deliver one letter. |
| **Cool-down** | The window after a successful send during which the same letter is not due. |
| **Suppression** | A letter that was due but not sent, because it was inside its cool-down. |
| **Sent** | The transport confirmed. The only state the cool-down reads. |
| **Failed** | Every attempt failed. The letter is recorded and the cool-down is untouched. |
| **Transport** | Whatever actually delivers the letter. `IMailer` in the application, the console in development. |

## The questions this model settles

| Question | Answer | Why |
|---|---|---|
| Does the letter store the text or the template id? | The text. | A template can be edited tomorrow; the letter must still say what was sent. |
| Is the cool-down measured from the send or from the attempt? | From the **successful send**. | A mail outage must not burn the window for every driver in the company. |
| Is the language in the cool-down key? | Yes. | A driver who switches language gets the new letter immediately. AC17.5. |
| Is the default cool-down applied at send time or at rule creation? | At rule creation. | A default that is visible in the rule table is a default HR can see and change. |
| Is a suppressed letter a row or a gap? | A row. | HR asking "why did driver X not get the letter?" needs an answer, and the answer is a row. |
| Is the retry in-process or on a queue? | In-process. | The brief does not ask for a queue, and a background worker is a different design with a different operational story. |
| Does the transport get the driver's phone number? | Yes — it has to, to deliver. But it never reaches a log. | The letter cannot be delivered without an address. |
| What is a match? | An active driver with a truck and an active document of the trigger's type that meets the expiry test and the condition. | A letter needs something to be about. |

## What this bolt does not decide

- **The dry run** — unit 007. It is this same pipeline, stopping before the transport.
- **The letter log** — unit 007. It reads the rows this bolt writes.
- **Paging, sorting and filtering** — unit 008. The list endpoint here is unpaged.
- **SMTP** — the transport is an interface. The console is the default; a real transport is a
  registration away.
