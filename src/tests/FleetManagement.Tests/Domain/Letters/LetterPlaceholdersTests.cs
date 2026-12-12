using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Letters;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Letters;

/// <summary>
/// The placeholder names a letter knows, and the values for one driver.
/// </summary>
/// <remarks>
/// The names are a closed set in code, separate from the values. That separation is what lets
/// the renderer tell a known name with no value (an empty string) from an unknown name (left as
/// written) — see ADR 0007.
/// </remarks>
public class LetterPlaceholdersTests
{
    [Fact]
    public void the_known_names_are_the_five_the_letter_may_carry()
    {
        LetterPlaceholders.Known.Should().BeEquivalentTo(
        [
            LetterPlaceholders.DriverName,
            LetterPlaceholders.PlateNumber,
            LetterPlaceholders.DocumentNumber,
            LetterPlaceholders.ExpiryDate,
            LetterPlaceholders.DocumentType
        ]);
    }

    [Fact]
    public void an_english_letter_carries_the_english_names()
    {
        var values = LetterPlaceholders.ValuesFor(
            Driver(),
            Truck(),
            Document(),
            PreferredLanguage.En);

        values[LetterPlaceholders.DriverName].Should().Be("Driver One");
        values[LetterPlaceholders.PlateNumber].Should().Be("DHA-1-ACME");
    }

    // A Bangla letter addresses the driver in Bangla.
    [Fact]
    public void a_bangla_letter_carries_the_bangla_names()
    {
        var values = LetterPlaceholders.ValuesFor(
            Driver(),
            Truck(),
            Document(),
            PreferredLanguage.Bn);

        values[LetterPlaceholders.DriverName].Should().Be("ড্রাইভার ওয়ান");
        values[LetterPlaceholders.PlateNumber].Should().Be("ঢাকা-১-এসিএমই");
    }

    [Fact]
    public void the_expiry_date_is_an_iso_date()
    {
        var values = LetterPlaceholders.ValuesFor(
            Driver(),
            Truck(),
            Document(),
            PreferredLanguage.En);

        values[LetterPlaceholders.ExpiryDate].Should().Be("2026-12-22");
    }

    // A document that never expires has no expiry date, and the placeholder is empty rather
    // than a made-up date.
    [Fact]
    public void a_document_with_no_expiry_date_yields_an_empty_expiry()
    {
        var document = Document();
        document.ExpiryDate = null;

        var values = LetterPlaceholders.ValuesFor(
            Driver(),
            Truck(),
            document,
            PreferredLanguage.En);

        values[LetterPlaceholders.ExpiryDate].Should().BeEmpty();
    }

    [Fact]
    public void the_document_number_and_type_are_the_same_in_both_languages()
    {
        var values = LetterPlaceholders.ValuesFor(
            Driver(),
            Truck(),
            Document(),
            PreferredLanguage.Bn);

        values[LetterPlaceholders.DocumentNumber].Should().Be("DL-1");
        values[LetterPlaceholders.DocumentType].Should().Be("Licence");
    }

    [Fact]
    public void every_known_name_has_a_value()
    {
        var values = LetterPlaceholders.ValuesFor(
            Driver(),
            Truck(),
            Document(),
            PreferredLanguage.En);

        values.Keys.Should().BeEquivalentTo(LetterPlaceholders.Known);
    }

    private static Driver Driver() => new()
    {
        Id = 1,
        ClientCompanyId = 1,
        Name = "Driver One",
        NameBn = "ড্রাইভার ওয়ান",
        Phone = "+8801700000000"
    };

    private static Truck Truck() => new()
    {
        Id = 1,
        ClientCompanyId = 1,
        PlateNumber = "DHA-1-ACME",
        PlateNumberBn = "ঢাকা-১-এসিএমই",
        Model = "Hino 500"
    };

    private static TruckDocument Document() => new()
    {
        Id = 1,
        ClientCompanyId = 1,
        TruckId = 1,
        DocumentType = DocumentType.Licence,
        Number = "DL-1",
        ExpiryDate = new DateOnly(2026, 12, 22),
        IssuedBy = "Test Authority"
    };
}
