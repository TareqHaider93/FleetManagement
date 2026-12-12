# UML diagrams — Fleet and HR Letters

BMAD agent: Winston, the System Architect

The [architecture diagram](architecture.md) says how the pieces fit; the [ERD](erd.md) says how
the tables relate. This file says what the domain **does** — the classes and the rules they
carry, the states a trip and a letter move through, and the order of the calls in the three
flows the brief cares about.

---

## 1. Class diagram — the domain, and the abstractions it depends on

Business logic sits on the left and depends only on the abstractions on the right, so the rules
unit-test without a database or a mail server.

```mermaid
classDiagram
    direction LR

    class ClientCompany {
        +int Id
        +string Name
        +string NameBn
    }

    class Driver {
        +int Id
        +int ClientCompanyId
        +int UserId
        +string Name
        +string NameBn
        +string Phone
        +string PreferredLanguage
        +int TruckId
    }

    class Truck {
        +int Id
        +int ClientCompanyId
        +string PlateNumber
        +string PlateNumberBn
        +string Model
    }

    class TruckDocument {
        +int Id
        +int ClientCompanyId
        +int TruckId
        +DocumentType DocumentType
        +string Number
        +DateOnly ExpiryDate
        +string IssuedBy
        +bool IsExpiredOn(DateOnly dhakaToday) bool
    }

    class Trip {
        +int Id
        +int ClientCompanyId
        +int TruckId
        +int DriverId
        +string IdempotencyKey
        +TripStatus Status
        +string Origin
        +string Destination
        +DateTime CreatedAtUtc
        +DateTime StartedAtUtc
        +DateTime CompletedAtUtc
        +Start(nowUtc) void
        +Complete(nowUtc) void
    }

    class LetterTemplate {
        +int Id
        +int ClientCompanyId
        +string TemplateKey
        +string Subject
        +string BodyText
        +string SubjectBn
        +string BodyTextBn
        +bool IsActive
        +Render(lang, placeholders) RenderedLetter
    }

    class LetterRule {
        +int Id
        +int ClientCompanyId
        +int LetterTemplateId
        +TriggerType TriggerType
        +int ThresholdDays
        +string ConditionKey
        +string ConditionValue
        +int CoolDownDays
        +string Severity
        +bool IsActive
        +bool IsDraft
        +Activate() void
        +Retire() void
        +Validate() ValidationResult
    }

    class Letter {
        +int Id
        +int ClientCompanyId
        +int DriverId
        +int LetterRuleId
        +int LetterTemplateId
        +Language Language
        +string Subject
        +string BodyText
        +LetterStatus Status
        +string SuppressionReason
        +DateTime SentAtUtc
        +int AttemptCount
    }

    class LetterDeliveryAttempt {
        +int Id
        +int LetterId
        +int AttemptNumber
        +bool Succeeded
        +string FailureReason
        +DateTime AttemptedAtUtc
    }

    class IClock {
        <<interface>>
        +DateTime UtcNow
        +TodayInDhaka() DateOnly
    }

    class IRepository {
        <<interface>>
        +GetByIdAsync(id) Task
        +ListAsync() IReadOnlyList
        +AddAsync(entity) Task
    }

    class IMailer {
        <<interface>>
        +SendAsync(message) Task
    }

    class IRuleEvaluator {
        <<interface>>
        +MatchDriversAsync(rule) IReadOnlyList
    }

    class ICoolDownGuard {
        <<interface>>
        +IsSuppressedAsync(rule, driver, lang) bool
    }

    Driver "1" --> "0..1" Truck : assigned to
    Truck "1" *-- "0..*" TruckDocument : carries
    ClientCompany "1" --> "0..*" Truck : operates
    ClientCompany "1" --> "0..*" Driver : employs
    Trip "*" --> "1" Truck : assigned_to
    Trip "*" --> "1" Driver : drives
    LetterRule "*" --> "1" LetterTemplate : uses
    Letter "*" --> "1" LetterTemplate : renders
    Letter "*" --> "0..1" LetterRule : triggered by
    Letter "*" --> "0..*" LetterDeliveryAttempt : attempts

    LetterTemplate ..> IClock : uses
    LetterRule ..> IRuleEvaluator : evaluated by
    Letter ..> ICoolDownGuard : checked against
    Letter ..> IMailer : sent by
    LetterDeliveryAttempt ..> IMailer : records
```

**The three abstractions that keep the rules testable.**

