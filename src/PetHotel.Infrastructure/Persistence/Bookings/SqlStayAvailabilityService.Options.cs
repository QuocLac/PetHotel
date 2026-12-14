using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Persistence.Pricing;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Bookings;

public sealed partial class SqlStayAvailabilityService
{
    private async Task<StayQuoteResult> PriceOptions(StayQuote quote, QuoteOptions? options, Guid? replacingBooking, CancellationToken ct)
    {
        if (options is null) return new(200, "Báo giá chưa giữ phòng.", quote);
        var holidays = await db.SurchargeRules.AsNoTracking().Where(x => x.IsActive &&
            x.RuleCategory == "HOLIDAY_SURCHARGE" && x.AppliesFromDate < quote.To && x.AppliesToDate >= quote.From)
            .OrderBy(x => x.Id).ToArrayAsync(ct);
        var fees = HolidayFees(quote, holidays);
        if (fees is null) return new(422, "Có quy tắc ngày lễ cần MyPet đối chiếu trước khi báo giá.");

        var catalog = await (from link in db.RoomTypeAddons.AsNoTracking()
            join service in db.AddonServices.AsNoTracking() on link.AddonServiceId equals service.Id
            where link.RoomTypeId == quote.RoomTypeId && service.IsActive && service.IsPubliclyVisible
            orderby service.Name, service.Id
            select new { Service = service, Included = link.IsIncludedComplimentary }).ToArrayAsync(ct);
        var available = (from pet in quote.Lines
            from entry in catalog
            where BookingExtraRules.Fits(entry.Service, pet.Species, pet.WeightKg) &&
                (quote.Nights > 0 || entry.Service.PricingUnit != "PER_NIGHT")
            select new AddonOption(pet.PetId, entry.Service.Id, entry.Service.Name, entry.Service.Description,
                entry.Service.PricingUnit, entry.Included ? 0 : entry.Service.UnitPrice, entry.Included)).ToArray();
        var publicSnapshot = publicInfo is null ? null : await publicInfo.Read(ct);
        var terms = new AcceptedStayTerms(quote.Timing?.DropOff ?? publicSnapshot?.Hotel?.CheckIn,
            quote.Timing?.PickUp ?? publicSnapshot?.Hotel?.CheckOut,
            publicSnapshot?.Policies.Where(p => p.Category is "BOOKING" or "PAYMENT" or "CANCELLATION" or "LODGING")
                .Select(p => new StayPolicyVersion(p.Code, p.Version, p.Title)).ToArray() ?? []);
        var programs = await SqlActivePricePrograms.Read(db, PriceService.Addon, quote.From, quote.To, ct);
        var versions = await SqlCatalogRateRevisions.Read(db, PriceService.Addon, catalog.Select(x => x.Service.Id).ToArray(),
            quote.From, quote.To, ct);
        AddonOption? Price(AddonOption option, DateOnly day)
        {
            if (option.Included) return option;
            var pet = quote.Lines.Single(p => p.PetId == option.PetId);
            var (version, amount) = SqlCatalogRateRevisions.Pick(versions, option.ServiceId, day, option.Price);
            var length = quote.Timing?.Minutes ?? quote.Nights * TimedStay.MinutesPerDay;
            var adjusted = PricePrograms.Apply(version, amount,
                new(PriceService.Addon, option.ServiceId, day, day == quote.From ? terms.DropOff : null,
                    pet.Species, pet.WeightKg, length, quote.Lines.Count), programs);
            return adjusted is null ? null : option with { Price = adjusted.Amount, Rate = adjusted };
        }
        quote = quote with { AddonOptions = available.Select(x => Price(x, quote.From)).OfType<AddonOption>().ToArray(), Terms = terms, Fees = fees };

        var addons = new List<QuotedAddon>();
        if (options.Addons.Count > 30 || options.Addons.Select(a => (a.PetId, a.ServiceId)).Distinct().Count() != options.Addons.Count)
            return Invalid("Kiểm tra danh sách dịch vụ đã chọn.");
        foreach (var choice in options.Addons.OrderBy(x => x.PetId).ThenBy(x => x.ServiceId))
        {
            var option = available.SingleOrDefault(x => x.PetId == choice.PetId && x.ServiceId == choice.ServiceId);
            if (option is null || option.Included || BookingExtraRules.Quantity(option.Unit, choice.Quantity, quote.Nights) is not int quantity ||
                choice.Date is { } date && (date < quote.From || date >= quote.To || option.Unit == "PER_NIGHT"))
                return Invalid("Dịch vụ, số lượng hoặc lịch dự kiến không còn phù hợp với bé.");
            var dayOfService = option.Unit == "PER_NIGHT" ? quote.From : choice.Date ?? quote.From;
            var priced = Price(option, dayOfService);
            if (priced is null) return Invalid("MyPet cần kiểm tra giá của dịch vụ bổ sung đã chọn.");
            addons.Add(new(priced, quantity, option.Unit == "PER_NIGHT" ? null : dayOfService));
        }
        var code = options.Promo?.Trim().ToUpperInvariant();
        QuotedPromotion? promotion = null;
        var now = clock.GetUtcNow().UtcDateTime;
        bool? returning = null;
        var hasPrograms = quote.Lines.Any(l => l.Rate?.Programs.Count > 0) ||
            addons.Any(a => a.Option.Rate?.Programs.Count > 0);
        async Task<(QuotedPromotion? Value, string Error)> Evaluate(PromotionCode? rule,
            (int Applied, int Reserved, int OwnerUses, decimal BudgetUsed)? counts = null)
        {
            if (rule is null || !BookingExtraRules.Eligible(rule, now, quote.RoomAmount, quote.Nights, holidays.Length != 0) ||
                rule.RoomTypeId is Guid eligibleType && eligibleType != quote.RoomTypeId)
                return (null, "Mã không còn hiệu lực hoặc kỳ lưu trú chưa đủ điều kiện.");
            if (rule.AllowWithPricePrograms == false && hasPrograms)
                return (null, "Mã này không áp dụng cùng chương trình giá của dịch vụ đã chọn.");
            if (rule.Audience != PromotionAudience.Everyone)
            {
                returning ??= await db.Bookings.AnyAsync(b => b.CustomerId == quote.CustomerId && b.BookingStatus == "CHECKED_OUT", ct);
                if (returning.Value != (rule.Audience == PromotionAudience.Returning))
                    return (null, rule.Audience == PromotionAudience.Returning
                        ? "Mã này dành cho khách đã hoàn thành một kỳ lưu trú."
                        : "Mã này áp dụng cho kỳ lưu trú đầu tiên.");
            }
            var usage = db.PromotionRedemptions.Where(x => x.PromotionCodeId == rule.Id && x.BookingId != replacingBooking &&
                (x.RedemptionStatus == "APPLIED" || x.RedemptionStatus == "RESERVED_ON_QUOTE" &&
                    db.Bookings.Any(b => b.Id == x.BookingId && b.BookingStatus == "PENDING")));
            var reserved = counts?.Reserved ?? await usage.CountAsync(x => x.RedemptionStatus == "RESERVED_ON_QUOTE", ct);
            var applied = counts?.Applied ?? await usage.CountAsync(x => x.RedemptionStatus == "APPLIED", ct);
            var ownApplied = replacingBooking.HasValue && await db.PromotionRedemptions.AnyAsync(x => x.PromotionCodeId == rule.Id &&
                x.BookingId == replacingBooking && x.RedemptionStatus == "APPLIED", ct);
            var priorCount = rule.CurrentConfirmedUsageCount - (ownApplied ? 1 : 0);
            if (rule.MaxTotalUsageCount is int max && Math.Max(priorCount, applied) + reserved >= max ||
                (counts?.OwnerUses ?? await usage.CountAsync(x => x.CustomerId == quote.CustomerId, ct)) >= rule.MaxUsagePerCustomer)
                return (null, "Mã đã hết lượt sử dụng.");
            var discount = BookingExtraRules.Discount(rule, quote.RoomAmount);
            if (discount <= 0) return (null, "Mã không giảm chi phí cho kỳ lưu trú này.");
            if (rule.BudgetVnd is decimal budget && (counts?.BudgetUsed ?? await usage.SumAsync(x => x.DiscountAmountSnapshot, ct)) + discount > budget)
                return (null, "Ngân sách của ưu đãi đã hết cho số tiền giảm này.");
            var unit = quote.Timing is null ? "đêm" : "ngày đủ 24 giờ";
            var conditions = $"Áp dụng cho tiền phòng, từ {rule.MinNightsRequired} {unit}, tối thiểu {rule.MinBookingSubtotalAmount:N0} ₫ tiền phòng.";
            if (!rule.AllowOnHolidayDates) conditions += " Không áp dụng ngày lễ.";
            if (rule.MaxDiscountCapAmount is { } cap) conditions += $" Giảm tối đa {cap:N0} ₫.";
            conditions += $" Tối đa {rule.MaxUsagePerCustomer} lượt mỗi khách. Hết hiệu lực {rule.ValidToUtc.AddHours(7):HH:mm dd/MM/yyyy} (giờ Việt Nam).";
            return (new(rule.Id, rule.Code, rule.Name, conditions, discount, rule.UpdatedAtUtc.Ticks), "");
        }

        QuotedPromotion? bestAutomatic = null;
        if (replacingBooking is null)
        {
            // Public visibility and automatic application are separate policies.
            var candidates = await db.PromotionCodes.AsNoTracking().Where(x => x.IsPubliclyListed && x.IsActive &&
                x.ValidFromUtc <= now && x.ValidToUtc > now &&
                (x.RoomTypeId == null || x.RoomTypeId == quote.RoomTypeId) &&
                x.MinBookingSubtotalAmount <= quote.RoomAmount && x.MinNightsRequired <= quote.Nights)
                .ToArrayAsync(ct);
            var ids = candidates.Select(x => x.Id).ToArray();
            var active = db.PromotionRedemptions.AsNoTracking().Where(x => ids.Contains(x.PromotionCodeId) &&
                (x.RedemptionStatus == "APPLIED" || x.RedemptionStatus == "RESERVED_ON_QUOTE" &&
                    db.Bookings.Any(b => b.Id == x.BookingId && b.BookingStatus == "PENDING")));
            var stats = await active.GroupBy(x => x.PromotionCodeId).Select(g => new
            {
                Id = g.Key,
                Applied = g.Count(x => x.RedemptionStatus == "APPLIED"),
                Reserved = g.Count(x => x.RedemptionStatus == "RESERVED_ON_QUOTE"),
                OwnerUses = g.Count(x => x.CustomerId == quote.CustomerId),
                Budget = g.Sum(x => x.DiscountAmountSnapshot)
            }).ToDictionaryAsync(x => x.Id, ct);
            var availableOffers = new List<QuotedPromotion>();
            foreach (var candidate in BookingExtraRules.RankPublicOffers(candidates, quote.RoomAmount))
            {
                var s = stats.GetValueOrDefault(candidate.Id);
                var evaluated = await Evaluate(candidate, (s?.Applied ?? 0, s?.Reserved ?? 0, s?.OwnerUses ?? 0, s?.Budget ?? 0m));
                if (evaluated.Value is not { } value) continue;
                if (availableOffers.Count < 12) availableOffers.Add(value);
                if (candidate.AutoApply && bestAutomatic is null) bestAutomatic = value;
            }
            quote = quote with { AvailablePromotions = availableOffers };
        }

        if (!string.IsNullOrEmpty(code))
        {
            if (code.Length > 40 || code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
                return Invalid("Mã ưu đãi không hợp lệ.");
            var evaluated = await Evaluate(await db.PromotionCodes.AsNoTracking().SingleOrDefaultAsync(x => x.Code == code, ct));
            if (evaluated.Value is null) return Invalid(evaluated.Error);
            promotion = evaluated.Value;
        }
        else if (options.AutoPromotion && replacingBooking is null)
        {
            promotion = bestAutomatic;
        }
        var total = quote.RoomAmount + addons.Sum(a => a.Total) + fees.Sum(f => f.Total) - (promotion?.Discount ?? 0);
        if (total is < 0 or > 1_000_000_000_000m) return new(422, "Tổng chi phí vượt giới hạn báo giá.");
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { quote.Fingerprint, addons, fees, promotion, terms, Version = AcceptedStayTerms.Version, total })));
        return new(200, "", quote with { Addons = addons, Promotion = promotion, Total = total, Fingerprint = fingerprint });

        StayQuoteResult Invalid(string message) => new(422, message, quote with
        {
            Addons = addons, Total = quote.RoomAmount + addons.Sum(a => a.Total) + fees.Sum(f => f.Total)
        }) { ExtrasValid = false };
    }

    internal static QuotedFee[]? HolidayFees(StayQuote quote, IReadOnlyList<SurchargeRule> rules)
    {
        var result = new List<QuotedFee>();
        for (var night = quote.From; night < quote.To; night = night.AddDays(1))
        {
            var active = rules.Where(x => x.AppliesFromDate <= night && x.AppliesToDate >= night).ToArray();
            if (active.Length == 0) continue;
            if (active.Length != 1 || !active[0].IsPubliclyListed || active[0].TriggerTimeStart != null ||
                active[0].TriggerTimeEnd != null || active[0].CalculationMethod == "PER_HOUR") return null;
            var rule = active[0];
            var dailyFee = rule.CalculationMethod == "FIXED_AMOUNT" ? rule.FlatAmountVnd!.Value :
                quote.Lines.Sum(p => p.ChargedNightlyRate) * rule.RatePercent!.Value / 100;
            var amount = quote.Timing is { } timing
                ? TimedStay.FromMinutes(dailyFee, timing.MinutesOn(night)) : decimal.Ceiling(dailyFee);
            if (amount > 0) result.Add(new(rule.Id, $"{rule.Name} ({night:dd/MM/yyyy})", "HOLIDAY_SURCHARGE", 1, amount));
        }
        return result.ToArray();
    }
}
