namespace PetHotel.Infrastructure.Domain;

public sealed class RoomMaintenanceBlock
{
    public Guid Id { get; set; }
    public Guid RoomId { get; set; }
    public string BlockType { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
