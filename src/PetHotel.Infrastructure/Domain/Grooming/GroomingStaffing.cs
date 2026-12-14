namespace PetHotel.Infrastructure.Domain;

public sealed class GroomingCapability
{
    public Guid StaffUserId { get; set; }
    public Guid ServiceId { get; set; }
}

public sealed class GroomingShift
{
    public Guid Id { get; set; }
    public Guid StaffUserId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public bool IsUnavailable { get; set; }
    public string? Note { get; set; }
}
