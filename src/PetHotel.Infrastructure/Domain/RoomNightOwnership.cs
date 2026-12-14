namespace PetHotel.Infrastructure.Domain;

public sealed class RoomNightOwnership
{
    public Guid RoomId { get; set; }
    public DateOnly StayDate { get; set; }
    public Guid CustomerId { get; set; }
    public DateTime ClaimedAtUtc { get; set; }
}
