using FleetManagement.Common;
using FleetManagement.Domain.Fleet;
using FleetManagement.Fleet;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Fleet;

/// <summary>
/// The refusal shape for a truck whose documents have expired. Unit 003 blocks on it; this
/// proves the shape before anything depends on it.
/// </summary>
public class ExpiredDocumentExceptionTests
{
    private static ExpiredDocumentSummary Summary(DocumentType type, string number, int daysAgo)
        => new()
        {
            DocumentType = type,
            Number = number,
            ExpiryDate = new DateOnly(2026, 12, 12).AddDays(-daysAgo)
        };

    // AC6.4 — the status is 409: the request is valid, the truck's current state forbids it.
    [Fact]
    public void the_refusal_answers_409()
    {
        var refusal = ExpiredDocumentException.Build(
            [Summary(DocumentType.Licence, "DL-2025-0005", 30)]);

        refusal.StatusCode.Should().Be(409);
        refusal.ErrorResponse.Errors.Should().ContainSingle();
        refusal.ErrorResponse.Errors[0].Code.Should().Be(ExpiredDocumentException.Code);
    }

    // AC6.4 — the body names each expired document, not just that something expired.
    [Fact]
    public void the_body_names_each_expired_document()
    {
        var refusal = ExpiredDocumentException.Build(
        [
            Summary(DocumentType.Licence, "DL-2025-0005", 30),
            Summary(DocumentType.Insurance, "INS-2025-0005", 60)
        ]);

        var message = refusal.ErrorResponse.Errors[0].Message;

        message.Should().Contain("2 expired documents");
        message.Should().Contain("Licence");
        message.Should().Contain("DL-2025-0005");
        message.Should().Contain("Insurance");
        message.Should().Contain("INS-2025-0005");
    }

    // The message names the expiry date, so the reader knows which day it lapsed on.
    [Fact]
    public void the_body_names_the_date_each_document_expired_on()
    {
        var refusal = ExpiredDocumentException.Build(
            [Summary(DocumentType.Insurance, "INS-2025-0005", 60)]);

        refusal.ErrorResponse.Errors[0].Message.Should().Contain("2026-10-13");
    }

    // One expired document reads as one document.
    [Fact]
    public void a_single_expired_document_is_worded_in_the_singular()
    {
        var refusal = ExpiredDocumentException.Build(
            [Summary(DocumentType.Licence, "DL-2025-0005", 30)]);

        refusal.ErrorResponse.Errors[0].Message.Should().Contain("1 expired document");
    }

    // A refusal with nothing in it is a programming error, not a refusal.
    [Fact]
    public void a_refusal_must_name_at_least_one_document()
    {
        var build = () => ExpiredDocumentException.Build([]);

        build.Should().Throw<ArgumentException>();
    }
}
