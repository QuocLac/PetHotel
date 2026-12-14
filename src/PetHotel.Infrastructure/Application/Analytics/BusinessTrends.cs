using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Analytics;

public sealed record ProgramResult(Guid Id, string Name, int Orders, int Customers, decimal Difference);
public sealed record PromotionResult(Guid Id, string Code, string Name, int Orders, int Customers,
    decimal Discount, decimal Revenue, decimal? Budget)
{
    public decimal? MarketingCost { get; init; }
}
public sealed record CustomerUsage(int Served, int FirstTime, int Returning, int UsedBoth, int Visits, decimal Revenue)
{
    public decimal? ReturnPercent => Served > 0 ? 100m * Returning / Served : null;
    public decimal? VisitsPerCustomer => Served > 0 ? (decimal)Visits / Served : null;
    public decimal? OrderAverage => Visits > 0 ? Revenue / Visits : null;
}
public sealed record CustomerCohort(DateOnly FirstMonth, int CustomersServed, int ReturningInSelectedPeriod);
public sealed record UnitPriceDay(DateOnly Day, string Service, decimal BaseTotal, decimal FinalTotal, decimal Units);

public sealed record BusinessTrends(AnalyticsPeriod Period, string Service, IReadOnlyList<ProgramResult> Programs,
    IReadOnlyList<PromotionResult> Promotions, CustomerUsage Customers, IReadOnlyList<CustomerCohort> Cohorts,
    bool UsageComplete)
{
    public IReadOnlyList<UnitPriceDay> UnitPrices { get; init; } = [];
    public CohortRetention? Retention { get; init; }
    public IReadOnlyList<RoomPriceCapacityPoint> PriceCapacity { get; init; } = [];
}
public sealed record CampaignOrder(Guid Id, string Service, DateTime At, decimal Effect, decimal? Revenue);
public sealed record CampaignOrderPage(AnalyticsPeriod Period, string Service, Guid Id, bool Promotion, string Name, int Page,
    bool More, IReadOnlyList<CampaignOrder> Orders);

public sealed record RetentionObservation(DateOnly FirstMonth, DateOnly ActivityMonth, int Customers);
public sealed record RetentionCell(int? Customers, decimal? Percent);
public sealed record RetentionRow(DateOnly FirstMonth, int Customers, IReadOnlyList<RetentionCell> Cells);
public sealed record CohortRetention(DateOnly FromMonth, DateOnly EndExclusive, IReadOnlyList<RetentionRow> Rows)
{
    public int Months => (EndExclusive.Year - FromMonth.Year) * 12 + EndExclusive.Month - FromMonth.Month;
}

public static class RetentionRules
{
    // Count each customer once in each observed month. Later months which have not
    // fully elapsed are unknown, not zero. Cohorts include every first-time customer,
    // even if that customer never returns.
    public static CohortRetention? Build(DateOnly from, DateOnly to, DateOnly today,
        IEnumerable<RetentionObservation> observations)
    {
        var first = OperatingCostRules.MonthOf(from);
        if (from.Day != 1) first = first.AddMonths(1);
        var end = OperatingCostRules.MonthOf(to < today ? to.AddDays(1) : today);
        if (first >= end) return null;
        var months = (end.Year - first.Year) * 12 + end.Month - first.Month;
        var counts = observations.ToDictionary(x => (x.FirstMonth, x.ActivityMonth), x => x.Customers);
        var rows = Enumerable.Range(0, months).Select(i => first.AddMonths(i))
            .Select(month => {
                var total = counts.GetValueOrDefault((month, month));
                var cells = Enumerable.Range(0, months).Select(offset => {
                    var activity = month.AddMonths(offset);
                    if (activity >= end || total <= 0) return new RetentionCell(null, null);
                    var count = counts.GetValueOrDefault((month, activity));
                    return count is < 0 || count > total
                        ? new RetentionCell(null, null)
                        : new RetentionCell(count, 100m * count / total);
                }).ToArray();
                return new RetentionRow(month, total, cells);
            }).Where(row => row.Customers > 0).ToArray();
        return new(first, end, rows);
    }
}

public sealed record RoomNightPrice(DateOnly Day, decimal Amount, decimal Nights);
public sealed record RoomPriceCapacityPoint(DateOnly Day, decimal AveragePrice, decimal Nights,
    decimal OccupiedHours, decimal AvailableHours)
{
    public decimal Percent => 100m * OccupiedHours / AvailableHours;
}
public static class RoomPriceCapacityRules
{
    public const int MaximumDays = 90;

    public static IReadOnlyList<RoomPriceCapacityPoint> Pair(IEnumerable<RoomNightPrice> prices,
        IEnumerable<RoomCapacityDay> capacity)
    {
        return prices.Where(p => p.Nights > 0 && p.Amount >= 0)
            .Join(capacity.Where(c => c.Percent.HasValue), p => p.Day, c => c.Day,
                (p, c) => new RoomPriceCapacityPoint(p.Day, p.Amount / p.Nights, p.Nights, c.OccupiedHours, c.AvailableHours))
            .OrderBy(p => p.Day).ToArray();
    }
}
