namespace PetHotel.Infrastructure.Domain;

public sealed class VnPaySandboxRefund
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "PROCESSING";
    public string? ProviderRefundId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastQueryAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
}
