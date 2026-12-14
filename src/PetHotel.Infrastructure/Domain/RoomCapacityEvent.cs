namespace PetHotel.Infrastructure.Domain;

// Null RoomId marks the start of known capacity history; no FK so historical IDs survive inventory removal.
public sealed class RoomCapacityEvent
{
    public long Id { get; set; }
    public Guid? RoomId { get; set; }
    public DateTime AtUtc { get; set; }
    public bool InService { get; set; }
}
