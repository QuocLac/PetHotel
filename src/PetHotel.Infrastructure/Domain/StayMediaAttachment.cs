namespace PetHotel.Infrastructure.Domain;

public sealed class StayMediaAttachment
{
    public Guid Id { get; set; }
    public Guid MediaAssetId { get; set; }
    public Guid StayRecordId { get; set; }
    public Guid? CareLogId { get; set; }
    public Guid? HealthIncidentId { get; set; }
    public string? Caption { get; set; }
    public bool IsSharedWithOwner { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
}
