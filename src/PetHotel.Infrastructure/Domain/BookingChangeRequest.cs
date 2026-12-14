namespace PetHotel.Infrastructure.Domain;

public sealed class BookingChangeRequest
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public DateOnly? ProposedCheckInDate { get; set; }
    public DateOnly? ProposedCheckOutDate { get; set; }
    public string? ProposalSnapshot { get; set; }
    public string? TimingSettlementSnapshot { get; set; }
    public string CustomerReason { get; set; } = string.Empty;
    public string RequestStatus { get; set; } = "PENDING";
    public decimal? CalculatedRefundableAmountSnapshot { get; set; }
    public string? AppliedPolicyNoteSnapshot { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? StaffDecisionNote { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
