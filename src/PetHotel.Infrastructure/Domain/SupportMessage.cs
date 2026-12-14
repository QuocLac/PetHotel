namespace PetHotel.Infrastructure.Domain;

public sealed class SupportMessage
{
    public long Id { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid SenderUserId { get; set; }
    public Guid ClientMessageId { get; set; }
    public string SenderRole { get; set; } = "";
    public string Body { get; set; } = "";
    public byte[]? Image { get; set; }
    public byte[]? Thumbnail { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
