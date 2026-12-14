using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed class SqlOperatingResults(AppDbContext db, SqlBusinessAdmin admin)
{
    private sealed record RevenueDay(DateTime Date, int Count, decimal Net, decimal Discounts);
    private sealed record CostPoint(DateOnly Day, CostCategory Category, CostBehavior Behavior, decimal Cost, decimal Unallocated);
    private const int ExpenseLimit = 25_000;

    public async Task<OperatingReport?> Read(WorkspaceActor actor, AnalyticsPeriod period, string service, CancellationToken ct,
        bool compareYear = false)
    {
        if (service is not ("all" or "stay" or "spa") || !await admin.CanRead(actor, ct)) return null;
        var previous = period.Previous;
        if (compareYear && AnalyticsPeriod.TryCreate(period.From.AddYears(-1), period.To.AddYears(-1), admin.Today, out var lastYear))
            previous = lastYear;
        return new(service, await Totals(period, service, ct), await Totals(previous, service, ct));
    }

    public async Task<OperatingTotals?> ReadCurrent(WorkspaceActor actor, AnalyticsPeriod period, string service, CancellationToken ct)
    {
        if (service is not ("all" or "stay" or "spa") || !await admin.CanRead(actor, ct)) return null;
        return await Totals(period, service, ct);
    }

    private async Task<OperatingTotals> Totals(AnalyticsPeriod period, string service, CancellationToken ct)
    {
        var (from, to) = (period.StartUtc, period.EndUtc);
        var days = new List<RevenueDay>();
        if (service is "all" or "stay") days.AddRange(await Revenues(RecognizedServices.Hotel(db, from, to), ct));
        if (service is "all" or "spa") days.AddRange(await Revenues(RecognizedServices.Spa(db, from, to), ct));
        var revenue = days.ToLookup(d => DateOnly.FromDateTime(d.Date));
        var (first, last) = (OperatingCostRules.MonthOf(period.From), OperatingCostRules.MonthOf(period.To));
        var finalized = await db.Set<ClosedCostMonth>().AsNoTracking().Where(x => x.Month >= first && x.Month <= last).ToArrayAsync(ct);
        var weights = finalized.ToDictionary(x => x.Month, x => JsonSerializer.Deserialize<PeriodCostWeights>(x.AllocationWeights));
        var expenses = await db.Set<OperatingCost>().AsNoTracking().Where(x => x.IncurredOn >= period.From && x.IncurredOn <= period.To)
            .OrderBy(x => x.Id).Take(ExpenseLimit + 1)
            .Select(x => new { x.IncurredOn, x.Category, x.Behavior, x.Driver, x.Service, x.Amount }).ToArrayAsync(ct);

        // Never publish partial expense totals when the reporting limit is reached.
        if (expenses.Length > ExpenseLimit)
            return new(period, RevenueOnly(), false, false, [], 0) { ExpenseLimitReached = true };

        var costs = expenses.Select(x =>
        {
            var basis = weights.GetValueOrDefault(OperatingCostRules.MonthOf(x.IncurredOn))?.For(x.Driver) ?? new CostDriverWeights(0, 0);
            var allocation = OperatingCostRules.Allocate(x.Amount, x.Service, basis);
            var amount = service switch { "stay" => allocation.Stay, "spa" => allocation.Spa, _ => x.Amount };
            return new CostPoint(x.IncurredOn, x.Category, x.Behavior, amount, allocation.Unallocated);
        }).ToArray();
        var dailyCosts = costs.ToLookup(x => x.Day);
        var categories = costs.GroupBy(x => x.Category).Select(g => new OperatingCategory(g.Key, g.Sum(x => x.Cost)))
            .Where(x => x.Amount != 0).OrderByDescending(x => x.Amount).ThenBy(x => x.Category).ToArray();
        var dates = Enumerable.Range(0, period.Days).Select(i => period.From.AddDays(i)).ToArray();
        var allMonthsClosed = dates.All(d => weights.ContainsKey(OperatingCostRules.MonthOf(d)));
        var allocationComplete = service == "all" || costs.All(x => x.Unallocated == 0);
        var daily = dates.Select(date =>
        {
            var x = revenue[date];
            var spend = dailyCosts[date];
            var net = x.Sum(d => d.Net);
            return new OperatingDay(date, x.Sum(d => d.Count), net + x.Sum(d => d.Discounts), net,
                spend.Sum(d => d.Cost), spend.Where(d => d.Behavior == CostBehavior.Variable).Sum(d => d.Cost),
                spend.Sum(d => d.Unallocated),
                weights.ContainsKey(OperatingCostRules.MonthOf(date)) && (service == "all" || spend.All(d => d.Unallocated == 0))) { HasRecognizedEntries = x.Any() };
        }).ToArray();
        var paid = service == "all" ? await db.Set<OperatingCostPayment>().AsNoTracking()
            .Where(p => p.PaidOn >= period.From && p.PaidOn <= period.To).SumAsync(p => p.Amount, ct) : 0;
        return new(period, daily, allMonthsClosed, allocationComplete, categories, paid) { UnallocatedEntries = costs.Count(x => x.Unallocated != 0) };

        OperatingDay[] RevenueOnly() => Enumerable.Range(0, period.Days).Select(i =>
        {
            var date = period.From.AddDays(i);
            var data = revenue[date];
            var net = data.Sum(d => d.Net);
            return new OperatingDay(date, data.Sum(d => d.Count), net + data.Sum(d => d.Discounts), net, 0, 0, 0, false) { HasRecognizedEntries = data.Any() };
        }).ToArray();
    }

    public async Task<RecognizedOrderPage?> Detail(WorkspaceActor actor, AnalyticsPeriod period,
        DateOnly day, string service, int page, CancellationToken ct)
    {
        if (service is not ("stay" or "spa") || day < period.From || day > period.To || !await admin.CanRead(actor, ct)) return null;
        const int size = 30;
        var from = AnalyticsPeriod.AtHotelMidnight(day);
        var to = AnalyticsPeriod.AtHotelMidnight(day.AddDays(1));
        var query = service == "stay" ? RecognizedServices.Hotel(db, from, to) : RecognizedServices.Spa(db, from, to);
        var count = await query.CountAsync(ct);
        var revenue = await query.SumAsync(x => x.Net, ct);
        var rows = await query.OrderByDescending(x => x.DateUtc).ThenBy(x => x.EntryId).Skip((page - 1) * size).Take(size)
            .Select(x => new RecognizedOrder(x.Id, x.Code, x.DateUtc, x.Net + x.Discount, x.Discount, x.Net, x.IsAdjustment)).ToArrayAsync(ct);
        return new(period, day, service, page, (count + size - 1) / size, revenue, rows);
    }

    private static Task<RevenueDay[]> Revenues(IQueryable<RecognizedService> query, CancellationToken ct) =>
        query.GroupBy(x => x.DateUtc.AddHours(7).Date)
            .Select(g => new RevenueDay(g.Key, g.Count(x => !x.IsAdjustment), g.Sum(x => x.Net), g.Sum(x => x.Discount))).ToArrayAsync(ct);
}
