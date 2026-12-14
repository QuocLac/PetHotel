namespace PetHotel.Infrastructure.Domain;

public sealed class RoomTypeAmenity
{
    public Guid RoomTypeId { get; set; }
    public Guid AmenityId { get; set; }
    public string? Note { get; set; }
}
