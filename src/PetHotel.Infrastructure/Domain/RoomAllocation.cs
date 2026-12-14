namespace PetHotel.Infrastructure.Domain;

public sealed class RoomAllocation
{
    public Guid Id { get; set; }
    public Guid BookingPetItemId { get; set; }
    public Guid PetId { get; set; }
    public Guid RoomId { get; set; }
    public int SlotNumber { get; set; } = 1;
    public DateOnly AllocatedFromDate { get; set; }
    public DateOnly AllocatedToDate { get; set; }
    public DateOnly EffectiveToDate { get; set; }
    public string AllocationStatus { get; set; } = "ACTIVE";
    public Guid AllocatedByUserId { get; set; }
    public DateTime AllocatedAtUtc { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public string? ReleaseReason { get; set; }
}
