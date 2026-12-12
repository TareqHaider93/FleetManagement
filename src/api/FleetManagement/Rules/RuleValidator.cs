using System.Text.Json;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;

namespace FleetManagement.Rules;

/// <summary>
/// One thing that is wrong with a candidate rule, and the request field that carries it.
/// </summary>
/// <remarks>
/// The field is the **request field name**, so the phone can put the marker on the right input
/// box without parsing the message.
/// </remarks>
/// <param name="Field">The request field name.</param>
/// <param name="Message">What is wrong, in words HR can act on.</param>
public sealed record RuleFieldError(string Field, string Message);

/// <summary>
/// The whitelisted keys of a rule's condition object.
/// </summary>
/// <remarks>
/// The whitelist is a **closed set in code**, so an unknown key is a compile-time-visible
/// constant rather than a configuration that could drift. A condition object is data the system
/// reads, and it needs the same discipline as the template text: a free-form object would need
/// an evaluator of its own, and an evaluator of its own is an interpreter.
/// </remarks>
public static class RuleConditionKeys
{
    /// <summary>Which kind of document the trigger applies to.</summary>
    public const string DocumentType = "documentType";

    /// <summary>A single truck.</summary>
    public const string TruckId = "truckId";

    /// <summary>A single driver.</summary>
    public const string DriverId = "driverId";

    /// <summary>Every key a condition object may carry, and the type its value must have.</summary>
    public static IReadOnlyDictionary<string, ConditionValueType> Allowed { get; } =
        new Dictionary<string, ConditionValueType>(StringComparer.Ordinal)
        {
            [DocumentType] = ConditionValueType.Text,
            [TruckId] = ConditionValueType.Number,
            [DriverId] = ConditionValueType.Number
        };
}

/// <summary>The type a whitelisted condition value must have.</summary>
public enum ConditionValueType
{
    /// <summary>A string, such as "licence".</summary>
    Text,

    /// <summary>A number, such as a truck id.</summary>
    Number
}

/// <summary>
/// Checks a candidate rule against the rules the domain states, and reports the first failure.
/// </summary>
/// <remarks>
/// The validator is **pure**. It takes the fields of the rule and the templates it points at,
/// and answers "is this allowed to exist?" — no database, no clock, no request context. That is
/// what lets the unit-test project prove every rejection without a host.
///
/// The checks run in a fixed order, and the order puts the cheap and fundamental first: the
/// trigger, the severity and the numbers are checked before the template, because the template
/// is the only check that needs the database.
/// </remarks>
public static class RuleValidator
{
    /// <summary>The smallest threshold a rule may carry. Zero means "on the day".</summary>
    public const int MinimumThresholdDays = 0;

    /// <summary>
    /// The largest threshold a rule may carry. The bound exists so a rule cannot warn about a
    /// document that expires next decade.
    /// </summary>
    public const int MaximumThresholdDays = 365;

