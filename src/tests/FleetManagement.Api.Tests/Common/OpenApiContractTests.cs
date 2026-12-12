using Xunit;
using FleetManagement.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace FleetManagement.Api.Tests.Common;

/// <summary>
/// The committed OpenAPI document must match the running application.
/// </summary>
/// <remarks>
/// The document is generated, not hand-written. This test regenerates it from the running
/// application and compares it with the committed file, so an endpoint that is added, renamed
/// or removed without regenerating the document fails the build.
/// </remarks>
public class OpenApiContractTests : IClassFixture<Infrastructure.ApiFactory>
{
    private readonly Infrastructure.ApiFactory _factory;

    public OpenApiContractTests(Infrastructure.ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void the_committed_document_matches_the_running_application()
    {
        var generated = Generate();

        var committedPath = ResolveCommittedPath();
        File.Exists(committedPath).Should().BeTrue(
            "the OpenAPI document is committed at {0}", committedPath);

        var committed = File.ReadAllText(committedPath);

        committed.Should().Be(generated,
            "the committed OpenAPI document must be regenerated with " +
            "`dotnet run --project src/api/FleetManagement -- openapi`");
    }

    [Fact]
    public void the_document_describes_every_mapped_route()
    {
        var document = BuildDocument();

        var expectedRoutes = new[]
        {
            "/health",
            "/api/v1/auth/login",
            "/api/v1/companies/current",
            "/api/v1/users",
            "/api/v1/users/{id}",
            "/api/v1/trucks/{truckId}/documents",
            "/api/v1/drivers",
            "/api/v1/trips/{tripId}",
            "/api/v1/mobile/v1/trips",
            "/api/v1/mobile/v1/trips/{tripId}/start",
            "/api/v1/letter-templates",
            "/api/v1/letter-templates/{templateId}",
            "/api/v1/letter-rules",
            "/api/v1/letter-rules/{ruleId}",
            "/api/v1/letter-rules/{ruleId}/activate",
            "/api/v1/letter-rules/{ruleId}/run",
            "/api/v1/letters"
        };

        document.Paths.Keys.Should().BeEquivalentTo(expectedRoutes);
    }

    private string Generate()
    {
        // The API explorer reads the endpoint data source, which only exists once the
        // application has started. The factory's host is already started by the test server.
        var document = BuildDocument();
        return OpenApiWriter.ToYaml(document);
    }

    private Microsoft.OpenApi.Models.OpenApiDocument BuildDocument()
    {
        var provider = _factory.Services.GetRequiredService<SwaggerGenerator>();
        return provider.GetSwagger("v1", null, null);
    }

    /// <summary>
    /// Walks up from the test assembly to the repository root, so the test finds the committed
    /// document wherever the test runs from.
    /// </summary>
    private static string ResolveCommittedPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FleetManagement.slnx")))
            {
                return Path.Combine(directory.FullName, OpenApiWriter.DocumentPath);
            }

            directory = directory.Parent;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), OpenApiWriter.DocumentPath);
    }
}
