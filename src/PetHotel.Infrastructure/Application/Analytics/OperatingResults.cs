using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Analytics;

public sealed record OperatingDay(DateOnly Date, int Services, decimal Gross, decimal Revenue, decimal Cost,
    decimal VariableCost, decimal Unallocated, bool Complete)
{
    public bool HasRecognizedEntries { get; init; }
    public bool HasOrderDetail => HasRecognizedEntries || Services > 0 || Revenue != 0 || Discount != 0;
    public decimal Discount => Gross - Revenue;
    public decimal? Profit => Complete ? Revenue - Cost : null;
}

public sealed record OperatingCategory(CostCategory Category, decimal Amount);
public sealed record OperatingTotals(AnalyticsPeriod Period, IReadOnlyList<OperatingDay> Days, bool CostsComplete,
    bool AllocationComplete, IReadOnlyList<OperatingCategory> Categories, decimal CashPaid)
{
    public bool ExpenseLimitReached { get; init; }
    public int UnallocatedEntries { get; init; }
    public bool Complete => !ExpenseLimitReached && CostsComplete && AllocationComplete;
    public decimal Gross => Days.Sum(d => d.Gross);
    public decimal Revenue => Days.Sum(d => d.Revenue);
    public decimal Discount => Gross - Revenue;
    public int Services => Days.Sum(d => d.Services);
    public decimal? Average => Services > 0 ? Revenue / Services : null;
    public decimal Cost => Days.Sum(d => d.Cost);
    public decimal Unallocated => Days.Sum(d => d.Unallocated);
    public decimal? Contribution => Complete ? Revenue - Days.Sum(d => d.VariableCost) : null;
    public decimal? Profit => Complete ? Revenue - Cost : null;
    public decimal? Margin => OperatingCostRules.Margin(Profit, Revenue);
}

public sealed record OperatingReport(string Service, OperatingTotals Current, OperatingTotals Previous);
public sealed record RecognizedOrder(Guid Id, string Code, DateTime DateUtc, decimal Gross, decimal Discount, decimal Revenue, bool IsAdjustment);
public sealed record RecognizedOrderPage(AnalyticsPeriod Period, DateOnly Day, string Service, int Page, int Pages,
    decimal Revenue, IReadOnlyList<RecognizedOrder> Orders);
