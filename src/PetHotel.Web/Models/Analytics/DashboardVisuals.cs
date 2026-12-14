using PetHotel.Infrastructure.Application.Analytics;

namespace PetHotel.Web.Models.Analytics;

public sealed record DashboardBar(string Label, decimal First, decimal Second = 0);
public sealed record DashboardBarChart(string Title, string FirstLabel, string? SecondLabel,
    IReadOnlyList<DashboardBar> Bars, bool Money = false)
{
    public decimal Maximum => Math.Max(1m, Bars.Select(b => Math.Max(b.First, b.Second)).DefaultIfEmpty().Max());
    public bool HasValues => Bars.Any(b => b.First > 0 || b.Second > 0);
    public string Format(decimal value) => Money ? AnalyticsDisplay.Cash(value) : AnalyticsDisplay.Number(value);
}
public static class DashboardVisuals
{
    // Equal, contiguous buckets across the selected period, including zero days.
    // Sum each event once; do not infer missing historical balances.
    public static IReadOnlyList<DashboardBar> Cash(AnalyticsPeriod period, IEnumerable<FinancialDay> rows)
    {
        var byDay = rows.GroupBy(x => x.Date).ToDictionary(g => g.Key,
            g => (g.Sum(x => x.Received), g.Sum(x => x.Refunded)));
        return Bucket(period, d => byDay.GetValueOrDefault(d));
    }
    public static IReadOnlyList<DashboardBar> Support(AnalyticsPeriod period, IEnumerable<SupportActivityDay> rows)
    {
        var byDay = rows.GroupBy(x => x.Date).ToDictionary(g => g.Key,
            g => ((decimal)g.Sum(x => x.Created), (decimal)g.Sum(x => x.Ended)));
        return Bucket(period, d => byDay.GetValueOrDefault(d));
    }
    private static IReadOnlyList<DashboardBar> Bucket(AnalyticsPeriod period, Func<DateOnly, (decimal First, decimal Second)> values)
    {
        var step = Math.Max(1, (period.Days + 11) / 12);
        return Enumerable.Range(0, period.Days).GroupBy(i => i / step).Select(g =>
        {
            var start = period.From.AddDays(g.First());
            var end = period.From.AddDays(g.Last());
            var amounts = g.Select(i => values(period.From.AddDays(i))).ToArray();
            return new DashboardBar(start == end ? start.ToString("dd/MM") : $"{start:dd/MM}–{end:dd/MM}",
                amounts.Sum(x => x.First), amounts.Sum(x => x.Second));
        }).ToArray();
    }
}
