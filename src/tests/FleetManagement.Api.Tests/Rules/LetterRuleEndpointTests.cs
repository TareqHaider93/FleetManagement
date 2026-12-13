using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Rules;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FleetManagement.Api.Tests.Rules;

/// <summary>
/// The letter rule endpoints. Stories 013, 014 and 015.
/// </summary>
/// <remarks>
/// The fixture is shared by every test in the class, so each test takes its own rule id and
/// its own name. A shared name would make one test's rule collide with another's, and a shared
/// trigger would make one test's activation retire another test's rule.
/// </remarks>
public class LetterRuleEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Each test gets its own rule, so one test's rule never reaches another's answer. The
    // counter is static because xUnit builds a new instance of this class per test, while the
    // fixture — and therefore the database — is shared.
    private static int _nextRuleId = 9400;
    private static int _nextName = 9400;

    // AC13.1 — a rule naming a known template, a known trigger and a valid threshold is stored
    // as a draft and validated.
    [Fact]
    public async Task a_valid_rule_is_stored_as_a_draft_and_validated()
    {
        var templateId = await SeedTemplateAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"rule_{Interlocked.Increment(ref _nextName)}",
            triggerType = "LicenceExpiring",
            thresholdDays = 30,
            severity = "Warning",
            coolDownDays = 30,
            condition = new { documentType = "licence" },
            templateId
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<LetterRuleResponse>();

        body!.Name.Should().StartWith("rule_");
        body.TriggerType.Should().Be("LicenceExpiring");
        body.ThresholdDays.Should().Be(30);
        body.Severity.Should().Be("Warning");
        body.CoolDownDays.Should().Be(30);
        body.TemplateId.Should().Be(templateId);
        body.Status.Should().Be("draft");
        body.ActivatedAtUtc.Should().BeNull();

        // The rule is data, not code: a trigger, a threshold, a template, a cool-down and a
        // whitelisted condition object.
        body.Condition.GetProperty("documentType").GetString().Should().Be("licence");
    }

    // AC13.4 — the saved rule is data: a trigger, a threshold, a template, a cool-down and a
    // whitelisted condition object — and it comes back exactly as it was stored.
    [Fact]
    public async Task a_saved_rule_is_data_and_comes_back_as_it_was_stored()
    {
        var templateId = await SeedTemplateAsync();
        var name = $"data_rule_{Interlocked.Increment(ref _nextName)}";
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var created = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name,
            triggerType = "InsuranceExpiring",
            thresholdDays = 45,
            severity = "Critical",
            coolDownDays = 60,
            condition = new { truckId = 4 },
            templateId
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await created.Content.ReadFromJsonAsync<LetterRuleResponse>();
        var ruleId = body!.Id;

        var reread = await client.GetFromJsonAsync<LetterRuleResponse>(
            $"/api/v1/letter-rules/{ruleId}");

        reread!.Name.Should().Be(name);
        reread.TriggerType.Should().Be("InsuranceExpiring");
        reread.ThresholdDays.Should().Be(45);
        reread.Severity.Should().Be("Critical");
        reread.CoolDownDays.Should().Be(60);
        reread.TemplateId.Should().Be(templateId);
        reread.Condition.GetProperty("truckId").GetInt32().Should().Be(4);
        reread.Status.Should().Be("draft");
    }

    // AC13.2 — a rule naming a template that does not exist is refused, naming the template.
    [Fact]
    public async Task a_template_that_does_not_exist_is_refused_and_named()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"no_template_{Interlocked.Increment(ref _nextName)}",
            triggerType = "LicenceExpiring",
            thresholdDays = 30,
            severity = "Warning",
            coolDownDays = 30,
            condition = new { },
            templateId = 987654
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be("templateId");
    }

    // AC13.3 — an out-of-range threshold or a negative cool-down is refused, naming the bad
    // field.
    [Theory]
    [InlineData(-1, 30, "thresholdDays")]
    [InlineData(366, 30, "thresholdDays")]
    [InlineData(30, -1, "coolDownDays")]
    public async Task a_bad_number_is_refused_and_names_the_field(
        int thresholdDays,
        int coolDownDays,
        string expectedField)
    {
        var templateId = await SeedTemplateAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"bad_number_{Interlocked.Increment(ref _nextName)}",
            triggerType = "LicenceExpiring",
            thresholdDays,
            severity = "Warning",
            coolDownDays,
            condition = new { },
            templateId
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be(expectedField);
    }

    // A condition object with an unknown key is refused, naming the key.
    [Fact]
    public async Task a_condition_with_an_unknown_key_is_refused_and_named()
    {
        var templateId = await SeedTemplateAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"bad_condition_{Interlocked.Increment(ref _nextName)}",
            triggerType = "LicenceExpiring",
            thresholdDays = 30,
            severity = "Warning",
            coolDownDays = 30,
            condition = new { sendOnFriday = true },
            templateId
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be("condition");
        body.Errors[0].Message.Should().Contain("sendOnFriday");
    }

    // An unknown trigger is refused, naming the trigger.
    [Fact]
    public async Task an_unknown_trigger_is_refused_and_named()
    {
        var templateId = await SeedTemplateAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"bad_trigger_{Interlocked.Increment(ref _nextName)}",
            triggerType = "moonPhase",
            thresholdDays = 30,
            severity = "Warning",
            coolDownDays = 30,
            condition = new { },
            templateId
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be("triggerType");
    }

    // AC11.3 — a template that cannot render in both languages is refused.
    [Fact]
    public async Task a_template_that_cannot_render_in_both_languages_is_refused()
    {
        var templateId = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextRuleId),
            1,
            $"one_language_{Interlocked.Increment(ref _nextName)}",
            bodyBn: "   ");

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"one_language_rule_{Interlocked.Increment(ref _nextName)}",
            triggerType = "LicenceExpiring",
            thresholdDays = 30,
            severity = "Warning",
            coolDownDays = 30,
            condition = new { },
            templateId
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be("templateId");
    }

    // AC14.1 — activating a validated draft makes it active.
    [Fact]
    public async Task activating_a_draft_makes_it_active()
    {
        var ruleId = await SeedRuleAsync(TriggerType.LicenceExpiring);
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsync($"/api/v1/letter-rules/{ruleId}/activate", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRuleResponse>();

        body!.Status.Should().Be("active");
        body.ActivatedAtUtc.Should().NotBeNull();
        body.RetiredAtUtc.Should().BeNull();
    }

    // AC14.2 — activating a new rule for a trigger retires the old one in the same operation,
    // so exactly one is active.
    [Fact]
    public async Task activating_a_second_rule_for_one_trigger_retires_the_first()
    {
        var trigger = TriggerType.RegistrationExpiring;

        var firstId = await SeedRuleAsync(trigger);
        var secondId = await SeedRuleAsync(trigger);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        // The first activation makes the first rule active.
        var firstActivation = await client.PostAsync($"/api/v1/letter-rules/{firstId}/activate", null);
        firstActivation.StatusCode.Should().Be(HttpStatusCode.OK);

        // The second activation replaces it.
        var secondActivation = await client.PostAsync($"/api/v1/letter-rules/{secondId}/activate", null);
        secondActivation.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await secondActivation.Content.ReadFromJsonAsync<LetterRuleResponse>();
        second!.Status.Should().Be("active");

        // The first rule was retired, not deleted — it keeps its row and gains a date.
        var first = await client.GetFromJsonAsync<LetterRuleResponse>(
            $"/api/v1/letter-rules/{firstId}");

        first!.Status.Should().Be("retired");
        first.RetiredAtUtc.Should().NotBeNull();

        // Exactly one is active for the trigger.
        var active = await ActiveCountAsync(trigger);
        active.Should().Be(1);
    }

    // AC14.3 — an activation that would leave two active rules is refused by the database
    // constraint, so the state can never be reached.
    [Fact]
    public async Task the_database_refuses_a_second_active_rule_for_one_trigger()
    {
        var trigger = TriggerType.InsuranceExpiring;

        var firstId = await SeedRuleAsync(trigger);
        var secondId = await SeedRuleAsync(trigger);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        await client.PostAsync($"/api/v1/letter-rules/{firstId}/activate", null);

        // The second activation retires the first in the same transaction, so the index never
        // sees two active rows. The refusal is proved by writing the clash directly — which is
        // what the database constraint is there to stop.
        var clash = await TryActivateWithoutRetiringAsync(secondId);

        clash.Should().BeFalse();
        (await ActiveCountAsync(trigger)).Should().Be(1);
    }

    // AC14.4 — a draft rule sends nothing. It is not the active rule for its trigger, so the
    // evaluator would never read it.
    [Fact]
    public async Task a_draft_rule_is_not_the_active_rule_for_its_trigger()
    {
        var trigger = TriggerType.LicenceExpired;

        var draftId = await SeedRuleAsync(trigger);

        var active = await ActiveRuleIdAsync(trigger);

        active.Should().NotBe(draftId);
        active.Should().BeNull();
    }

    // AC15.1 — two rules for one company and one trigger cannot both be active.
    [Fact]
    public async Task two_rules_for_one_trigger_in_one_company_cannot_both_be_active()
    {
        var trigger = TriggerType.RegistrationExpired;

        var firstId = await SeedRuleAsync(trigger);
        var secondId = await SeedRuleAsync(trigger);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        await client.PostAsync($"/api/v1/letter-rules/{firstId}/activate", null);
        await client.PostAsync($"/api/v1/letter-rules/{secondId}/activate", null);

        (await ActiveCountAsync(trigger)).Should().Be(1);
    }

    // AC15.2 — the same trigger in two different client companies can both be active, because
    // the rule is scoped per company.
    [Fact]
    public async Task the_same_trigger_in_two_companies_can_both_be_active()
    {
        var trigger = TriggerType.LicenceExpiring;

        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);
        await factory.SeedUserAsync("blue.hr", 2, Roles.HrOfficer);

        var acmeTemplate = await SeedTemplateAsync(1);
        var blueTemplate = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextRuleId),
            2,
            $"blue_template_{Interlocked.Increment(ref _nextName)}");

        var acmeRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextRuleId),
            1,
            $"acme_rule_{Interlocked.Increment(ref _nextName)}",
            trigger,
            acmeTemplate);

        var blueRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextRuleId),
            2,
            $"blue_rule_{Interlocked.Increment(ref _nextName)}",
            trigger,
            blueTemplate);

        var acmeClient = await ClientForAsync("acme.hr", Roles.HrOfficer);
        var blueClient = await ClientForAsync("blue.hr", Roles.HrOfficer);

        var acmeActivation = await acmeClient.PostAsync($"/api/v1/letter-rules/{acmeRuleId}/activate", null);
        acmeActivation.StatusCode.Should().Be(HttpStatusCode.OK);

        var blueActivation = await blueClient.PostAsync($"/api/v1/letter-rules/{blueRuleId}/activate", null);
        blueActivation.StatusCode.Should().Be(HttpStatusCode.OK);

        // Both are active. The company is part of the clash key.
        var acme = await acmeClient.GetFromJsonAsync<LetterRuleResponse>(
            $"/api/v1/letter-rules/{acmeRuleId}");
        var blue = await blueClient.GetFromJsonAsync<LetterRuleResponse>(
            $"/api/v1/letter-rules/{blueRuleId}");

        acme!.Status.Should().Be("active");
        blue!.Status.Should().Be("active");
    }

    // A rule of another company is a 404, never a 403.
    [Fact]
    public async Task a_rule_of_another_company_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var blueTemplate = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextRuleId),
            2,
            $"blue_template_{Interlocked.Increment(ref _nextName)}");

        var blueRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextRuleId),
            2,
            $"blue_rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            blueTemplate);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.GetAsync($"/api/v1/letter-rules/{blueRuleId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    // The list shows only the caller's own company's rules.
    [Fact]
    public async Task the_rule_list_shows_only_the_callers_own_company()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);

        var templateId = await SeedTemplateAsync();

        var mine = await SeedRuleAsync(TriggerType.LicenceExpiring, templateId);

        var blueTemplate = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextRuleId),
            2,
            $"blue_template_{Interlocked.Increment(ref _nextName)}");

        var theirs = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextRuleId),
            2,
            $"blue_rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            blueTemplate);

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.GetAsync("/api/v1/letter-rules");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRuleListResponse>();

        body!.Items.Should().Contain(rule => rule.Id == mine);
        body.Items.Should().NotContain(rule => rule.Id == theirs);
    }

    // A driver may not write a rule — the wording is HR's business.
    [Fact]
    public async Task a_driver_may_not_write_a_rule()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver);

        var templateId = await SeedTemplateAsync();
        var client = await ClientForAsync("acme.driver1", Roles.Driver);

        var response = await client.PostAsJsonAsync("/api/v1/letter-rules", new
        {
            name = $"driver_rule_{Interlocked.Increment(ref _nextName)}",
            triggerType = "LicenceExpiring",
            thresholdDays = 30,
            severity = "Warning",
            coolDownDays = 30,
            condition = new { },
            templateId
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<int> SeedTemplateAsync(int clientCompanyId = 1)
    {
        await factory.SeedCompanyAsync(clientCompanyId, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.hr", clientCompanyId, Roles.HrOfficer);

        return await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextRuleId),
            clientCompanyId,
            $"template_{Interlocked.Increment(ref _nextName)}");
    }

    private async Task<int> SeedRuleAsync(TriggerType trigger, int? templateId = null)
    {
        var template = templateId ?? await SeedTemplateAsync();

        return await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextRuleId),
            1,
            $"rule_{Interlocked.Increment(ref _nextName)}",
            trigger,
            template);
    }

    /// <summary>
    /// Writes a second active rule for one trigger directly, which is what the filtered unique
    /// index exists to refuse.
    /// </summary>
    private async Task<bool> TryActivateWithoutRetiringAsync(int ruleId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetManagement.Data.FleetDbContext>();

        var rule = await db.LetterRules.FirstAsync(candidate => candidate.Id == ruleId);
        rule.Status = RuleStatus.Active;

        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    private async Task<int> ActiveCountAsync(TriggerType trigger)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetManagement.Data.FleetDbContext>();

        return await db.LetterRules
            .CountAsync(rule => rule.TriggerType == trigger && rule.Status == RuleStatus.Active);
    }

    private async Task<int?> ActiveRuleIdAsync(TriggerType trigger)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetManagement.Data.FleetDbContext>();

        var rule = await db.LetterRules
            .FirstOrDefaultAsync(candidate => candidate.TriggerType == trigger
                && candidate.Status == RuleStatus.Active);

        return rule?.Id;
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
