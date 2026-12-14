namespace PetHotel.Infrastructure.Domain;

public sealed class RoomTypeAddon
{
    public Guid RoomTypeId { get; set; }
    public Guid AddonServiceId { get; set; }
    public bool IsIncludedComplimentary { get; set; }
}
