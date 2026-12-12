using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FleetManagement.Domain.Trips;

namespace FleetManagement.Data.Seed;

/// <summary>
/// The development seed: three client companies, four roles, the users in them, and a handful
/// of trucks whose documents cover the three cases that matter.
/// </summary>
/// <remarks>
/// The seed is idempotent — a row is inserted only when it is not already there, so a restart
/// does not duplicate it. The password is dev-only, documented in the README, and never
/// written to a log.
/// </remarks>
public static class SeedData
{
    /// <summary>The development-only password every seeded user shares.</summary>
    public const string DevelopmentPassword = "Fleet@2026";

    public static readonly ClientCompanySeed[] Companies =
    [
        new(1, "Acme Logistics Ltd", "অ্যাকমি লজিস্টিকস লিঃ"),
        new(2, "Blue Ocean Transport", "ব্লু ওশান ট্রান্সপোর্ট"),
        new(3, "Green Valley Cargo", "গ্রিন ভ্যালি কার্গো")
    ];

    public static readonly UserSeed[] Users =
    [
        new("acme.admin", 1, Auth.Roles.OperationsDirector, "en"),
        new("acme.manager", 1, Auth.Roles.FleetManager, "en"),
        new("acme.hr", 1, Auth.Roles.HrOfficer, "en"),
        new("acme.driver1", 1, Auth.Roles.Driver, "en"),
        new("acme.driver2", 1, Auth.Roles.Driver, "bn"),
        new("blue.admin", 2, Auth.Roles.OperationsDirector, "en"),
        new("blue.driver1", 2, Auth.Roles.Driver, "en"),
        new("green.manager", 3, Auth.Roles.FleetManager, "en"),
        new("green.driver1", 3, Auth.Roles.Driver, "bn")
    ];

    public static readonly TruckSeed[] Trucks =
    [
        // Every document valid. The truck can move.
        new(1, 1, "DHA-11-ACME", "ঢাকা-১১-এসিএমই", "Hino 500"),
        new(2, 1, "DHA-12-ACME", "ঢাকা-১২-এসিএমই", "Isuzu FVR"),
        new(3, 1, "DHA-13-ACME", "ঢাকা-১৩-এসিএমই", "Freightliner M2"),
        new(4, 2, "DHA-21-BLUE", "ঢাকা-২১-ব্লু", "Hino 700"),
        new(5, 3, "DHA-31-GREEN", "ঢাকা-৩১-গ্রিন", "Tata 1613")
    ];

    /// <summary>
    /// The documents of the seeded trucks. The offsets are relative to the seeded day, so the
    /// three cases — valid, expiring and expired — stay true however long after the seed the
    /// database is read.
    /// </summary>
    public static readonly TruckDocumentSeed[] TruckDocuments =
    [
        // Truck 1 — every document valid.
        new(1, DocumentType.Licence, "DL-2026-0001", 400, "Dhaka Metropolitan Police"),
        new(1, DocumentType.Registration, "REG-2026-0001", 400, "BRTA"),
        new(1, DocumentType.Insurance, "INS-2026-0001", 400, "Sadabil Insurance"),

        // Truck 2 — the licence expires today. Still valid for the whole of that day.
        new(2, DocumentType.Licence, "DL-2026-0002", 0, "Dhaka Metropolitan Police"),
        new(2, DocumentType.Registration, "REG-2026-0002", 400, "BRTA"),
        new(2, DocumentType.Insurance, "INS-2026-0002", 400, "Sadabil Insurance"),

        // Truck 3 — the insurance expired yesterday, the licence is valid.
        new(3, DocumentType.Licence, "DL-2026-0003", 400, "Dhaka Metropolitan Police"),
        new(3, DocumentType.Registration, "REG-2026-0003", 400, "BRTA"),
        new(3, DocumentType.Insurance, "INS-2025-0003", -1, "Sadabil Insurance"),

        // Truck 4 — the insurance never expires.
        new(4, DocumentType.Licence, "DL-2026-0004", 400, "Dhaka Metropolitan Police"),
        new(4, DocumentType.Registration, "REG-2026-0004", 400, "BRTA"),
        new(4, DocumentType.Insurance, "INS-2026-0004", null, "Sadabil Insurance"),

        // Truck 5 — the licence and the insurance both expired.
        new(5, DocumentType.Licence, "DL-2025-0005", -30, "Dhaka Metropolitan Police"),
        new(5, DocumentType.Registration, "REG-2025-0005", 400, "BRTA"),
        new(5, DocumentType.Insurance, "INS-2025-0005", -60, "Sadabil Insurance")
    ];

