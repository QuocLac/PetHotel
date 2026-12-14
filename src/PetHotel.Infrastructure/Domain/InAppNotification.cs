namespace PetHotel.Infrastructure.Domain;

public sealed class InAppNotification
{
    public Guid Id { get; set; }
    public Guid RecipientUserId { get; set; }
    public string NotificationType { get; set; } = string.Empty;
    public string Priority { get; set; } = "NORMAL";
    public string Title { get; set; } = string.Empty;
    public string MessageBody { get; set; } = string.Empty;
    public string? TargetEntityType { get; set; }
    public string? TargetEntityId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public string? DeduplicationKey { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
