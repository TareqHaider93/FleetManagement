using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FleetManagement.Api.Tests.Letters;

/// <summary>
/// The dry run and the letter log. Stories 019 and 020.
/// </summary>
/// <remarks>
/// The fixture — and therefore the database — is shared by every test in the class, but each
/// test gets its own **company**. A rule only ever sees the drivers of its own company, so
/// one test's driver can never reach another test's answer.
/// </remarks>
public class DryRunAndLetterLogEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // The counters are static because xUnit builds a new instance of this class per test,
    // while the fixture — and therefore the database — is shared.
    private static int _nextCompanyId = 500;
    private static int _nextId = 12000;
    private static int _nextName = 12000;

    // AC19.1 — given an active rule, when I dry run it for a set of drivers, then the rendered
    // letters, in both languages, are returned.
    [Fact]
    public async Task a_dry_run_returns_the_rendered_letters()
    {
        var setup = await ArrangeAsync();

        // A second driver, in the other language, so the preview carries both.
        var otherDriverId = await AddDriverAsync(setup, PreferredLanguage.Bn, "Karim Mia");

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=dry", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<DryRunResponse>();

        body!.Mode.Should().Be("dry");
        body.RuleId.Should().Be(setup.RuleId);
        body.MatchedDrivers.Should().Be(2);

        body.Letters.Should().HaveCount(2);

        // The English driver's letter is rendered in English, with their own name in it.
        var english = body.Letters.Single(letter => letter.DriverId == setup.DriverId);
        english.Language.Should().Be("en");
        english.Status.Should().Be("wouldSend");
        english.Subject.Should().NotBeNullOrEmpty();
        english.Body.Should().NotBeNullOrEmpty();
        english.Body.Should().Contain("Rahim Uddin");

        // And the Bangla driver's letter is rendered in Bangla.
        var bangla = body.Letters.Single(letter => letter.DriverId == otherDriverId);
        bangla.Language.Should().Be("bn");
        bangla.Status.Should().Be("wouldSend");
        bangla.Subject.Should().NotBeNullOrEmpty();
        bangla.Body.Should().NotBeNullOrEmpty();
    }

    // AC19.2 — given the same dry run, when I check what was sent, then nothing was sent.
    [Fact]
    public async Task a_dry_run_sends_nothing()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=dry", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<DryRunResponse>();

        // Nothing was sent, so the count is zero.
        body!.Sent.Should().Be(0);
        body.Failed.Should().Be(0);

        // The transport was never reached — not disabled, not stubbed: never called.
        factory.Mailer.CallCount.Should().Be(0);

        // And no letter row was written, because no letter exists.
        (await LetterCountAsync(setup.CompanyId)).Should().Be(0);
    }

    // AC19.3 — given a dry run, when I inspect the log, then it is recorded as a dry run, so
    // HR can act on the output.
    [Fact]
    public async Task a_dry_run_is_recorded_in_the_log()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=dry", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // The trace is written, and it says this was a dry run.
        var runs = await RuleRunsAsync(setup.CompanyId);

        runs.Should().ContainSingle();
        runs[0].Mode.Should().Be(RunMode.Dry);
        runs[0].RuleId.Should().Be(setup.RuleId);
        runs[0].MatchedCount.Should().Be(1);

        // The counts are honest: nothing was sent, and nothing failed, because the transport
        // was never called.
        runs[0].SentCount.Should().Be(0);
        runs[0].FailedCount.Should().Be(0);

        // The run finished.
        runs[0].CompletedAtUtc.Should().NotBeNull();
    }

    // AC20.1 — given sent and suppressed letters, when I list them, then both appear, each with
    // its company, driver, rule, template, language and outcome.
    [Fact]
    public async Task the_log_shows_sent_and_suppressed_letters()
    {
        var setup = await ArrangeAsync();

        var sentId = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent,
            factory.Clock.UtcNow.AddDays(-5));

        var suppressedId = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.Bn,
            LetterStatus.Suppressed,
            suppressionReason: "The same letter was sent on 2026-12-08 and the cool-down of 30 day(s) has not passed.");

        var client = await ClientForAsync(setup);

        var response = await client.GetAsync("/api/v1/letters");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterListResponse>();

        body!.Letters.Should().Contain(letter => letter.Id == sentId);
        body.Letters.Should().Contain(letter => letter.Id == suppressedId);

        var sent = body.Letters.Single(letter => letter.Id == sentId);
        sent.DriverId.Should().Be(setup.DriverId);
        sent.RuleId.Should().Be(setup.RuleId);
        sent.TemplateId.Should().Be(setup.TemplateId);
        sent.Language.Should().Be("en");
        sent.Status.Should().Be("sent");
        sent.SentAtUtc.Should().NotBeNull();

        var suppressed = body.Letters.Single(letter => letter.Id == suppressedId);
        suppressed.Status.Should().Be("suppressed");

        // A suppressed letter carries its reason. A log entry with no reason is an unanswered
        // question.
        suppressed.SuppressionReason.Should().NotBeNullOrEmpty();
    }

    // AC20.2 — given a list of letters, when I request it, then it is paged.
    [Fact]
    public async Task the_log_is_paged()
    {
        var setup = await ArrangeAsync();

        for (var index = 0; index < 5; index++)
        {
            await factory.SeedLetterAsync(
                Interlocked.Increment(ref _nextId),
                setup.CompanyId,
                setup.DriverId,
                setup.RuleId,
                setup.TemplateId,
                PreferredLanguage.En,
                LetterStatus.Sent);
        }

        var client = await ClientForAsync(setup);

        var response = await client.GetAsync("/api/v1/letters?page=1&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterListResponse>();

        body!.Letters.Should().HaveCount(2);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(2);
        body.TotalCount.Should().Be(5);

        // The second page holds the next two, and the two pages do not overlap.
        var second = await client.GetAsync("/api/v1/letters?page=2&pageSize=2");
        var secondBody = await second.Content.ReadFromJsonAsync<LetterListResponse>();

        secondBody!.Letters.Should().HaveCount(2);
        secondBody.Page.Should().Be(2);

        var firstIds = body.Letters.Select(letter => letter.Id).ToList();
        secondBody.Letters.Should().NotContain(letter => firstIds.Contains(letter.Id));
    }

    // AC20.3 — given a list of letters, when I filter it, then it is filterable by driver, rule
    // and outcome.
    [Fact]
    public async Task the_log_is_filtered_by_driver_rule_and_outcome()
    {
        var setup = await ArrangeAsync();

        var otherDriverId = await AddDriverAsync(setup, PreferredLanguage.En, "Karim Mia");

        var otherRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            $"rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            setup.TemplateId,
            RuleStatus.Active,
            thresholdDays: 30,
            coolDownDays: 30);

        var mine = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent);

        var byDriver = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            otherDriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent);

        var byRule = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            otherRuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent);

        var failed = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Failed);

        var client = await ClientForAsync(setup);

        // By driver.
        var driverResponse = await client.GetAsync($"/api/v1/letters?driverId={setup.DriverId}");
        var driverBody = await driverResponse.Content.ReadFromJsonAsync<LetterListResponse>();

        driverBody!.Letters.Should().Contain(letter => letter.Id == mine);
        driverBody.Letters.Should().Contain(letter => letter.Id == byRule);
        driverBody.Letters.Should().Contain(letter => letter.Id == failed);
        driverBody.Letters.Should().NotContain(letter => letter.Id == byDriver);

        // By rule.
        var ruleResponse = await client.GetAsync($"/api/v1/letters?ruleId={otherRuleId}");
        var ruleBody = await ruleResponse.Content.ReadFromJsonAsync<LetterListResponse>();

        ruleBody!.Letters.Should().ContainSingle();
        ruleBody.Letters[0].Id.Should().Be(byRule);

        // By outcome.
        var statusResponse = await client.GetAsync("/api/v1/letters?status=failed");
        var statusBody = await statusResponse.Content.ReadFromJsonAsync<LetterListResponse>();

        statusBody!.Letters.Should().ContainSingle();
        statusBody.Letters[0].Id.Should().Be(failed);
    }

    // ---- The behavioural tests ---------------------------------------------------

    // A dry run does not consume the cool-down.
    [Fact]
    public async Task a_dry_run_does_not_consume_the_cool_down()
    {
        var setup = await ArrangeAsync();

        // A letter sent five days ago opens the window.
        await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent,
            factory.Clock.UtcNow.AddDays(-5));

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=dry", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // The window is where it was: the dry run wrote no letter and opened nothing.
        var afterDryRun = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);
        var liveBody = await afterDryRun.Content.ReadFromJsonAsync<LetterRunResponse>();

        // The driver is still inside the window, so the live run suppresses them — exactly as it
        // would have if the dry run had never happened.
        liveBody!.Suppressed.Should().Be(1);
        liveBody.Sent.Should().Be(0);
    }

    // The preview shows the letters the cool-down would suppress.
    [Fact]
    public async Task a_dry_run_shows_the_letters_the_cool_down_would_suppress()
    {
        var setup = await ArrangeAsync();

        await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent,
            factory.Clock.UtcNow.AddDays(-5));

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=dry", null);
        var body = await response.Content.ReadFromJsonAsync<DryRunResponse>();

        body!.Suppressed.Should().Be(1);
        body.Letters.Should().ContainSingle();

        var letter = body.Letters[0];
        letter.Status.Should().Be("wouldSuppress");
        letter.SuppressionReason.Should().NotBeNullOrEmpty();

        // The preview is not a lie: a suppressed letter carries no text, because there would be
        // no text to send.
        letter.Subject.Should().BeNull();
        letter.Body.Should().BeNull();
    }

    // The dry run renders the real driver details.
    [Fact]
    public async Task a_dry_run_renders_the_real_driver_details()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=dry", null);
        var body = await response.Content.ReadFromJsonAsync<DryRunResponse>();

        var letter = body!.Letters.Single();

        // The driver's own name, the actual document number and the actual expiry date — not
        // a placeholder.
        letter.Body.Should().Contain("Rahim Uddin");
        letter.Body.Should().Contain($"DL-{setup.TruckId}");
        letter.Body.Should().Contain(factory.Clock.DhakaToday.AddDays(10).ToString("yyyy-MM-dd"));
    }

    // A typo in the mode is refused and named.
    [Fact]
    public async Task an_unknown_mode_is_refused_and_named()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run?mode=diry", null);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        error!.Errors.Should().ContainSingle();
        error.Errors[0].Field.Should().Be("mode");

        // The dangerous direction is a typo answered with a live run, so nothing was sent.
        factory.Mailer.CallCount.Should().Be(0);
        (await LetterCountAsync(setup.CompanyId)).Should().Be(0);
    }

    // The log shows only the caller's own company's letters.
    [Fact]
    public async Task the_log_does_not_show_another_companys_letters()
    {
        var setup = await ArrangeAsync();

        var blueCompanyId = Interlocked.Increment(ref _nextCompanyId);
        await factory.SeedCompanyAsync(blueCompanyId, $"Blue Ocean {blueCompanyId}");

        var blueDriverId = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(blueDriverId, blueCompanyId, $"Blue Driver {blueDriverId}");

        var blueTruckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(blueTruckId, blueCompanyId, $"DHA-BLUE-{blueTruckId}");

        var blueTemplateId = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId),
            blueCompanyId,
            $"blue_template_{Interlocked.Increment(ref _nextName)}");

        var blueRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextId),
            blueCompanyId,
            $"blue_rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            blueTemplateId,
            RuleStatus.Active);

        var theirs = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            blueCompanyId,
            blueDriverId,
            blueRuleId,
            blueTemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent);

        var client = await ClientForAsync(setup);

        var response = await client.GetAsync("/api/v1/letters");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterListResponse>();

        body!.Letters.Should().NotContain(letter => letter.Id == theirs);
    }

    // The log does not carry the letter text.
    [Fact]
    public async Task the_log_does_not_carry_the_letter_text()
    {
        var setup = await ArrangeAsync();

        await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent);

        var client = await ClientForAsync(setup);

        var response = await client.GetAsync("/api/v1/letters");
        var json = await response.Content.ReadAsStringAsync();

        // The log is read over a shoulder, so it carries the outcome and not the words.
        json.Should().NotContain("Subject");
        json.Should().NotContain("Body");
        json.Should().NotContain("Dear");
        json.Should().NotContain("Rahim");
    }

    // A live run is traced too.
    [Fact]
    public async Task a_live_run_is_still_traced()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var runs = await RuleRunsAsync(setup.CompanyId);

        runs.Should().ContainSingle();
        runs[0].Mode.Should().Be(RunMode.Live);
        runs[0].SentCount.Should().Be(1);
        runs[0].MatchedCount.Should().Be(1);
        runs[0].CompletedAtUtc.Should().NotBeNull();
    }

    // The default mode is a live run.
    [Fact]
    public async Task the_run_defaults_to_a_live_run()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Mode.Should().Be("live");
        body.Sent.Should().Be(1);

        factory.Mailer.CallCount.Should().Be(1);
    }

    // An unknown status filter is refused and named, rather than answered with an empty list.
    [Fact]
    public async Task an_unknown_status_filter_is_refused_and_named()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.GetAsync("/api/v1/letters?status=delivered");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        error!.Errors.Should().ContainSingle();
        error.Errors[0].Field.Should().Be("status");
    }

    // A bad page is refused and named.
    [Fact]
    public async Task a_bad_page_is_refused_and_named()
    {
        var setup = await ArrangeAsync();

        var client = await ClientForAsync(setup);

        var response = await client.GetAsync("/api/v1/letters?page=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        error!.Errors.Should().ContainSingle();
        error.Errors[0].Field.Should().Be("page");
    }

    // A dry run over fifty drivers finishes well inside two seconds.
    [Fact]
    public async Task a_dry_run_over_fifty_drivers_completes_within_two_seconds()
    {
        factory.Mailer.Reset();
        factory.Delay.Reset();

        var companyId = Interlocked.Increment(ref _nextCompanyId);
        await factory.SeedCompanyAsync(companyId, $"Company {companyId}");
        await factory.SeedUserAsync($"bulk_{companyId}", companyId, Roles.HrOfficer);

        var templateId = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId),
            companyId,
            $"bulk_template_{Interlocked.Increment(ref _nextName)}");

        var truckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(truckId, companyId, $"DHA-BULK-{truckId}");
        await factory.SeedDocumentAsync(
            truckId,
            companyId,
            DocumentType.Licence,
            factory.Clock.DhakaToday.AddDays(10),
            $"DL-BULK-{truckId}");

        for (var index = 0; index < 50; index++)
        {
            // The id is captured, so the truck is set on the driver that was just created.
            var driverId = Interlocked.Increment(ref _nextId);

            await factory.SeedDriverAsync(
                driverId,
                companyId,
                $"Bulk Driver {index}",
                preferredLanguage: index % 2 == 0 ? PreferredLanguage.En : PreferredLanguage.Bn);

            await SetDriverTruckAsync(driverId, truckId);
        }

        var ruleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextId),
            companyId,
            $"bulk_rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            templateId,
            RuleStatus.Active,
            thresholdDays: 30);

        var client = await ClientForAsync($"bulk_{companyId}", Roles.HrOfficer);

        var started = DateTime.UtcNow;

        var response = await client.PostAsync($"/api/v1/letter-rules/{ruleId}/run?mode=dry", null);

        var elapsed = DateTime.UtcNow - started;

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<DryRunResponse>();

        body!.MatchedDrivers.Should().Be(50);
        body.Sent.Should().Be(0);

        elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }

    // ---- The arrangement ---------------------------------------------------------

    /// <summary>
    /// The rows a run needs: a company, an HR officer, a template, an active rule, a truck with
    /// a licence that expires inside the rule's threshold, and a driver who drives it.
    /// </summary>
    private async Task<DispatchSetup> ArrangeAsync()
    {
        // The transport and the delay provider are shared by every test in the class, so each
        // test starts them from their beginning state.
        factory.Mailer.Reset();
        factory.Delay.Reset();

        var companyId = Interlocked.Increment(ref _nextCompanyId);
        var userName = $"hr_{companyId}";

        await factory.SeedCompanyAsync(companyId, $"Company {companyId}");
        await factory.SeedUserAsync(userName, companyId, Roles.HrOfficer);

        var templateId = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId),
            companyId,
            $"template_{Interlocked.Increment(ref _nextName)}");

        var truckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(truckId, companyId, $"DHA-{truckId}-ACME");

        var documentId = await factory.SeedDocumentAsync(
            truckId,
            companyId,
            DocumentType.Licence,
            factory.Clock.DhakaToday.AddDays(10),
            $"DL-{truckId}");

        var driverId = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(driverId, companyId, "Rahim Uddin", preferredLanguage: PreferredLanguage.En);
        await SetDriverTruckAsync(driverId, truckId);

        var ruleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextId),
            companyId,
            $"rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            templateId,
            RuleStatus.Active,
            thresholdDays: 30,
            coolDownDays: 30);

        return new DispatchSetup(companyId, userName, ruleId, driverId, truckId, templateId, documentId);
    }

    /// <summary>
    /// Adds a second driver to the same company and truck.
    /// </summary>
    private async Task<int> AddDriverAsync(DispatchSetup setup, PreferredLanguage language, string name)
    {
        var driverId = Interlocked.Increment(ref _nextId);

        await factory.SeedDriverAsync(driverId, setup.CompanyId, name, preferredLanguage: language);
        await SetDriverTruckAsync(driverId, setup.TruckId);

        return driverId;
    }

    private sealed record DispatchSetup(
        int CompanyId,
        string UserName,
        int RuleId,
        int DriverId,
        int TruckId,
        int TemplateId,
        int DocumentId);

    private async Task SetDriverTruckAsync(int driverId, int truckId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        var driver = await db.Drivers.FirstAsync(candidate => candidate.Id == driverId);
        driver.TruckId = truckId;

        await db.SaveChangesAsync();
    }

    private async Task<int> LetterCountAsync(int companyId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return await db.Letters.CountAsync(letter => letter.ClientCompanyId == companyId);
    }

    private async Task<List<RuleRun>> RuleRunsAsync(int companyId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return await db.RuleRuns
            .Where(run => run.ClientCompanyId == companyId)
            .OrderBy(run => run.Id)
            .ToListAsync();
    }

    private async Task<HttpClient> ClientForAsync(DispatchSetup setup) =>
        await ClientForAsync(setup.UserName, Roles.HrOfficer);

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
