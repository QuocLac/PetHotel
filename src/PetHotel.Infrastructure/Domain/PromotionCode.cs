namespace PetHotel.Infrastructure.Domain;

public enum PromotionAudience { Everyone, FirstStay, Returning }

public sealed class PromotionCode
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DiscountType { get; set; } = string.Empty;
    public decimal? FlatAmountVnd { get; set; }
    public decimal? RatePercent { get; set; }
    public decimal? MaxDiscountCapAmount { get; set; }
    public decimal MinBookingSubtotalAmount { get; set; }
    public int MinNightsRequired { get; set; } = 1;
    public DateTime ValidFromUtc { get; set; }
    public DateTime ValidToUtc { get; set; }
    public int? MaxTotalUsageCount { get; set; }
    public int CurrentConfirmedUsageCount { get; set; }
    public int MaxUsagePerCustomer { get; set; } = 1;
    public bool AllowOnHolidayDates { get; set; }
    public bool? AllowWithPricePrograms { get; set; }
    public bool IsPubliclyListed { get; set; }
    public bool AutoApply { get; set; }
    public Guid? RoomTypeId { get; set; }
    public PromotionAudience Audience { get; set; }
    public decimal? BudgetVnd { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
