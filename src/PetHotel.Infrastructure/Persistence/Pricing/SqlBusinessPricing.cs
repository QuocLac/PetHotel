using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Catalog;
using PetHotel.Infrastructure.Persistence.Grooming;

namespace PetHotel.Infrastructure.Persistence.Pricing;

public sealed class SqlBusinessPricing(AppDbContext db, SqlBusinessAdmin admin)
{
    private const int PageSize = 30;
    private const int CatalogLimit = 2000;
    private DbSet<BusinessPriceProgram> Programs => db.Set<BusinessPriceProgram>();
    private DbSet<CatalogRateRevision> Revisions => db.Set<CatalogRateRevision>();

    public async Task<BusinessPricingPage?> Read(WorkspaceActor actor, int page, CancellationToken ct)
    {
        if (!await admin.CanRead(actor, ct)) return null;
        var rows = await Programs.AsNoTracking().OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToArrayAsync(ct);
        var history = await Revisions.AsNoTracking().OrderByDescending(x => x.PublishedAtUtc).ThenBy(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToArrayAsync(ct);
        var catalog = await BaseCatalog(admin.Today, admin.Today.AddDays(730), ct);
        var rateIds = catalog.Where(x => x.Service is PriceService.Spa or PriceService.Addon)
            .Select(x => x.VersionId).Distinct().ToArray();
        var effectiveRevisions = await Revisions.AsNoTracking()
            .Where(x => rateIds.Contains(x.SourceId) && x.From <= admin.Today && x.To >= admin.Today)
            .Select(x => new { x.Service, x.SourceId, x.Amount }).ToArrayAsync(ct);
        var overrides = effectiveRevisions.GroupBy(x => (x.Service, x.SourceId))
            .ToDictionary(g => g.Key, g => g.Count() == 1 ? (decimal?)g.First().Amount : null);
        catalog = catalog.Select(x => x with { CurrentAmount = (x.From is null || x.From <= admin.Today) &&
            (x.To is null || x.To >= admin.Today) ? overrides.GetValueOrDefault((x.Service, x.VersionId), x.Amount) : null }).ToArray();
        return new(rows.Take(PageSize).ToArray(), catalog,
            history.Take(PageSize).ToArray(), admin.Today, page, rows.Length > PageSize || history.Length > PageSize);
    }

    public Task<InventoryResult> Draft(WorkspaceActor actor, Guid id, BusinessPriceProgram row, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (id == Guid.Empty || !PricePrograms.Valid(row) || row.From < admin.Today)
                return new(422, "Kiểm tra lại phạm vi, thời gian và mức điều chỉnh.");
            var previous = await Programs.AsNoTracking().Include(p => p.Targets).SingleOrDefaultAsync(p => p.Id == id, ct);
            if (previous is not null)
                return previous.CreatedBy == actor.UserId
                    ? new(303, Id: previous.Id) : new(409, "Yêu cầu này đã được sử dụng.");
            var targets = row.Targets.Select(t => t.CatalogId).ToHashSet();
            if (targets.Count > 0)
            {
                var catalog = await BaseCatalog(row.From, row.To, ct);
                if (!targets.IsSubsetOf(catalog.Where(c => c.Service == row.Service).Select(c => c.CatalogId)))
                    return new(422, "Có dịch vụ được chọn không thuộc nhóm hoặc chưa có biểu giá trong kỳ.");
            }
            row.Id = id;
            row.CreatedBy = actor.UserId;
            row.CreatedAtUtc = admin.UtcNow;
            Programs.Add(row);
            admin.Audit(actor, "BUSINESS_PRICE_DRAFT", nameof(BusinessPriceProgram), id, "Lập chương trình giá.");
            return new(303, Id: id);
        }, ct);

    public async Task<PriceProgramPreview?> Preview(WorkspaceActor actor, Guid id, CancellationToken ct)
    {
        if (!await admin.CanRead(actor, ct)) throw new UnauthorizedAccessException();
        var program = await Programs.AsNoTracking().Include(p => p.Targets).SingleOrDefaultAsync(p => p.Id == id, ct);
        return program is null ? null : await CalculatePreview(program, ct);
    }

