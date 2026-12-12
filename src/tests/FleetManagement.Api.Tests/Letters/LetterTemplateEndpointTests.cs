using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FleetManagement.Api.Tests.Letters;

/// <summary>
/// The letter template endpoints. Story 010 — create and edit a template as plain text.
/// </summary>
/// <remarks>
/// The fixture is shared by every test in the class, so each test takes its own template id
/// and its own name. A shared name would make one test's template collide with another's.
/// </remarks>
public class LetterTemplateEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Each test gets its own template, so one test's template never reaches another's
    // answer. The counter is static because xUnit builds a new instance of this class per
    // test, while the fixture — and therefore the database — is shared.
    private static int _nextTemplateId = 9300;
    private static int _nextName = 9300;

    // AC10.1 — a template with placeholders and both language texts is stored as plain text
    // with its placeholders.
    [Fact]
    public async Task a_template_with_both_languages_is_stored_as_plain_text_with_its_placeholders()
    {
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);
        var name = $"licence_warning_{Interlocked.Increment(ref _nextName)}";

        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", new
        {
            name,
            subjectEn = "Your licence expires on {{ExpiryDate}}",
            subjectBn = "লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
            bodyEn = "Dear {{DriverName}}, your licence {{DocumentNumber}} expires on {{ExpiryDate}}.",
            bodyBn = "প্রিয় {{DriverName}}, আপনার লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<LetterTemplateResponse>();

        body!.Name.Should().Be(name);
        body.SubjectEn.Should().Be("Your licence expires on {{ExpiryDate}}");
        body.SubjectBn.Should().Be("লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে");
        body.BodyEn.Should().Contain("{{DriverName}}");
        body.BodyBn.Should().Contain("{{ExpiryDate}}");
    }

    // AC10.2 — the edit is saved, and no release is needed.
    [Fact]
    public async Task an_edited_template_is_saved()
    {
        var templateId = await SeedTemplateAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PutAsJsonAsync($"/api/v1/letter-templates/{templateId}", new
        {
            name = $"edited_{Interlocked.Increment(ref _nextName)}",
            subjectEn = "A new subject",
            subjectBn = "একটি নতুন বিষয়",
            bodyEn = "A new body for {{DriverName}}.",
            bodyBn = "{{DriverName}}-এর জন্য নতুন বডি।"
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterTemplateResponse>();

        body!.SubjectEn.Should().Be("A new subject");
        body.BodyEn.Should().Be("A new body for {{DriverName}}.");
        body.UpdatedAtUtc.Should().NotBeNull();

        // The edit is saved in place — the same row, changed.
        var reread = await client.GetFromJsonAsync<LetterTemplateResponse>(
            $"/api/v1/letter-templates/{templateId}");

        reread!.BodyEn.Should().Be("A new body for {{DriverName}}.");
    }

    // AC10.3 — the text is never evaluated, executed or interpolated beyond the named
    // placeholders.
    [Fact]
    public async Task the_stored_text_is_never_evaluated()
    {
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);
        var name = $"script_{Interlocked.Increment(ref _nextName)}";

        const string body = "{{7*7}} and $(whoami) and `id` and <script>alert(1)</script> are text.";

        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", new
        {
            name,
            subjectEn = "Proof",
            subjectBn = "প্রমাণ",
            bodyEn = body,
            bodyBn = body
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var created = await response.Content.ReadFromJsonAsync<LetterTemplateResponse>();

        // The text comes back exactly as it was written. Nothing was evaluated, and the
        // placeholders were not touched either.
        created!.BodyEn.Should().Be(body);
        created.BodyEn.Should().Contain("{{7*7}}");
        created.BodyEn.Should().Contain("<script>alert(1)</script>");
    }

    // A template missing one of the two languages is refused, and the refusal names the
    // missing language.
    [Theory]
    [InlineData("subjectEn")]
    [InlineData("subjectBn")]
    [InlineData("bodyEn")]
    [InlineData("bodyBn")]
    public async Task a_template_missing_a_language_is_refused_and_the_refusal_names_it(string missingField)
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);
        var name = $"missing_{Interlocked.Increment(ref _nextName)}";

        var request = new Dictionary<string, string>
        {
            ["name"] = name,
            ["subjectEn"] = "Your licence expires on {{ExpiryDate}}",
            ["subjectBn"] = "লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
            ["bodyEn"] = "Dear {{DriverName}}.",
            ["bodyBn"] = "প্রিয় {{DriverName}}।"
        };

        request[missingField] = "";

        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be(missingField);
    }

    // A template of another company is a 404, never a 403.
    [Fact]
    public async Task a_template_of_another_company_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var templateId = await factory.SeedTemplateAsync(
            9290,
            2,
            $"blue_template_{Interlocked.Increment(ref _nextName)}");

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.GetAsync($"/api/v1/letter-templates/{templateId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    // A name already taken in the same company is a conflict.
    [Fact]
    public async Task a_name_already_taken_in_the_same_company_answers_409()
    {
        var templateId = await SeedTemplateAsync();
        var name = await NameOfAsync(templateId);
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", new
        {
            name,
            subjectEn = "Another subject",
            subjectBn = "আরেকটি বিষয়",
            bodyEn = "Another body.",
            bodyBn = "আরেকটি বডি।"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be("name");
    }

    // The list shows only the caller's own company's templates.
    [Fact]
    public async Task the_template_list_shows_only_the_callers_own_company()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var mine = await SeedTemplateAsync();
        var theirs = await factory.SeedTemplateAsync(
            9280,
            2,
            $"blue_only_{Interlocked.Increment(ref _nextName)}");

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.GetAsync("/api/v1/letter-templates");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterTemplateListResponse>();

        body!.Templates.Should().Contain(template => template.Id == mine);
        body.Templates.Should().NotContain(template => template.Id == theirs);
    }

    // A driver may not write a template — the wording is HR's business.
    [Fact]
    public async Task a_driver_may_not_write_a_template()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver);

        var client = await ClientForAsync("acme.driver1", Roles.Driver);

        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", new
        {
            name = $"driver_{Interlocked.Increment(ref _nextName)}",
            subjectEn = "Subject",
            subjectBn = "বিষয়",
            bodyEn = "Body.",
            bodyBn = "বডি।"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<int> SeedTemplateAsync()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var templateId = Interlocked.Increment(ref _nextTemplateId);

        return await factory.SeedTemplateAsync(
            templateId,
            1,
            $"template_{Interlocked.Increment(ref _nextName)}");
    }

    private async Task<string> NameOfAsync(int templateId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetManagement.Data.FleetDbContext>();

        var template = await db.LetterTemplates.FirstAsync(candidate => candidate.Id == templateId);

        return template.Name;
    }

    private async Task<HttpClient> ClientForAsync(string userName, string role)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName,
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {body!.Token}");
        return client;
    }
}
