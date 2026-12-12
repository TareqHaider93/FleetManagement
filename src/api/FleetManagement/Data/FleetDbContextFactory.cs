using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetManagement.Data;

/// <summary>
/// The factory <c>dotnet ef</c> uses to build a context when the application is not running.
/// The connection string here is only used to read the model — the migration is generated
/// from the model, so no database has to be reachable to create one.
/// </summary>
public sealed class FleetDbContextFactory : IDesignTimeDbContextFactory<FleetDbContext>
{
    public FleetDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Fleet")
            ?? DevelopmentConnectionString.Value;

        var options = new DbContextOptionsBuilder<FleetDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new FleetDbContext(options);
    }
}
