namespace PetHotel.Infrastructure.Domain;

public sealed class ReconciliationItem
{
    public Guid Id { get; set; }
    public Guid ReconciliationRecordId { get; set; }
    public Guid? PaymentTransactionId { get; set; }
    public Guid? RefundTransactionId { get; set; }
    public string ProviderReference { get; set; } = string.Empty;
    public decimal ProviderAmount { get; set; }
    public decimal SystemAmount { get; set; }
    public string MatchStatus { get; set; } = string.Empty;
    public string? ResolutionNote { get; set; }
}
