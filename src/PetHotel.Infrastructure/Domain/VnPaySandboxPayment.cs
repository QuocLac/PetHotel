namespace PetHotel.Infrastructure.Domain;

public sealed class VnPaySandboxPayment
{
    public Guid Id { get; set; }
    public Guid CustomerUserId { get; set; }
    public Guid? BookingId { get; set; }
    public Guid? GroomingAppointmentId { get; set; }
    public string Purpose { get; set; } = "";
    public bool IsSimulated { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "PENDING_PROVIDER";
    public string? ProviderTransactionId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? LastQueryAtUtc { get; set; }
    public List<VnPaySandboxRefund> Refunds { get; set; } = [];
}
