using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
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

