using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pricing;

internal static class SqlActivePricePrograms
{
    internal static IQueryable<BusinessPriceProgram> Published(AppDbContext db, DateOnly from, DateOnly to) =>
        db.Set<BusinessPriceProgram>().Where(p => p.PublishedAtUtc != null && p.StoppedAtUtc == null &&
            p.From <= to && p.To >= from);

    public static Task<BusinessPriceProgram[]> Read(AppDbContext db, PriceService service,
        DateOnly from, DateOnly to, CancellationToken ct) =>
        Published(db, from, to).AsNoTracking().Where(p => p.Service == PriceService.All || p.Service == service)
            .Include(p => p.Targets).ToArrayAsync(ct);
}
