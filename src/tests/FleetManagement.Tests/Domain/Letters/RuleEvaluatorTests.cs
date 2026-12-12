using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Rules;
using FleetManagement.Letters;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Letters;

/// <summary>
/// The evaluator. It reads rows and never evaluates stored text.
/// </summary>
/// <remarks>
/// The evaluator is pure — the rule, the rows and the Dhaka date go in, the matches come out.
/// The midnight boundary is therefore testable at a fixed instant, with no fixture and no
/// frozen clock.
/// </remarks>
public class RuleEvaluatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);

    [Fact]
    public void a_driver_whose_licence_expires_inside_the_threshold_matches()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
        matches[0].Driver.Id.Should().Be(driver.Id);
        matches[0].Truck.Id.Should().Be(truck.Id);
        matches[0].Document.Id.Should().Be(document.Id);
    }

    // The threshold's boundary is inclusive: a document expiring in exactly the threshold's
    // number of days is still expiring.
    [Fact]
    public void the_threshold_boundary_is_inclusive()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(30));

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    [Fact]
    public void a_driver_whose_licence_expires_beyond_the_threshold_does_not_match()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(31));

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    // A document whose expiry is today is valid for the whole of that day.
    [Fact]
    public void a_document_expiring_today_is_not_expired()
    {
        var (rule, driver, truck, document) = Arrange(Today);
        rule.TriggerType = TriggerType.LicenceExpired;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void a_document_that_expired_yesterday_is_expired()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(-1));
        rule.TriggerType = TriggerType.LicenceExpired;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    // A document that never expires is neither expired nor expiring.
    [Fact]
    public void a_document_with_no_expiry_date_never_matches()
    {
        var (rule, driver, truck, document) = Arrange(null);

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void an_inactive_driver_is_not_matched()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        driver.IsActive = false;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void a_driver_with_no_truck_is_not_matched()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        driver.TruckId = null;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void an_inactive_truck_is_not_matched()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        truck.IsActive = false;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    // The trigger names the document type, so a licence trigger ignores a registration.
    [Fact]
    public void a_document_of_another_type_is_not_matched()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        document.DocumentType = DocumentType.Registration;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void an_inactive_document_is_not_matched()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        document.IsActive = false;

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    // One letter per driver per run — a second document of the same type would say the same
    // thing twice.
    [Fact]
    public void a_driver_with_two_matching_documents_matches_once()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));

        var second = new TruckDocument
        {
            Id = 2,
            ClientCompanyId = 1,
            TruckId = truck.Id,
            DocumentType = DocumentType.Licence,
            Number = "DL-2",
            ExpiryDate = Today.AddDays(12),
            IssuedBy = "Test Authority",
            IsActive = true
        };

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document, second], Today);

        matches.Should().ContainSingle();
    }

    // ---- The condition object ---------------------------------------------------

    [Fact]
    public void an_empty_condition_matches_on_the_trigger_alone()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = "{}";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    [Fact]
    public void a_condition_naming_the_truck_matches_only_that_truck()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"truckId": 1}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    [Fact]
    public void a_condition_naming_another_truck_does_not_match()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"truckId": 999}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void a_condition_naming_the_driver_matches_only_that_driver()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"driverId": 1}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    [Fact]
    public void a_condition_naming_another_driver_does_not_match()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"driverId": 999}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    [Fact]
    public void a_condition_naming_the_document_type_matches()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"documentType": "Licence"}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    [Fact]
    public void a_condition_naming_another_document_type_does_not_match()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"documentType": "Insurance"}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().BeEmpty();
    }

    // An unknown key is ignored, and an absent key means no restriction on that dimension.
    [Fact]
    public void an_unknown_condition_key_is_ignored()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """{"somethingElse": "anything"}""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    // A condition that will not parse is treated as no condition. The validator refuses such
    // a rule before it can be activated; this is the guard for a row written outside the
    // application, and it errs towards sending rather than towards silence.
    [Fact]
    public void a_condition_that_will_not_parse_is_treated_as_no_condition()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = "{ not json";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    [Fact]
    public void a_condition_of_the_wrong_shape_is_treated_as_no_condition()
    {
        var (rule, driver, truck, document) = Arrange(Today.AddDays(10));
        rule.ConditionJson = """["truckId"]""";

        var matches = RuleEvaluator.Match(rule, [driver], [truck], [document], Today);

        matches.Should().ContainSingle();
    }

    // ---- The trigger set --------------------------------------------------------

    [Fact]
    public void every_trigger_names_a_document_type()
    {
        foreach (var trigger in Enum.GetValues<TriggerType>())
        {
            var action = () => RuleEvaluator.DocumentTypeOf(trigger);

            action.Should().NotThrow("the trigger set is closed and the mapping is total");
        }
    }

    [Theory]
    [InlineData(TriggerType.LicenceExpiring, DocumentType.Licence)]
    [InlineData(TriggerType.LicenceExpired, DocumentType.Licence)]
    [InlineData(TriggerType.RegistrationExpiring, DocumentType.Registration)]
    [InlineData(TriggerType.RegistrationExpired, DocumentType.Registration)]
    [InlineData(TriggerType.InsuranceExpiring, DocumentType.Insurance)]
    [InlineData(TriggerType.InsuranceExpired, DocumentType.Insurance)]
    public void a_trigger_names_its_document_type(TriggerType trigger, DocumentType expected)
    {
        RuleEvaluator.DocumentTypeOf(trigger).Should().Be(expected);
    }

    [Theory]
    [InlineData(TriggerType.LicenceExpired, true)]
    [InlineData(TriggerType.RegistrationExpired, true)]
    [InlineData(TriggerType.InsuranceExpired, true)]
    [InlineData(TriggerType.LicenceExpiring, false)]
    [InlineData(TriggerType.RegistrationExpiring, false)]
    [InlineData(TriggerType.InsuranceExpiring, false)]
    public void an_expired_trigger_is_told_from_an_expiring_one(TriggerType trigger, bool expected)
    {
        RuleEvaluator.IsExpiredTrigger(trigger).Should().Be(expected);
    }

    // ---- The arrangement --------------------------------------------------------

    /// <summary>
    /// A company with one driver, one truck and one licence, and a rule that fires when the
    /// licence expires inside thirty days.
    /// </summary>
    private static (LetterRule Rule, Driver Driver, Truck Truck, TruckDocument Document) Arrange(
        DateOnly? expiryDate)
    {
        var truck = new Truck
        {
            Id = 1,
            ClientCompanyId = 1,
            PlateNumber = "DHA-1-ACME",
            PlateNumberBn = "ঢাকা-১-এসিএমই",
            Model = "Hino 500",
            IsActive = true
        };

        var driver = new Driver
        {
            Id = 1,
            ClientCompanyId = 1,
            Name = "Driver One",
            NameBn = "ড্রাইভার ওয়ান",
            Phone = "+8801700000000",
            TruckId = truck.Id,
            IsActive = true
        };

        var document = new TruckDocument
        {
            Id = 1,
            ClientCompanyId = 1,
            TruckId = truck.Id,
            DocumentType = DocumentType.Licence,
            Number = "DL-1",
            ExpiryDate = expiryDate,
            IssuedBy = "Test Authority",
            IsActive = true
        };

        var rule = new LetterRule
        {
            Id = 1,
            ClientCompanyId = 1,
            Name = "licence_expiring",
            TriggerType = TriggerType.LicenceExpiring,
            ThresholdDays = 30,
            CoolDownDays = 30,
            ConditionJson = "{}",
            LetterTemplateId = 1,
            Status = RuleStatus.Active
        };

        return (rule, driver, truck, document);
    }
}
