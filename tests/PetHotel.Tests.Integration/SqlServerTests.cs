using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute(bool localBooking = false)
    {
        if (localBooking && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(
                Bookings.BookingLocalDbFixture.InstanceVariable)))
            return;
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PETHOTEL_TEST_SQL")))
            Skip = "Set PETHOTEL_TEST_SQL to an explicitly selected, migrated PetHotel SQL Server database. No InMemory fallback.";
    }
}

[Collection("IsolatedSqlServer")]
public sealed class SqlServerTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task RealSqlServerHasAppliedMigrationAndExactlyOneBootstrapSeed()
    {
        await using var db = await fixture.CreateAppDbContextAsync();

        Assert.True(await db.Database.CanConnectAsync());
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var marker = Assert.Single(await db.BootstrapStates.AsNoTracking().ToListAsync());
        Assert.Equal(1, marker.Id);
        Assert.Equal("OPS-01", marker.Version);
        var health = await new DatabaseReadinessCheck(db).CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Healthy, health.Status);
    }
}