    /// <summary>
    /// Checks the fields of a rule that do not need the database, and then the template.
    /// </summary>
    /// <param name="name">The rule's name.</param>
    /// <param name="triggerType">The trigger, as the caller named it.</param>
    /// <param name="thresholdDays">The threshold, in whole days.</param>
    /// <param name="severity">The severity, as the caller named it.</param>
    /// <param name="coolDownDays">The cool-down, in whole days.</param>
    /// <param name="conditionJson">The condition object, as JSON.</param>
    /// <param name="template">The template the rule points at, or null when there is none.</param>
    /// <returns>The first failure, or null when the rule is allowed to exist.</returns>
    public static RuleFieldError? Validate(
        string? name,
        string? triggerType,
        int thresholdDays,
        string? severity,
        int coolDownDays,
        string? conditionJson,
        LetterTemplate? template)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return new RuleFieldError("name", "The rule name is required.");
        }

        if (string.IsNullOrWhiteSpace(triggerType))
        {
            return new RuleFieldError("triggerType", "The trigger is required.");
        }

        if (!TryParseTrigger(triggerType, out _))
        {
            return new RuleFieldError(
                "triggerType",
                $"'{triggerType}' is not a trigger. A trigger is one of: {TriggerNames()}.");
        }

        if (string.IsNullOrWhiteSpace(severity))
        {
            return new RuleFieldError("severity", "The severity is required.");
        }

        if (!TryParseSeverity(severity, out _))
        {
            return new RuleFieldError(
                "severity",
                $"'{severity}' is not a severity. A severity is one of: {SeverityNames()}.");
        }

        if (thresholdDays < MinimumThresholdDays || thresholdDays > MaximumThresholdDays)
        {
            return new RuleFieldError(
                "thresholdDays",
                $"The threshold must be between {MinimumThresholdDays} and {MaximumThresholdDays} days.");
        }

        if (coolDownDays < 0)
        {
            return new RuleFieldError("coolDownDays", "The cool-down cannot be negative.");
        }

        var conditionError = ValidateCondition(conditionJson);
        if (conditionError is not null)
        {
            return conditionError;
        }

        if (template is null)
        {
            return new RuleFieldError("templateId", "The template does not exist in this company.");
        }

        if (!RendersInBothLanguages(template))
        {
            return new RuleFieldError(
                "templateId",
                $"The template '{template.Name}' cannot render in both languages.");
        }

        return null;
    }

    /// <summary>
    /// Checks the condition object against the whitelist. The object is parsed, never
    /// interpreted.
    /// </summary>
    /// <remarks>
    /// An empty object is accepted: it matches on the trigger alone, which is the common case.
    /// An unknown key is refused rather than dropped — a silently dropped key would make a rule
    /// that does not do what HR wrote, which is worse than a refused save.
    /// </remarks>
    public static RuleFieldError? ValidateCondition(string? conditionJson)
    {
        if (string.IsNullOrWhiteSpace(conditionJson))
        {
            return null;
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(conditionJson);
        }
        catch (JsonException)
        {
            return new RuleFieldError("condition", "The condition is not a valid JSON object.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new RuleFieldError("condition", "The condition must be a JSON object.");
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!RuleConditionKeys.Allowed.TryGetValue(property.Name, out var expected))
                {
                    return new RuleFieldError(
                        "condition",
                        $"'{property.Name}' is not a condition this system knows. A condition may hold: {string.Join(", ", RuleConditionKeys.Allowed.Keys)}.");
                }

                var actual = property.Value.ValueKind;

                var matches = expected switch
                {
                    ConditionValueType.Text => actual == JsonValueKind.String,
                    ConditionValueType.Number => actual == JsonValueKind.Number,
                    _ => false
                };

                if (!matches)
                {
                    return new RuleFieldError(
                        "condition",
                        $"'{property.Name}' must be {(expected == ConditionValueType.Text ? "text" : "a number")}.");
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Reads a trigger from the name the caller used. The names are matched without regard to
    /// case, because a phone's keyboard may capitalise differently.
    /// </summary>
    public static bool TryParseTrigger(string value, out TriggerType trigger)
    {
        var parsed = Enum.TryParse<TriggerType>(value, ignoreCase: true, out trigger);

        // Enum.TryParse accepts a number as a name, so "7" would parse into a value outside the
        // set. The set is closed, so the ordinal has to be checked as well.
        return parsed && Enum.IsDefined(trigger);
    }

    /// <summary>Reads a severity from the name the caller used.</summary>
    public static bool TryParseSeverity(string value, out RuleSeverity severity)
    {
        var parsed = Enum.TryParse<RuleSeverity>(value, ignoreCase: true, out severity);
        return parsed && Enum.IsDefined(severity);
    }

    /// <summary>The trigger names, for a refusal that says what the choices are.</summary>
    public static string TriggerNames() => string.Join(", ", Enum.GetNames<TriggerType>());

    /// <summary>The severity names, for a refusal that says what the choices are.</summary>
    public static string SeverityNames() => string.Join(", ", Enum.GetNames<RuleSeverity>());

    /// <summary>
    /// Whether a template can render in both languages.
    /// </summary>
    /// <remarks>
    /// The renderer has no concept of a language being absent — the template endpoint refuses a
    /// template that is missing one — so a stored template always has both. The check exists
    /// anyway, because a template row can be inserted outside the endpoint, and a rule that
    /// points at a one-language template must not become active.
    /// </remarks>
    public static bool RendersInBothLanguages(LetterTemplate template) =>
        !string.IsNullOrWhiteSpace(template.SubjectEn)
        && !string.IsNullOrWhiteSpace(template.SubjectBn)
        && !string.IsNullOrWhiteSpace(template.BodyEn)
        && !string.IsNullOrWhiteSpace(template.BodyBn);
}
