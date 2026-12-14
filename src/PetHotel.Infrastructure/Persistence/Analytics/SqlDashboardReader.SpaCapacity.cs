using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    private async Task<SpaCapacitySummary> SpaCapacity(AnalyticsPeriod period, DateTime now, CancellationToken ct)
    {
        var start = period.StartUtc;
        var end = period.EndUtc < now ? period.EndUtc : now;
        var shiftQuery = db.Set<GroomingShift>().AsNoTracking().Where(s => s.StartsAtUtc < end && s.EndsAtUtc > start &&
            (s.IsUnavailable || db.Set<GroomingCapability>().Any(c => c.StaffUserId == s.StaffUserId)));
        var shifts = await shiftQuery.OrderBy(x => x.StartsAtUtc).ThenBy(x => x.Id).Take(MaxDetailedRows + 1)
            .Select(x => new { x.StaffUserId, x.StartsAtUtc, x.EndsAtUtc, x.IsUnavailable }).ToArrayAsync(ct);
        var active = Grooming.Where(a => a.StaffUserId != null && a.StartsAtUtc < end && a.ReservedUntilUtc > start &&
            a.Status != GroomingStatus.Pending && a.Status != GroomingStatus.Cancelled &&
            a.Status != GroomingStatus.Rejected && a.Status != GroomingStatus.NoShow);
        var scheduled = await active.OrderBy(a => a.StartsAtUtc).ThenBy(a => a.Id).Take(MaxDetailedRows + 1)
            .Select(a => new RoomUse(a.StaffUserId!.Value, Guid.Empty, a.StartsAtUtc, a.ReservedUntilUtc)).ToArrayAsync(ct);
        var actual = await Grooming.Where(a => (a.PerformedByUserId != null || a.StaffUserId != null) && a.StartedAtUtc != null &&
                a.StartedAtUtc < end && (a.WorkEndedAtUtc == null || a.WorkEndedAtUtc > start))
            .OrderBy(a => a.StartedAtUtc).ThenBy(a => a.Id).Take(MaxDetailedRows + 1)
            .Select(a => new RoomUse((a.PerformedByUserId ?? a.StaffUserId)!.Value, Guid.Empty,
                a.StartedAtUtc!.Value, a.WorkEndedAtUtc ?? end)).ToArrayAsync(ct);
        if (shifts.Length > MaxDetailedRows || scheduled.Length > MaxDetailedRows || actual.Length > MaxDetailedRows)
            return new(null, null, null, null, "Kỳ quá lớn, hãy chọn khoảng ngắn hơn.");

        var open = shifts.Where(s => !s.IsUnavailable)
            .Select(s => new RoomUse(s.StaffUserId, Guid.Empty, s.StartsAtUtc, s.EndsAtUtc));
        var closed = shifts.Where(s => s.IsUnavailable)
            .Select(s => new RoomUse(s.StaffUserId, Guid.Empty, s.StartsAtUtc, s.EndsAtUtc));
        var supply = RoomUsage.Exclude(open, closed).ToArray();
        var available = RoomUsage.Hours(supply, start, end);
        var busy = RoomUsage.Hours(actual, start, end);
        var booked = RoomUsage.Hours(scheduled, start, end);
        var within = RoomUsage.IntersectionHours(actual, supply, start, end);
        var group = supply.Select(s => s.RoomId).Distinct().Count();
        return new(available > 0 ? available : null, booked, busy, available > 0 && busy == within ? 100m * within / available : null,
            available <= 0 ? "Chưa có ca Spa đủ điều kiện để tính công suất." :
                busy != within ? "Có giờ phục vụ ngoài ca đã ghi nhận." : null)
        { StaffWithCapacity = group };
    }
}
