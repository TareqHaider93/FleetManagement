using FleetManagement.Trips;
using Microsoft.Data.Sqlite;

namespace FleetManagement.Api.Tests.Infrastructure;

/// <summary>
/// The SQLite answer to "was that a uniqueness violation?".
/// </summary>
/// <remarks>
/// The API runs on SQL Server, so the application ships the SQL Server detector. The test
/// suite runs on SQLite, which reports a uniqueness violation differently: base code 19
/// (<c>SQLITE_CONSTRAINT</c>) with the extended code 2067
/// (<c>SQLITE_CONSTRAINT_UNIQUE</c>). The base code alone covers every constraint — not
/// null, foreign key, check and unique — so it cannot tell a replay from a real failure.
/// </remarks>
public sealed class SqliteUniqueViolationDetector : IUniqueViolationDetector
{
    private const int Constraint = 19;
    private const int ConstraintUnique = 2067;

    /// <inheritdoc />
    public bool IsUniqueViolation(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqliteException
                && sqliteException.SqliteErrorCode == Constraint
                && sqliteException.SqliteExtendedErrorCode == ConstraintUnique)
            {
                return true;
            }
        }

        return false;
    }
}
