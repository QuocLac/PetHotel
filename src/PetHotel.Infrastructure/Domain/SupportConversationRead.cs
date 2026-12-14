namespace PetHotel.Infrastructure.Domain;

public sealed class SupportConversationRead
{
    public Guid SupportRequestId { get; set; }
    public Guid UserId { get; set; }
    public long LastReadMessageId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
