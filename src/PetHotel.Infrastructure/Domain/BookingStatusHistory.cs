namespace PetHotel.Infrastructure.Domain;

public sealed class BookingStatusHistory
{
    public long Id { get; set; }
    public Guid BookingId { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public Guid? ChangedByUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; }
    public string? Note { get; set; }
}
