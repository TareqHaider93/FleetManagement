using Xunit;
using FleetManagement.Common;
using FluentAssertions;

namespace FleetManagement.Api.Tests.Tenancy;

/// <summary>A tenant-owned row that belongs to a driver, for the scope tests.</summary>
public sealed class TestRecord : ITenantOwned, IDriverOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    public int DriverId { get; set; }

    public string Label { get; set; } = string.Empty;
}

public class ScopedQueryExtensionsTests
{
    private static readonly IReadOnlyList<TestRecord> Rows =
    [
        new() { Id = 1, ClientCompanyId = 1, DriverId = 10, Label = "acme driver 1" },
        new() { Id = 2, ClientCompanyId = 1, DriverId = 11, Label = "acme driver 2" },
        new() { Id = 3, ClientCompanyId = 2, DriverId = 20, Label = "blue driver 1" }
    ];

    private static TenantScope Scope(int companyId, int? driverId = null, string role = "FleetManager") => new()
    {
        ClientCompanyId = companyId,
        UserId = "user-1",
        Role = role,
        DriverId = driverId
    };

    // AC2.2 — a manager sees only their own company's records.
    [Fact]
    public void in_scope_returns_only_the_callers_company_rows()
    {
        var result = Rows.AsQueryable().InScope(Scope(1)).ToList();

        result.Should().HaveCount(2);
        result.Should().OnlyContain(row => row.ClientCompanyId == 1);
    }

    // AC2.3 — the company filter is applied by the data-access layer, not by the endpoint.
    [Fact]
    public void in_scope_excludes_every_row_of_another_company()
    {
        var result = Rows.AsQueryable().InScope(Scope(2)).ToList();

        result.Should().ContainSingle();
        result[0].Id.Should().Be(3);
    }

    // AC2.1 — a driver sees only their own records.
    [Fact]
    public void for_driver_returns_only_the_callers_own_rows()
    {
        var result = Rows.AsQueryable()
            .InScope(Scope(1, driverId: 10, role: "Driver"))
            .ForDriver(Scope(1, driverId: 10, role: "Driver"))
            .ToList();

        result.Should().ContainSingle();
        result[0].Id.Should().Be(1);
    }

    // A driver in one company must not see another driver's rows in the same company.
    [Fact]
    public void for_driver_excludes_another_driver_in_the_same_company()
    {
        var scope = Scope(1, driverId: 10, role: "Driver");

        var result = Rows.AsQueryable().InScope(scope).ForDriver(scope).ToList();

        result.Should().NotContain(row => row.Id == 2);
    }

    // A driver must not see another company's rows, even with the driver filter on top.
    [Fact]
    public void for_driver_still_excludes_another_company()
    {
        var scope = Scope(1, driverId: 20, role: "Driver");

        var result = Rows.AsQueryable().InScope(scope).ForDriver(scope).ToList();

        result.Should().BeEmpty();
    }

    [Fact]
    public void for_driver_leaves_a_manager_unfiltered()
    {
        var scope = Scope(1);

        var result = Rows.AsQueryable().InScope(scope).ForDriver(scope).ToList();

        result.Should().HaveCount(2);
    }
}
