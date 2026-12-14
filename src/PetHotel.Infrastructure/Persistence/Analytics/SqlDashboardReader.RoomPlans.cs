using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    private async Task<RoomPlanSummary> RoomPlan(AnalyticsPeriod period, IReadOnlyList<RoomUse> actual, DateTime upper,
        CancellationToken ct)
    {
        var allocations = await (from plan in db.RoomAllocations.AsNoTracking()
                                 join item in db.BookingPetItems.AsNoTracking() on plan.BookingPetItemId equals item.Id
                                 join b in db.Bookings.AsNoTracking() on item.BookingId equals b.Id
                                 join room in db.Rooms.AsNoTracking() on plan.RoomId equals room.Id
                                 where plan.AllocationStatus != "RELEASED" && plan.AllocatedFromDate <= period.To &&
                                     plan.EffectiveToDate >= period.From &&
                                     (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN" || b.BookingStatus == "CHECKED_OUT")
                                 select new
                                 {
                                     BookingId = b.Id, plan.RoomId, room.RoomTypeId, plan.AllocatedFromDate, plan.EffectiveToDate,
                                     b.CheckInDate, b.CheckOutDate, b.PlannedDropOffTime, b.PlannedPickUpTime, b.TimedDepartureLocal
                                 }).Distinct().OrderBy(x => x.RoomId).ThenBy(x => x.BookingId).Take(MaxDetailedRows + 1)
            .ToArrayAsync(ct);
        if (allocations.Length > MaxDetailedRows) return new(null, null, []);

        var plans = new List<RoomUse>();
        var unknown = 0;
        foreach (var row in allocations)
        {
            var startTime = row.AllocatedFromDate == row.CheckInDate ? row.PlannedDropOffTime : TimeOnly.MinValue;
            var endTime = row.EffectiveToDate == row.CheckOutDate ? row.PlannedPickUpTime : TimeOnly.MinValue;
            var start = PlannedTime(row.AllocatedFromDate, startTime);
            var end = PlannedTime(row.EffectiveToDate, endTime,
                row.EffectiveToDate == row.CheckOutDate ? row.TimedDepartureLocal : null);
            if (start is DateTime from && end is DateTime to && to > from)
                plans.Add(new(row.RoomId, row.RoomTypeId, from, to));
            else unknown++;
        }

        var days = Enumerable.Range(0, period.Days).Select(i => period.From.AddDays(i)).ToArray();
        RoomPlanDay[] Timeline(IEnumerable<RoomUse> scheduled, IEnumerable<RoomUse> used)
        {
            return days.Select(day =>
            {
                var first = AnalyticsPeriod.AtHotelMidnight(day);
                var last = AnalyticsPeriod.AtHotelMidnight(day.AddDays(1));
                var cutoff = upper < last ? upper : last;
                return new RoomPlanDay(day, RoomUsage.Hours(scheduled.Where(x => x.Start < last && x.End > first), first, last),
                    RoomUsage.Hours(used.Where(x => x.Start < cutoff && x.End > first), first, cutoff));
            }).ToArray();
        }

        var ranges = Timeline(plans, actual);
        var plannedByType = plans.ToLookup(x => x.TypeId);
        var usedByType = actual.ToLookup(x => x.TypeId);
        var majorTypes = plans.Select(x => x.TypeId).Union(actual.Select(x => x.TypeId))
            .Select(id => new
            {
                Id = id,
                Booked = RoomUsage.Hours(plannedByType[id], period.StartUtc, period.EndUtc),
                Used = RoomUsage.Hours(usedByType[id], period.StartUtc, upper)
            }).OrderByDescending(x => x.Booked + x.Used).ThenBy(x => x.Id).Take(10)
            .Select(x => new RoomPlanType(x.Id, x.Booked, Timeline(plannedByType[x.Id], usedByType[x.Id]))).ToArray();
        return new(ranges.Sum(x => x.Booked), unknown, ranges) { Types = majorTypes };
    }
}
