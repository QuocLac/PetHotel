namespace PetHotel.Infrastructure.Domain;

public sealed class PromotionRedemption
{
    public Guid Id { get; set; }
    public Guid PromotionCodeId { get; set; }
    public Guid BookingId { get; set; }
    public Guid CustomerId { get; set; }
    public decimal DiscountAmountSnapshot { get; set; }
    public string RedemptionStatus { get; set; } = "RESERVED_ON_QUOTE";
    public DateTime RedeemedAtUtc { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public string? ReleaseReason { get; set; }
}
