namespace PetHotel.Infrastructure.Domain;

public sealed class GroomingChargeAdjustment
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public Guid RequestKey { get; set; }
    public decimal Reduction { get; set; }
    public string Reason { get; set; } = "";
    public string EvidenceReference { get; set; } = "";
    public Guid RecordedByUserId { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}