| Abstraction | Why it is an interface, not a class |
|---|---|
| `IClock` | Dhaka-time boundaries must be testable at a fixed instant, so no code calls the system clock directly. A test injects a clock frozen on the expiry date. |
| `IRepository<T>` | Tenant scope is applied inside the data-access layer, so a query that forgot its scope cannot be written outside it. |
| `IMailer` | A console transport in development means the app runs with no external dependency, and a failed send can be simulated to prove the retry path. |

**Enums that appear as types above.**

| Enum | Values |
|---|---|
| `DocumentType` | `licence`, `registration`, `insurance` |
| `TripStatus` | `assigned`, `started`, `completed` |
| `LetterStatus` | `sent`, `suppressed`, `failed`, `dry_run` |
| `Language` | `en`, `bn` |
| `TriggerType` | `licence_expiring`, `licence_expired`, `insurance_expiring`, `insurance_expired`, `registration_expiring`, `registration_expired`, `manual` |

---

## 2. State machines

### 2.1 Trip

A trip is created `assigned` and can only be started when the truck's documents are all valid.
There is no path from `assigned` to `completed` — a trip that never started was never driven.

```mermaid
stateDiagram-v2
    [*] --> assigned : POST /mobile/v1/trips<br/>documents all valid
    [*] --> rejected : a document is expired
    assigned --> started : POST /mobile/v1/trips/{id}/start<br/>documents re-checked at this instant
    started --> completed : trip ends
    rejected --> [*]
    assigned --> [*] : trip cancelled
    started --> [*] : trip abandoned

    note right of assigned
        The expiry check runs twice:
        once when the trip is created,
        once when it is started.
        A document can expire between
        the two, so the start re-checks.
    end note

    note left of rejected
        422 with the expired document
        named — licence, registration
        or insurance.
    end note
```

### 2.2 Letter

The states that matter are the send outcome and the cool-down. A letter is only ever `sent` if a
real delivery attempt succeeded.

```mermaid
stateDiagram-v2
    [*] --> pending : rule matched a driver
    pending --> suppressed : a letter with the same<br/>(company, driver, rule, template, language)<br/>was sent inside the cool-down
    pending --> dryrun : the run was a dry run
    pending --> failed : the mail transport rejected it
    failed --> pending : retry scheduled
    pending --> sent : the transport accepted it
    sent --> [*]
    suppressed --> [*]
    dryrun --> [*]
    failed --> [*] : retries exhausted

    note right of pending
        A dry run renders the letter
        and sends nothing, but still
        leaves an auditable trace.
    end note

    note left of failed
        A failed send does NOT consume
        the cool-down. The window runs
        from the last successful send.
    end note
```

### 2.3 Letter rule

A rule is edited as a draft, validated, and only then activated. Activation retires the previous
active rule of the same trigger in the same transaction.

```mermaid
stateDiagram-v2
    [*] --> draft : POST /letter-rules
    draft --> draft : edited
    draft --> draft : validation failed — stays a draft,<br/>and a draft never sends
    draft --> active : POST /letter-rules/{id}/activate<br/>previous rule of this trigger retired
    active --> retired : a newer rule of this trigger<br/>was activated
    active --> draft : edited — the edit makes it a draft again
    retired --> [*]

    note right of active
        At most one active rule per
        (client company, trigger type).
        The database enforces it with a
        filtered unique index.
    end note
```

---

## 3. Sequence diagrams — the three flows the brief cares about

### 3.1 Signing in, and the tenant scope that follows

This is the flow behind R3 and the module rule that another company's record answers `404`.

```mermaid
sequenceDiagram
    autonumber
    actor C as Client (HR officer)
    participant API as API
    participant ID as ASP.NET Identity
    participant DB as SQL Server
    participant S as TenantScope

    C->>API: POST /api/v1/auth/login {userName, password}
    API->>ID: verify password hash
    ID->>DB: find user by userName
    DB-->>ID: user row + roles + ClientCompanyId
    ID-->>API: authenticated principal
    API->>API: issue JWT with role + client company claims
    API-->>C: 200 {accessToken, expiresAt}

    Note over C,API: Every later call carries the token

    C->>API: GET /api/v1/drivers/42 (Bearer token)
    API->>API: validate token, read claims
    API->>S: resolve the caller's ClientCompanyId
    S->>DB: SELECT … WHERE Id = 42 AND ClientCompanyId = caller
    alt the row is not the caller's company
        DB-->>S: no row
        S-->>API: not found
        API-->>C: 404 — not 403, so the response<br/>does not reveal that the record exists
    else the row belongs to the caller's company
        DB-->>S: the row
        S-->>API: the record
        API-->>C: 200 {driver}
    end
```

