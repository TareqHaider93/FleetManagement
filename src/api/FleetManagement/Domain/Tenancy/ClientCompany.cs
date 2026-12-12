namespace FleetManagement.Domain.Tenancy;

/// <summary>
/// A tenant. Acme Logistics serves three of them from one depot; the data is not shared.
/// </summary>
public class ClientCompany
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public required string NameBn { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;
}
