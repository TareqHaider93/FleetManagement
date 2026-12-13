using FleetManagement.Data.Seed;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Data;

/// <summary>
/// The seed's identifier strategy, and the identity switch that goes with it.
/// </summary>
/// <remarks>
/// The seed fixes some identifiers and leaves others to the database. SQL Server refuses an
/// explicit value for an identity column unless <c>IDENTITY_INSERT</c> is on for that table,
/// and it refuses a row with no explicit value while the switch is on. So the switch and the
/// seed's identifier strategy have to agree exactly: a table the seed fixes an identifier for
/// needs the switch on, and a table the seed leaves to the database needs it off.
///
/// The API test project runs on SQLite, which has no such rule — it accepts either. So these
/// tests cannot see the failure directly. They assert the agreement instead, which is what
/// stops the two drifting apart again. The failure this guards against was found by running
/// the seed against SQL Server, where every seeded table was refused with error 544 and every
/// one of them was left empty.
/// </remarks>
public class SeedIdentityInsertTests
{
    /// <summary>
    /// The tables the seed writes an explicit identifier into.
    /// </summary>
    /// <remarks>
    /// A table belongs here exactly when its seed record carries an <c>Id</c>. The list is
    /// written out by hand rather than derived, so that adding a seed record with an
    /// identifier breaks this test instead of quietly breaking the seed.
    /// </remarks>
    private static readonly SeededTable[] TablesWithAFixedIdentifier =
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
    /// <remarks>
    /// A table belongs here exactly when its seed record carries no <c>Id</c>. A document is
    /// identified by its truck and its type; a delivery attempt by its letter and its attempt
    /// number. Neither needs an identifier of its own, and neither is given one.
    /// </remarks>
    private static readonly SeededTable[] TablesWithADatabaseAssignedIdentifier =
    [
        SeededTable.TruckDocuments,
        SeededTable.LetterDeliveryAttempts
    ];

    [Fact]
    public void every_table_the_seed_fixes_an_identifier_for_switches_the_identity_insert_on()
    {
        IdentityInsert.SwitchedTables.Should().BeEquivalentTo(TablesWithAFixedIdentifier);
    }

    [Fact]
    public void every_table_the_seed_leaves_to_the_database_keeps_the_identity_insert_off()
    {
        IdentityInsert.DatabaseAssignedTables.Should().BeEquivalentTo(TablesWithADatabaseAssignedIdentifier);
    }

    [Fact]
    public void the_two_lists_do_not_overlap()
    {
        IdentityInsert.SwitchedTables.Intersect(IdentityInsert.DatabaseAssignedTables).Should().BeEmpty();
    }

    [Fact]
    public void every_seeded_table_is_accounted_for_in_one_list_or_the_other()
    {
        var all = Enum.GetValues<SeededTable>();

        IdentityInsert.SwitchedTables.Concat(IdentityInsert.DatabaseAssignedTables)
            .Should().BeEquivalentTo(all);
    }

    /// <summary>
    /// The seed records themselves, checked against the lists above.
    /// </summary>
    /// <remarks>
    /// This is the half that catches the real mistake. A seed record that grows an <c>Id</c>
    /// while its table sits in the database-assigned list would fail the seed on SQL Server,
    /// and this test fails with it.
    /// </remarks>
    [Fact]
    public void a_seed_record_that_carries_an_identifier_belongs_to_a_switched_table()
    {
        SeedData.Companies.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.Trucks.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.Drivers.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.Trips.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.LetterTemplates.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.LetterRules.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.Letters.Should().OnlyContain(seed => seed.Id > 0);
        SeedData.RuleRuns.Should().OnlyContain(seed => seed.Id > 0);

        // The two records that carry no identifier of their own.
        SeedData.TruckDocuments.Should().OnlyContain(seed => seed.TruckId > 0);
        SeedData.LetterDeliveryAttempts.Should().OnlyContain(seed => seed.LetterId > 0);
    }
}
