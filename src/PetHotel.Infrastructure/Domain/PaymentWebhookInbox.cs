namespace PetHotel.Infrastructure.Domain;

public sealed class PaymentWebhookInbox
{
    public Guid Id { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public Guid? PaymentTransactionId { get; set; }
    public bool SignatureVerified { get; set; }
    public string PayloadSha256 { get; set; } = string.Empty;
    public string? SanitizedSummary { get; set; }
    public string ProcessingStatus { get; set; } = "RECEIVED";
    public DateTime ReceivedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public string? ErrorMessage { get; set; }
}
