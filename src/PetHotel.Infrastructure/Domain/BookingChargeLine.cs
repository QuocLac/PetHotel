namespace PetHotel.Infrastructure.Domain;

public sealed class BookingChargeLine
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid? BookingPetItemId { get; set; }
    public Guid? PhysicalRoomId { get; set; }
    public DateOnly? StayDate { get; set; }
    public string LineType { get; set; } = string.Empty;
    public Guid? SourceRuleId { get; set; }
    public string? PriceSnapshot { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineAmount { get; set; }
    public bool IsActive { get; set; } = true;
    public string CreatedStage { get; set; } = string.Empty;
    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SupersededAtUtc { get; set; }
    public Guid? SupersedesChargeLineId { get; set; }
    public string? PricingMutationKey { get; set; }
}
