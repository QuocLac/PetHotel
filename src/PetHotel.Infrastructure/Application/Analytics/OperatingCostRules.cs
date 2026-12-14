using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Analytics;

public sealed record CostInput(string Name, string Reference, CostCategory Category, CostBehavior Behavior,
    CostService Service, CostDriver Driver, decimal Amount)
{
    public Guid? PromotionCodeId { get; init; }
}

public sealed record CostPromotion(Guid Id, string Code, string Name);
public sealed record StaffAllocationBasis(int StayMinutes, int SpaMinutes, string Reference);

public sealed record CostDriverWeights(decimal Stay, decimal Spa);

public sealed record PeriodCostWeights(CostDriverWeights Revenue, CostDriverWeights Services,
    CostDriverWeights ServiceMinutes, CostDriverWeights StaffMinutes)
{
    public CostDriverWeights For(CostDriver driver) => driver switch
    {
        CostDriver.Revenue => Revenue,
        CostDriver.Services => Services,
        CostDriver.ServiceMinutes => ServiceMinutes,
        CostDriver.StaffMinutes => StaffMinutes,
        _ => new(0, 0)
    };
}

public sealed record CostSplit(decimal Stay, decimal Spa, decimal Unallocated);

public static class OperatingCostRules
{
    public const decimal MaxEntryAmount = 1_000_000_000_000m;

    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    public static DateOnly OccurrenceDate(DateOnly month, int dueDay) =>
        month.AddDays(Math.Min(dueDay, DateTime.DaysInMonth(month.Year, month.Month)) - 1);

    public static bool Valid(CostInput input) =>
        InventoryRules.Clean(input.Name, 120, true, true) && InventoryRules.Clean(input.Reference, 500, true, true) &&
        Enum.IsDefined(input.Category) && Enum.IsDefined(input.Behavior) && Enum.IsDefined(input.Service) && Enum.IsDefined(input.Driver) &&
        (input.Service != CostService.Shared ? input.Driver == CostDriver.Direct : input.Driver != CostDriver.Direct) &&
        (input.PromotionCodeId is null || input.Category == CostCategory.Marketing) && ValidAmount(input.Amount);

    public static bool ValidAmount(decimal amount) => amount is > 0 and <= MaxEntryAmount && decimal.Truncate(amount) == amount;

    public static CostSplit Allocate(decimal amount, CostService service, CostDriverWeights weights)
    {
        if (service == CostService.Stay) return new(amount, 0, 0);
        if (service == CostService.Spa) return new(0, amount, 0);
        var total = weights.Stay + weights.Spa;
        if (weights.Stay < 0 || weights.Spa < 0 || total <= 0) return new(0, 0, amount);
        // Round one share to VND. The second share receives the exact remainder, including adjustments.
        var stay = decimal.Round(amount * (weights.Stay / total), 0, MidpointRounding.AwayFromZero);
        return new(stay, amount - stay, 0);
    }

    public static decimal? Margin(decimal? profit, decimal revenue) => revenue > 0 ? 100m * profit / revenue : null;
}

public sealed record CostRegisterRow(OperatingCost Cost, decimal AdjustedAmount, decimal Paid, decimal? Outstanding);
public sealed record CostClosure(DateOnly Month, DateTime ConfirmedAtUtc, PeriodCostWeights? Weights, string? StaffReference);
public sealed record CostRegister(AnalyticsPeriod Period, IReadOnlyList<CostRegisterRow> Rows,
    IReadOnlyList<RecurringCostPlan> Plans, IReadOnlyList<CostClosure> ClosedMonths, decimal Incurred,
    decimal Paid, int Page, bool More)
{
    public IReadOnlyList<CostPromotion> Promotions { get; init; } = [];
}
public sealed record CostDetail(OperatingCost Cost, IReadOnlyList<OperatingCost> Adjustments,
    IReadOnlyList<OperatingCostPayment> Payments, decimal Total, decimal Paid);
