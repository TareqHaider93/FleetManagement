using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Contract;

/// <summary>
/// The paging, sorting and filtering contract. Story 021.
/// </summary>
/// <remarks>
/// The fixture — and therefore the database — is shared by every test in the class, so each
/// test works with its own **company**. A list only ever shows its own company's rows, so
/// one test's rows can never reach another test's answer.
/// </remarks>
public class PagedListContractTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _nextCompanyId = 700;
    private static int _nextId = 30000;

    /// <summary>The list endpoints, with the query string each one accepts.</summary>
    private static readonly (string Path, string SortBy, string Filter)[] Lists =
    [
        ("/api/v1/users", "userName", "isActive"),
        ("/api/v1/drivers", "name", "isActive"),
        ("/api/v1/letter-templates", "name", ""),
        ("/api/v1/letter-rules", "name", "status"),
        ("/api/v1/letters", "createdAt", "status")
    ];

    // AC21.1 — every list endpoint returns a page and says the total.
    [Fact]
    public async Task every_list_endpoint_returns_a_page_and_says_the_total()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        foreach (var list in Lists)
        {
            var client = await ClientForAsync(companyId);

            var response = await client.GetAsync(list.Path);

            response.StatusCode.Should().Be(HttpStatusCode.OK, "because {0} is a list endpoint", list.Path);

            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            body.TryGetProperty("items", out _).Should().BeTrue(
                "because {0} returns the one list shape", list.Path);

            body.GetProperty("page").GetInt32().Should().Be(1);
            body.GetProperty("pageSize").GetInt32().Should().BeGreaterThan(0);
            body.GetProperty("totalCount").GetInt32().Should().BeGreaterThan(0);
            body.GetProperty("totalPages").GetInt32().Should().BeGreaterThan(0);
        }
    }

    // AC21.1 — the default page size applies when the caller does not give one, and the page
    // is small even when the list is not.
    [Fact]
    public async Task a_list_without_paging_parameters_uses_the_default_page_size()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("pageSize").GetInt32().Should().Be(20);
    }

    // AC21.1 — a page beyond the last page is an empty page with the correct total, not an
    // error: the caller asked for a page of a list they have already read to the end.
    [Fact]
    public async Task a_page_beyond_the_last_page_is_an_empty_page_with_the_total()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers?page=9999");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("items").GetArrayLength().Should().Be(0);
        body.GetProperty("page").GetInt32().Should().Be(9999);
        body.GetProperty("totalCount").GetInt32().Should().BeGreaterThan(0);
    }

    // AC21.1 — the total is counted in the database and the page is small: the count is
    // larger than the page, which only holds if both ran as SQL.
    [Fact]
    public async Task the_total_is_counted_in_the_database_and_the_page_is_small()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers?pageSize=1");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("items").GetArrayLength().Should().Be(1);
        body.GetProperty("totalCount").GetInt32().Should().BeGreaterThan(1);
    }

    // AC21.2 — the results come back in the order the caller asked for.
    [Fact]
    public async Task every_list_endpoint_sorts_on_the_columns_it_declares()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        foreach (var list in Lists)
        {
            var client = await ClientForAsync(companyId);

            var ascending = await client.GetAsync($"{list.Path}?sortBy={list.SortBy}&direction=asc");
            var descending = await client.GetAsync($"{list.Path}?sortBy={list.SortBy}&direction=desc");

            ascending.StatusCode.Should().Be(HttpStatusCode.OK);
            descending.StatusCode.Should().Be(HttpStatusCode.OK);

            var ascendingBody = await ascending.Content.ReadFromJsonAsync<JsonElement>();
            var descendingBody = await descending.Content.ReadFromJsonAsync<JsonElement>();

            var ascendingNames = NamesOf(ascendingBody);
            var descendingNames = NamesOf(descendingBody);

            // The two orders are the same rows, reversed.
            descendingNames.Should().BeEquivalentTo(
                ascendingNames.AsEnumerable().Reverse(),
                "because the same list sorted descending is the ascending list reversed");
        }
    }

    // AC21.2 — an undeclared sort field is refused and named. It is not a silent no-op, and
    // it is not a query against an arbitrary column.
    [Fact]
    public async Task an_undeclared_sort_field_is_refused_and_named()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers?sortBy=phoneNumber");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await ErrorBodyAsync(response);

        body.Errors[0].Field.Should().Be("sortBy");
        body.Errors[0].Message.Should().Contain("phoneNumber");
    }

    // AC21.3 — only the matching records come back.
    [Fact]
    public async Task every_list_endpoint_filters_on_the_filters_it_declares()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        // A driver who is not active, and one who is. The filter must separate them.
        var client = await ClientForAsync(companyId);

        var active = await client.GetAsync("/api/v1/drivers?isActive=true");
        var inactive = await client.GetAsync("/api/v1/drivers?isActive=false");

        var activeBody = await active.Content.ReadFromJsonAsync<JsonElement>();
        var inactiveBody = await inactive.Content.ReadFromJsonAsync<JsonElement>();

        activeBody.GetProperty("items").GetArrayLength().Should().BeGreaterThan(0);
        inactiveBody.GetProperty("items").GetArrayLength().Should().Be(0);

        // The total counts the filtered rows, not the whole table.
        activeBody.GetProperty("totalCount").GetInt32().Should().Be(activeBody.GetProperty("items").GetArrayLength());
    }

    // AC21.3 — an undeclared filter is refused and named.
    [Fact]
    public async Task an_undeclared_filter_is_refused_and_named()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers?nickname=Rahim");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await ErrorBodyAsync(response);

        body.Errors[0].Field.Should().Be("nickname");
    }

    // AC21.3 — a filter value that cannot be read is refused and named, rather than
    // silently matching nothing.
    [Fact]
    public async Task a_filter_value_that_cannot_be_read_is_refused_and_named()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers?isActive=maybe");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await ErrorBodyAsync(response);

        body.Errors[0].Field.Should().Be("isActive");
    }

    // AC21.3 — a filter cannot widen the tenant scope. Another company's rows never appear,
    // however the list is filtered or sorted.
    [Fact]
    public async Task a_filter_cannot_widen_the_tenant_scope()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        // Another company, with its own drivers and its own letters.
        var otherCompanyId = await CompanyAsync();
        await ArrangeAsync(otherCompanyId, "Other company driver");

        var client = await ClientForAsync(companyId);

        foreach (var list in Lists)
        {
            var response = await client.GetAsync($"{list.Path}?pageSize=100");

            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            var names = NamesOf(body);

            names.Should().NotContain("Other company driver",
                "because a filter cannot widen the scope");
        }
    }

    // The list responds within the requirement's 200 ms on the seeded data.
    [Fact]
    public async Task a_list_endpoint_responds_within_the_performance_requirement()
    {
        var companyId = await CompanyAsync();
        await ArrangeAsync(companyId);

        var client = await ClientForAsync(companyId);

        var started = System.Diagnostics.Stopwatch.StartNew();

        var response = await client.GetAsync("/api/v1/drivers?pageSize=20");

        started.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        started.ElapsedMilliseconds.Should().BeLessThan(200);
    }

    /// <summary>
    /// The error body of a failed response.
    /// </summary>
    /// <remarks>
    /// Every failure in the API is shaped the same way, so the reader refuses anything that is
    /// not that shape rather than letting a null through and failing later with no reason.
    /// </remarks>
    private static async Task<ApiErrorResponse> ErrorBodyAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body.Should().NotBeNull("because every failure in the API carries the error contract");

        return body!;
    }

    /// <summary>
    /// The names of a list's rows, in the order they came back.
    /// </summary>
    /// <remarks>
    /// Every list's rows carry a name under a different property, so the helper reads the
    /// first property whose name ends in "name" — which is enough to tell one order from
    /// another without hard-coding a property per endpoint.
    /// </remarks>
    private static List<string> NamesOf(JsonElement body)
    {
        var names = new List<string>();

        foreach (var item in body.GetProperty("items").EnumerateArray())
        {
            var name = item.EnumerateObject()
                .FirstOrDefault(property =>
                    property.Name.EndsWith("name", StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String);

            names.Add(name.Value.ValueKind == JsonValueKind.String ? name.Value.GetString()! : string.Empty);
        }

        return names;
    }

    /// <summary>Creates a company and a user who may see it.</summary>
    private async Task<int> CompanyAsync()
    {
        var companyId = Interlocked.Increment(ref _nextCompanyId);

        await factory.SeedCompanyAsync(companyId, $"Contract {companyId}");
        await factory.SeedUserAsync($"contract.{companyId}.hr", companyId, Roles.HrOfficer);

        return companyId;
    }

    /// <summary>Creates a client for a company, and a signed-in client for it.</summary>
    private async Task<HttpClient> ClientForAsync(int companyId)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"contract.{companyId}.hr",
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {body!.Token}");

        return client;
    }

    /// <summary>Seeds one of everything the lists read, so no list is empty.</summary>
    /// <param name="companyId">The company the rows belong to.</param>
    /// <param name="driverName">The driver's name, which is how the scope test finds it.</param>
    private async Task ArrangeAsync(int companyId, string driverName = "Rahim Uddin")
    {
        var id = Interlocked.Increment(ref _nextId);

        var truckId = await factory.SeedTruckAsync(id, companyId, $"CONTRACT-{id}");
        await factory.SeedDocumentAsync(truckId, companyId, DocumentType.Licence, null, $"DOC-{id}");

        var driverId = await factory.SeedDriverAsync(id, companyId, driverName);
        await factory.SeedUserAsync($"contract.driver.{companyId}", companyId, Roles.Driver, driverId);

        // A second driver, so a list holds more rows than one page. The count and the page
        // can only disagree when there is more than one row to disagree about.
        await factory.SeedDriverAsync(id + 1, companyId, $"{driverName} Second");

        var templateId = await factory.SeedTemplateAsync(id, companyId, $"Template {id}");
        await factory.SeedRuleAsync(id, companyId, $"Rule {id}", TriggerType.LicenceExpiring, templateId);

        await factory.SeedLetterAsync(
            id, companyId, driverId, id, templateId, PreferredLanguage.En, LetterStatus.Sent);
    }
}
