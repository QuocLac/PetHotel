using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

internal static class CostAllocationWeights
{
    public static async Task<PeriodCostWeights> Measure(AppDbContext db, DateOnly month, CancellationToken ct)
    {
        var from = AnalyticsPeriod.AtHotelMidnight(month);
        var to = AnalyticsPeriod.AtHotelMidnight(month.AddMonths(1));
        var stay = await Totals(RecognizedServices.Hotel(db, from, to), ct);
        var spa = await Totals(RecognizedServices.Spa(db, from, to), ct);
        var stayMinutes = await db.Bookings.AsNoTracking().Where(b => b.BookingStatus == "CHECKED_OUT" &&
                b.ActualCheckOutAtUtc >= from && b.ActualCheckOutAtUtc < to && b.ActualCheckInAtUtc != null &&
                b.ActualCheckOutAtUtc > b.ActualCheckInAtUtc)
            .SumAsync(b => (long?)EF.Functions.DateDiffMinute(b.ActualCheckInAtUtc, b.ActualCheckOutAtUtc), ct) ?? 0;
        var spaMinutes = await db.Set<GroomingAppointment>().AsNoTracking().Where(a => a.BookingAddonItemId == null &&
                (a.Status == GroomingStatus.Completed || a.Status == GroomingStatus.Interrupted) &&
                a.HandedOverAtUtc >= from && a.HandedOverAtUtc < to && a.StartedAtUtc != null && a.WorkEndedAtUtc > a.StartedAtUtc)
            .SumAsync(a => (long?)EF.Functions.DateDiffMinute(a.StartedAtUtc, a.WorkEndedAtUtc), ct) ?? 0;
        // Only compare recorded durations for both service groups. The stay module has no time clock.
        return new(new(stay.Revenue, spa.Revenue), new(stay.Count, spa.Count), new(stayMinutes, spaMinutes), new(0, 0));
    }

    private static async Task<(decimal Revenue, int Count)> Totals(IQueryable<RecognizedService> rows, CancellationToken ct)
    {
        var total = await rows.GroupBy(_ => 1).Select(g => new { Revenue = g.Sum(x => x.Net), Count = g.Count(x => !x.IsAdjustment) })
            .FirstOrDefaultAsync(ct);
        return total is null ? (0, 0) : (total.Revenue, total.Count);
    }
}