### 3.2 Creating a trip from the phone, twice, on a bad signal

This is the flow behind R2 and the idempotency rule. The uniqueness lives in the database, not
in the application, so a retry that races the original still cannot create a second trip.

```mermaid
sequenceDiagram
    autonumber
    actor D as Driver (phone)
    participant API as Mobile API
    participant CLK as IClock
    participant DB as SQL Server
    participant EX as ExpiryPolicy

    D->>API: POST /api/v1/mobile/v1/trips<br/>Idempotency-Key: 6f1b0a2c-…<br/>{truckId, driverId, origin, destination}
    API->>API: validate the body — 422 naming the bad fields
    API->>CLK: TodayInDhaka()
    CLK-->>API: 2026-12-11
    API->>EX: check the truck's documents against that date
    EX-->>API: one document is expired
    API-->>D: 422 {errors: [{field, code, message}]}<br/>naming the expired document

    Note over D,API: The driver renews the document and the phone retries<br/>the same tap — with the SAME Idempotency-Key

    D->>API: POST /api/v1/mobile/v1/trips<br/>Idempotency-Key: 6f1b0a2c-…<br/>(same body, now valid)
    API->>EX: check the documents again
    EX-->>API: all valid
    API->>DB: INSERT trip (ClientCompanyId, IdempotencyKey)
    alt the key was never seen
        DB-->>API: row inserted
        API-->>D: 201 Created {trip}
    else the key was seen — a retry
        DB-->>API: unique index violation
        API->>DB: SELECT by (ClientCompanyId, IdempotencyKey)
        DB-->>API: the original trip
        API-->>D: 200 {the original trip} — never a second 201
    end
```

### 3.3 Sending a warning letter, and the cool-down that stops a duplicate

This is the flow behind R4 and the cool-down decision. The window is measured from the last
**successful** send, so a mail outage cannot silently swallow the next letter for a month.

```mermaid
sequenceDiagram
    autonumber
    actor H as HR officer
    participant API as API
    participant RE as RuleEvaluator
    participant CD as CoolDownGuard
    participant DB as SQL Server
    participant ML as IMailer

    H->>API: POST /api/v1/letter-rules/7/run
    API->>DB: load the rule — must be active, not a draft
    API->>RE: find the drivers the rule matches
    RE->>DB: drivers with an expired licence
    DB-->>RE: 12 drivers
    RE-->>API: 12 drivers

    loop for each matched driver
        API->>CD: is a letter already inside the cool-down?<br/>(company, driver, rule, template, language)
        CD->>DB: the last successful send for that key
        alt a send happened inside 30 days
            DB-->>CD: sent 12 days ago
            CD-->>API: suppressed
            API->>DB: write the letter with status = suppressed<br/>and the reason
        else no recent send
            DB-->>CD: none
            CD-->>API: send
            API->>DB: write the letter with status = pending
            API->>ML: send the letter in the driver's language
            alt the transport accepts it
                ML-->>API: accepted
                API->>DB: status = sent, SentAtUtc = now
            else the transport rejects it
                ML-->>API: failed
                API->>DB: status = failed, AttemptCount = 1<br/>record the delivery attempt
                Note over API,ML: The cool-down is NOT consumed.<br/>A retry is scheduled and the letter<br/>is sent again on the next attempt.
            end
        end
    end

    API-->>H: 200 {sent, suppressed, failed counts}
```

---

## 4. Where these diagrams live in the code

| Diagram | The code it describes |
|---|---|
| Class diagram | `src/api/FleetManagement/Domain/` — the entities, value objects and policies |
| Interfaces | `src/api/FleetManagement/Domain/` — `IClock`, and the abstractions in `Common/` |
| Trip state machine | `src/api/FleetManagement/Trips/` — assignment, start and idempotency |
| Letter state machine | `src/api/FleetManagement/Letters/` — dispatch, suppression, retry |
| Rule state machine | `src/api/FleetManagement/Rules/` — draft, validation, activation |
| Sign-in sequence | `src/api/FleetManagement/Auth/` and `Common/` — the tenant scope |
| Trip sequence | `src/api/FleetManagement/Trips/` — the versioned mobile API |
| Letter sequence | `src/api/FleetManagement/Letters/` and `Rules/` — the rule run |
| ERD | `aidlc-docs/inception/application-design/erd.md` — the tables |
| Architecture | `aidlc-docs/inception/application-design/architecture.md` — the container and layers |