    /// <summary>
    /// The seeded drivers. Most are linked to a login; one is not, because a driver exists in
    /// the fleet records whether or not they have an account.
    /// </summary>
    public static readonly DriverSeed[] Drivers =
    [
        new(1, 1, "acme.driver1", "Rahim Uddin", "রহিম উদ্দিন", "+8801700000001", PreferredLanguage.En, 1),
        new(2, 1, "acme.driver2", "Karim Mia", "করিম মিয়া", "+8801700000002", PreferredLanguage.Bn, 2),
        new(3, 1, null, "Jamal Hossain", "জামাল হোসেন", "+8801700000003", PreferredLanguage.En, null),
        new(4, 2, "blue.driver1", "Sabbir Ahmed", "সাব্বির আহমেদ", "+8801800000001", PreferredLanguage.En, 4),
        new(5, 3, "green.driver1", "Mizanur Rahman", "মিজানুর রহমান", "+8801900000001", PreferredLanguage.Bn, 5)
    ];

    /// <summary>
    /// The seeded trips. The keys are fixed strings so a retry of a seeded trip is harmless.
    /// </summary>
    public static readonly TripSeed[] Trips =
    [
        // An assigned trip on a truck whose documents are all valid.
        new(1, 1, 1, 1, "seed-trip-assigned-1", TripStatus.Assigned, "Depot", "Gazipur", null),
        // A started trip, on the truck whose licence expires today.
        new(2, 1, 2, 2, "seed-trip-started-1", TripStatus.Started, "Depot", "Chattogram", -30),
        // An assigned trip on the truck whose insurance expired yesterday. Assigning it again
        // is refused, and the refusal names the insurance.
        new(3, 1, 3, 3, "seed-trip-expired-1", TripStatus.Assigned, "Depot", "Khulna", null)
    ];

    /// <summary>
    /// The seeded letter templates. Each has English and Bangla text and real placeholders.
    /// </summary>
    /// <remarks>
    /// The fourth one is the one that matters. Its body reads like script, so the property that
    /// stored text is never executed is visible in the running system and not only in a test:
    /// an operator can open it and see it stored as plain text.
    /// </remarks>
    public static readonly LetterTemplateSeed[] LetterTemplates =
    [
        new(
            1,
            1,
            "licence_expiring_warning",
            "Your driving licence expires on {{ExpiryDate}}",
            "আপনার ড্রাইভিং লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
            """
            Dear {{DriverName}},

            Your driving licence ({{DocumentNumber}}) for truck {{PlateNumber}} expires on {{ExpiryDate}}.
            Please renew it at the Dhaka Metropolitan Police before that date, or the truck may not be
            allowed to leave the depot.

            Thank you,
            Acme Logistics
            """,
            """
            প্রিয় {{DriverName}},

            {{PlateNumber}} নম্বর ট্রাকের ড্রাইভিং লাইসেন্স ({{DocumentNumber}}) {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।
            অনুগ্রহ করে সেই তারিখের আগে ঢাকা মেট্রোপলিটান পুলিশ অফিসে লাইসেন্স নবায়ন করুন।
            না হলে ট্রাকটি ডিপোটা থেকে বের হতে পারবে না।

            ধন্যবাদ,
            অ্যাকমি লজিস্টিকস
            """),

        new(
            2,
            1,
            "insurance_expiring_warning",
            "Your vehicle insurance expires on {{ExpiryDate}}",
            "আপনার গাড়ির বীমা {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
            """
            Dear {{DriverName}},

            The insurance certificate ({{DocumentNumber}}) for truck {{PlateNumber}} expires on {{ExpiryDate}}.
            Please arrange renewal before that date.

            Thank you,
            Acme Logistics
            """,
            """
            প্রিয় {{DriverName}},

            {{PlateNumber}} নম্বর ট্রাকের বীমা সার্টিফিকেট ({{DocumentNumber}}) {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।
            অনুগ্রহ করে সেই তারিখের আগে বীমা নবায়নের ব্যবস্থা নিন।

            ধন্যবাদ,
            অ্যাকমি লজিস্টিকস
            """),

        new(
            3,
            1,
            "registration_expired_notice",
            "Your vehicle registration has expired",
            "আপনার গাড়ির রেজিস্ট্রেশনের মেয়াদ শেষ হয়েছে",
            """
            Dear {{DriverName}},

            The registration certificate ({{DocumentNumber}}) for truck {{PlateNumber}} expired on {{ExpiryDate}}.
            The truck cannot be dispatched until it is renewed with the BRTA.

            Thank you,
            Acme Logistics
            """,
            """
            প্রিয় {{DriverName}},

            {{PlateNumber}} নম্বর ট্রাকের রেজিস্ট্রেশন সার্টিফিকেট ({{DocumentNumber}}) {{ExpiryDate}} তারিখে মেয়াদ শেষ হয়েছে।
            বিআরটিএ-তে নবায়ন করা পর্যন্ত ট্রাকটি পাঠানো যাবে না।

            ধন্যবাদ,
            অ্যাকমি লজিস্টিকস
            """),

        // The template whose text looks like script. It is seeded so the property is visible
        // in the running system: the body is stored as plain text and rendered as plain text,
        // because the renderer has no interpreter in it. {{7*7}} is not arithmetic here — it
        // is a name nobody supplied, so it is left exactly as written.
        new(
            4,
            1,
            "script_looks_alike_template",
            "Proof that stored text is never executed",
            "প্রমাণ যে সংরক্ষিত লেখা কখনো কার্যকর হয় না",
            """
            Dear {{DriverName}},

            {{7*7}} and $(whoami) and `id` and <script>alert(1)</script> are all just text.

            So is {{DrivrName}} — a name nobody supplied, left exactly as written.

            Thank you,
            Acme Logistics
            """,
            """
            প্রিয় {{DriverName}},

            {{7*7}} এবং $(whoami) এবং `id` এবং <script>alert(1)</script> — সবই শুধু লেখা।

            {{DrivrName}}-ও তাই — কেউ সেই নাম দেয়নি, তাই যেমন ছিল তেমনই রয়ে গেছে।

            ধন্যবাদ,
            অ্যাকমি লজিস্টিকস
            """),

        // The template of the second client company. A rule belongs to a company, so Blue Ocean
        // needs a template of its own to point at.
        new(
            5,
            2,
            "licence_expiring_warning",
            "Your driving licence expires on {{ExpiryDate}}",
            "আপনার ড্রাইভিং লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
            """
            Dear {{DriverName}},

            Your driving licence ({{DocumentNumber}}) for truck {{PlateNumber}} expires on {{ExpiryDate}}.
            Please renew it before that date.

            Thank you,
            Blue Ocean Transport
            """,
            """
            প্রিয় {{DriverName}},

            {{PlateNumber}} নম্বর ট্রাকের ড্রাইভিং লাইসেন্স ({{DocumentNumber}}) {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।
            অনুগ্রহ করে সেই তারিখের আগে লাইসেন্স নবায়ন করুন।

            ধন্যবাদ,
            ব্লু ওশান ট্রান্সপোর্ট
            """)
    ];

