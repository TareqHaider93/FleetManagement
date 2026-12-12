using FleetManagement.Domain.Fleet;
using FleetManagement.Fleet;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Fleet;

/// <summary>
/// The expiry rule. It is a pure function, so every case here runs without a database, a
/// clock or a container.
/// </summary>
public class ExpiryPolicyTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);

    private static TruckDocument Document(
        DocumentType type = DocumentType.Licence,
        DateOnly? expiryDate = null,
        string number = "DL-2026-0001")
        => new()
        {
            Id = 1,
            ClientCompanyId = 1,
            TruckId = 1,
            DocumentType = type,
            Number = number,
            ExpiryDate = expiryDate,
            IssuedBy = "Dhaka Metropolitan Police",
            IsActive = true,
            CreatedAtUtc = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc)
        };

    // AC5.1 — the expiry date itself is still valid, for the whole of that day.
    [Fact]
    public void a_document_expiring_today_is_valid_for_the_whole_of_that_day()
    {
        var document = Document(expiryDate: Today);

        ExpiryPolicy.IsExpiredOn(document.ExpiryDate, Today).Should().BeFalse();

        var status = ExpiryPolicy.StatusOf(document, Today);

        status.IsExpired.Should().BeFalse();
        status.IsNonExpiring.Should().BeFalse();
    }

    // AC5.2 — yesterday is expired, and the status names the document.
    [Fact]
    public void a_document_that_expired_yesterday_is_expired_and_the_status_names_it()
    {
        var document = Document(expiryDate: Today.AddDays(-1));

        var status = ExpiryPolicy.StatusOf(document, Today);

        status.IsExpired.Should().BeTrue();
        status.DocumentType.Should().Be(DocumentType.Licence);
    }

    // AC5.3 — the comparison is against the Dhaka date that was passed in, never a clock the
    // policy reads itself.
    [Fact]
    public void the_comparison_uses_the_dhaka_date_it_is_given_and_not_any_clock()
    {
        var document = Document(expiryDate: new DateOnly(2026, 12, 13));

        // The same document, the same expiry date, two different Dhaka days.
        ExpiryPolicy.IsExpiredOn(document.ExpiryDate, new DateOnly(2026, 12, 12)).Should().BeFalse();
        ExpiryPolicy.IsExpiredOn(document.ExpiryDate, new DateOnly(2026, 12, 13)).Should().BeFalse();
        ExpiryPolicy.IsExpiredOn(document.ExpiryDate, new DateOnly(2026, 12, 14)).Should().BeTrue();
    }

    // AC4.3 — a document with no expiry date is non-expiring, which is a distinct state from
    // expired. It never expires and never blocks.
    [Fact]
    public void a_document_with_no_expiry_date_is_non_expiring_and_not_expired()
    {
        var document = Document(expiryDate: null);

        var status = ExpiryPolicy.StatusOf(document, Today);

        status.IsExpired.Should().BeFalse();
        status.IsNonExpiring.Should().BeTrue();
    }

    // AC5.4 — the expired list names each document, not just that something expired.
    [Fact]
    public void the_expired_list_names_each_expired_document()
    {
        var documents = new[]
        {
            Document(DocumentType.Licence, Today.AddDays(-1), "DL-2026-0001"),
            Document(DocumentType.Registration, Today.AddDays(30), "REG-2026-0001"),
            Document(DocumentType.Insurance, Today.AddDays(-60), "INS-2025-0001")
        };

        var expired = ExpiryPolicy.ExpiredDocumentsOf(documents, Today);

        expired.Should().HaveCount(2);
        expired.Should().Contain(summary => summary.DocumentType == DocumentType.Licence && summary.Number == "DL-2026-0001");
        expired.Should().Contain(summary => summary.DocumentType == DocumentType.Insurance && summary.Number == "INS-2025-0001");
        expired.Should().NotContain(summary => summary.DocumentType == DocumentType.Registration);
    }

    // AC5.4 — one expired insurance does not hide a valid licence. The status is per type.
    [Fact]
    public void the_status_is_computed_per_document_type()
    {
        var licence = Document(DocumentType.Licence, Today.AddDays(-1), "DL-2026-0001");
        var insurance = Document(DocumentType.Insurance, Today.AddDays(10), "INS-2026-0001");

        var licenceStatus = ExpiryPolicy.StatusOf(licence, Today);
        var insuranceStatus = ExpiryPolicy.StatusOf(insurance, Today);

        licenceStatus.IsExpired.Should().BeTrue();
        insuranceStatus.IsExpired.Should().BeFalse();
    }

    // The boundary the whole unit exists for: the same document, judged at 23:59 and at 00:01
    // the next Dhaka day.
    [Fact]
    public void the_same_document_is_valid_at_2359_and_expired_at_0001_the_next_day()
    {
        var document = Document(expiryDate: new DateOnly(2026, 12, 12));

        // 23:59 on the expiry date — still inside the expiry day.
        ExpiryPolicy.IsExpiredOn(document.ExpiryDate, new DateOnly(2026, 12, 12)).Should().BeFalse();

        // 00:01 the next Dhaka day — the expiry day is over.
        ExpiryPolicy.IsExpiredOn(document.ExpiryDate, new DateOnly(2026, 12, 13)).Should().BeTrue();
    }

    // A document whose expiry date is today is not in the expired list either.
    [Fact]
    public void a_document_expiring_today_is_not_in_the_expired_list()
    {
        var documents = new[]
        {
            Document(DocumentType.Licence, Today, "DL-2026-0002"),
            Document(DocumentType.Insurance, Today.AddDays(-1), "INS-2025-0002")
        };

        var expired = ExpiryPolicy.ExpiredDocumentsOf(documents, Today);

        expired.Should().ContainSingle();
        expired[0].DocumentType.Should().Be(DocumentType.Insurance);
    }
}
