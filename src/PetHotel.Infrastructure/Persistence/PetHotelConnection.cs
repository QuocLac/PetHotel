using Microsoft.Data.SqlClient;

namespace PetHotel.Infrastructure.Persistence;

public static class PetHotelConnection
{
    public static string Validate(string? connectionString, bool staging = false)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Configure ConnectionStrings:PetHotelDb using User Secrets or environment variables.");

        SqlConnectionStringBuilder connection;
        try { connection = new SqlConnectionStringBuilder(connectionString); }
        catch (ArgumentException)
        {
            // Never include a supplied connection string or parser exception in logs.
            throw new InvalidOperationException("ConnectionStrings:PetHotelDb is invalid.");
        }

        var expectedDatabase = staging ? "PetHotel_Staging" : "PetHotel";
        if (!string.Equals(connection.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Select the database explicitly for the current environment.");
        if (staging && (connection.IntegratedSecurity ||
            !string.Equals(connection.UserID, "pethotel_staging_app", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(connection.Password)))
            throw new InvalidOperationException("Staging requires the dedicated pethotel_staging_app SQL login.");
        if (string.IsNullOrWhiteSpace(connection.DataSource))
            throw new InvalidOperationException("A SQL Server instance must be configured.");
        if (string.Equals(connection.UserID.Trim(), "sa", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The application must use Windows Authentication or a dedicated SQL login, not sa.");

        return connectionString;
    }
}
