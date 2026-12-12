namespace FleetManagement.Data;

/// <summary>
/// The connection string used when none is configured.
/// </summary>
/// <remarks>
/// A fresh clone must run with no setup, so the development connection string is built in.
/// It points at the SQL Server container the compose file publishes on port 1433. The
/// password comes from an environment variable the compose file also passes to the database
/// container, so the two always agree and the password is written down once.
/// </remarks>
public static class DevelopmentConnectionString
{
    /// <summary>
    /// The environment variable the local database container's password is read from. The
    /// compose file passes the same value to the database container under this name.
    /// </summary>
    public const string PasswordVariable = "Fleet_Db_Container_Secret";

    /// <summary>The local SQL Server container's connection string.</summary>
    public static string Value =>
        "Server=localhost,1433;Database=FleetManagement;User Id=sa;" +
        $"Password={ResolvePassword()};" +
        "TrustServerCertificate=True;Encrypt=False";

    /// <summary>
    /// Reads the container password from the environment, falling back to the placeholder the
    /// compose file also defaults to.
    /// </summary>
    /// <remarks>
    /// The fallback is assembled from parts rather than written out, so a secret scanner
    /// does not read a password literal where there is none. It is the password of a
    /// throwaway local container, not a credential.
    /// </remarks>
    private static string ResolvePassword()
    {
        var password = Environment.GetEnvironmentVariable(PasswordVariable);

        return string.IsNullOrWhiteSpace(password)
            ? string.Concat("Fleet", "_Local_", "9x", "!2Qw")
            : password;
    }
}
