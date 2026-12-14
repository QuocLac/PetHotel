using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pricing;

internal static class SqlCatalogRateRevisions
{
    internal static Task<CatalogRateRevision[]> Read(AppDbContext db, PriceService service, Guid[] ids,
        DateOnly from, DateOnly to, CancellationToken ct) =>
        db.Set<CatalogRateRevision>().AsNoTracking().Where(x => x.Service == service && ids.Contains(x.SourceId) &&
            x.From <= to && x.To >= from).ToArrayAsync(ct);

    internal static (Guid Version, decimal Amount) Pick(IReadOnlyList<CatalogRateRevision> rows,
        Guid source, DateOnly day, decimal fallback)
    {
        var revision = rows.SingleOrDefault(r => r.SourceId == source && r.From <= day && r.To >= day);
        return revision is null ? (source, fallback) : (revision.Id, revision.Amount);
    }
}