    public Task<InventoryResult> Publish(WorkspaceActor actor, Guid id, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            var row = await Programs.Include(p => p.Targets).SingleOrDefaultAsync(p => p.Id == id, ct);
            if (row is null) return new(404);
            if (row.StoppedAtUtc is not null) return new(409, "Chương trình đã ngừng. Hãy tạo chương trình mới.");
            if (row.PublishedAtUtc is not null) return new(303, Id: row.Id);
            if (row.From < admin.Today) return new(422, "Lập chương trình mới với ngày bắt đầu từ hôm nay.");
            var preview = await CalculatePreview(row, ct);
            if (!preview.CanPublish) return new(409, "Cần xử lý xung đột, phạm vi hoặc mức giá trong bản xem trước.");
            row.PublishedAtUtc = admin.UtcNow;
            admin.Audit(actor, "BUSINESS_PRICE_PUBLISH", nameof(BusinessPriceProgram), row.Id, "Công bố chương trình giá.");
            return new(303, Id: row.Id);
        }, ct);

    public Task<InventoryResult> Stop(WorkspaceActor actor, Guid id, string? reason, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (!InventoryRules.Clean(reason, 500, true, true) || reason!.Trim().Length < 10)
                return new(422, "Nhập lý do ngừng áp dụng từ 10 đến 500 ký tự.");
            var row = await Programs.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (row is null) return new(404);
            if (row.PublishedAtUtc is null) return new(409, "Chỉ ngừng chương trình đã công bố.");
            if (row.StoppedAtUtc is not null) return new(303, Id: row.Id);
            row.StoppedAtUtc = admin.UtcNow;
            row.StopReason = reason.Trim();
            admin.Audit(actor, "BUSINESS_PRICE_STOP", nameof(BusinessPriceProgram), row.Id, "Ngừng chương trình giá.", row.StopReason);
            return new(303, Id: row.Id);
        }, ct);

    public Task<InventoryResult> PublishRate(WorkspaceActor actor, Guid id, PriceService service, Guid source,
        DateOnly from, DateOnly to, decimal amount, string? reason, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (id == Guid.Empty || service is not (PriceService.Spa or PriceService.Addon) || source == Guid.Empty ||
                from < admin.Today || to < from || to.DayNumber - from.DayNumber > 730 || !PricingRules.Money(amount) ||
                amount > 1_000_000_000m || !InventoryRules.Clean(reason, 500, true, true) || reason!.Trim().Length < 10)
                return new(422, "Kiểm tra đơn giá, kỳ áp dụng và lý do thay đổi.");
            var previous = await Revisions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (previous is not null)
                return previous.PublishedBy == actor.UserId ? new(303, Id: previous.Id) : new(409, "Yêu cầu này đã được sử dụng.");
            if (!(await BaseCatalog(from, to, ct)).Any(c => c.Service == service && c.VersionId == source))
                return new(422, "Mức giá cơ sở đã chọn không còn sử dụng được.");
            if (await Revisions.AnyAsync(x => x.Service == service && x.SourceId == source && x.From <= to && x.To >= from, ct))
                return new(409, "Kỳ áp dụng chồng lấn với phiên bản đã công bố.");
            Revisions.Add(new CatalogRateRevision
            {
                Id = id, Service = service, SourceId = source, Amount = amount, From = from, To = to,
                Reason = reason.Trim(), PublishedAtUtc = admin.UtcNow, PublishedBy = actor.UserId
            });
            admin.Audit(actor, "BUSINESS_RATE_PUBLISH", nameof(CatalogRateRevision), id, "Công bố phiên bản giá.", reason.Trim());
            return new(303, Id: id);
        }, ct);

    private async Task<PriceProgramPreview> CalculatePreview(BusinessPriceProgram row, CancellationToken ct)
    {
        var existing = await SqlActivePricePrograms.Published(db, row.From, row.To).AsNoTracking()
            .Where(p => p.Id != row.Id).Include(p => p.Targets).ToArrayAsync(ct);
        var conflicts = existing.Where(p => PricePrograms.Conflicts(p, row)).Select(p => p.Name).Order().ToArray();
        var baseCatalog = await BaseCatalog(row.From, row.To, ct);
        var applicable = baseCatalog.Where(c => Eligible(row, c)).ToArray();
        var scope = await AddRevisions(applicable, row.From, row.To, ct);
        var overlapping = existing.Where(p => PricePrograms.SharesScope(p, row)).ToArray();
        var comparisons = scope.Select(c =>
        {
            var compatible = overlapping.Where(p => Eligible(p, c)).Append(row);
            decimal? Estimate(decimal amount) => row.Stackable && !PricePrograms.CanStack(amount, compatible)
                ? null : PricePrograms.Adjust(amount, row);
            return new ProgramPriceComparison(c, c.Amount, Estimate(c.Amount), c.Shared is decimal shared ? Estimate(shared) : null);
        }).ToArray();
        return new(row, comparisons, conflicts, baseCatalog.Count >= CatalogLimit || scope.Count >= CatalogLimit);
    }

    private static bool Eligible(BusinessPriceProgram row, PriceCatalogOption c)
    {
        if (row.Service != PriceService.All && row.Service != c.Service ||
            row.Targets.Count > 0 && !row.Targets.Any(t => t.CatalogId == c.CatalogId) ||
            row.Species is not null && c.Species is "DOG" or "CAT" && row.Species != c.Species ||
            row.MaxWeightKg < c.MinKg || row.MinWeightKg >= c.UnderKg ||
            row.From > c.To || row.To < c.From) return false;
        return c.Service != PriceService.Spa || row.MinPets is null or 1;
    }

    private async Task<IReadOnlyList<PriceCatalogOption>> AddRevisions(PriceCatalogOption[] catalog,
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        var map = catalog.Where(c => c.Service is PriceService.Addon or PriceService.Spa).ToDictionary(c => c.VersionId);
        var keys = map.Keys.ToArray();
        var changes = await Revisions.AsNoTracking().Where(x => keys.Contains(x.SourceId) && x.From <= to && x.To >= from)
            .OrderBy(x => x.From).ThenBy(x => x.Id).Take(CatalogLimit).ToArrayAsync(ct);
        return catalog.Concat(changes.Select(r =>
        {
            var basis = map[r.SourceId];
            return basis with
            {
                VersionId = r.Id, Amount = r.Amount, From = r.From, To = r.To, Supersedes = r.SourceId,
                Description = $"{basis.Description} · {r.From:dd/MM/yyyy} – {r.To:dd/MM/yyyy}"
            };
        })).Take(CatalogLimit).ToArray();
    }

    private async Task<IReadOnlyList<PriceCatalogOption>> BaseCatalog(DateOnly firstDay, DateOnly lastDay, CancellationToken ct)
    {
        var room = await (from rate in db.RoomPricingTiers.AsNoTracking()
                          join type in db.RoomTypes.AsNoTracking() on rate.RoomTypeId equals type.Id
                          where rate.IsActive && type.IsActive && rate.EffectiveFrom <= lastDay &&
                              (rate.EffectiveTo == null || rate.EffectiveTo >= firstDay)
                          orderby type.Name, rate.MinWeightKg, rate.Id
                          select new PriceCatalogOption(PriceService.Stay, type.Id, rate.Id, type.Name,
                              rate.TierName, rate.PricePerNightVnd, rate.AdditionalPetPricePerNightVnd)
                          {
                              Species = type.TargetSpecies, MinKg = rate.MinWeightKg, UnderKg = rate.MaxWeightKg,
                              From = rate.EffectiveFrom, To = rate.EffectiveTo
                          })
            .Take(CatalogLimit).ToArrayAsync(ct);
        var roomIds = room.Select(x => x.CatalogId).Distinct().ToArray();
        var photos = await (from photo in db.RoomTypeMedias.AsNoTracking()
                            join asset in CatalogQueries.Assets(db) on photo.MediaAssetId equals asset.Id
                            where roomIds.Contains(photo.RoomTypeId)
                            orderby photo.IsPrimary descending, photo.SortOrder, photo.Id
                            select new { photo.RoomTypeId, photo.Id }).ToArrayAsync(ct);
        var thumbnails = photos.GroupBy(x => x.RoomTypeId).ToDictionary(g => g.Key, g => g.First().Id);
        room = room.Select(x => x with { ThumbnailUrl = thumbnails.TryGetValue(x.CatalogId, out var photo)
            ? $"/Admin/Inventory/Types/{x.CatalogId}/Photos/{photo}/thumb" : null }).ToArray();
        var spa = await (from rate in db.Set<GroomingRate>().AsNoTracking()
                         join service in db.Set<GroomingService>().AsNoTracking() on rate.ServiceId equals service.Id
                         where rate.IsActive && service.IsActive && service.Category.IsActive
                         orderby service.Name, rate.FromKg, rate.Id
                         select new { service.Id, service.Name, service.CoverPath, RateId = rate.Id, rate.Species, rate.Coat, rate.FromKg, rate.UnderKg, rate.Price })
            .Take(CatalogLimit).ToArrayAsync(ct);
        var addons = await db.AddonServices.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new PriceCatalogOption(PriceService.Addon, x.Id, x.Id, x.Name, "", x.UnitPrice, null)
            { Species = x.TargetSpecies, MinKg = x.MinWeightKg, UnderKg = x.MaxWeightKg != null ? x.MaxWeightKg + .01m : null })
            .Take(CatalogLimit).ToArrayAsync(ct);
        return room.Concat(spa.Select(s => new PriceCatalogOption(PriceService.Spa, s.Id, s.RateId, s.Name,
                $"{(s.Species == "CAT" ? "Mèo" : "Chó")} · {(s.Coat == "LONG" ? "lông dài" : "lông ngắn")} · {s.FromKg:0.##} kg" +
                (s.UnderKg is decimal limit ? $" đến dưới {limit:0.##} kg" : " trở lên"), s.Price)
            { Species = s.Species, MinKg = s.FromKg, UnderKg = s.UnderKg,
                ThumbnailUrl = s.CoverPath is { } cover && SqlGroomingCatalog.Covers.ContainsKey(cover) ? cover : null }))
            .Concat(addons).ToArray();
    }
}
