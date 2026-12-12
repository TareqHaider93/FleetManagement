using System.Text;
using FleetManagement.Common;
using FleetManagement.Tenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FleetManagement.Api.Tests.Common;

/// <summary>
/// The pieces of the pipeline that turn a failure into the contract.
/// </summary>
public class ExceptionPipelineTests
{
    private static HttpContext ContextWithStatus(int statusCode)
    {
        var context = new DefaultHttpContext();
        context.Response.StatusCode = statusCode;
        context.Response.Body = new MemoryStream();
        return context;
    }

    // A 401 is written with the contract, not the framework's empty body.
    [Fact]
    public async Task a_401_is_written_with_the_error_contract()
    {
        var context = ContextWithStatus(StatusCodes.Status401Unauthorized);

        await ApiStatusCodeHandler.WriteAsync(context);

        context.Response.ContentType.Should().StartWith("application/json");

        var body = await ReadBodyAsync(context);
        body.Should().Contain("unauthorized");
        body.Should().Contain("errors");
    }

    // A 403 is written with the contract too.
    [Fact]
    public async Task a_403_is_written_with_the_error_contract()
    {
        var context = ContextWithStatus(StatusCodes.Status403Forbidden);

        await ApiStatusCodeHandler.WriteAsync(context);

        var body = await ReadBodyAsync(context);
        body.Should().Contain("forbidden");
    }

    [Fact]
    public async Task any_other_status_code_is_left_alone()
    {
        var context = ContextWithStatus(StatusCodes.Status404NotFound);

        await ApiStatusCodeHandler.WriteAsync(context);

        (await ReadBodyAsync(context)).Should().BeEmpty();
    }

    // The handler writes the contract for an exception, and never a stack trace.
    [Fact]
    public async Task the_handler_writes_the_contract_and_no_stack_trace()
    {
        var context = ContextWithStatus(StatusCodes.Status500InternalServerError);
        var handler = new ApiExceptionHandler(
            new StubProblemDetailsService(),
            NullLogger<ApiExceptionHandler>.Instance,
            new StubScopeFactory());

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("boom"), CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);

        var body = await ReadBodyAsync(context);
        body.Should().Contain("internal");
        body.Should().NotContain("boom");
        body.Should().NotContain("InvalidOperationException");
    }

    // A refusal carries its own status and body through the handler unchanged.
    [Fact]
    public async Task the_handler_writes_an_api_exception_with_its_own_status()
    {
        var context = ContextWithStatus(StatusCodes.Status200OK);
        var handler = new ApiExceptionHandler(
            new StubProblemDetailsService(),
            NullLogger<ApiExceptionHandler>.Instance,
            new StubScopeFactory());

        await handler.TryHandleAsync(context, ApiException.NotFound("id"), CancellationToken.None);

        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);

        var body = await ReadBodyAsync(context);
        body.Should().Contain("not_found");
        body.Should().Contain("No such record.");
    }

    // A scope that cannot be resolved is a 401, not an unscoped request.
    [Fact]
    public void a_missing_scope_becomes_a_401()
    {
        var (statusCode, body) = ApiExceptionHandler.Translate(new ScopeNotFoundException("no scope"));

        statusCode.Should().Be(401);
        body.Errors[0].Code.Should().Be(ErrorCodes.Unauthorized);
    }

    // The model-binding failure is answered with a 422 in the contract shape. The end-to-end
    // path is proven by the sign-in test that expects a 422 for a missing password; this test
    // proves the translation itself.
    [Fact]
    public void a_binding_failure_is_translated_to_a_422_in_the_contract_shape()
    {
        var options = new ApiBehaviorOptions();
        ApiBehaviorOptionsSetup.UseApiErrorContract(options);

        options.InvalidModelStateResponseFactory.Should().NotBeNull();

        var problem = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            ["userName"] = ["The user name is required."]
        })
        {
            Status = StatusCodes.Status422UnprocessableEntity
        };

        var body = ValidationProblemTranslator.Translate(problem);

        body.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("userName");
        body.Errors[0].Code.Should().Be(ErrorCodes.Required);
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    /// <summary>The problem-details service is not used by the handler's own body.</summary>
    private sealed class StubProblemDetailsService : IProblemDetailsService
    {
        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;

        public ValueTask TryWriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
    }

    /// <summary>
    /// A scope factory that resolves no unique-violation detector, so a database fault is
    /// translated as a fault rather than a conflict.
    /// </summary>
    /// <remarks>
    /// The handler resolves the detector from the request's scope. This stub stands in for
    /// that scope in a unit test of the handler's own body, where no detector is needed.
    /// </remarks>
    private sealed class StubScopeFactory : Microsoft.Extensions.DependencyInjection.IServiceScopeFactory
    {
        public Microsoft.Extensions.DependencyInjection.IServiceScope CreateScope() => new StubScope();

        private sealed class StubScope : Microsoft.Extensions.DependencyInjection.IServiceScope
        {
            public IServiceProvider ServiceProvider { get; } = new EmptyServiceProvider();

            public void Dispose()
            {
            }
        }

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object? GetService(Type serviceType) => null;
        }
    }
}
