namespace PetHotel.Infrastructure.Domain;

public sealed class RoomAllocationNight
{
    public long Id { get; set; }
    public Guid RoomAllocationId { get; set; }
    public Guid RoomId { get; set; }
    public int SlotNumber { get; set; }
    public Guid PetId { get; set; }
    public Guid CustomerId { get; set; }
    public DateOnly AllocatedFromDate { get; set; }
    public DateOnly AllocatedToDate { get; set; }
    public DateOnly StayDate { get; set; }
}
