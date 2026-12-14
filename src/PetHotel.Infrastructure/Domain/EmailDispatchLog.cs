namespace PetHotel.Infrastructure.Domain;

public sealed class EmailDispatchLog
{
    public Guid Id { get; set; }
    public Guid? RecipientUserId { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string? RelatedEntityType { get; set; }
    public string? RelatedEntityId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string DeliveryStatus { get; set; } = "QUEUED";
    public int AttemptCount { get; set; }
    public DateTime? NextRetryAtUtc { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? LastErrorSummary { get; set; }
    public string? ProtectedToken { get; set; }
    public string? EnvironmentMode { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
}
