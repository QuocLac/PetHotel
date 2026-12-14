namespace PetHotel.Infrastructure.Domain;

public sealed class RoomTypeMedia
{
    public Guid Id { get; set; }
    public Guid RoomTypeId { get; set; }
    public Guid MediaAssetId { get; set; }
    public string? Caption { get; set; }
    public int SortOrder { get; set; }
    public bool IsPrimary { get; set; }
}