    /// <summary>
    /// The seeded letter rules. There is one in each lifecycle state, so the states are visible
    /// in the running system and not only in a test.
    /// </summary>
    /// <remarks>
    /// The fourth row is the point of the seed: the **same trigger, the same rule name, two
    /// companies, both active**. That is the per-company scoping visible in the running system
    /// rather than only in a test.
    ///
    /// Rule 3 is retired with a retirement date, so the "retired, not deleted" truth is visible
    /// too. Rule 2 is a draft for a trigger that already has an active rule, which is the
    /// ordinary way a policy change starts.
    /// </remarks>
    public static readonly LetterRuleSeed[] LetterRules =
    [
        new(
            1,
            1,
            "licence_expiring_30_days",
            TriggerType.LicenceExpiring,
            30,
            RuleSeverity.Warning,
            30,
            "{}",
            1,
            RuleStatus.Active,
            null),

        // A draft for a trigger that already has an active rule. It cannot fire until it is
        // activated, and activating it retires rule 1.
        new(
            2,
            1,
            "licence_expiring_60_days",
            TriggerType.LicenceExpiring,
            60,
            RuleSeverity.Info,
            60,
            "{}",
            1,
            RuleStatus.Draft,
            null),

        // Retired with its retirement date. The rule table is the evidence that the policy
        // changed and when.
        new(
            3,
            1,
            "insurance_expired_notice",
            TriggerType.InsuranceExpired,
            0,
            RuleSeverity.Critical,
            30,
            "{}",
            2,
            RuleStatus.Retired,
            -30),

        // The same trigger and the same rule name as rule 1, in a different company, and both
        // are active. The company is part of the clash key.
        new(
            4,
            2,
            "licence_expiring_30_days",
            TriggerType.LicenceExpiring,
            30,
            RuleSeverity.Warning,
            30,
            "{}",
            5,
            RuleStatus.Active,
            null)
    ];

