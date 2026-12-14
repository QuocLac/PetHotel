namespace PetHotel.Infrastructure.Domain;

public sealed class Booking
{
    public Guid Id { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string? SubmissionKey { get; set; }
    public string? AcceptedTermsSnapshot { get; set; }
    public Guid CustomerId { get; set; }
    public DateOnly CheckInDate { get; set; }
    public DateOnly CheckOutDate { get; set; }
    public int NightsCount { get; set; }
    public TimeOnly? PlannedDropOffTime { get; set; }
    public TimeOnly? PlannedPickUpTime { get; set; }
    public DateTime? TimedDepartureLocal { get; set; }
    public string? CustomerNote { get; set; }
    public string? StaffInternalNote { get; set; }
    public string BookingStatus { get; set; } = "PENDING";
    public string PaymentStatus { get; set; } = "UNPAID";
    public Guid? AppliedPromotionCodeId { get; set; }
    public string? AppliedPromoCodeSnapshot { get; set; }
    public string CurrencyCode { get; set; } = "VND";
    public decimal SubtotalRoomAmount { get; set; }
    public decimal SubtotalAddonAmount { get; set; }
    public decimal SubtotalSurchargeAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalTotalAmount { get; set; }
    public decimal RequiredDepositAmount { get; set; }
    public DateTime? DepositDueAtUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public Guid? ResponsibleStaffUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? ActualCheckInAtUtc { get; set; }
    public DateTime? ActualCheckOutAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
