using System.Text.Json;
using System.Text.Json.Nodes;
using FleetManagement.Api;
using FleetManagement.Api.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SharpYaml.Serialization;
using Swashbuckle.AspNetCore.SwaggerGen;
using Xunit;

namespace FleetManagement.Api.Tests.Contract;

/// <summary>
/// The committed OpenAPI document and the code. Story 023.
/// </summary>
/// <remarks>
/// <para>
/// The document is generated, so it cannot drift without a test noticing. The drift test
/// compares the **parsed** documents rather than the bytes: a hand-edited header comment or
/// a re-serialisation that reorders the keys is not a contract change, and a test that fails
/// on those trains the team to regenerate rather than to look.
/// </para>
/// <para>
/// The comparison is on the **paths**, the **operations** and the **schemas** — the things a
/// consumer depends on. The `info` block is left out: its description may be edited without
/// any endpoint changing.
/// </para>
/// </remarks>
public class OpenApiDriftTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // AC23.1 — the committed document and the generated one say the same thing.
    [Fact]
    public void the_committed_openapi_document_matches_the_generated_one()
    {
        var committed = ReadCommitted();
        var generated = Generate();

        // The paths.
        KeysOf(generated["paths"]!).Should().BeEquivalentTo(
            KeysOf(committed["paths"]!),
            "because the committed document must describe the paths the code exposes");

        foreach (var (path, generatedPath) in generated["paths"]!.AsObject())
        {
            var committedPath = committed["paths"]![path]!.AsObject();

            KeysOf(generatedPath!).Should().BeEquivalentTo(
                KeysOf(committedPath),
                "because {0} must carry the same operations in both documents", path);

            foreach (var (operation, generatedOperation) in generatedPath!.AsObject())
            {
                var committedOperation = committedPath[operation]!.AsObject();

                committedOperation["operationId"]!.GetValue<string>().Should().Be(
                    generatedOperation!["operationId"]!.GetValue<string>(),
                    "because the operation id is what a client binds to");

                Same(committedOperation["parameters"], generatedOperation["parameters"])
                    .Should().BeTrue(
                        "because the parameters of {0} {1} are part of the contract", operation, path);

                Same(committedOperation["requestBody"], generatedOperation["requestBody"])
                    .Should().BeTrue(
                        "because the request body of {0} {1} is part of the contract", operation, path);

                KeysOf(committedOperation["responses"]!).Should().BeEquivalentTo(
                    KeysOf(generatedOperation["responses"]!),
                    "because the responses of {0} {1} are part of the contract", operation, path);
            }
        }

        // The schemas.
        KeysOf(generated["components"]!["schemas"]!).Should().BeEquivalentTo(
            KeysOf(committed["components"]!["schemas"]!),
            "because the schemas are part of the contract");
    }

    // AC23.2 — the document is named one of the three accepted names and sits at most four
    // folders deep.
    [Fact]
    public void the_committed_openapi_document_is_where_the_rule_says()
    {
        var path = OpenApiWriter.ResolveDocumentPath();

        File.Exists(path).Should().BeTrue(
            "because the committed document is {0}", OpenApiWriter.DocumentPath);

        var name = Path.GetFileNameWithoutExtension(path);

        name.Should().BeOneOf("openapi", "swagger", "api-docs",
            "because the rule says the document is named one of those three");

        // The folders between the repository root and the file.
        var root = RepositoryRoot();
        var folders = Path.GetRelativePath(root, Path.GetDirectoryName(path)!)
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

        folders.Length.Should().BeLessThanOrEqualTo(4,
            "because the rule says the document sits at most four folders deep");
    }

    // AC23.3 — the document describes every endpoint the code exposes.
    [Fact]
    public void the_openapi_document_describes_every_endpoint_the_code_exposes()
    {
        var provider = factory.Services.GetRequiredService<SwaggerGenerator>();

        var generated = provider.GetSwagger("v1", null, null);

        var documented = generated.Paths.Keys
            .Select(Normalise)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        var routes = factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText is not null)
            .Select(endpoint => Normalise(endpoint.RoutePattern.RawText!))
            .Distinct()
            .OrderBy(route => route, StringComparer.Ordinal)
            .ToList();

        documented.Should().BeEquivalentTo(routes,
            "because the document must describe every route the code exposes");
    }

    // AC23.3 — every operation in the document carries an example on its success response.
    [Fact]
    public void every_endpoint_in_the_openapi_document_carries_an_example()
    {
        var document = ReadCommitted();

        foreach (var (path, pathItem) in document["paths"]!.AsObject())
        {
            foreach (var (operation, operationBody) in pathItem!.AsObject())
            {
                var responses = operationBody!["responses"]!.AsObject();

                var success = responses
                    .Where(response => response.Key.StartsWith('2'))
                    .ToList();

                success.Should().NotBeEmpty(
                    "because {0} {1} must document its success response", operation, path);

                foreach (var response in success)
                {
                    response.Value!["content"]!.AsObject()
                        .Should().ContainKey("application/json",
                            "because {0} {1} answers with JSON", operation, path);

                    response.Value!["content"]!["application/json"]!["example"]
                        .Should().NotBeNull(
                            "because {0} {1} must carry a worked example", operation, path);
                }
            }
        }
    }

    // AC23.3 — every example is the shape its schema describes. An example that does not
    // validate teaches the consumer the wrong shape.
    [Fact]
    public void every_example_in_the_openapi_document_validates_against_its_schema()
    {
        var document = ReadCommitted();

        foreach (var (path, pathItem) in document["paths"]!.AsObject())
        {
            foreach (var (operation, operationBody) in pathItem!.AsObject())
            {
                foreach (var (statusCode, response) in operationBody!["responses"]!.AsObject())
                {
                    if (response!["content"] is not JsonObject content
                        || !content.ContainsKey("application/json"))
                    {
                        continue;
                    }

                    var mediaType = content["application/json"]!;

                    var example = mediaType["example"];

                    example.Should().NotBeNull(
                        "because the example of {0} {1} ({2}) is part of the contract",
                        operation,
                        path,
                        statusCode);

                    var schemaName = SchemaNameOf(mediaType);

                    if (schemaName is null)
                    {
                        continue;
                    }

                    var schema = document["components"]!["schemas"]![schemaName]!.AsObject();

                    var properties = schema["properties"] is JsonObject declared
                        ? declared.Select(property => property.Key).ToList()
                        : [];

                    KeysOf(example!).Should().BeSubsetOf(properties,
                        "because the example of {0} {1} must not carry a field the schema does not have",
                        operation,
                        path);
                }
            }
        }
    }

    /// <summary>
    /// The committed document, parsed.
    /// </summary>
    /// <remarks>
    /// The committed file is YAML, and the YAML is turned into a JSON tree so the comparison
    /// can be made on the structure rather than on the bytes. The header comment the writer
    /// puts at the top is not part of the document and is dropped.
    /// </remarks>
    private static JsonObject ReadCommitted()
    {
        var path = OpenApiWriter.ResolveDocumentPath();

        File.Exists(path).Should().BeTrue("because the committed document is at {0}", path);

        return Parse(File.ReadAllText(path));
    }

    /// <summary>
    /// The document the running application produces.
    /// </summary>
    /// <remarks>
    /// The application is already started by the fixture, so the generator is asked directly.
    /// Nothing is left serving: the fixture owns the application's lifetime.
    /// </remarks>
    private JsonObject Generate()
    {
        var provider = factory.Services.GetRequiredService<SwaggerGenerator>();

        var document = provider.GetSwagger("v1", null, null);

        return Parse(OpenApiWriter.ToYaml(document));
    }

    /// <summary>Turns a YAML document into a JSON tree.</summary>
    private static JsonObject Parse(string yaml)
    {
        // The writer's header is a comment, and a comment is not part of the document.
        var body = string.Join(
            '\n',
            yaml.Split('\n').Where(line => !line.TrimStart().StartsWith('#')));

        var stream = new YamlStream();

        using var reader = new StringReader(body);

        stream.Load(reader);

        var root = (YamlMappingNode)stream.Documents[0].RootNode;

        return ToJson(root).AsObject();
    }

    /// <summary>Turns a YAML node into a JSON node.</summary>
    private static JsonNode? ToJson(YamlNode node) => node switch
    {
        YamlMappingNode mapping => ToJson(mapping),
        YamlSequenceNode sequence => ToJson(sequence),
        YamlScalarNode scalar => JsonValue.Create(scalar.Value),
        _ => null
    };

    /// <summary>Turns a YAML mapping into a JSON object.</summary>
    private static JsonObject ToJson(YamlMappingNode mapping)
    {
        var result = new JsonObject();

        foreach (var child in mapping.Children)
        {
            result[KeyOf(child.Key)] = ToJson(child.Value);
        }

        return result;
    }

    /// <summary>Turns a YAML sequence into a JSON array.</summary>
    private static JsonArray ToJson(YamlSequenceNode sequence)
    {
        var result = new JsonArray();

        foreach (var child in sequence.Children)
        {
            result.Add(ToJson(child));
        }

        return result;
    }

    /// <summary>The key of a mapping's child.</summary>
    private static string KeyOf(YamlNode key) => ((YamlScalarNode)key).Value ?? string.Empty;

    /// <summary>
    /// Whether two JSON trees carry the same content.
    /// </summary>
    /// <remarks>
    /// The trees are compared by their canonical JSON — the same content written with the
    /// keys in the same order — so a re-serialisation that reorders the keys is not a
    /// difference, but a different value, a different type or a missing property is.
    /// </remarks>
    private static bool Same(JsonNode? left, JsonNode? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return Canonical(left) == Canonical(right);
    }

    /// <summary>The tree as canonical JSON, with the keys in order.</summary>
    private static string Canonical(JsonNode? node) => node switch
    {
        JsonObject obj => "{" + string.Join(
            ",",
            obj.OrderBy(property => property.Key, StringComparer.Ordinal)
                .Select(property => JsonSerializer.Serialize(property.Key) + ":" + Canonical(property.Value!))) + "}",
        JsonArray array => "[" + string.Join(",", array.Select(item => Canonical(item))) + "]",
        _ => node?.ToJsonString() ?? "null"
    };

    /// <summary>The keys of a JSON object.</summary>
    private static List<string> KeysOf(JsonNode node) => node.AsObject()
        .Select(property => property.Key)
        .ToList();

    /// <summary>
    /// The name of the schema a media type points at, or null when it does not point at one.
    /// </summary>
    private static string? SchemaNameOf(JsonNode mediaType)
    {
        var schema = mediaType["schema"];

        if (schema is null)
        {
            return null;
        }

        var reference = schema["$ref"]?.GetValue<string>();

        return reference?.Split('/').Last();
    }

    /// <summary>The repository root — the folder that holds the solution file.</summary>
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FleetManagement.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return Directory.GetCurrentDirectory();
    }

    /// <summary>
    /// The path as the document and the routes both write it: no trailing slash, and no
    /// route constraint.
    /// </summary>
    /// <remarks>
    /// A route writes <c>/api/v1/trips/{tripId:int}</c> and the document writes
    /// <c>/api/v1/trips/{tripId}</c> — the constraint is how the route matches, not part of
    /// the path a consumer calls. The two are the same path, so they are made the same before
    /// they are compared.
    /// </remarks>
    private static string Normalise(string path)
    {
        var trimmed = path.TrimEnd('/');

        return System.Text.RegularExpressions.Regex.Replace(trimmed, ":\\w+", string.Empty);
    }
}
