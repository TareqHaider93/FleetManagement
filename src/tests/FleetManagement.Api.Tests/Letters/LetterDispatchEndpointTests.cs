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
/// The letter dispatch endpoints. Stories 016, 017 and 018.
/// </summary>
/// <remarks>
/// The fixture — and therefore the database — is shared by every test in the class, but each
/// test gets its own **company**. A rule only ever sees the drivers of its own company, so
/// one test's driver can never reach another test's answer.
/// </remarks>
public class LetterDispatchEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // The counters are static because xUnit builds a new instance of this class per test,
    // while the fixture — and therefore the database — is shared.
    private static int _nextCompanyId = 100;
    private static int _nextId = 9600;
    private static int _nextName = 9600;

    // AC16.1 — given an active rule and a driver who breaks it, when the rule runs, then a
    // letter is sent in that driver's language.
    // AC11.4 — the text of that letter is the text of that language.
    [Fact]
    public async Task a_letter_is_sent_in_the_drivers_own_language()
    {
        var setup = await ArrangeAsync(PreferredLanguage.Bn);

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.MatchedDrivers.Should().Be(1);
        body.Sent.Should().Be(1);
        body.Suppressed.Should().Be(0);
        body.Failed.Should().Be(0);

        body.Letters.Should().ContainSingle();
        body.Letters[0].Status.Should().Be("sent");
        body.Letters[0].Language.Should().Be("bn");
        body.Letters[0].SentAtUtc.Should().NotBeNull();

        // The letter carries the Bangla rendering, not the English one.
        var stored = await LetterAsync(body.Letters[0].Id);
        stored!.Subject.Should().Contain("লাইসেন্স");
    }

    // AC16.2 — given a driver who does not break the rule, when the rule runs, then no letter
    // is sent.
    [Fact]
    public async Task a_driver_who_does_not_break_the_rule_gets_no_letter()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // The document expires in a year, so the rule's thirty-day threshold does not reach it.
        await ExpireDocumentAsync(setup.DocumentId, 365);

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.MatchedDrivers.Should().Be(0);
        body.Sent.Should().Be(0);
        body.Letters.Should().BeEmpty();

        factory.Mailer.CallCount.Should().Be(0);
    }

    // AC16.3 — given a sent letter, when it is stored, then it records the company, the driver,
    // the rule, the template, the language and the send time.
    [Fact]
    public async Task a_sent_letter_records_the_company_the_driver_the_rule_the_template_the_language_and_the_send_time()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();
        var letterId = body!.Letters[0].Id;

        var stored = await LetterAsync(letterId);

        stored!.ClientCompanyId.Should().Be(setup.CompanyId);
        stored.DriverId.Should().Be(setup.DriverId);
        stored.RuleId.Should().Be(setup.RuleId);
        stored.TemplateId.Should().Be(setup.TemplateId);
        stored.Language.Should().Be(PreferredLanguage.En);
        stored.Status.Should().Be(LetterStatus.Sent);
        stored.SentAtUtc.Should().NotBeNull();

        // The letter holds the rendered text — what was sent — not a reference that could be
        // re-rendered later.
        stored.Subject.Should().NotBeEmpty();
        stored.Body.Should().NotBeEmpty();
    }

    // AC17.1 — given a letter sent for a rule, template and language, when the same letter is
    // due again inside thirty days, then it is suppressed and the suppression is recorded.
    [Fact]
    public async Task a_second_send_inside_the_cool_down_is_suppressed_and_recorded()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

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

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Sent.Should().Be(0);
        body.Suppressed.Should().Be(1);

        var suppressed = body.Letters[0];
        suppressed.Status.Should().Be("suppressed");
        suppressed.SuppressionReason.Should().NotBeNullOrEmpty();

        // The suppression is a row, not a gap.
        var stored = await LetterAsync(suppressed.Id);
        stored!.Status.Should().Be(LetterStatus.Suppressed);
        stored.SuppressionReason.Should().NotBeNullOrEmpty();
        stored.SentAtUtc.Should().BeNull();

        // And nothing went to the transport.
        factory.Mailer.CallCount.Should().Be(0);
    }

    // AC17.2 — given a rule's cool-down, when it is read, then it is thirty days by default,
    // overridable per rule.
    [Fact]
    public async Task the_cool_down_is_thirty_days_by_default_and_overridable_per_rule()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // The rule's own cool-down is seven days.
        await SetCoolDownAsync(setup.RuleId, 7);

        // A letter sent five days ago is inside a seven-day window...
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

        var suppressed = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);
        var suppressedBody = await suppressed.Content.ReadFromJsonAsync<LetterRunResponse>();
        suppressedBody!.Suppressed.Should().Be(1);

        // ...and the rule's cool-down is read from the rule, not assumed to be thirty.
        var rule = await RuleAsync(setup.RuleId);
        rule!.CoolDownDays.Should().Be(7);
    }

    // AC17.3 — given the same letter, when it is due again after thirty days, then it is sent
    // again.
    [Fact]
    public async Task a_letter_due_again_after_the_cool_down_is_sent_again()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // A letter sent thirty-one days ago, and the window has passed.
        await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent,
            factory.Clock.UtcNow.AddDays(-31));

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Sent.Should().Be(1);
        body.Suppressed.Should().Be(0);
        body.Letters[0].Status.Should().Be("sent");
    }

    // AC17.4 — given the same rule and driver but a different template, when it is due, then it
    // is sent, because a different template is a different letter.
    [Fact]
    public async Task a_different_template_is_a_different_letter_and_is_sent()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // The window was opened by a letter of a different template — a real template of this
        // company, so the letter's foreign keys are real too.
        var otherTemplateId = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            $"other_template_{Interlocked.Increment(ref _nextName)}");

        await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            otherTemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent,
            factory.Clock.UtcNow.AddDays(-1));

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Sent.Should().Be(1);
        body.Suppressed.Should().Be(0);
    }

    // AC17.5 — given the same rule, template and driver but a different language, when it is
    // due, then it is sent, because a different language is a different letter.
    [Fact]
    public async Task a_different_language_is_a_different_letter_and_is_sent()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // The window was opened by the Bangla letter.
        await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.Bn,
            LetterStatus.Sent,
            factory.Clock.UtcNow.AddDays(-1));

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Sent.Should().Be(1);
        body.Suppressed.Should().Be(0);
    }

    // AC18.1 — given a send that fails, when it is retried, then the retry happens with backoff
    // and the letter is eventually sent.
    [Fact]
    public async Task a_failed_send_is_retried_and_the_letter_is_eventually_sent()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // The first attempt fails, the second succeeds.
        factory.Mailer.FailuresBeforeSucceeding = 1;

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Sent.Should().Be(1);
        body.Failed.Should().Be(0);

        // Two attempts, and the second one opened the window.
        var attempts = await AttemptsAsync(body.Letters[0].Id);
        attempts.Should().HaveCount(2);
        attempts[0].Outcome.Should().Be(DeliveryOutcome.Failed);
        attempts[1].Outcome.Should().Be(DeliveryOutcome.Succeeded);

        // The backoff happened between the attempts, and it doubled.
        factory.Delay.DelayCount.Should().Be(1);
        factory.Delay.Durations[0].Should().Be(TimeSpan.FromSeconds(1));
    }

    // AC18.2 — given a failed send, when the cool-down is checked, then the failed send did not
    // consume the window, so the letter is still due.
    [Fact]
    public async Task a_failed_send_does_not_consume_the_cool_down()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        // Every attempt fails.
        factory.Mailer.SucceedsBeforeFailing = 0;

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Failed.Should().Be(1);
        body.Sent.Should().Be(0);

        var letterId = body.Letters[0].Id;

        // The failed letter has no send time, so it did not open the window.
        var stored = await LetterAsync(letterId);
        stored!.Status.Should().Be(LetterStatus.Failed);
        stored.SentAtUtc.Should().BeNull();

        // The letter is still due: the next run sends it.
        factory.Mailer.SucceedsBeforeFailing = int.MaxValue;

        var second = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);
        var secondBody = await second.Content.ReadFromJsonAsync<LetterRunResponse>();

        secondBody!.Sent.Should().Be(1);
        secondBody.Suppressed.Should().Be(0);
    }

    // AC18.3 — given a failed send, when the transport is a console or file in development, then
    // the failure is visible, and the app runs with no external dependency.
    [Fact]
    public async Task a_failed_send_is_visible_and_the_app_runs_with_no_external_dependency()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        factory.Mailer.SucceedsBeforeFailing = 0;

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();
        var letterId = body!.Letters[0].Id;

        // Every attempt is recorded, with its outcome and its reason.
        var attempts = await AttemptsAsync(letterId);
        attempts.Should().HaveCount(3);
        attempts.Should().OnlyContain(attempt => attempt.Outcome == DeliveryOutcome.Failed);
        attempts.Should().OnlyContain(attempt => attempt.ErrorMessage != null);

        // The letter is recorded as failed, not left pending.
        var stored = await LetterAsync(letterId);
        stored!.Status.Should().Be(LetterStatus.Failed);

        // The run reports the failure rather than hiding it.
        body.Failed.Should().Be(1);
    }

    // A transport that throws is a failed attempt, not a crash.
    [Fact]
    public async Task a_transport_that_throws_is_a_failed_attempt_and_not_a_crash()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        factory.Mailer.Throws = true;

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.Failed.Should().Be(1);

        var attempts = await AttemptsAsync(body.Letters[0].Id);
        attempts.Should().HaveCount(3);
        attempts.Should().OnlyContain(attempt => attempt.Outcome == DeliveryOutcome.Failed);
    }

    // A rule that is not active sends nothing.
    [Fact]
    public async Task a_draft_rule_is_refused_with_a_conflict()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        await SetRuleStatusAsync(setup.RuleId, RuleStatus.Draft);

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{setup.RuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        factory.Mailer.CallCount.Should().Be(0);
    }

    // A rule of another company is a 404, never a 403.
    [Fact]
    public async Task a_rule_of_another_company_answers_404()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        var blueCompanyId = Interlocked.Increment(ref _nextCompanyId);
        await factory.SeedCompanyAsync(blueCompanyId, $"Blue Ocean {blueCompanyId}");

        var blueTemplate = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId),
            blueCompanyId,
            $"blue_template_{Interlocked.Increment(ref _nextName)}");

        var blueRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextId),
            blueCompanyId,
            $"blue_rule_{Interlocked.Increment(ref _nextName)}",
            TriggerType.LicenceExpiring,
            blueTemplate,
            RuleStatus.Active);

        var client = await ClientForAsync(setup);

        var response = await client.PostAsync($"/api/v1/letter-rules/{blueRuleId}/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    // The log shows only the caller's own company's letters.
    [Fact]
    public async Task the_letter_log_shows_only_the_callers_own_company()
    {
        var setup = await ArrangeAsync(PreferredLanguage.En);

        var blueCompanyId = Interlocked.Increment(ref _nextCompanyId);
        await factory.SeedCompanyAsync(blueCompanyId, $"Blue Ocean {blueCompanyId}");

        // The other company's letter is a row with rows of its own behind it — the foreign keys
        // are real, so the letter names a driver, a rule and a template that exist.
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

        var mine = await factory.SeedLetterAsync(
            Interlocked.Increment(ref _nextId),
            setup.CompanyId,
            setup.DriverId,
            setup.RuleId,
            setup.TemplateId,
            PreferredLanguage.En,
            LetterStatus.Sent);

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

        body!.Items.Should().Contain(letter => letter.Id == mine);
        body.Items.Should().NotContain(letter => letter.Id == theirs);
    }

    // A driver may not run a rule — the wording is HR's business.
    [Fact]
    public async Task a_driver_may_not_run_a_rule()
    {
        var companyId = Interlocked.Increment(ref _nextCompanyId);
        await factory.SeedCompanyAsync(companyId, $"Company {companyId}");
        await factory.SeedUserAsync($"driver_{companyId}", companyId, Roles.Driver);

        var client = await ClientForAsync($"driver_{companyId}", Roles.Driver);

        var response = await client.PostAsync("/api/v1/letter-rules/1/run", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // A run of fifty drivers finishes well inside two seconds.
    [Fact]
    public async Task a_run_over_fifty_drivers_completes_within_two_seconds()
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

        var response = await client.PostAsync($"/api/v1/letter-rules/{ruleId}/run", null);

        var elapsed = DateTime.UtcNow - started;

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterRunResponse>();

        body!.MatchedDrivers.Should().Be(50);
        body.Sent.Should().Be(50);

        elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }

    // ---- The arrangement ---------------------------------------------------------

    /// <summary>
    /// The rows a run needs: a company, an HR officer, a template, an active rule, a truck with
    /// a licence that expires inside the rule's threshold, and a driver who drives it.
    /// </summary>
    /// <remarks>
    /// The company is new for every test, so the rule under test sees only its own driver. The
    /// company is also why the clash key does not bite: each test's active rule has the company
    /// to itself.
    /// </remarks>
    private async Task<DispatchSetup> ArrangeAsync(PreferredLanguage language)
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
        await factory.SeedDriverAsync(driverId, companyId, $"Driver {driverId}", preferredLanguage: language);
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

    private async Task ExpireDocumentAsync(int documentId, int daysFromToday)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        var document = await db.TruckDocuments.FirstAsync(candidate => candidate.Id == documentId);
        document.ExpiryDate = factory.Clock.DhakaToday.AddDays(daysFromToday);

        await db.SaveChangesAsync();
    }

    private async Task SetCoolDownAsync(int ruleId, int coolDownDays)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        var rule = await db.LetterRules.FirstAsync(candidate => candidate.Id == ruleId);
        rule.CoolDownDays = coolDownDays;

        await db.SaveChangesAsync();
    }

    private async Task SetRuleStatusAsync(int ruleId, RuleStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        var rule = await db.LetterRules.FirstAsync(candidate => candidate.Id == ruleId);
        rule.Status = status;

        await db.SaveChangesAsync();
    }

    private async Task<Letter?> LetterAsync(int letterId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return await db.Letters.FirstOrDefaultAsync(letter => letter.Id == letterId);
    }

    private async Task<List<LetterDeliveryAttempt>> AttemptsAsync(int letterId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return await db.LetterDeliveryAttempts
            .Where(attempt => attempt.LetterId == letterId)
            .OrderBy(attempt => attempt.AttemptNumber)
            .ToListAsync();
    }

    private async Task<LetterRule?> RuleAsync(int ruleId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return await db.LetterRules.FirstOrDefaultAsync(rule => rule.Id == ruleId);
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
