namespace PetHotel.Infrastructure.Domain;

public sealed class BookingPetItem
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid PetId { get; set; }
    public Guid RequestedRoomTypeId { get; set; }
    public int? RoomShareGroupNo { get; set; }
    public Guid? TargetSharedRoomId { get; set; }
    public string PetSpeciesSnapshot { get; set; } = string.Empty;
    public decimal PetWeightKgSnapshot { get; set; }
    public Guid? AppliedPricingTierId { get; set; }
    public decimal QuotedBaseNightlyRate { get; set; }
    public decimal? QuotedSharedNightlyRate { get; set; }
    public string? SpecialCareNote { get; set; }
    public string StayItemStatus { get; set; } = "PENDING";
    public string? IntakeHoldReason { get; set; }
    public string? IntakeObservationOnHold { get; set; }
}
