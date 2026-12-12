using System.Globalization;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;

namespace FleetManagement.Letters;

/// <summary>
/// The placeholder names a letter knows, and the values for one driver.
/// </summary>
/// <remarks>
/// The known names are a **closed set in code**. They are separate from the values on purpose:
/// the renderer needs both to tell a known name with no value (an empty string) from an
/// unknown name (left as written). See ADR 0007.
///
/// The set is the letter's shape, and the shape belongs to the dispatch — not to the renderer,
/// which owns only the syntax. That is what lets a new placeholder be added without touching
/// the renderer.
/// </remarks>
public static class LetterPlaceholders
{
    /// <summary>The driver's name.</summary>
    public const string DriverName = "DriverName";

    /// <summary>The truck's registration plate.</summary>
    public const string PlateNumber = "PlateNumber";

    /// <summary>The document's number.</summary>
    public const string DocumentNumber = "DocumentNumber";

    /// <summary>The document's expiry date, as an ISO date.</summary>
    public const string ExpiryDate = "ExpiryDate";

    /// <summary>The document's type.</summary>
    public const string DocumentType = "DocumentType";

    /// <summary>
    /// Every placeholder name a letter may carry.
    /// </summary>
    public static IReadOnlySet<string> Known { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        DriverName,
        PlateNumber,
        DocumentNumber,
        ExpiryDate,
        DocumentType
    };

    /// <summary>
    /// The values for one driver, the truck they drive and the document the letter is about.
    /// </summary>
    /// <remarks>
    /// The driver's name is the one in the letter's own language: a Bangla letter addresses the
    /// driver in Bangla, and an English letter in English. The plate number likewise has a
    /// Bangla form, and the letter should carry the form that matches the language it is
    /// written in.
    /// </remarks>
    public static IReadOnlyDictionary<string, string> ValuesFor(
        Driver driver,
        Truck truck,
        TruckDocument document,
        PreferredLanguage language)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(truck);
        ArgumentNullException.ThrowIfNull(document);

        var isBangla = language == PreferredLanguage.Bn;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DriverName] = isBangla ? driver.NameBn : driver.Name,
            [PlateNumber] = isBangla ? truck.PlateNumberBn : truck.PlateNumber,
            [DocumentNumber] = document.Number,
            [ExpiryDate] = document.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            [DocumentType] = document.DocumentType.ToString()
        };
    }
}
