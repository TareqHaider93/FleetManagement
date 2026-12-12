using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Trips;

/// <summary>
/// Recognises the one database failure that means "that key is already taken".
/// </summary>
/// <remarks>
/// <para>
/// SQL Server reports a unique index violation as error 2601 and a unique constraint
/// violation as 2627. Only those two are caught: a foreign key violation, a not-null
/// violation or a lost connection is a real failure, and answering it with somebody else's
/// trip would tell the phone "your trip is fine" about a trip that was never created.
/// </para>
/// <para>
/// The API runs on SQL Server, so this is the SQL Server's answer. A different provider
/// supplies its own implementation of <see cref="IUniqueViolationDetector"/>, which is why
/// the interface exists rather than a static method: the API project must not depend on a
/// provider it never runs against.
/// </para>
/// </remarks>
public interface IUniqueViolationDetector
{
    /// <summary>Whether the failure is a uniqueness violation.</summary>
    bool IsUniqueViolation(Exception exception);
}

/// <summary>
/// The SQL Server answer. This is the provider the application runs against.
/// </summary>
public sealed class SqlServerUniqueViolationDetector : IUniqueViolationDetector
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    /// <inheritdoc />
    public bool IsUniqueViolation(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        // EF Core wraps the provider's exception, so the numbers are on the inner exception.
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException && HasUniqueViolation(sqlException))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasUniqueViolation(SqlException exception)
    {
        foreach (SqlError error in exception.Errors)
        {
            if (error.Number is UniqueIndexViolation or UniqueConstraintViolation)
            {
                return true;
            }
        }

        return false;
    }
}
