using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    public async Task<AdminDashboard?> Admin(WorkspaceActor actor, AnalyticsPeriod period, string service, CancellationToken ct)
    {
        if (service is not ("all" or "stay" or "spa") || await CheckActor(actor, "ADMIN", ct) is null) return null;
        var now = clock.GetUtcNow();
        var lower = period.StartUtc;
        var upper = period.EndUtc;
        var current = await Finance(period, service, null, ct);
        var previous = await Finance(period.Previous, service, null, ct);
        var bookings = db.Bookings.AsNoTracking();
        var booked = bookings.Where(b => b.SubmittedAtUtc >= lower && b.SubmittedAtUtc < upper);
        var spa = Grooming.Where(a => a.CreatedAtUtc >= lower && a.CreatedAtUtc < upper);
        var stayCompleted = bookings.Where(b => b.BookingStatus == "CHECKED_OUT" &&
            b.ActualCheckOutAtUtc >= lower && b.ActualCheckOutAtUtc < upper);
        var spaCompleted = Grooming.Where(a => (a.Status == GroomingStatus.Completed || a.Status == GroomingStatus.Interrupted) &&
            a.HandedOverAtUtc >= lower && a.HandedOverAtUtc < upper);
        var status = new List<ServiceStatus>();
        var demand = new List<ServiceDemand>();
        var served = bookings.Where(_ => false).Select(b => b.CustomerId);
        var historic = served;
        decimal? averageStay = null, averageSpa = null;
        ServiceCount[] popular = [];
        OccupancySummary occupancy = new(null, null, []);
        var arrivals = 0;
        var departures = 0;
        var care = 0;
        var incidents = 0;
        var resolved = 0;

        if (Includes(service, "stay"))
        {
            status.AddRange(await booked.GroupBy(b => b.BookingStatus)
                .Select(g => new ServiceStatus("stay", g.Key, g.Count())).ToArrayAsync(ct));
            served = served.Union(stayCompleted.Select(b => b.CustomerId));
            historic = historic.Union(bookings.Where(b => b.BookingStatus == "CHECKED_OUT" && b.ActualCheckOutAtUtc < lower)
                .Select(b => b.CustomerId));
            var averageMinutes = await stayCompleted.Where(b => b.ActualCheckInAtUtc != null &&
                    b.ActualCheckInAtUtc <= b.ActualCheckOutAtUtc)
                .AverageAsync(b => (double?)EF.Functions.DateDiffMinute(b.ActualCheckInAtUtc, b.ActualCheckOutAtUtc), ct);
            averageStay = (decimal?)averageMinutes / 60;
            var stayTimes = await bookings.Where(b => b.ActualCheckInAtUtc >= lower && b.ActualCheckInAtUtc < upper)
                .GroupBy(b => new { Day = b.ActualCheckInAtUtc!.Value.AddHours(7).Date, Hour = b.ActualCheckInAtUtc!.Value.AddHours(7).Hour })
                .Select(g => new { g.Key.Day, g.Key.Hour, Count = g.Count() }).ToArrayAsync(ct);
            demand.AddRange(stayTimes.GroupBy(x => new { Weekday = (int)x.Day.DayOfWeek, x.Hour })
                .Select(g => new ServiceDemand("stay", g.Key.Weekday, g.Key.Hour, g.Sum(x => x.Count))));
            occupancy = await Occupancy(period, now.UtcDateTime, ct);
            arrivals = await db.StayRecords.CountAsync(s => s.CheckedInAtUtc >= lower && s.CheckedInAtUtc < upper, ct);
            departures = await db.StayRecords.CountAsync(s => s.CheckedOutAtUtc >= lower && s.CheckedOutAtUtc < upper, ct);
            care = await db.CareLogs.CountAsync(c => c.PerformedAtUtc >= lower && c.PerformedAtUtc < upper, ct);
            incidents = await db.HealthIncidents.CountAsync(i => i.IncidentStatus != "RESOLVED" &&
                i.IncidentStatus != "CLOSED" && i.DetectedAtUtc >= lower && i.DetectedAtUtc < upper, ct);
            resolved = await db.HealthIncidents.CountAsync(i => i.ResolvedAtUtc >= lower && i.ResolvedAtUtc < upper, ct);
        }

        if (Includes(service, "spa"))
        {
            var groups = await spa.GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() }).ToArrayAsync(ct);
            status.AddRange(groups.Select(x => new ServiceStatus("spa", x.Key.ToString(), x.Count)));
            served = served.Union(spaCompleted.Select(a => a.CustomerId));
            historic = historic.Union(Grooming.Where(a => (a.Status == GroomingStatus.Completed ||
                a.Status == GroomingStatus.Interrupted) && a.HandedOverAtUtc < lower).Select(a => a.CustomerId));
            var minutes = await spaCompleted.Where(a => a.StartedAtUtc != null && a.WorkEndedAtUtc >= a.StartedAtUtc)
                .AverageAsync(a => (double?)EF.Functions.DateDiffMinute(a.StartedAtUtc, a.WorkEndedAtUtc), ct);
            averageSpa = (decimal?)minutes;
            var spaLines = from a in spaCompleted join line in db.Set<GroomingLine>().AsNoTracking() on a.Id equals line.AppointmentId
                where line.Status == GroomingLineStatus.Completed select line;
            popular = await spaLines.GroupBy(l => l.Name).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Take(10).Select(g => new ServiceCount(g.Key, g.Count())).ToArrayAsync(ct);
            var spaTimes = await Grooming.Where(a => a.CheckedInAtUtc >= lower && a.CheckedInAtUtc < upper)
                .GroupBy(a => new { Day = a.CheckedInAtUtc!.Value.AddHours(7).Date, Hour = a.CheckedInAtUtc!.Value.AddHours(7).Hour })
                .Select(g => new { g.Key.Day, g.Key.Hour, Count = g.Count() }).ToArrayAsync(ct);
            demand.AddRange(spaTimes.GroupBy(x => new { Weekday = (int)x.Day.DayOfWeek, x.Hour })
                .Select(g => new ServiceDemand("spa", g.Key.Weekday, g.Key.Hour, g.Sum(x => x.Count))));
        }

        var newCustomers = await db.CustomerProfiles.CountAsync(c => c.CreatedAtUtc >= lower && c.CreatedAtUtc < upper, ct);
        var servedCount = await served.Distinct().CountAsync(ct);
        var returning = await served.Intersect(historic).CountAsync(ct);
        var quality = await reviews.Measure(period, service, ct);
        var support = await Support(period, ct);

        return new AdminDashboard(period, service, now, current, previous, status, popular, demand, occupancy,
            newCustomers, servedCount, returning, averageStay, averageSpa, quality, support, care, arrivals, departures, incidents, resolved)
        {
            Operating = operatingResults is null ? null : await operatingResults.ReadCurrent(actor, period, service, ct),
            SpaCapacity = Includes(service, "spa") ? await SpaCapacity(period, now.UtcDateTime, ct) : null,
            Notices = await Notices(actor, ct)
        };
    }

    public async Task<IReadOnlyList<RoomCapacityDay>> RoomCapacityDays(WorkspaceActor actor, AnalyticsPeriod period, CancellationToken ct)
    {
        if (period.Days > RoomPriceCapacityRules.MaximumDays || await CheckActor(actor, "ADMIN", ct) is null) return [];
        return (await Occupancy(period, clock.GetUtcNow().UtcDateTime, ct, includeDaily: true)).DailyCapacity;
    }

    private async Task<OccupancySummary> Occupancy(AnalyticsPeriod period, DateTime now, CancellationToken ct, bool includeDaily = false)
    {
        var lower = period.StartUtc;
        var upper = period.EndUtc < now ? period.EndUtc : now;
        var stays = await (from s in db.StayRecords.AsNoTracking()
            join r in db.Rooms on s.AssignedRoomId equals r.Id
            where s.CheckedInAtUtc < upper && (s.CheckedOutAtUtc == null || s.CheckedOutAtUtc > lower)
            orderby s.CheckedInAtUtc, s.Id
            select new RoomUse(s.AssignedRoomId, r.RoomTypeId, s.CheckedInAtUtc, s.CheckedOutAtUtc ?? upper))
            .Take(MaxDetailedRows + 1).ToArrayAsync(ct);
        if (stays.Length > MaxDetailedRows) return new(null, null, []) { UnavailableReason = "Kỳ quá lớn, hãy chọn khoảng ngắn hơn" };
        var names = await db.RoomTypes.AsNoTracking().Select(t => new { t.Id, t.Name }).Take(1000).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var used = stays.ToLookup(s => s.TypeId);
        var plan = includeDaily ? new RoomPlanSummary(null, null, []) : await RoomPlan(period, stays, upper, ct);
        var byType = stays.Select(s => s.TypeId).Union(plan.Types.Select(p => p.TypeId)).Select(id =>
            new UsageByRoomType(names.GetValueOrDefault(id, "Loại phòng đã lưu hồ sơ"),
                RoomUsage.Hours(used[id], lower, upper), used[id].Select(s => s.RoomId).Distinct().Count()) { TypeId = id })
            .OrderByDescending(g => g.OccupiedHours).ThenBy(g => g.Name).ToArray();
        var occupied = byType.Sum(g => g.OccupiedHours);

        // No backdating: legacy stays remain visible as hours, while percentages
        // only cover the intersection of the selected period and recorded history.
        var tracked = await db.RoomCapacityEvents.AsNoTracking().Where(e => e.RoomId == null)
            .Select(e => (DateTime?)e.AtUtc).MinAsync(ct);
        if (tracked is null || tracked.Value >= upper)
            return new(occupied, null, byType) { Planned = plan, UnavailableReason = "Chưa có lịch sử khai thác trong kỳ" };

        var measuredLower = tracked.Value > lower ? tracked.Value : lower;
        var history = db.RoomCapacityEvents.AsNoTracking();
        var changes = await history.Where(e => e.RoomId != null && e.AtUtc < upper &&
            (e.AtUtc >= measuredLower || !history.Any(n => n.RoomId == e.RoomId && n.AtUtc < measuredLower &&
                (n.AtUtc > e.AtUtc || n.AtUtc == e.AtUtc && n.Id > e.Id))))
            .OrderBy(e => e.AtUtc).ThenBy(e => e.Id)
            .Select(e => new CapacityChange(e.Id, e.RoomId!.Value, e.AtUtc, e.InService))
            .Take(MaxDetailedRows + 1).ToArrayAsync(ct);
        if (changes.Length > MaxDetailedRows)
            return new(occupied, null, byType) { Planned = plan, UnavailableReason = "Kỳ quá lớn, hãy chọn khoảng ngắn hơn" };

        var schedule = await db.RoomMaintenanceBlocks.AsNoTracking().Where(b => b.StartDate <= period.To && b.EndDate > period.From &&
                b.Status != "CANCELLED" && b.CreatedAtUtc < upper)
            .OrderBy(b => b.StartDate).ThenBy(b => b.Id).Take(MaxDetailedRows + 1)
            .Select(b => new { b.RoomId, b.StartDate, b.EndDate, b.CreatedAtUtc, b.CompletedAtUtc }).ToArrayAsync(ct);
        if (schedule.Length > MaxDetailedRows) return new(occupied, null, byType) { Planned = plan, UnavailableReason = "Kỳ quá lớn, hãy chọn khoảng ngắn hơn" };
        var closures = schedule.Select(b =>
        {
            var start = AnalyticsPeriod.AtHotelMidnight(b.StartDate);
            var end = AnalyticsPeriod.AtHotelMidnight(b.EndDate);
            return new RoomUse(b.RoomId, Guid.Empty, start > b.CreatedAtUtc ? start : b.CreatedAtUtc,
                b.CompletedAtUtc < end ? b.CompletedAtUtc.Value : end);
        }).Where(x => x.End > x.Start).ToArray();
        var measured = RoomCapacity.Measure(changes, stays, measuredLower, upper, closures);
        var daily = new List<RoomCapacityDay>();
        if (includeDaily)
        {
            for (var day = period.From; day <= period.To; day = day.AddDays(1))
            {
                ct.ThrowIfCancellationRequested();
                var first = AnalyticsPeriod.AtHotelMidnight(day);
                var last = AnalyticsPeriod.AtHotelMidnight(day.AddDays(1));
                // No backdating and no partial days: use the same room-hour
                // measurement as the existing operating report.
                if (first < measuredLower || last > upper) continue;
                var point = RoomCapacity.Measure(changes, stays.Where(s => s.Start < last && s.End > first),
                    first, last, closures.Where(s => s.Start < last && s.End > first));
                if (point.Consistent && point.AvailableHours > 0)
                    daily.Add(new(day, point.OccupiedHours, point.AvailableHours));
            }
        }
        return new(occupied, measured.Consistent && measured.AvailableHours > 0 ? measured.AvailableHours : null, byType)
        {
            Planned = plan,
            DailyCapacity = daily,
            CoverageStartUtc = measuredLower,
            CoverageEndUtc = upper,
            MeasuredOccupiedHours = measured.OccupiedHours,
            UnavailableReason = !measured.Consistent ? "Giờ lưu trú xung đột lịch sử trạng thái phòng" :
                measured.AvailableHours <= 0 ? "Không có giờ phòng đủ điều kiện khai thác" : null
        };
    }

    private async Task<SupportSummary> Support(AnalyticsPeriod period, CancellationToken ct)
    {
        var lower = period.StartUtc;
        var upper = period.EndUtc;
        var tickets = db.SupportRequests.AsNoTracking();
        var cohort = tickets.Where(s => s.CreatedAtUtc >= lower && s.CreatedAtUtc < upper);
        var active = cohort.Where(s => s.Status == "OPEN" || s.Status == "IN_PROGRESS");
        var messages = db.SupportMessages.AsNoTracking();
        var durations = await cohort.OrderBy(s => s.CreatedAtUtc).ThenBy(s => s.Id)
            .Select(s => new
            {
                Response = messages.Where(m => m.SupportRequestId == s.Id && (m.SenderRole == "STAFF" || m.SenderRole == "ADMIN") &&
                        m.CreatedAtUtc >= s.CreatedAtUtc)
                    .OrderBy(m => m.CreatedAtUtc).Select(m => EF.Functions.DateDiffSecond((DateTime?)s.CreatedAtUtc, m.CreatedAtUtc))
                    .FirstOrDefault(),
                Resolution = s.ResolvedAtUtc >= s.CreatedAtUtc ? EF.Functions.DateDiffSecond(s.CreatedAtUtc, s.ResolvedAtUtc) : null
            }).Take(MaxDetailedRows + 1).ToArrayAsync(ct);
        var responses = durations.Length > MaxDetailedRows ? [] : durations.Where(d => d.Response.HasValue)
            .Select(d => d.Response!.Value / 60m).Order().ToArray();
        var resolutions = durations.Length > MaxDetailedRows ? [] : durations.Where(d => d.Resolution.HasValue)
            .Select(d => d.Resolution!.Value / 60m).Order().ToArray();
        var assignments = from s in active join u in db.Users on s.AssignedStaffUserId equals u.Id group s by new { u.Id, u.FullName } into g
            orderby g.Count() descending, g.Key.FullName, g.Key.Id select new ServiceCount(g.Key.FullName, g.Count());
        var createdByDay = await cohort.GroupBy(s => s.CreatedAtUtc.AddHours(7).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToDictionaryAsync(x => DateOnly.FromDateTime(x.Day), x => x.Count, ct);
        var endedByDay = await tickets.Where(s => s.ResolvedAtUtc >= lower && s.ResolvedAtUtc < upper)
            .GroupBy(s => s.ResolvedAtUtc!.Value.AddHours(7).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToDictionaryAsync(x => DateOnly.FromDateTime(x.Day), x => x.Count, ct);
        var messagesByDay = await messages.Where(m => m.CreatedAtUtc >= lower && m.CreatedAtUtc < upper)
            .GroupBy(m => m.CreatedAtUtc.AddHours(7).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToDictionaryAsync(x => DateOnly.FromDateTime(x.Day), x => x.Count, ct);
        var channels = await cohort.GroupBy(s => s.PreferredChannel).Select(g => new ServiceCount(g.Key, g.Count())).ToArrayAsync(ct);
        var activity = Enumerable.Range(0, period.Days).Select(offset =>
        {
            var day = period.From.AddDays(offset);
            return new SupportActivityDay(day, createdByDay.GetValueOrDefault(day), endedByDay.GetValueOrDefault(day), messagesByDay.GetValueOrDefault(day));
        }).ToArray();
        return new(await cohort.CountAsync(ct),
            await tickets.CountAsync(s => s.ResolvedAtUtc >= lower && s.ResolvedAtUtc < upper, ct),
            await active.CountAsync(ct), await active.CountAsync(s => s.AssignedStaffUserId == null, ct),
            await cohort.CountAsync(s => s.SourceContext == "CHATBOT_ESCALATION", ct),
            await messages.CountAsync(m => m.CreatedAtUtc >= lower && m.CreatedAtUtc < upper, ct),
            responses.Length, resolutions.Length, AnalyticsPeriod.Median(responses),
            responses.Length == 0 ? null : responses.Average(), AnalyticsPeriod.Median(resolutions),
            resolutions.Length == 0 ? null : resolutions.Average(), await assignments.Take(10).ToArrayAsync(ct))
        { Activity = activity, Channels = channels };
    }
}
