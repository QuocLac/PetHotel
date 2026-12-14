namespace PetHotel.Infrastructure.Domain;

public sealed class CatalogRateRevision
{
    public Guid Id { get; set; }
    public PriceService Service { get; set; }
    public Guid SourceId { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime PublishedAtUtc { get; set; }
    public Guid PublishedBy { get; set; }
}
