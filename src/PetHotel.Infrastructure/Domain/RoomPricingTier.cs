namespace PetHotel.Infrastructure.Domain;

public sealed class RoomPricingTier
{
    public Guid Id { get; set; }
    public Guid RoomTypeId { get; set; }
    public string TierName { get; set; } = string.Empty;
    public decimal MinWeightKg { get; set; }
    public decimal MaxWeightKg { get; set; }
    public decimal PricePerNightVnd { get; set; }
    public decimal? AdditionalPetPricePerNightVnd { get; set; }
    public decimal? PricePerHourVnd { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
