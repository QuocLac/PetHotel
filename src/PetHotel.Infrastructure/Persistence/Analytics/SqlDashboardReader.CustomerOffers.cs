using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    private async Task<DashboardOffer[]> CustomerOffers(Guid owner, DateTime now, CancellationToken ct) =>
        await (await CustomerOfferQuery(owner, now, ct)).Take(5).ToArrayAsync(ct);

    public async Task<CustomerVoucherPage?> CustomerVouchers(WorkspaceActor actor, string tab, int page, CancellationToken ct)
    {
        if (page is < 1 or > 500 || tab is not ("available" or "reserved" or "used" or "released") ||
            await CheckActor(actor, "CUSTOMER", ct) is null) return null;
        var owner = await db.CustomerProfiles.AsNoTracking().Where(c => c.UserId == actor.UserId)
            .Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
        if (owner is not Guid ownerId) return null;
        const int size = 12;
        if (tab == "available")
        {
            var offers = await (await CustomerOfferQuery(ownerId, clock.GetUtcNow().UtcDateTime, ct))
                .Skip((page - 1) * size).Take(size + 1).ToArrayAsync(ct);
            return new(tab, page, offers.Length > size, offers.Take(size).ToArray(), []);
        }

        var status = tab switch { "reserved" => "RESERVED_ON_QUOTE", "used" => "APPLIED", _ => "RELEASED" };
        var history = await (from r in db.PromotionRedemptions.AsNoTracking()
            join b in db.Bookings.AsNoTracking() on r.BookingId equals b.Id
            join p in db.PromotionCodes.AsNoTracking() on r.PromotionCodeId equals p.Id
            where r.CustomerId == ownerId && b.CustomerId == ownerId && r.RedemptionStatus == status &&
                (status != "RESERVED_ON_QUOTE" || b.BookingStatus == "PENDING")
            orderby r.RedeemedAtUtc descending, r.Id descending
            select new VoucherUse(b.Id, b.BookingCode, p.Code, p.Name, r.DiscountAmountSnapshot,
                r.RedemptionStatus, r.ReleasedAtUtc ?? r.RedeemedAtUtc))
            .Skip((page - 1) * size).Take(size + 1).ToArrayAsync(ct);
        return new(tab, page, history.Length > size, [], history.Take(size).ToArray());
    }

    private async Task<IQueryable<DashboardOffer>> CustomerOfferQuery(Guid owner, DateTime now, CancellationToken ct)
    {
        var returning = await db.Bookings.AnyAsync(b => b.CustomerId == owner && b.BookingStatus == "CHECKED_OUT", ct);
        var audience = returning ? PromotionAudience.Returning : PromotionAudience.FirstStay;
        var activeRedemptions = db.PromotionRedemptions.AsNoTracking().Where(r => r.RedemptionStatus == "APPLIED" ||
            r.RedemptionStatus == "RESERVED_ON_QUOTE" && db.Bookings.Any(b => b.Id == r.BookingId && b.BookingStatus == "PENDING"));

        return from p in db.PromotionCodes.AsNoTracking()
                      where p.IsPubliclyListed && p.IsActive && p.ValidFromUtc <= now && p.ValidToUtc > now &&
                            (p.Audience == PromotionAudience.Everyone || p.Audience == audience) &&
                            (p.RoomTypeId == null || db.RoomTypes.Any(t => t.Id == p.RoomTypeId && t.IsActive && t.IsPublished))
                      let ownerUses = activeRedemptions.Count(r => r.PromotionCodeId == p.Id && r.CustomerId == owner)
                      let totalUses = activeRedemptions.Count(r => r.PromotionCodeId == p.Id)
                      let reservedUses = activeRedemptions.Count(r => r.PromotionCodeId == p.Id && r.RedemptionStatus == "RESERVED_ON_QUOTE")
                      let budgetUsed = activeRedemptions.Where(r => r.PromotionCodeId == p.Id)
                          .Sum(r => (decimal?)r.DiscountAmountSnapshot) ?? 0m
                      where ownerUses < p.MaxUsagePerCustomer &&
                            (p.MaxTotalUsageCount == null || totalUses < p.MaxTotalUsageCount &&
                                p.CurrentConfirmedUsageCount + reservedUses < p.MaxTotalUsageCount) &&
                            (p.BudgetVnd == null || budgetUsed < p.BudgetVnd)
                      orderby p.ValidToUtc, p.Id
                      select new DashboardOffer(p.Code, p.Name,
                          db.RoomTypes.Where(t => t.Id == p.RoomTypeId).Select(t => t.Name).FirstOrDefault(),
                          p.MinBookingSubtotalAmount, p.MinNightsRequired, p.ValidToUtc)
                      {
                          Percent = p.DiscountType == "PERCENTAGE" ? p.RatePercent : null,
                          Flat = p.DiscountType == "FIXED_AMOUNT" ? p.FlatAmountVnd : null,
                          Cap = p.MaxDiscountCapAmount, AllowsHoliday = p.AllowOnHolidayDates,
                          AllowsPrograms = p.AllowWithPricePrograms, Automatic = p.AutoApply
                      };
    }
}
