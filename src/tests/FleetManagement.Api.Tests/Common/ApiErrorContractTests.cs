using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Common;
using FleetManagement.Trips;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetManagement.Api.Tests.Common;

/// <summary>
/// The error contract, tested where it is produced — in the API assembly.
/// </summary>
public class ApiErrorContractTests
{
    // Every failure has the same body shape: {errors: [{field, code, message}]}.
    [Fact]
    public void not_found_body_names_the_field_and_never_says_whose_record_it_was()
    {
        var body = ApiErrors.NotFound("id");

        body.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("id");
        body.Errors[0].Code.Should().Be(ErrorCodes.NotFound);
        body.Errors[0].Message.Should().Be("No such record.");
    }

    [Fact]
    public void unauthorized_body_does_not_reveal_which_part_of_the_sign_in_was_wrong()
    {
        var body = ApiErrors.Unauthorized();

        body.Errors[0].Code.Should().Be(ErrorCodes.Unauthorized);

        // The message names both fields together, so it cannot be read as "the password was
        // wrong" or as "the user name does not exist".
        body.Errors[0].Message.Should().Be("The user name or password is not correct.");
        body.Errors[0].Message.Should().NotContain("does not exist");
        body.Errors[0].Message.Should().NotContain("is incorrect");
    }

    [Fact]
    public void required_body_names_the_field_that_is_missing()
    {
        var body = ApiErrors.Required("password", "The password is required.");

        body.Errors[0].Field.Should().Be("password");
        body.Errors[0].Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public void invalid_body_names_the_field_that_is_wrong()
    {
        var body = ApiErrors.Invalid("expiryDate", "The expiry date is not a date.");

        body.Errors[0].Field.Should().Be("expiryDate");
        body.Errors[0].Code.Should().Be(ErrorCodes.Invalid);
    }

    // AC22.5 — the error body is the fixed message, never the exception.
    [Fact]
    public void internal_body_carries_no_stack_trace()
    {
        var body = ApiErrors.Internal();

        body.Errors[0].Code.Should().Be(ErrorCodes.Internal);
        body.Errors[0].Message.Should().NotContain("Exception");
        body.Errors[0].Message.Should().NotContain("at ");
    }

    // A validation failure names the field, rather than saying "the request body is invalid".
    [Fact]
    public void validation_problem_is_translated_to_the_contract_naming_the_field()
    {
        var problem = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            ["userName"] = ["The user name is required."],
            ["password"] = ["The password is required."]
        });

        var response = ValidationProblemTranslator.Translate(problem);

        response.Errors.Should().HaveCount(2);
        response.Errors.Should().Contain(error => error.Field == "userName" && error.Code == ErrorCodes.Required);
        response.Errors.Should().Contain(error => error.Field == "password");
    }

    [Fact]
    public void validation_problem_with_no_field_falls_back_to_the_body()
    {
        var problem = new ValidationProblemDetails(new Dictionary<string, string[]>());

        var response = ValidationProblemTranslator.Translate(problem);

        response.Errors.Should().ContainSingle();
        response.Errors[0].Field.Should().Be("body");
        response.Errors[0].Code.Should().Be(ErrorCodes.Invalid);
    }

    // The exception handler is the single producer of the contract, so its mapping is tested
    // directly.
    [Theory]
    [InlineData(typeof(ArgumentNullException), 500, ErrorCodes.Internal)]
    [InlineData(typeof(InvalidOperationException), 500, ErrorCodes.Internal)]
    public void an_unhandled_exception_becomes_an_internal_error(Type exceptionType, int expectedStatus, string expectedCode)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType)!;

        var (statusCode, body) = ApiExceptionHandler.Translate(exception);

        statusCode.Should().Be(expectedStatus);
        body.Errors[0].Code.Should().Be(expectedCode);
    }

    [Fact]
    public void an_api_exception_keeps_its_own_status_and_body()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(ApiException.NotFound("id"));

        statusCode.Should().Be(404);
        body.Errors[0].Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public void a_forbidden_exception_becomes_a_403()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(ApiException.Forbidden("You may not do this."));

        statusCode.Should().Be(403);
        body.Errors[0].Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public void an_unauthorized_exception_becomes_a_401()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(ApiException.Unauthorized("The token is not valid."));

        statusCode.Should().Be(401);
        body.Errors[0].Code.Should().Be(ErrorCodes.Unauthorized);
    }

    [Fact]
    public void a_missing_record_becomes_a_404()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(new KeyNotFoundException("gone"));

        statusCode.Should().Be(404);
        body.Errors[0].Code.Should().Be(ErrorCodes.NotFound);
    }

    // AC22.4 — a write that conflicts with the current state is a 409.
    [Fact]
    public void a_concurrent_write_becomes_a_409()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(new DbUpdateConcurrencyException("conflict"));

        statusCode.Should().Be(409);
        body.Errors[0].Code.Should().Be(ErrorCodes.Conflict);
    }

    // ADR 0011 — a uniqueness violation is a conflict the client can act on; every other
    // database failure is the server's own fault. Answering a deadlock with a 409 would send
    // the operator after a phantom concurrency problem while the real fault goes unreported.
    [Fact]
    public void a_failed_save_becomes_a_409()
    {
        var scopeFactory = new StubScopeFactory(new Dictionary<Type, object>
        {
            [typeof(IUniqueViolationDetector)] = new AlwaysUniqueViolationDetector()
        });

        var (statusCode, body) = ApiExceptionHandler.Translate(
            new DbUpdateException("failed"), scopeFactory);

        statusCode.Should().Be(409);
        body.Errors[0].Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public void a_database_fault_that_is_not_a_uniqueness_violation_becomes_a_500()
    {
        var scopeFactory = new StubScopeFactory(new Dictionary<Type, object>
        {
            [typeof(IUniqueViolationDetector)] = new NeverUniqueViolationDetector()
        });

        var (statusCode, body) = ApiExceptionHandler.Translate(
            new DbUpdateException("failed"), scopeFactory);

        statusCode.Should().Be(500);
        body.Errors[0].Code.Should().Be(ErrorCodes.Internal);
    }

    /// <summary>A detector that always says yes.</summary>
    private sealed class AlwaysUniqueViolationDetector : IUniqueViolationDetector
    {
        public bool IsUniqueViolation(Exception exception) => true;
    }

    /// <summary>A detector that always says no.</summary>
    private sealed class NeverUniqueViolationDetector : IUniqueViolationDetector
    {
        public bool IsUniqueViolation(Exception exception) => false;
    }

    [Fact]
    public void an_unauthorised_access_becomes_a_401()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(new UnauthorizedAccessException("no"));

        statusCode.Should().Be(401);
        body.Errors[0].Code.Should().Be(ErrorCodes.Unauthorized);
    }
}
