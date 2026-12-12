# Entity relationship diagram — Fleet and HR Letters

BMAD agent: Winston, the System Architect

Every tenant-owned table carries `ClientCompanyId`. The unique indexes below are enforced by the
database, not by application code — see `docs/adr/0002-sql-server-with-ef-core.md` and
`docs/adr/0005-tenant-scoped-rows.md`.

```mermaid
erDiagram
    CLIENT_COMPANY ||--o{ DRIVER : employs
    CLIENT_COMPANY ||--o{ TRUCK : operates
    CLIENT_COMPANY ||--o{ TRIP : "owns records for"
    CLIENT_COMPANY ||--o{ LETTER_RULE : configures
    CLIENT_COMPANY ||--o{ LETTER : "owns records for"

    ASPNET_USER ||--o| DRIVER : "may be"
    ASPNET_USER ||--o{ ASPNET_USER_ROLE : has
    ASPNET_ROLE ||--o{ ASPNET_USER_ROLE : grants

    TRUCK ||--o{ TRUCK_DOCUMENT : carries
    TRUCK ||--o{ TRIP : assigned_to
    DRIVER ||--o{ TRIP : drives

    LETTER_RULE }o--|| LETTER_TEMPLATE : uses
    LETTER_TEMPLATE ||--o{ LETTER : renders

    DRIVER ||--o{ LETTER : "receives"
    TRIP ||--o{ LETTER : "may trigger"

    CLIENT_COMPANY {
        int Id PK
        string Name
        string NameBn
        datetime CreatedAtUtc
    }

    ASPNET_USER {
        int Id PK
        string UserName
        string PasswordHash
        int ClientCompanyId FK
        bool IsActive
    }

    ASPNET_ROLE {
        int Id PK
        string Name
    }

    ASPNET_USER_ROLE {
        int UserId FK
        int RoleId FK
    }

    DRIVER {
        int Id PK
        int ClientCompanyId FK
        int UserId FK "nullable"
        string Name
        string NameBn
        string Phone
        string PreferredLanguage
        int? TruckId FK "nullable"
    }

    TRUCK {
        int Id PK
        int ClientCompanyId FK
        string PlateNumber
        string PlateNumberBn
        string Model
    }

    TRUCK_DOCUMENT {
        int Id PK
        int ClientCompanyId FK
        int TruckId FK
        string DocumentType "licence | registration | insurance"
        string Number
        date ExpiryDate "civil date in Asia/Dhaka"
        string IssuedBy
    }

    TRIP {
        int Id PK
        int ClientCompanyId FK
        int TruckId FK
        int DriverId FK
        string IdempotencyKey "unique per company"
        string Status "assigned | started | completed"
        string Origin
        string Destination
        datetime CreatedAtUtc
        datetime StartedAtUtc "nullable"
    }

    LETTER_TEMPLATE {
        int Id PK
        int ClientCompanyId FK
        string TemplateKey
        string Name
        string Subject
        string BodyText "plain text - never executed"
        string SubjectBn
        string BodyTextBn
        bool IsActive
    }

    LETTER_RULE {
        int Id PK
        int ClientCompanyId FK
        int LetterTemplateId FK
        string TriggerType
        int? ThresholdDays
        string ConditionKey "whitelisted"
        string ConditionValue
        int CoolDownDays "default 30"
        string Severity
        bool IsActive "one active per trigger per company"
        bool IsDraft
    }

    LETTER {
        int Id PK
        int ClientCompanyId FK
        int DriverId FK
        int LetterRuleId FK "nullable - manual letters"
        int LetterTemplateId FK
        string Language "en | bn"
        string Subject
        string BodyText
        string Status "sent | suppressed | failed | dry_run"
        string SuppressionReason "nullable"
        datetime SentAtUtc "nullable"
        int AttemptCount
    }

    LETTER_DELIVERY_ATTEMPT {
        int Id PK
        int LetterId FK
        int AttemptNumber
        bool Succeeded
        string FailureReason "nullable"
        datetime AttemptedAtUtc
    }
```

## Constraints the database enforces

| Constraint | Where | Why |
|---|---|---|
| `IdempotencyKey` unique per company | `TRIP` | A retry must never create a second trip (R2) |
| One active rule per trigger per company | filtered unique index on `LETTER_RULE` | Two rules must not clash (D2) |
| `ExpiryDate` is a `date`, not a `datetime` | `TRUCK_DOCUMENT` | Expiry is a civil day in Dhaka (D1) |
| `ClientCompanyId` required on every tenant table | all | Isolation cannot be optional (R3) |
| `Letter` unique on (driver, rule, template, language, cooldown window) | `LETTER` | "The same letter" must be decidable by the database (D3) |

## Notes

- `DRIVER.UserId` is nullable: a driver may exist in the fleet records without a login.
- `LETTER.Delivery` attempts are recorded separately so a retry history survives, and so a failed
  attempt does not consume the cool-down (D3).
- `LETTER.Status` covers `dry_run`, so a dry run leaves an auditable trace that nothing was sent.