    /// <summary>
    /// The seeded letters. One in each of the states that matter.
    /// </summary>
    /// <remarks>
    /// Letter 3 is the important one. It is a **failed** letter with no send time, in the same
    /// company and for the same driver and the same rule as letter 1 — which is a successful
    /// send. A driver running the rule again is still due the letter, because the failed send
    /// consumed nothing. The seed makes that visible in the running system and not only in a
    /// test.
    ///
    /// Letter 2 is a Bangla letter for a driver whose preference is Bangla, suppressed by an
    /// earlier Bangla send. The English letter did not suppress it, because the language is
    /// part of the cool-down key.
    /// </remarks>
    public static readonly LetterSeed[] Letters =
    [
        // Sent. The cool-down window is open for this driver and this letter.
        new(
            1,
            1,
            1,
            1,
            1,
            PreferredLanguage.En,
            LetterStatus.Sent,
            null,
            -5,
            "Your driving licence expires on 2026-12-18",

            """
            Dear Rahim Uddin,

            Your driving licence (DL-2026-0001) for truck DHA-11-ACME expires on 2026-12-18.

            Thank you,
            Acme Logistics
            """),

        // Suppressed by an earlier Bangla send. The English letter did not suppress it —
        // the language is part of the cool-down key.
        new(
            2,
            1,
            2,
            1,
            1,
            PreferredLanguage.Bn,
            LetterStatus.Suppressed,
            "The same letter was sent on 2026-12-08 and the cool-down of 30 day(s) has not passed.",
            -5,
            string.Empty,
            string.Empty),

        // Failed. Two attempts, both refused. The send time stays null, so the cool-down is
        // untouched and the letter is still due.
        new(
            3,
            1,
            1,
            1,
            1,
            PreferredLanguage.En,
            LetterStatus.Failed,
            null,
            -2,
            "Your driving licence expires on 2026-12-18",

            """
            Dear Rahim Uddin,

            Your driving licence (DL-2026-0001) for truck DHA-11-ACME expires on 2026-12-18.

            Thank you,
            Acme Logistics
            """)
    ];

    /// <summary>
    /// The seeded delivery attempts. Letter 1 succeeded on its first attempt; letter 3 failed
    /// twice.
    /// </summary>
    /// <remarks>
    /// Letter 3's two attempts are the point: the history survives the retry, and neither
    /// attempt opened the cool-down.
    /// </remarks>
    public static readonly LetterDeliveryAttemptSeed[] LetterDeliveryAttempts =
    [
        new(1, 1, DeliveryOutcome.Succeeded, null, -5),
        new(3, 1, DeliveryOutcome.Failed, "The mail transport refused the message.", -2),
        new(3, 2, DeliveryOutcome.Failed, "The mail transport refused the message.", -2)
    ];

    /// <summary>
    /// The seeded rule runs. One per mode, on the same rule.
    /// </summary>
    /// <remarks>
    /// Run 2 is the point of the seed: **the same rule, the same counts, and nothing sent.** HR
    /// can see in the running system that a dry run was traced and did not send.
    /// </remarks>
    public static readonly RuleRunSeed[] RuleRuns =
    [
        // A live run: three drivers matched, two letters went out, one was suppressed.
        new(1, 1, 1, RunMode.Live, 3, 2, 1, 0, -1),

        // The same rule, dry. The same match and the same suppression — and nothing sent,
        // because the transport was never called.
        new(2, 1, 1, RunMode.Dry, 3, 0, 1, 0, -1)
    ];
}

public sealed record ClientCompanySeed(int Id, string Name, string NameBn);

public sealed record UserSeed(string UserName, int ClientCompanyId, string Role, string Language);

public sealed record TruckSeed(int Id, int ClientCompanyId, string PlateNumber, string PlateNumberBn, string Model);

/// <summary>
/// A seeded document. The expiry date is an offset in days from the seeded day, or null for a
/// document that never expires.
/// </summary>
public sealed record TruckDocumentSeed(
    int TruckId,
    DocumentType DocumentType,
    string Number,
    int? ExpiryOffsetDays,
    string IssuedBy);

/// <summary>
/// A seeded driver. The login is optional — a driver exists in the fleet records whether or
/// not they have an account.
/// </summary>
public sealed record DriverSeed(
    int Id,
    int ClientCompanyId,
    string? UserName,
    string Name,
    string NameBn,
    string Phone,
    PreferredLanguage PreferredLanguage,
    int? TruckId);

