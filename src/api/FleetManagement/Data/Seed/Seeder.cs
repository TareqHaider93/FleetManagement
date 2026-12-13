using FleetManagement.Auth;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Domain.Trips;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Data.Seed;

/// <summary>
/// Applies the development seed. Every step checks before it inserts, so the seed is safe to
/// run on every start.
/// </summary>
public sealed class Seeder(
    FleetDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IClockAdapter clock,
    ILogger<Seeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedCompaniesAsync(cancellationToken);
        await SeedRolesAsync(cancellationToken);
        await SeedUsersAsync(cancellationToken);
        await SeedTrucksAsync(cancellationToken);
        await SeedDocumentsAsync(cancellationToken);
        await SeedDriversAsync(cancellationToken);
        await LinkDriverUsersAsync(cancellationToken);
        await SeedTripsAsync(cancellationToken);
        await SeedLetterTemplatesAsync(cancellationToken);
        await SeedLetterRulesAsync(cancellationToken);
        await SeedLettersAsync(cancellationToken);
        await SeedLetterDeliveryAttemptsAsync(cancellationToken);
        await SeedRuleRunsAsync(cancellationToken);
    }

    private async Task SeedCompaniesAsync(CancellationToken cancellationToken)
    {
        foreach (var company in SeedData.Companies)
        {
            var existing = await db.ClientCompanies
                .FirstOrDefaultAsync(candidate => candidate.Id == company.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.ClientCompanies.Add(new ClientCompany
            {
                Id = company.Id,
                Name = company.Name,
                NameBn = company.NameBn,
                CreatedAtUtc = clock.UtcNow,
                IsActive = true
            });

            logger.LogInformation("Seeded client company {Name}", company.Name);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.ClientCompanies,
            () => db.SaveChangesAsync(cancellationToken));
    }

    private async Task SeedRolesAsync(CancellationToken cancellationToken)
    {
        foreach (var role in Roles.All)
        {
            if (await roleManager.RoleExistsAsync(role))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new ApplicationRole { Name = role });
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The role {role} could not be seeded: {string.Join(", ", result.Errors.Select(error => error.Description))}");
            }

            logger.LogInformation("Seeded role {Role}", role);
        }
    }

    private async Task SeedUsersAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Users)
        {
            var existing = await userManager.FindByNameAsync(seed.UserName);
            if (existing is not null)
            {
                continue;
            }

            var user = new ApplicationUser
            {
                UserName = seed.UserName,
                Email = $"{seed.UserName}@example.test",
                EmailConfirmed = true,
                ClientCompanyId = seed.ClientCompanyId,
                IsActive = true,
                Language = seed.Language,
                CreatedAtUtc = clock.UtcNow
            };

            var created = await userManager.CreateAsync(user, SeedData.DevelopmentPassword);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The user {seed.UserName} could not be seeded: {string.Join(", ", created.Errors.Select(error => error.Description))}");
            }

            await userManager.AddToRoleAsync(user, seed.Role);

            logger.LogInformation("Seeded user {UserName}", seed.UserName);
        }
    }

    private async Task SeedTrucksAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Trucks)
        {
            var existing = await db.Trucks
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.Trucks.Add(new Truck
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                PlateNumber = seed.PlateNumber,
                PlateNumberBn = seed.PlateNumberBn,
                Model = seed.Model,
                IsActive = true,
                CreatedAtUtc = clock.UtcNow
            });

            logger.LogInformation("Seeded truck {TruckId}", seed.Id);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.Trucks,
            () => db.SaveChangesAsync(cancellationToken));
    }

    /// <summary>
    /// Seeds the truck documents. The expiry date is an offset in days from the seeded day, so
    /// the three cases that matter — valid, expiring and expired — stay true however long
    /// after the seed the database is read.
    /// </summary>
    /// <remarks>
    /// The offset is resolved once, against the seeded day, and stored as an absolute date.
    /// A later read therefore judges the stored date against that same day. The document
    /// number and the issuing authority are never logged — only the truck it belongs to.
    /// </remarks>
    private async Task SeedDocumentsAsync(CancellationToken cancellationToken)
    {
        var seededDay = clock.DhakaToday;

        foreach (var seed in SeedData.TruckDocuments)
        {
            var truck = await db.Trucks
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.TruckId, cancellationToken);

            if (truck is null)
            {
                throw new InvalidOperationException(
                    $"The document seed for truck {seed.TruckId} has no truck to attach to.");
            }

            var existing = await db.TruckDocuments
                .FirstOrDefaultAsync(candidate => candidate.TruckId == seed.TruckId
                    && candidate.DocumentType == seed.DocumentType
                    && candidate.IsActive, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.TruckDocuments.Add(new TruckDocument
            {
                ClientCompanyId = truck.ClientCompanyId,
                TruckId = truck.Id,
                DocumentType = seed.DocumentType,
                Number = seed.Number,
                ExpiryDate = seed.ExpiryOffsetDays.HasValue
                    ? seededDay.AddDays(seed.ExpiryOffsetDays.Value)
                    : null,
                IssuedBy = seed.IssuedBy,
                IsActive = true,
                CreatedAtUtc = clock.UtcNow
            });

            logger.LogInformation(
                "Seeded a {DocumentType} document for truck {TruckId}",
                seed.DocumentType,
                seed.TruckId);
        }

        // The seed fixes no identifier for a document — it is identified by its truck and its
        // type — so the identifier is left to the database and no identity switch is needed.
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Seeds the drivers. A driver may have a login or may not — the brief has 110 drivers and
    /// a handful of logins, so the link is optional in both directions.
    /// </summary>
    private async Task SeedDriversAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Drivers)
        {
            var existing = await db.Drivers
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.Drivers.Add(new Driver
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                Name = seed.Name,
                NameBn = seed.NameBn,
                Phone = seed.Phone,
                PreferredLanguage = seed.PreferredLanguage,
                TruckId = seed.TruckId,
                IsActive = true,
                CreatedAtUtc = clock.UtcNow
            });

            // The driver's name and phone number never reach the log.
            logger.LogInformation("Seeded driver {DriverId}", seed.Id);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.Drivers,
            () => db.SaveChangesAsync(cancellationToken));
    }

    /// <summary>
    /// Links the driver users to their driver records.
    /// </summary>
    /// <remarks>
    /// The link is what puts a driver id in the token, and the driver id in the token is what
    /// narrows a driver's queries to their own rows. It is set here rather than in the user
    /// seed, because the driver records have to exist first.
    ///
    /// The link is written on both sides. The user carries the driver id because the token
    /// is read from the user; the driver carries the user id because the driver record is
    /// read on its own. A one-way link would leave the driver's own row unable to name its
    /// login.
    /// </remarks>
    private async Task LinkDriverUsersAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Drivers.Where(candidate => candidate.UserName is not null))
        {
            var user = await userManager.FindByNameAsync(seed.UserName!);

            if (user is null)
            {
                throw new InvalidOperationException(
                    $"The driver {seed.UserName} has a user but no user was seeded.");
            }

            var driver = await db.Drivers
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (driver is null)
            {
                throw new InvalidOperationException(
                    $"The driver {seed.UserName} has no driver record.");
            }

            if (user.DriverId == seed.Id && driver.UserId == user.Id)
            {
                continue;
            }

            user.DriverId = seed.Id;
            await userManager.UpdateAsync(user);

            driver.UserId = user.Id;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Seeds the trips. The idempotency keys are fixed strings, so a retry of a seeded trip
    /// returns the seeded trip rather than creating a second one.
    /// </summary>
    private async Task SeedTripsAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Trips)
        {
            var existing = await db.Trips
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.Trips.Add(new Trip
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                TruckId = seed.TruckId,
                DriverId = seed.DriverId,
                IdempotencyKey = seed.IdempotencyKey,
                Origin = seed.Origin,
                Destination = seed.Destination,
                Status = seed.Status,
                CreatedAtUtc = clock.UtcNow,
                StartedAtUtc = seed.StartedOffsetMinutes.HasValue
                    ? clock.UtcNow.AddMinutes(seed.StartedOffsetMinutes.Value)
                    : null
            });

            logger.LogInformation("Seeded trip {TripId}", seed.Id);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.Trips,
            () => db.SaveChangesAsync(cancellationToken));
    }

    /// <summary>
    /// Seeds the letter templates. The text is stored exactly as written — nothing evaluates
    /// it on the way in.
    /// </summary>
    private async Task SeedLetterTemplatesAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.LetterTemplates)
        {
            var existing = await db.LetterTemplates
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.LetterTemplates.Add(new LetterTemplate
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                Name = seed.Name,
                SubjectEn = seed.SubjectEn,
                SubjectBn = seed.SubjectBn,
                BodyEn = seed.BodyEn,
                BodyBn = seed.BodyBn,
                CreatedAtUtc = clock.UtcNow
            });

            // The template's text is not logged. A template body may name a position or a person
            // by title, and the module rule says the logs carry no personal data.
            logger.LogInformation("Seeded letter template {TemplateId}", seed.Id);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.LetterTemplates,
            () => db.SaveChangesAsync(cancellationToken));
    }

    /// <summary>
    /// Seeds the letter rules. There is one in each lifecycle state, so the states are visible
    /// in the running system and not only in a test.
    /// </summary>
    /// <remarks>
    /// The seeded rules respect the clash key: at most one active rule per company and trigger.
    /// Rule 1 is active for Acme's licence-expiring trigger and rule 2 is a draft for the same
    /// trigger, and rule 4 is active for Blue Ocean's — the same trigger, the same name, a
    /// different company. Rule 3 is retired, and keeps its retirement date.
    ///
    /// The rule's name and its condition object are not logged. The name is HR's wording, and
    /// the condition object can carry a driver id.
    /// </remarks>
    private async Task SeedLetterRulesAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.LetterRules)
        {
            var existing = await db.LetterRules
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.LetterRules.Add(new LetterRule
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                Name = seed.Name,
                TriggerType = seed.TriggerType,
                ThresholdDays = seed.ThresholdDays,
                Severity = seed.Severity,
                CoolDownDays = seed.CoolDownDays,
                ConditionJson = seed.ConditionJson,
                LetterTemplateId = seed.LetterTemplateId,
                Status = seed.Status,
                CreatedAtUtc = clock.UtcNow,
                ActivatedAtUtc = seed.Status == RuleStatus.Draft ? null : clock.UtcNow,
                RetiredAtUtc = seed.RetiredOffsetDays.HasValue
                    ? clock.UtcNow.AddDays(seed.RetiredOffsetDays.Value)
                    : null
            });

            logger.LogInformation(
                "Seeded letter rule {RuleId} for trigger {TriggerType}",
                seed.Id,
                seed.TriggerType);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.LetterRules,
            () => db.SaveChangesAsync(cancellationToken));
    }

    /// <summary>
    /// Seeds the letters. One in each of the states that matter: sent, suppressed and failed.
    /// </summary>
    /// <remarks>
    /// The failed letter is the point of the seed. It has **no send time**, in the same company
    /// and for the same driver and the same rule as a successful send — so a driver running the
    /// rule again is still due the letter, because the failed send consumed nothing.
    ///
    /// The letter's subject and body are not logged. The body names a driver.
    /// </remarks>
    private async Task SeedLettersAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Letters)
        {
            var existing = await db.Letters
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.Letters.Add(new Letter
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                DriverId = seed.DriverId,
                RuleId = seed.RuleId,
                TemplateId = seed.TemplateId,
                Language = seed.Language,
                Subject = seed.Subject,
                Body = seed.Body,
                Status = seed.Status,
                SuppressionReason = seed.SuppressionReason,
                SentAtUtc = seed.SentOffsetDays.HasValue
                    ? clock.UtcNow.AddDays(seed.SentOffsetDays.Value)
                    : null,
                CreatedAtUtc = clock.UtcNow.AddDays(seed.SentOffsetDays ?? 0)
            });

            logger.LogInformation(
                "Seeded letter {LetterId} with status {LetterStatus}",
                seed.Id,
                seed.Status);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.Letters,
            () => db.SaveChangesAsync(cancellationToken));
    }

    /// <summary>
    /// Seeds the delivery attempts. The history survives the retry, and neither attempt of the
    /// failed letter opened the cool-down.
    /// </summary>
    private async Task SeedLetterDeliveryAttemptsAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.LetterDeliveryAttempts)
        {
            var existing = await db.LetterDeliveryAttempts
                .FirstOrDefaultAsync(
                    candidate => candidate.LetterId == seed.LetterId
                        && candidate.AttemptNumber == seed.AttemptNumber,
                    cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            var startedAt = clock.UtcNow.AddDays(seed.OffsetDays);

            db.LetterDeliveryAttempts.Add(new LetterDeliveryAttempt
            {
                LetterId = seed.LetterId,
                AttemptNumber = seed.AttemptNumber,
                StartedAtUtc = startedAt,
                CompletedAtUtc = startedAt,
                Outcome = seed.Outcome,
                ErrorMessage = seed.ErrorMessage
            });

            logger.LogInformation(
                "Seeded delivery attempt {AttemptNumber} for letter {LetterId} with outcome {Outcome}",
                seed.AttemptNumber,
                seed.LetterId,
                seed.Outcome);
        }

        // The seed fixes no identifier for an attempt — it is identified by its letter and its
        // attempt number — so the identifier is left to the database.
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Seeds the rule runs. One per mode, on the same rule.
    /// </summary>
    /// <remarks>
    /// The dry run is the point. It has the same match and the same suppression as the live run
    /// beside it, and **nothing sent** — so the trace of a dry run, and the fact that it sent
    /// nothing, are visible in the running system and not only in a test.
    ///
    /// The trace holds counts. There is no name, no subject and no body in it, so there is
    /// nothing here to log either.
    /// </remarks>
    private async Task SeedRuleRunsAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.RuleRuns)
        {
            var existing = await db.RuleRuns
                .FirstOrDefaultAsync(candidate => candidate.Id == seed.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            var startedAt = clock.UtcNow.AddDays(seed.OffsetDays);

            db.RuleRuns.Add(new RuleRun
            {
                Id = seed.Id,
                ClientCompanyId = seed.ClientCompanyId,
                RuleId = seed.RuleId,
                Mode = seed.Mode,
                StartedAtUtc = startedAt,
                CompletedAtUtc = startedAt,
                MatchedCount = seed.MatchedCount,
                SentCount = seed.SentCount,
                SuppressedCount = seed.SuppressedCount,
                FailedCount = seed.FailedCount
            });

            logger.LogInformation(
                "Seeded a {Mode} rule run {RuleRunId} for rule {RuleId}",
                seed.Mode,
                seed.Id,
                seed.RuleId);
        }

        await IdentityInsert.WithIdentityInsertAsync(
            db,
            SeededTable.RuleRuns,
            () => db.SaveChangesAsync(cancellationToken));
    }
}

/// <summary>The clock the seeder reads, so the seeded timestamps come from the injected clock.</summary>
public interface IClockAdapter
{
    DateTime UtcNow { get; }

    DateOnly DhakaToday { get; }
}

/// <inheritdoc />
public sealed class SystemClockAdapter(FleetManagement.Common.IClock clock) : IClockAdapter
{
    public DateTime UtcNow => clock.UtcNow;

    public DateOnly DhakaToday => clock.DhakaToday;
}
