namespace PetHotel.Infrastructure.Domain;

public sealed class StayRecord
{
    public Guid Id { get; set; }
    public Guid BookingPetItemId { get; set; }
    public Guid AssignedRoomId { get; set; }
    public string StayStatus { get; set; } = "CHECKED_IN";
    public DateTime CheckedInAtUtc { get; set; }
    public Guid CheckedInByUserId { get; set; }
    public decimal CheckInWeightKg { get; set; }
    public bool VaccineVerifiedAtCheckIn { get; set; }
    public string VaccineVerificationSummarySnapshot { get; set; } = string.Empty;
    public string IntakeHealthConditionNote { get; set; } = string.Empty;
    public string? IntakeCareSnapshotJson { get; set; }
    public string HandedOverByPersonName { get; set; } = string.Empty;
    public string? HandedOverByPersonPhone { get; set; }
    public DateTime? CheckedOutAtUtc { get; set; }
    public Guid? CheckedOutByUserId { get; set; }
    public decimal? CheckOutWeightKg { get; set; }
    public string? CheckoutHealthConditionNote { get; set; }
    public string? ReceivedByPersonName { get; set; }
    public string? ReceivedByPersonPhone { get; set; }
    public bool? BelongingsReturnedConfirmed { get; set; }
    public bool? SettlementConfirmedAtCheckout { get; set; }
}
