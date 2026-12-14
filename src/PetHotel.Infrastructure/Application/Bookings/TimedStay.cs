using System.Globalization;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Bookings;

public sealed record TimedStay(DateTime Start, DateTime End)
{
    private static readonly TimeZoneInfo Vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
    public const int MinutesPerDay = 24 * 60;
    public const string ProratedPricingVersion = "elapsed-prorated-v2";
    public DateOnly ArrivalDate => DateOnly.FromDateTime(Start);
    public DateOnly DepartureDate => DateOnly.FromDateTime(End);
    public TimeOnly DropOff => TimeOnly.FromDateTime(Start);
    public TimeOnly PickUp => TimeOnly.FromDateTime(End);
    // Room maintenance and existing overnight allocations use whole calendar dates.
    public DateOnly InventoryEnd => PickUp == TimeOnly.MinValue ? DepartureDate : DepartureDate.AddDays(1);
    public int Minutes => (int)((End - Start).Ticks / TimeSpan.TicksPerMinute);
    public int FullDays => Minutes / MinutesPerDay;
    public string DurationText
    {
        get
        {
            var hours = Minutes / 60;
            var remainder = Minutes % 60;
            if (FullDays > 0)
            {
                var extraHours = hours % 24;
                var day = $"{FullDays} ngày";
                if (extraHours > 0) day += $" {extraHours} giờ";
                return remainder > 0 ? day + $" {remainder} phút" : day;
            }
            return hours == 0 ? $"{remainder} phút" : remainder == 0 ? $"{hours} giờ" : $"{hours} giờ {remainder} phút";
        }
    }

    public static DateTime LocalNow(TimeProvider clock) => TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Vietnam).DateTime;

    public static TimedStay? Parse(DateOnly from, DateOnly to, TimeOnly? dropOff, TimeOnly? pickUp) =>
        dropOff is { } start && pickUp is { } end && to < DateOnly.MaxValue &&
        start.Ticks % TimeSpan.TicksPerMinute == 0 && end.Ticks % TimeSpan.TicksPerMinute == 0 &&
        from.ToDateTime(start) < to.ToDateTime(end)
            ? new(from.ToDateTime(start), to.ToDateTime(end)) : null;

    public static TimedStay? FromBooking(Booking booking) =>
        booking.TimedDepartureLocal is { } end && booking.PlannedDropOffTime is { } start
            ? new(booking.CheckInDate.ToDateTime(start), end) : null;

    public bool Overlaps(DateTime start, DateTime end) => Start < end && start < End;
    public decimal Price(decimal dailyRate, decimal hourlyRate) => FullDays > 0
        ? FromMinutes(dailyRate, Minutes)
        : Math.Min(dailyRate, decimal.Round(hourlyRate * Minutes / 60, 0, MidpointRounding.AwayFromZero));

    public decimal LegacyPrice(decimal dailyRate, decimal hourlyRate) =>
        FullDays * dailyRate + Math.Min(dailyRate,
            decimal.Round(hourlyRate * (Minutes % MinutesPerDay) / 60, 0, MidpointRounding.AwayFromZero));

    public static decimal HourlyRate(decimal dailyRate, decimal? configuredHourlyRate) =>
        configuredHourlyRate ?? dailyRate / 24;

    public static decimal HourlyForPet(decimal hourlyRate, decimal baseDailyRate, decimal petDailyRate) =>
        baseDailyRate > 0 ? hourlyRate * (petDailyRate / baseDailyRate) : 0;

    public int MinutesOn(DateOnly date)
    {
        var day = date.ToDateTime(TimeOnly.MinValue);
        var start = Start > day ? Start : day;
        var end = End < day.AddDays(1) ? End : day.AddDays(1);
        return Math.Max(0, (int)(end - start).TotalMinutes);
    }

    public static decimal FromMinutes(decimal dailyRate, int minutes) =>
        decimal.Round(dailyRate * minutes / MinutesPerDay, 0, MidpointRounding.AwayFromZero);

    public string QueryParameters => $"&dropOff={DropOff.ToString("HH:mm", CultureInfo.InvariantCulture)}&pickUp={PickUp.ToString("HH:mm", CultureInfo.InvariantCulture)}";
}
