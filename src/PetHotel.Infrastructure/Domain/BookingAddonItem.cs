namespace PetHotel.Infrastructure.Domain;

public sealed class BookingAddonItem
{
    public Guid Id { get; set; }
    public Guid BookingPetItemId { get; set; }
    public Guid AddonServiceId { get; set; }
    public DateOnly? ScheduledForDate { get; set; }
    public int Quantity { get; set; } = 1;
    public int? FulfilledQuantity { get; set; }
    public string ServiceNameSnapshot { get; set; } = string.Empty;
    public string PricingUnitSnapshot { get; set; } = string.Empty;
    public decimal UnitPriceSnapshot { get; set; }
    public decimal LineTotalAmount { get; set; }
    public string FulfillmentStatus { get; set; } = "SCHEDULED";
    public string AddedStage { get; set; } = "AT_BOOKING";
}
