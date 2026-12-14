namespace PetHotel.Infrastructure.Domain;

public sealed class Room
{
    public Guid Id { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public string? FloorOrZone { get; set; }
    public string OperationalStatus { get; set; } = "AVAILABLE";
    public int SlotCapacity { get; set; } = 1;
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
