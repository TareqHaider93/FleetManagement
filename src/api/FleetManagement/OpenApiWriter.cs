using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Writers;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace FleetManagement.Api;

/// <summary>
/// Writes the committed OpenAPI document from the running application.
/// </summary>
/// <remarks>
/// The document is generated rather than hand-written, so it cannot drift from the code
/// without the contract test failing. It is written in the same change as the code that
/// produced it.
/// </remarks>
public static class OpenApiWriter
{
    /// <summary>Where the committed document lives, relative to the repository root.</summary>
    public const string DocumentPath = "docs/api/openapi.yaml";

    private const string Header = """
        # The committed OpenAPI document.
        #
        # It is generated from the running application by
        #   dotnet run --project src/api/FleetManagement -- openapi
        # Do not edit it by hand: a contract test fails the build when the generated document
        # and this file differ.

        """;

    public static async Task WriteAsync(WebApplication app)
    {
        var services = app.Services;
        var provider = services.GetRequiredService<SwaggerGenerator>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("FleetManagement.OpenApi");

        // The API explorer reads the endpoint data source, which the application only builds
        // once it has started. The application is started and stopped inside this method, so
        // the document is generated from the running application and nothing is left serving.
        await app.StartAsync();

        try
        {
            var document = provider.GetSwagger("v1", null, null);
            var yaml = ToYaml(document);

            var path = ResolveDocumentPath();
            var directory = Path.GetDirectoryName(path);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await File.WriteAllTextAsync(path, yaml);

            logger.LogInformation("The OpenAPI document was written to {Path}", path);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    /// <summary>
    /// Walks up from the running assembly to the repository root, so the document lands in the
    /// same place whether the command runs from the project folder or the repository root.
    /// </summary>
    internal static string ResolveDocumentPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FleetManagement.slnx")))
            {
                return Path.Combine(directory.FullName, DocumentPath);
            }

            directory = directory.Parent;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), DocumentPath);
    }

    /// <summary>
    /// Writes the document as YAML, so the committed file is readable in a diff.
    /// </summary>
    public static string ToYaml(OpenApiDocument document)
    {
        using var stream = new MemoryStream();
        var writer = new OpenApiYamlWriter(new StreamWriter(stream));

        document.SerializeAsV3(writer);
        writer.Flush();

        return Header + System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}
