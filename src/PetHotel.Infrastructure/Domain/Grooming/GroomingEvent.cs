namespace PetHotel.Infrastructure.Domain;

public enum GroomingEventKind
{
    Requested, Confirmed, RescheduleRequested, Rescheduled, RescheduleDeclined, Cancelled, Rejected, NoShow,
    CheckedIn, Started, Progress, ChangeProposed, ChangeAccepted, ChangeDeclined, Ready, Interrupted, HandedOver,
    ReceiptRecorded, TransferReported, TransferVerified, TransferRejected, RefundRecorded, PhotoShared, ChargeReduced
}

public sealed class GroomingEvent
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public Guid ActorUserId { get; set; }
    public GroomingEventKind Kind { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? Note { get; set; }
    public bool VisibleToCustomer { get; set; }
}
