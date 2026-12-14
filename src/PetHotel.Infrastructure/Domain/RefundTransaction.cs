namespace PetHotel.Infrastructure.Domain;

public sealed class RefundTransaction
{
    public Guid Id { get; set; }
    public string RefundCode { get; set; } = string.Empty;
    public Guid BookingId { get; set; }
    public Guid OriginalPaymentTransactionId { get; set; }
    public Guid? BookingChangeRequestId { get; set; }
    public decimal RefundAmount { get; set; }
    public string RefundMethod { get; set; } = string.Empty;
    public string EnvironmentMode { get; set; } = string.Empty;
    public string RefundStatus { get; set; } = "PENDING_APPROVAL";
    public string? ProviderRefundId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public Guid RequestedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
    public string ReconciliationStatus { get; set; } = "NOT_REQUIRED";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
