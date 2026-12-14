using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Pricing;

public sealed record PromotionInput(string Code, string Name, string? Description, bool Percent, decimal Discount,
    decimal? Cap, decimal Minimum, int MinimumNights, DateOnly StartsOn, DateOnly EndsOn, int? TotalUses,
    int UsesPerCustomer, decimal? Budget, Guid? RoomTypeId, PromotionAudience Audience, bool Holiday, bool WithPrograms, bool Public)
{
    public bool AutoApply { get; init; }
}
public sealed record PromotionRegisterRow(PromotionCode Offer, decimal BudgetUsed, int Reserved, int Applied);
public sealed record PromotionRegister(IReadOnlyList<PromotionRegisterRow> Offers,
    IReadOnlyList<PriceCatalogOption> RoomTypes, DateTime NowUtc, int Page, bool More);