/// <summary>
/// A seeded trip. The start offset is relative to the seeded day, or null for a trip that has
/// not started.
/// </summary>
public sealed record TripSeed(
    int Id,
    int ClientCompanyId,
    int TruckId,
    int DriverId,
    string IdempotencyKey,
    TripStatus Status,
    string Origin,
    string Destination,
    int? StartedOffsetMinutes);

/// <summary>
/// A seeded letter template. The text is stored exactly as written — nothing evaluates it on
/// the way in, and nothing evaluates it on the way out.
/// </summary>
public sealed record LetterTemplateSeed(
    int Id,
    int ClientCompanyId,
    string Name,
    string SubjectEn,
    string SubjectBn,
    string BodyEn,
    string BodyBn);

/// <summary>
/// A seeded letter rule. The rule is data — a trigger, a threshold, a severity, a cool-down and
/// a whitelisted condition object — and never code.
/// </summary>
/// <param name="Id">The rule's id.</param>
/// <param name="ClientCompanyId">The company that owns the rule.</param>
/// <param name="Name">The human key, unique within the company.</param>
/// <param name="TriggerType">What fires the rule.</param>
/// <param name="ThresholdDays">How far ahead the rule fires.</param>
/// <param name="Severity">How serious the warning is.</param>
/// <param name="CoolDownDays">The gap between two letters to the same driver.</param>
/// <param name="ConditionJson">The whitelisted condition object, as JSON.</param>
/// <param name="LetterTemplateId">The template the rule sends.</param>
/// <param name="Status">Where the rule is in its lifecycle.</param>
/// <param name="RetiredOffsetDays">
/// The retirement date, as an offset in days from the seeded day, or null when the rule has
/// not been retired.
/// </param>
public sealed record LetterRuleSeed(
    int Id,
    int ClientCompanyId,
    string Name,
    TriggerType TriggerType,
    int ThresholdDays,
    RuleSeverity Severity,
    int CoolDownDays,
    string ConditionJson,
    int LetterTemplateId,
    RuleStatus Status,
    int? RetiredOffsetDays);

/// <summary>
/// A seeded letter. The subject and the body are the **rendered** text — the letter holds what
/// was sent, not a reference that could be re-rendered later.
/// </summary>
/// <param name="Id">The letter's id.</param>
/// <param name="ClientCompanyId">The company that owns the letter.</param>
/// <param name="DriverId">The driver the letter is for.</param>
/// <param name="RuleId">The rule that produced it.</param>
/// <param name="TemplateId">The template it was rendered from.</param>
/// <param name="Language">The language it was written in.</param>
/// <param name="Status">Where the letter ended up.</param>
/// <param name="SuppressionReason">Why it was not sent, when it was suppressed.</param>
/// <param name="SentOffsetDays">
/// The send time, as an offset in days from the seeded day. Null when the letter was never sent
/// successfully — which is the whole point of letter 3.
/// </param>
/// <param name="Subject">The rendered subject.</param>
/// <param name="Body">The rendered body.</param>
public sealed record LetterSeed(
    int Id,
    int ClientCompanyId,
    int DriverId,
    int RuleId,
    int TemplateId,
    PreferredLanguage Language,
    LetterStatus Status,
    string? SuppressionReason,
    int? SentOffsetDays,
    string Subject,
    string Body);

/// <summary>
/// A seeded delivery attempt. The offset is relative to the seeded day.
/// </summary>
public sealed record LetterDeliveryAttemptSeed(
    int LetterId,
    int AttemptNumber,
    DeliveryOutcome Outcome,
    string? ErrorMessage,
    int OffsetDays);

/// <summary>
/// A seeded rule run — the trace of one execution of a rule.
/// </summary>
/// <param name="Id">The run's id.</param>
/// <param name="ClientCompanyId">The company that owns the run.</param>
/// <param name="RuleId">The rule that was run.</param>
/// <param name="Mode">Which kind of run it was.</param>
/// <param name="MatchedCount">How many drivers the rule matched.</param>
/// <param name="SentCount">How many letters went out. Zero in a dry run.</param>
/// <param name="SuppressedCount">How many the cool-down held back.</param>
/// <param name="FailedCount">How many failed every attempt. Zero in a dry run.</param>
/// <param name="OffsetDays">
/// The start of the run, as an offset in days from the seeded day. The run ends on the same
/// day, because the seeded run is a finished one.
/// </param>
public sealed record RuleRunSeed(
    int Id,
    int ClientCompanyId,
    int RuleId,
    RunMode Mode,
    int MatchedCount,
    int SentCount,
    int SuppressedCount,
    int FailedCount,
    int OffsetDays);

