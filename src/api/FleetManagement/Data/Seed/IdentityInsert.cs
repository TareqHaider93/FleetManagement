using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Data.Seed;

/// <summary>
/// The tables whose identifiers the development seed fixes.
/// </summary>
/// <remarks>
/// Each one carries the two statements that switch <c>IDENTITY_INSERT</c> on and off for it.
/// The statements are complete literals rather than interpolated text, because
/// <c>SET IDENTITY_INSERT</c> takes a table name and not a parameter — so the name cannot be
/// bound — and because a statement that is a constant cannot carry a value in from anywhere.
/// The table list here is that guarantee made explicit.
///
/// Two seeded tables are deliberately absent: <c>TruckDocuments</c> and
/// <c>LetterDeliveryAttempts</c>. The seed fixes no identifier for either — a document is
/// identified by its truck and its type, an attempt by its letter and its number — so their
/// identifiers are left to the database. Switching <c>IDENTITY_INSERT</c> on for them would
/// make SQL Server demand an explicit value that the seed does not have to give.
/// </remarks>
public enum SeededTable
{
    ClientCompanies,
    Trucks,
    TruckDocuments,
    Drivers,
    Trips,
    LetterTemplates,
    LetterRules,
    Letters,
    LetterDeliveryAttempts,
    RuleRuns
}

/// <summary>
/// Lets the seed write explicit identifiers into an identity column.
/// </summary>
/// <remarks>
/// The seed fixes the identifiers — a rule points at its template by id, a letter at its driver
/// by id — so it inserts rows with those identifiers already set. SQL Server refuses an explicit
/// value for an identity column unless <c>IDENTITY_INSERT</c> is on for that table, so the seed
/// turns it on for the table it is writing and off again afterwards.
///
/// The switch is session-scoped and only one table may have it on at a time, so it is turned off
/// before the next table is written. Turning it off again matters as much as turning it on: a
/// session that leaves it on would let any later insert bypass the identity, and the seed runs
/// inside the same session as the application.
///
/// SQLite — the provider the API test project runs on — has no such restriction and accepts an
/// explicit value for the primary key directly. The switch is therefore issued only on SQL
/// Server, and the seed behaves identically on both.
/// </remarks>
public static class IdentityInsert
{
    /// <summary>
    /// The tables the seed writes explicit identifiers into — the ones whose identity switch is
    /// on for the save.
    /// </summary>
    /// <remarks>
    /// A table is in this list exactly when the seed fixes an identifier for it. A table whose
    /// identifier the seed leaves to the database must not be in it, because
    /// <c>IDENTITY_INSERT</c> on makes SQL Server demand an explicit value that the seed has no
    /// reason to give.
    /// </remarks>
    public static IReadOnlyList<SeededTable> SwitchedTables { get; } =
    [
        SeededTable.ClientCompanies,
        SeededTable.Trucks,
        SeededTable.Drivers,
        SeededTable.Trips,
        SeededTable.LetterTemplates,
        SeededTable.LetterRules,
        SeededTable.Letters,
        SeededTable.RuleRuns
    ];

    /// <summary>
    /// The tables the seed leaves the identifier of to the database.
    /// </summary>
    public static IReadOnlyList<SeededTable> DatabaseAssignedTables { get; } =
    [
        SeededTable.TruckDocuments,
        SeededTable.LetterDeliveryAttempts
    ];

    /// <summary>
    /// Runs the save with <c>IDENTITY_INSERT</c> enabled for the given table, and disabled
    /// again once it is done.
    /// </summary>
    /// <param name="db">The context whose provider decides whether the switch applies.</param>
    /// <param name="table">The table the seed writes explicit identifiers into.</param>
    /// <param name="save">The save itself.</param>
    public static async Task WithIdentityInsertAsync(
        FleetDbContext db,
        SeededTable table,
        Func<Task> save)
    {
        if (!IsSqlServer(db))
        {
            await save();
            return;
        }

        var (on, off) = Statements(table);

        // The switch is session-scoped, so it has to be set on the very connection the save
        // runs on. EF Core opens and closes a connection per operation, so the connection is
        // held open here — otherwise the switch would be set on one session and the save would
        // run on another, and the save would be refused exactly as it is now.
        await db.Database.OpenConnectionAsync();
        try
        {
            await db.Database.ExecuteSqlRawAsync(on);
            try
            {
                await save();
            }
            finally
            {
                // The switch is left off whatever happens, so a failed seed does not leave the
                // session able to write explicit identifiers into the next table by accident.
                await db.Database.ExecuteSqlRawAsync(off);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>
    /// The two statements that switch the given table's <c>IDENTITY_INSERT</c> on and off.
    /// </summary>
    private static (string On, string Off) Statements(SeededTable table) => table switch
    {
        SeededTable.ClientCompanies =>
            ("SET IDENTITY_INSERT ClientCompanies ON", "SET IDENTITY_INSERT ClientCompanies OFF"),
        SeededTable.Trucks =>
            ("SET IDENTITY_INSERT Trucks ON", "SET IDENTITY_INSERT Trucks OFF"),
        SeededTable.Drivers =>
            ("SET IDENTITY_INSERT Drivers ON", "SET IDENTITY_INSERT Drivers OFF"),
        SeededTable.Trips =>
            ("SET IDENTITY_INSERT Trips ON", "SET IDENTITY_INSERT Trips OFF"),
        SeededTable.LetterTemplates =>
            ("SET IDENTITY_INSERT LetterTemplates ON", "SET IDENTITY_INSERT LetterTemplates OFF"),
        SeededTable.LetterRules =>
            ("SET IDENTITY_INSERT LetterRules ON", "SET IDENTITY_INSERT LetterRules OFF"),
        SeededTable.Letters =>
            ("SET IDENTITY_INSERT Letters ON", "SET IDENTITY_INSERT Letters OFF"),
        SeededTable.RuleRuns =>
            ("SET IDENTITY_INSERT RuleRuns ON", "SET IDENTITY_INSERT RuleRuns OFF"),
        _ => throw new ArgumentOutOfRangeException(
            nameof(table),
            table,
            "The table is not one the seed writes.")
    };

    private static bool IsSqlServer(FleetDbContext db) =>
        db.Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer";
}
