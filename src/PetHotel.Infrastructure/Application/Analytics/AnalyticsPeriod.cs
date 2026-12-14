namespace PetHotel.Infrastructure.Application.Analytics;

public sealed record AnalyticsPeriod
{
    public const int MaximumDays = 366;
    public static readonly TimeSpan HotelOffset = TimeSpan.FromHours(7);

    private AnalyticsPeriod(DateOnly from, DateOnly to)
    {
        From = from;
        To = to;
    }

    public DateOnly From { get; }
    public DateOnly To { get; }
    public int Days => To.DayNumber - From.DayNumber + 1;
    public DateTime StartUtc => AtHotelMidnight(From);
    public DateTime EndUtc => AtHotelMidnight(To.AddDays(1));
    public AnalyticsPeriod Previous => new(From.AddDays(-Days), From.AddDays(-1));

    public static DateOnly HotelDate(DateTimeOffset utc) => DateOnly.FromDateTime(utc.ToOffset(HotelOffset).DateTime);

    public static bool TryCreate(DateOnly from, DateOnly to, DateOnly today, out AnalyticsPeriod period)
    {
        period = null!;
        if (from.Year < 2000 || to > today || to < from || to.DayNumber - from.DayNumber >= MaximumDays)
            return false;
        period = new(from, to);
        return true;
    }

    public static DateTime AtHotelMidnight(DateOnly date) =>
        new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), HotelOffset).UtcDateTime;

    public static decimal? ChangePercent(decimal current, decimal previous) =>
        previous == 0 ? null : 100 * (current - previous) / Math.Abs(previous);

    public static decimal? Median(IReadOnlyList<decimal> sorted) =>
        sorted.Count == 0 ? null : (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
}
