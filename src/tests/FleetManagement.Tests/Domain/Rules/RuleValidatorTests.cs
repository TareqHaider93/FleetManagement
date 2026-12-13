using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FleetManagement.Rules;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Rules;

/// <summary>
/// The rule validator. The validator is pure, so every one of these tests needs no database,
/// no clock and no host.
/// </summary>
public class RuleValidatorTests
{
    // AC13.1 — a rule naming a known template, a known trigger and a valid threshold is
    // allowed to exist.
    [Fact]
    public void a_valid_rule_is_allowed_to_exist()
    {
        var failure = RuleValidator.Validate(
            "licence_expiring_30_days",
            "LicenceExpiring",
            30,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().BeNull();
    }

    // AC13.3 — a threshold below the minimum is refused, naming the field.
    [Fact]
    public void a_threshold_below_the_minimum_is_refused_and_names_the_field()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            -1,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("thresholdDays");
    }

    // AC13.3 — a threshold above the maximum is refused, naming the field.
    [Fact]
    public void a_threshold_above_the_maximum_is_refused_and_names_the_field()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            RuleValidator.MaximumThresholdDays + 1,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("thresholdDays");
    }

    // AC13.3 — a negative cool-down is refused, naming the field.
    [Fact]
    public void a_negative_cool_down_is_refused_and_names_the_field()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            30,
            "Warning",
            -1,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("coolDownDays");
    }

    // An unknown trigger is refused, naming the trigger.
    [Fact]
    public void an_unknown_trigger_is_refused_and_names_the_trigger()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "moonPhase",
            30,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("triggerType");
        failure.Message.Should().Contain("moonPhase");
    }

    // A number is not a trigger name, even though Enum.TryParse would accept one.
    [Fact]
    public void a_number_is_not_a_trigger()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "7",
            30,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("triggerType");
    }

    // Every trigger in the closed set is accepted.
    [Theory]
    [InlineData("LicenceExpiring")]
    [InlineData("licenceexpired")]
    [InlineData("RegistrationExpiring")]
    [InlineData("RegistrationExpired")]
    [InlineData("InsuranceExpiring")]
    [InlineData("InsuranceExpired")]
    public void every_trigger_in_the_closed_set_is_accepted(string trigger)
    {
        RuleValidator.TryParseTrigger(trigger, out var parsed).Should().BeTrue();
        Enum.IsDefined(parsed).Should().BeTrue();
    }

    // An unknown severity is refused, naming the field.
    [Fact]
    public void an_unknown_severity_is_refused_and_names_the_field()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            30,
            "Apocalyptic",
            30,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("severity");
    }

    // AC13.2 — a rule naming a template that does not exist is refused, naming the template.
    [Fact]
    public void a_missing_template_is_refused_and_names_the_field()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            30,
            "Warning",
            30,
            "{}",
            template: null);

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("templateId");
    }

    // AC11.3 — a template that cannot render in both languages is refused, naming the template.
    [Fact]
    public void a_template_that_cannot_render_in_both_languages_is_refused()
    {
        var template = Template();
        template.BodyBn = "   ";

        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            30,
            "Warning",
            30,
            "{}",
            template);

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("templateId");
        failure.Message.Should().Contain(template.Name);
    }

    // An empty name is refused, naming the field.
    [Fact]
    public void an_empty_name_is_refused_and_names_the_field()
    {
        var failure = RuleValidator.Validate(
            "   ",
            "LicenceExpiring",
            30,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("name");
    }

    // A condition object with an unknown key is refused, naming the key.
    [Fact]
    public void a_condition_with_an_unknown_key_is_refused_and_names_the_key()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            30,
            "Warning",
            30,
            """{"documentType":"licence","sendOnFriday":true}""",
            Template());

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("condition");
        failure.Message.Should().Contain("sendOnFriday");
    }

    // A condition object with no keys is accepted — it matches on the trigger alone.
    [Fact]
    public void a_condition_with_no_keys_is_accepted()
    {
        var failure = RuleValidator.Validate(
            "rule",
            "LicenceExpiring",
            30,
            "Warning",
            30,
            "{}",
            Template());

        failure.Should().BeNull();
    }

    // A condition value of the wrong type is refused, naming the key.
    [Fact]
    public void a_condition_value_of_the_wrong_type_is_refused()
    {
        var failure = RuleValidator.ValidateCondition("""{"truckId":"twelve"}""");

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("condition");
        failure.Message.Should().Contain("truckId");
    }

    // A condition that is not a JSON object is refused.
    [Fact]
    public void a_condition_that_is_not_an_object_is_refused()
    {
        var failure = RuleValidator.ValidateCondition("""["licence"]""");

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("condition");
    }

    // A condition that is not valid JSON is refused.
    [Fact]
    public void a_condition_that_is_not_valid_json_is_refused()
    {
        var failure = RuleValidator.ValidateCondition("{not json");

        failure.Should().NotBeNull();
        failure!.Field.Should().Be("condition");
    }

    // Every whitelisted key with a value of the right type is accepted.
    [Fact]
    public void every_whitelisted_key_with_the_right_value_type_is_accepted()
    {
        RuleValidator.ValidateCondition(
            """{"documentType":"licence","truckId":4,"driverId":9}""").Should().BeNull();
    }

    // The whitelist is closed. Every key it holds is one the evaluator already understands.
    [Fact]
    public void the_whitelist_holds_only_the_keys_the_evaluator_understands()
    {
        RuleConditionKeys.Allowed.Keys.Should().BeEquivalentTo(
            [RuleConditionKeys.DocumentType, RuleConditionKeys.TruckId, RuleConditionKeys.DriverId]);
    }

    private static LetterTemplate Template() => new()
    {
        Id = 1,
        ClientCompanyId = 1,
        Name = "licence_expiring_warning",
        SubjectEn = "Your licence expires on {{ExpiryDate}}",
        SubjectBn = "লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
        BodyEn = "Dear {{DriverName}}, your licence expires on {{ExpiryDate}}.",
        BodyBn = "প্রিয় {{DriverName}}, আপনার লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।",
        CreatedAtUtc = DateTime.UtcNow
    };
}
