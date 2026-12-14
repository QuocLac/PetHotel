using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pricing;

public sealed class SqlPromotionManagement(AppDbContext db, SqlBusinessAdmin admin)
{
    public async Task<PromotionRegister?> Read(WorkspaceActor actor, int page, CancellationToken ct)
    {
        if (!await admin.CanRead(actor, ct)) return null;
        const int size = 30;
        var rows = await db.PromotionCodes.AsNoTracking().OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id)
            .Skip((page - 1) * size).Take(size + 1).ToArrayAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray();
        var usage = await db.PromotionRedemptions.AsNoTracking().Where(r => ids.Contains(r.PromotionCodeId) &&
            (r.RedemptionStatus == "APPLIED" || r.RedemptionStatus == "RESERVED_ON_QUOTE" &&
             db.Bookings.Any(b => b.Id == r.BookingId && b.BookingStatus == "PENDING")))
            .GroupBy(r => r.PromotionCodeId).Select(g => new
            {
                Id = g.Key, Used = g.Sum(x => x.DiscountAmountSnapshot),
                Reserved = g.Count(x => x.RedemptionStatus == "RESERVED_ON_QUOTE"),
                Applied = g.Count(x => x.RedemptionStatus == "APPLIED")
            }).ToDictionaryAsync(x => x.Id, ct);
        var rooms = await db.RoomTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Name)
            .Select(t => new PriceCatalogOption(PriceService.Stay, t.Id, t.Id, t.Name, "", 0m, null)).Take(500).ToArrayAsync(ct);
        return new(rows.Take(size).Select(x =>
        {
            var count = usage.GetValueOrDefault(x.Id);
            return new PromotionRegisterRow(x, count?.Used ?? 0, count?.Reserved ?? 0, count?.Applied ?? 0);
        }).ToArray(), rooms, admin.UtcNow, page, rows.Length > size);
    }

    public Task<InventoryResult> Publish(WorkspaceActor actor, Guid id, PromotionInput input, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            var code = input.Code.Trim().ToUpperInvariant();
            if (id == Guid.Empty || code.Length is < 2 or > 40 ||
                code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')) ||
                !InventoryRules.Clean(input.Name, 150, true, true) || !InventoryRules.Clean(input.Description, 500, false, true) ||
                input.StartsOn < admin.Today || input.EndsOn < input.StartsOn ||
                input.StartsOn > admin.Today.AddDays(730) || input.EndsOn > admin.Today.AddDays(1460) ||
                input.EndsOn.DayNumber - input.StartsOn.DayNumber > 730 ||
                input.AutoApply && !input.Public ||
                !Enum.IsDefined(input.Audience) || input.MinimumNights is < 1 or > 60 ||
                !PricingRules.Money(input.Minimum) || input.TotalUses is <= 0 ||
                input.UsesPerCustomer < 1 || input.UsesPerCustomer > input.TotalUses ||
                input.Budget is decimal budget && (budget <= 0 || !PricingRules.Money(budget)) ||
                input.Discount <= 0 || (input.Percent
                    ? input.Discount > 100 || decimal.Round(input.Discount, 2) != input.Discount ||
                      input.Cap is decimal cap && (cap <= 0 || !PricingRules.Money(cap))
                    : !PricingRules.Money(input.Discount) || input.Cap.HasValue))
                return new(422, "Kiểm tra mã, mức giảm, giới hạn sử dụng và thời gian áp dụng.");
            var previous = await db.PromotionCodes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (previous is not null)
                return previous.CreatedByUserId == actor.UserId ? new(303, Id: id) : new(409, "Yêu cầu này đã được sử dụng.");
            if (await db.PromotionCodes.AnyAsync(x => x.Code == code, ct))
                return new(409, "Mã này đã từng được dùng. Chọn một mã mới để giữ lịch sử.");
            if (input.RoomTypeId is Guid room && !await db.RoomTypes.AnyAsync(t => t.Id == room && t.IsActive, ct))
                return new(422, "Loại phòng đã chọn không còn áp dụng.");
            var row = new PromotionCode
            {
                Id = id, Code = code, Name = input.Name.Trim(), Description = input.Description?.Trim(), IsActive = true,
                DiscountType = input.Percent ? "PERCENTAGE" : "FIXED_AMOUNT",
                RatePercent = input.Percent ? input.Discount : null,
                FlatAmountVnd = input.Percent ? null : input.Discount,
                MaxDiscountCapAmount = input.Cap, MinBookingSubtotalAmount = input.Minimum, MinNightsRequired = input.MinimumNights,
                ValidFromUtc = AnalyticsPeriod.AtHotelMidnight(input.StartsOn),
                ValidToUtc = AnalyticsPeriod.AtHotelMidnight(input.EndsOn.AddDays(1)),
                MaxTotalUsageCount = input.TotalUses, MaxUsagePerCustomer = input.UsesPerCustomer,
                AllowOnHolidayDates = input.Holiday, AllowWithPricePrograms = input.WithPrograms,
                RoomTypeId = input.RoomTypeId, Audience = input.Audience, BudgetVnd = input.Budget, IsPubliclyListed = input.Public, AutoApply = input.AutoApply,
                CreatedAtUtc = admin.UtcNow, UpdatedAtUtc = admin.UtcNow, CreatedByUserId = actor.UserId
            };
            db.PromotionCodes.Add(row);
            admin.Audit(actor, "PROMOTION_PUBLISH", nameof(PromotionCode), id, "Công bố mã ưu đãi.");
            return new(303, Id: id);
        }, ct);

    public Task<InventoryResult> Stop(WorkspaceActor actor, Guid id, string? reason, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (!InventoryRules.Clean(reason, 500, true, true) || reason!.Trim().Length < 10)
                return new(422, "Nhập lý do ngừng ưu đãi từ 10 đến 500 ký tự.");
            var row = await db.PromotionCodes.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null) return new(404);
            if (!row.IsActive) return new(303, Id: id);
            row.IsActive = false;
            row.UpdatedAtUtc = admin.UtcNow;
            admin.Audit(actor, "PROMOTION_STOP", nameof(PromotionCode), id, "Ngừng áp dụng mã ưu đãi.", reason.Trim());
            return new(303, Id: id);
        }, ct);
}
