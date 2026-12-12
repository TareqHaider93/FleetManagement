using FleetManagement.Domain.Tenancy;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Tenancy;

/// <summary>
/// The tenant entities and their invariants — the rules that hold regardless of storage,
/// transport or framework.
/// </summary>
public class DomainEntityTests
{
    // A client company is named, and the name is what a user signs in against.
    [Fact]
    public void a_client_company_carries_its_name_in_both_languages()
    {
        var company = new ClientCompany
        {
            Id = 1,
            Name = "Acme Logistics Ltd",
            NameBn = "অ্যাকমি লজিস্টিকস লিঃ"
        };

        company.Name.Should().Be("Acme Logistics Ltd");
        company.NameBn.Should().NotBeNullOrWhiteSpace();
        company.IsActive.Should().BeTrue();
    }

    // A user with no company has no scope, so a user always belongs to one.
    [Fact]
    public void a_user_belongs_to_exactly_one_client_company()
    {
        var user = new ApplicationUser
        {
            Id = "user-1",
            UserName = "acme.driver1",
            ClientCompanyId = 1
        };

        user.ClientCompanyId.Should().Be(1);
        user.ClientCompany.Should().BeNull();
    }

    // An inactive user cannot sign in, so the flag defaults to active.
    [Fact]
    public void a_new_user_is_active_and_speaks_english()
    {
        var user = new ApplicationUser { Id = "user-1", UserName = "acme.driver1", ClientCompanyId = 1 };

        user.IsActive.Should().BeTrue();
        user.Language.Should().Be("en");
        user.DriverId.Should().BeNull();
    }

    // Only a driver carries a driver id.
    [Fact]
    public void a_driver_carries_their_driver_id()
    {
        var user = new ApplicationUser
        {
            Id = "user-1",
            UserName = "acme.driver1",
            ClientCompanyId = 1,
            DriverId = 10
        };

        user.DriverId.Should().Be(10);
    }
}
