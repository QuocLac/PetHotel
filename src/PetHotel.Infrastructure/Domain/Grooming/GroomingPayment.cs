namespace PetHotel.Infrastructure.Domain;

public enum GroomingPaymentKind { Cash, BankTransfer, Refund }
public enum GroomingPaymentStatus { Pending, Confirmed, Rejected }

public sealed class GroomingPayment
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public Guid RequestKey { get; set; }
    public GroomingPaymentKind Kind { get; set; }
    public GroomingPaymentStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public Guid? RefundedPaymentId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
}
