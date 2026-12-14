namespace PetHotel.Infrastructure.Domain;

public sealed class PaymentTransaction
{
    public Guid Id { get; set; }
    public string PaymentCode { get; set; } = string.Empty;
    public Guid BookingId { get; set; }
    public string PaymentPurpose { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public string EnvironmentMode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "VND";
    public string TransactionStatus { get; set; } = "INITIATED";
    public string? ProviderTransactionId { get; set; }
    public string? ProviderReferenceCode { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? InitiatedByUserId { get; set; }
    public Guid? ConfirmedByStaffUserId { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public string? FailureCode { get; set; }
    public string? FailureMessage { get; set; }
    public string ReconciliationStatus { get; set; } = "NOT_REQUIRED";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
