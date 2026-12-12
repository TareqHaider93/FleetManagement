using System.Globalization;
using System.Text.Json;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Rules;

namespace FleetManagement.Letters;

/// <summary>
/// A driver the rule matches, with the truck and the document that made it match.
/// </summary>
/// <remarks>
/// The document is carried because the letter is about it: its number and its expiry date are
/// two of the placeholders. A match without the document would have to be looked up again.
/// </remarks>
public sealed record DriverMatch
{
    public required Driver Driver { get; init; }

    public required Truck Truck { get; init; }

    public required TruckDocument Document { get; init; }
}

/// <summary>
/// Finds the drivers a rule matches.
/// </summary>
/// <remarks>
/// The evaluator is **pure**. It takes the rule, the rows and the Dhaka date, and returns the
/// matching drivers. It reads no database and no clock, so the midnight boundary is testable at
/// a fixed instant without a fixture.
///
/// The evaluator **reads rows and never evaluates stored text**. The rule's condition object is
/// a whitelisted set of structured fields, compared with equality — no expression is parsed and
/// no condition is compiled. The same discipline the template bolt established for text applies
/// here to data.
/// </remarks>
public static class RuleEvaluator
{
    /// <summary>
    /// The drivers the rule matches.
    /// </summary>
    /// <param name="rule">The rule to run.</param>
    /// <param name="drivers">The company's drivers.</param>
    /// <param name="trucks">The company's trucks.</param>
    /// <param name="documents">The company's active documents.</param>
    /// <param name="dhakaToday">Today's date in Dhaka time.</param>
    public static IReadOnlyList<DriverMatch> Match(
        LetterRule rule,
        IReadOnlyList<Driver> drivers,
        IReadOnlyList<Truck> trucks,
        IReadOnlyList<TruckDocument> documents,
        DateOnly dhakaToday)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(drivers);
        ArgumentNullException.ThrowIfNull(trucks);
        ArgumentNullException.ThrowIfNull(documents);

        var documentType = DocumentTypeOf(rule.TriggerType);
        var condition = ParseCondition(rule.ConditionJson);

        var trucksById = trucks.ToDictionary(truck => truck.Id);
        var documentsByTruck = documents
            .Where(document => document.DocumentType == documentType && document.IsActive)
            .GroupBy(document => document.TruckId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var matches = new List<DriverMatch>();

        foreach (var driver in drivers)
        {
            // A driver with no truck has no document to be warned about, and an inactive driver
            // is not chased.
            if (!driver.IsActive || driver.TruckId is null)
            {
                continue;
            }

            var truckId = driver.TruckId.Value;

            if (!trucksById.TryGetValue(truckId, out var truck) || !truck.IsActive)
            {
                continue;
            }

            if (!documentsByTruck.TryGetValue(truckId, out var candidates))
            {
                continue;
            }

            foreach (var document in candidates)
            {
                if (!MeetsTrigger(rule, document, dhakaToday))
                {
                    continue;
                }

                if (!MeetsCondition(condition, driver, truck, document))
                {
                    continue;
                }

                matches.Add(new DriverMatch
                {
                    Driver = driver,
                    Truck = truck,
                    Document = document
                });

                // One letter per driver per run. A truck with two active documents of the same
                // type would otherwise produce two letters, and the second would say the same
                // thing as the first.
                break;
            }
        }

        return matches;
    }

    /// <summary>
    /// The document type a trigger is about.
    /// </summary>
    /// <remarks>
    /// The trigger set is closed and lives in code, so this mapping is total. A trigger that
    /// did not name a document type would have nothing to compare a date against.
    /// </remarks>
    public static DocumentType DocumentTypeOf(TriggerType trigger) => trigger switch
    {
        TriggerType.LicenceExpiring or TriggerType.LicenceExpired => DocumentType.Licence,
        TriggerType.RegistrationExpiring or TriggerType.RegistrationExpired => DocumentType.Registration,
        TriggerType.InsuranceExpiring or TriggerType.InsuranceExpired => DocumentType.Insurance,
        _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "The trigger set is closed.")
    };

    /// <summary>
    /// Whether the trigger is about a document that has already expired.
    /// </summary>
    public static bool IsExpiredTrigger(TriggerType trigger) => trigger
        is TriggerType.LicenceExpired
        or TriggerType.RegistrationExpired
        or TriggerType.InsuranceExpired;

    /// <summary>
    /// Whether the document meets the trigger's date test.
    /// </summary>
    /// <remarks>
    /// The expiry comparison is the one from the fleet bolt, unchanged: a document whose expiry
    /// date is today is valid for the whole of that day, so it has not expired. An expiring
    /// trigger fires when the document expires within the threshold, and the threshold's own
    /// boundary is inclusive — a document expiring in exactly `thresholdDays` days is expiring.
    /// </remarks>
    private static bool MeetsTrigger(LetterRule rule, TruckDocument document, DateOnly dhakaToday)
    {
        if (!document.ExpiryDate.HasValue)
        {
            // A document that never expires is neither expired nor expiring.
            return false;
        }

        var expiry = document.ExpiryDate.Value;

        if (IsExpiredTrigger(rule.TriggerType))
        {
            return expiry < dhakaToday;
        }

        return expiry >= dhakaToday && expiry <= dhakaToday.AddDays(rule.ThresholdDays);
    }

    /// <summary>
    /// Whether the rule's condition holds for the driver, the truck and the document.
    /// </summary>
    /// <remarks>
    /// The condition is **compared**, never interpreted. An absent key means no restriction on
    /// that dimension, and an empty object matches on the trigger alone — the common case.
    /// </remarks>
    private static bool MeetsCondition(
            RuleCondition condition,
            Driver driver,
            Truck truck,
            TruckDocument document)
    {
        if (condition.DocumentType is not null
            && !string.Equals(condition.DocumentType, document.DocumentType.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (condition.TruckId.HasValue && condition.TruckId.Value != truck.Id)
        {
            return false;
        }

        if (condition.DriverId.HasValue && condition.DriverId.Value != driver.Id)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Reads the rule's condition object into its three known fields.
    /// </summary>
    /// <remarks>
    /// A condition that will not parse, or that holds a value of the wrong type, is treated as
    /// no condition at all. The validator refuses such a rule before it can be activated, so a
    /// stored condition is well-formed; this is the guard for a row written outside the
    /// application, and it errs towards sending rather than towards silence.
    /// </remarks>
    private static RuleCondition ParseCondition(string? conditionJson)
    {
        var condition = new RuleCondition();

        if (string.IsNullOrWhiteSpace(conditionJson))
        {
            return condition;
        }

        try
        {
            using var document = JsonDocument.Parse(conditionJson);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return condition;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                switch (property.Name)
                {
                    case Rules.RuleConditionKeys.DocumentType when property.Value.ValueKind == JsonValueKind.String:
                        condition.DocumentType = property.Value.GetString();
                        break;

                    case Rules.RuleConditionKeys.TruckId when property.Value.ValueKind == JsonValueKind.Number:
                        condition.TruckId = property.Value.GetInt32();
                        break;

                    case Rules.RuleConditionKeys.DriverId when property.Value.ValueKind == JsonValueKind.Number:
                        condition.DriverId = property.Value.GetInt32();
                        break;

                    default:
                        break;
                }
            }
        }
        catch (JsonException)
        {
            return new RuleCondition();
        }

        return condition;
    }

    /// <summary>The three known condition fields, read into a plain holder.</summary>
    private sealed class RuleCondition
    {
        public string? DocumentType { get; set; }

        public int? TruckId { get; set; }

        public int? DriverId { get; set; }
    }
}
