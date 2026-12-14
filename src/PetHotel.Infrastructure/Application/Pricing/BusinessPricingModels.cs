using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Pricing;

public sealed record PriceCatalogOption(PriceService Service, Guid CatalogId, Guid VersionId, string Name,
    string Description, decimal Amount, decimal? Shared = null)
{
    public string? ThumbnailUrl { get; init; }
    public decimal? CurrentAmount { get; init; }
    public string? Species { get; init; }
    public decimal? MinKg { get; init; }
    public decimal? UnderKg { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public Guid? Supersedes { get; init; }
}
public sealed record ProgramPriceComparison(PriceCatalogOption Item, decimal? Before, decimal? After, decimal? SharedAfter)
{
    public decimal? Difference => After - Before;
    public decimal? Percent => Before > 0 ? 100m * Difference / Before : null;
}
public sealed record PriceProgramPreview(BusinessPriceProgram Program, IReadOnlyList<ProgramPriceComparison> Prices,
    IReadOnlyList<string> Conflicts, bool Truncated)
{
    public bool CanPublish => Prices.Count > 0 && !Truncated && Conflicts.Count == 0 &&
        Prices.All(p => p.After.HasValue && (!p.Item.Shared.HasValue || p.SharedAfter.HasValue));
}
public sealed record BusinessPricingPage(IReadOnlyList<BusinessPriceProgram> Programs,
    IReadOnlyList<PriceCatalogOption> Catalog, IReadOnlyList<CatalogRateRevision> RateHistory,
    DateOnly Today, int Page, bool More);
