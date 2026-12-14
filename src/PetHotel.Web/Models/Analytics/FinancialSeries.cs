namespace PetHotel.Web.Models.Analytics;

public sealed record FinancialPoint(string Label, decimal? First, decimal? Second = null);
public sealed record FinancialSeries(string Title, string First, string? Second, IReadOnlyList<FinancialPoint> Points)
{
    private decimal Minimum => Math.Min(0, Values.DefaultIfEmpty().Min());
    private decimal Maximum => Math.Max(1, Values.DefaultIfEmpty().Max());
    private IEnumerable<decimal> Values => Points.SelectMany(p => new[] { p.First, p.Second }).OfType<decimal>();
    public bool HasValues => Points.Any(p => p.First.HasValue || p.Second.HasValue);
    public IReadOnlyList<decimal> AxisTicks => new[] { Minimum, (Minimum + Maximum) / 2, Maximum, 0m }.Distinct().Order().ToArray();
    public decimal X(int index) => Points.Count == 1 ? 355m : 95m + 521m * index / Math.Max(1, Points.Count - 1);

    public static string AxisLabel(decimal amount)
    {
        if (Math.Abs(amount) >= 1_000_000) return $"{AnalyticsDisplay.Number(amount / 1_000_000)} tr ₫";
        if (Math.Abs(amount) >= 1000) return $"{AnalyticsDisplay.Number(amount / 1000)} nghìn ₫";
        return AnalyticsDisplay.Cash(amount);
    }
    public decimal Y(decimal value) => 156m - 132m * (value - Minimum) / (Maximum - Minimum);

    public IEnumerable<string> Segments(bool second)
    {
        var run = new List<string>();
        for (var i = 0; i < Points.Count; i++)
        {
            var point = Points[i];
            var value = second ? point.Second : point.First;
            if (value is decimal amount)
                run.Add(FormattableString.Invariant($"{X(i):0.##},{Y(amount):0.##}"));
            else if (run.Count > 0)
            {
                yield return string.Join(" ", run);
                run.Clear();
            }
        }
        if (run.Count > 0) yield return string.Join(" ", run);
    }
}
