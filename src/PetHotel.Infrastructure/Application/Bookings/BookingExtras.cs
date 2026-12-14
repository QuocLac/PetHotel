using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Bookings;

public sealed record AddonChoice(Guid PetId, Guid ServiceId, int Quantity, DateOnly? Date);
public sealed record AddonOption(Guid PetId, Guid ServiceId, string Name, string? Description, string Unit, decimal Price, bool Included)
{
    public AgreedUnitPrice? Rate { get; init; }
}
public sealed record QuotedAddon(AddonOption Option, int Quantity, DateOnly? Date)
{
    public decimal Total => Option.Price * Quantity;
}
public sealed record QuotedFee(Guid Id, string Name, string Category, decimal Quantity, decimal UnitAmount)
{
    public decimal Total => Quantity * UnitAmount;
}
public sealed record QuotedPromotion(Guid Id, string Code, string Name, string Conditions, decimal Discount, long Version);
public sealed record AcceptedStayTerms(TimeOnly? DropOff, TimeOnly? PickUp, IReadOnlyList<StayPolicyVersion> Policies)
{
    public const string Version = "M4-DEVELOPMENT-1";
    public const string Deposit = "Cọc 30% sau khi MyPet xác nhận và trước khi tiếp nhận bé. Tiền cọc được trừ vào số phải trả.";
    public const string Changes = "Bạn có thể gửi yêu cầu đổi lịch hoặc hủy trong chi tiết đặt chỗ. MyPet sẽ báo kết quả và thông tin về khoản đã thanh toán ngay trong đơn.";
    public const string Extras = "Bạn sẽ thấy giá của từng dịch vụ trước khi chọn. MyPet sẽ thông báo nếu thay đổi lịch hoặc dịch vụ làm thay đổi số tiền phải trả.";
}
public sealed record StayPolicyVersion(string Code, string Version, string Title);
public sealed record StayTermsReceipt(string Version, AcceptedStayTerms Terms, DateTime AcceptedAtUtc, string Deposit,
    string Changes, string Extras, DateOnly? From = null, DateOnly? To = null, decimal? Total = null, decimal? RequiredDeposit = null,
    IReadOnlyList<StayChargeRow>? Charges = null)
{
    public string? RoomPricingVersion { get; init; }
}
public sealed record QuoteOptions(IReadOnlyList<AddonChoice> Addons, string? Promo = null)
{
    // Explicit customer request to choose from publicly listed offers.
    public bool AutoPromotion { get; init; }
}

public static class BookingExtraRules
{
    public static decimal Discount(PromotionCode rule, decimal roomAmount)
    {
        var value = rule.DiscountType == "PERCENTAGE"
            ? decimal.Floor(roomAmount * (rule.RatePercent ?? 0) / 100)
            : rule.FlatAmountVnd ?? 0;
        return Math.Min(roomAmount, Math.Min(value, rule.MaxDiscountCapAmount ?? roomAmount));
    }

    public static IEnumerable<PromotionCode> RankPublicOffers(IEnumerable<PromotionCode> rules, decimal roomAmount) =>
        rules.Where(r => r.IsPubliclyListed && Discount(r, roomAmount) > 0)
            .OrderByDescending(r => Discount(r, roomAmount))
            .ThenBy(r => r.ValidToUtc).ThenBy(r => r.Code, StringComparer.Ordinal).ThenBy(r => r.Id);

    public static bool Eligible(PromotionCode rule, DateTime now, decimal roomAmount, int nights, bool holiday) =>
        rule.IsActive && now >= rule.ValidFromUtc && now < rule.ValidToUtc &&
        roomAmount >= rule.MinBookingSubtotalAmount && nights >= rule.MinNightsRequired &&
        (!holiday || rule.AllowOnHolidayDates);

    public static bool Fits(AddonService addon, string species, decimal weight) =>
        (addon.TargetSpecies == "BOTH" || addon.TargetSpecies == species) &&
        (addon.MinWeightKg is null || weight >= addon.MinWeightKg) &&
        (addon.MaxWeightKg is null || weight <= addon.MaxWeightKg);

    public static int? Quantity(string unit, int requested, int nights) => unit switch
    {
        "PER_BOOKING_PET" when requested == 1 => 1,
        "PER_NIGHT" when requested == 1 => nights,
        "PER_OCCURRENCE" when requested is >= 1 and <= 10 => requested,
        _ => null
    };
}
