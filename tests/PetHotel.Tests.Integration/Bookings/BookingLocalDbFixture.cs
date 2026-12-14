using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace PetHotel.Tests.Integration.Bookings;

public sealed class BookingLocalDbFixture : IAsyncLifetime
{
    internal const string InstanceVariable = "PETHOTEL_BOOKING_LOCALDB_INSTANCE";
    private const string InstancePrefix = "PetHotelQa_";
    private readonly SqlConnectionStringBuilder? _connection;
    private readonly string? _dataDirectory;
    private bool _createdDatabase;

    public BookingLocalDbFixture()
    {
        var instance = Environment.GetEnvironmentVariable(InstanceVariable);
        if (string.IsNullOrWhiteSpace(instance))
            return;
        if (!OperatingSystem.IsWindows() ||
            !instance.StartsWith(InstancePrefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(instance[InstancePrefix.Length..], "N", out _))
        {
            throw new InvalidOperationException("Use tools/Test-M1BookingLocal.ps1 to provision a private LocalDB instance.");
        }

        _dataDirectory = Path.Combine(Path.GetTempPath(), instance);
        _connection = new SqlConnectionStringBuilder
        {
            DataSource = $@"(localdb)\{instance}",
            InitialCatalog = "PetHotel",
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Pooling = false,
            ConnectTimeout = 10,
            ConnectRetryCount = 0
        };
        Sql = new Persistence.SqlFixture(_connection);
    }

    internal Persistence.SqlFixture? Sql { get; }

    public async Task InitializeAsync()
    {
        if (_connection is null || _dataDirectory is null || Sql is null)
            return;

        var master = new SqlConnectionStringBuilder(_connection.ConnectionString) { InitialCatalog = "master" };
        await using (var connection = new SqlConnection(master.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY(N'IsLocalDB'));";
            if (!Equals(await command.ExecuteScalarAsync(), 1))
                throw new InvalidOperationException("Booking QA requires a private LocalDB instance.");

            Directory.CreateDirectory(_dataDirectory);
            var dataFile = Path.Combine(_dataDirectory, "PetHotel.mdf").Replace("'", "''", StringComparison.Ordinal);
            var logFile = Path.Combine(_dataDirectory, "PetHotel_log.ldf").Replace("'", "''", StringComparison.Ordinal);
            command.CommandText = $"""
                CREATE DATABASE [PetHotel]
                    ON PRIMARY (NAME = N'PetHotel', FILENAME = N'{dataFile}')
                    LOG ON (NAME = N'PetHotel_log', FILENAME = N'{logFile}');
                """;
            await command.ExecuteNonQueryAsync();
            _createdDatabase = true;
        }

        try
        {
            await using var db = Sql.CreateDbContext();
            await db.Database.MigrateAsync();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (!_createdDatabase || Sql is null)
            return;

        await using var db = Sql.CreateDbContext();
        await db.Database.EnsureDeletedAsync();
        _createdDatabase = false;
    }
}
