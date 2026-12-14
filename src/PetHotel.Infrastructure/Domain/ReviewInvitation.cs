namespace PetHotel.Infrastructure.Domain;

/// <summary>Durable entitlement snapshot and reminder cursor, created by actual handover.</summary>
public sealed class ReviewInvitation
{
    public Guid Id { get; set; }
    public Guid? BookingId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? RoomTypeId { get; set; }
    public DateTime EligibleAtUtc { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public string ServiceSnapshotJson { get; set; } = "";
    public int Stage { get; set; }
    public DateTime? OptedOutAtUtc { get; set; }
    public DateTime? StoppedAtUtc { get; set; }
}
