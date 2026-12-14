namespace PetHotel.Infrastructure.Domain;

public enum GroomingLineStatus { Agreed, Proposed, Completed, Omitted, Declined }

public sealed class GroomingLine
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid RateId { get; set; }
    public Guid? ReplacesLineId { get; set; }
    public string Name { get; set; } = "";
    public string Components { get; set; } = "";
    public bool IsPackage { get; set; }
    public decimal Price { get; set; }
    public string? PriceSnapshot { get; set; }
    public int Minutes { get; set; }
    public int BufferMinutes { get; set; }
    public GroomingLineStatus Status { get; set; }
    public Guid? AcceptedByUserId { get; set; }
    public DateTime? AcceptedAtUtc { get; set; }
}
