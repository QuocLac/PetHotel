namespace PetHotel.Infrastructure.Domain;

public sealed class ReconciliationRecord
{
    public Guid Id { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public DateTime PeriodStartUtc { get; set; }
    public DateTime PeriodEndUtc { get; set; }
    public int TotalMatchedCount { get; set; }
    public int TotalDiscrepancyCount { get; set; }
    public decimal ProviderReportedNetAmount { get; set; }
    public decimal SystemRecordedNetAmount { get; set; }
    public string Status { get; set; } = "OPEN";
    public string? Notes { get; set; }
    public Guid ExecutedByUserId { get; set; }
    public DateTime ExecutedAtUtc { get; set; }
}
