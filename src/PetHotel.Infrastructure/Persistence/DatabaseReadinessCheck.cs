using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PetHotel.Infrastructure.Persistence;

public sealed class DatabaseReadinessCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var bootstrapped = await db.BootstrapStates.AnyAsync(
                x => x.Id == 1 && x.Version == "OPS-01", cancellationToken);
            if (!bootstrapped) return HealthCheckResult.Unhealthy("Database bootstrap is not ready.");

            await db.Bookings.Select(x => x.TimedDepartureLocal).Take(1).ToListAsync(cancellationToken);
            await db.RoomPricingTiers.Select(x => x.PricePerHourVnd).Take(1).ToListAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy("Database connection or required schema is not ready.");
        }
    }
}
