using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    public async Task<StaffDashboard?> Staff(WorkspaceActor actor, CancellationToken ct)
    {
        var name = await CheckActor(actor, "STAFF", ct);
        if (name is null || !await db.StaffProfiles.AsNoTracking().AnyAsync(s =>
                s.UserId == actor.UserId && s.IsActiveDuty, ct)) return null;
        var now = clock.GetUtcNow();
        var today = AnalyticsPeriod.HotelDate(now);
        var lower = AnalyticsPeriod.AtHotelMidnight(today);
        var upper = AnalyticsPeriod.AtHotelMidnight(today.AddDays(1));
        var active = db.Bookings.AsNoTracking().Where(b => b.ResponsibleStaffUserId == actor.UserId &&
            (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN"));
        var arrivals = active.Where(b => b.BookingStatus == "CONFIRMED" && b.CheckInDate <= today);
        var departures = active.Where(b => b.BookingStatus == "CHECKED_IN" && b.CheckOutDate <= today);
        var arrivalTotal = await arrivals.CountAsync(ct);
        var departureTotal = await departures.CountAsync(ct);
        var scheduled = await arrivals.OrderBy(b => b.CheckInDate).ThenBy(b => b.PlannedDropOffTime).ThenBy(b => b.Id).Take(8)
            .Concat(departures.OrderBy(b => b.CheckOutDate).ThenBy(b => b.PlannedPickUpTime).ThenBy(b => b.Id).Take(8))
            .Select(b => new { b.Id, b.BookingCode, b.BookingStatus, b.CheckInDate, b.CheckOutDate,
                b.PlannedDropOffTime, b.PlannedPickUpTime, b.TimedDepartureLocal }).ToArrayAsync(ct);
        var timeline = new List<StaffTask>();
        foreach (var booking in scheduled)
        {
            var href = $"/Staff/Bookings/{booking.Id:D}";
            if (booking.BookingStatus == "CONFIRMED" && booking.CheckInDate <= today)
            {
                var at = PlannedTime(booking.CheckInDate, booking.PlannedDropOffTime);
                timeline.Add(new("Đón bé lưu trú", booking.BookingCode, href, Due(at, booking.CheckInDate, now), at));
            }
            if (booking.BookingStatus == "CHECKED_IN" && booking.CheckOutDate <= today)
            {
                var at = PlannedTime(booking.CheckOutDate, booking.PlannedPickUpTime, booking.TimedDepartureLocal);
                timeline.Add(new("Bàn giao bé", booking.BookingCode, href, Due(at, booking.CheckOutDate, now), at));
            }
        }

        var spaQueue = Grooming.Where(a => a.StaffUserId == actor.UserId && a.StartsAtUtc < upper &&
            (a.Status == GroomingStatus.Confirmed || a.Status == GroomingStatus.CheckedIn ||
             a.Status == GroomingStatus.InProgress || a.Status == GroomingStatus.ReadyForPickup ||
             a.Status == GroomingStatus.Interrupted && a.HandedOverAtUtc == null));
        var spaTotal = await spaQueue.CountAsync(ct);
        var spa = await spaQueue.OrderBy(a => a.Status == GroomingStatus.Confirmed ? a.StartsAtUtc : a.ReservedUntilUtc).ThenBy(a => a.Id).Take(8)
            .Select(a => new { a.Id, a.PetName, a.Status, a.StartsAtUtc, a.ReservedUntilUtc }).ToArrayAsync(ct);
        timeline.AddRange(spa.Select(a =>
        {
            var ready = a.Status is GroomingStatus.ReadyForPickup or GroomingStatus.Interrupted;
            var newArrival = a.Status == GroomingStatus.Confirmed;
            var at = newArrival ? a.StartsAtUtc : a.ReservedUntilUtc;
            var title = ready ? "Bàn giao bé sau Spa" : newArrival ? "Đón bé vào Spa" : "Tiếp tục chăm sóc Spa";
            return new StaffTask(title, a.PetName, $"/Staff/Grooming/{a.Id:D}",
                Due(at, AnalyticsPeriod.HotelDate(new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc))), now), at);
        }));

        var ongoingQuery = (from b in active
            join item in db.BookingPetItems on b.Id equals item.BookingId
            join pet in db.Pets on item.PetId equals pet.Id
            join stay in db.StayRecords on item.Id equals stay.BookingPetItemId
            where stay.CheckedOutAtUtc == null && item.CustomerId == pet.CustomerId && item.CustomerId == b.CustomerId
            let urgent = db.HealthIncidents.Any(i => i.StayRecordId == stay.Id && i.ResolvedAtUtc == null &&
                i.IncidentStatus != "CLOSED" && i.IncidentStatus != "RESOLVED" &&
                (i.Severity == "URGENT" || i.Severity == "CRITICAL_EMERGENCY"))
            let hasCare = db.CareLogs.Any(c => c.StayRecordId == stay.Id &&
                c.PerformedAtUtc >= lower && c.PerformedAtUtc < upper)
            orderby urgent descending, hasCare, stay.CheckedInAtUtc, stay.Id
            select new { BookingId = b.Id, pet.Name, Urgent = urgent, HasCare = hasCare });
        var careTotal = await ongoingQuery.CountAsync(ct);
        var urgentTotal = await ongoingQuery.CountAsync(x => x.Urgent, ct);
        var ongoing = await ongoingQuery.Take(8).ToArrayAsync(ct);
        var inProgress = ongoing.Select(x => new StaffTask(x.Urgent ? "Kiểm tra sự cố" :
            x.HasCare ? "Theo dõi lưu trú" : "Cập nhật nhật ký hôm nay", x.Name,
            x.Urgent ? "/Staff/Work?filter=urgent" : $"/Staff/Bookings/{x.BookingId:D}",
            x.Urgent ? "Khẩn cấp" : x.HasCare ? "Đang chăm sóc" : "Cần xử lý", null)).ToArray();

        var visibleSupport = global::PetHotel.Infrastructure.Persistence.Support.SqlSupportService.Visible(db, actor.UserId, "STAFF").AsNoTracking()
            .Where(s => s.Status == "OPEN" || s.Status == "IN_PROGRESS");
        var supportQuery = visibleSupport
            .Select(s => new { s.Id, s.TicketCode, s.TopicSummary, s.Status, s.CreatedAtUtc,
                Unread = db.SupportMessages.Count(m => m.SupportRequestId == s.Id && m.SenderUserId != actor.UserId &&
                    m.Id > (db.SupportConversationReads.Where(r => r.SupportRequestId == s.Id && r.UserId == actor.UserId)
                        .Select(r => (long?)r.LastReadMessageId).FirstOrDefault() ?? 0)) });
        var supportTotal = await supportQuery.CountAsync(ct);
        var unreadTotal = await db.SupportMessages.CountAsync(m => m.SenderUserId != actor.UserId &&
            visibleSupport.Any(t => t.Id == m.SupportRequestId) &&
            m.Id > (db.SupportConversationReads.Where(r => r.SupportRequestId == m.SupportRequestId && r.UserId == actor.UserId)
                .Select(r => (long?)r.LastReadMessageId).FirstOrDefault() ?? 0), ct);
        var supportRows = await supportQuery.OrderByDescending(s => s.Unread).ThenBy(s => s.CreatedAtUtc).ThenBy(s => s.Id).Take(5).ToArrayAsync(ct);
        var support = supportRows.Select(s => new StaffTask(s.TicketCode, s.TopicSummary,
            $"/Staff/Support/{s.Id:D}", s.Unread > 0 ? $"{s.Unread} tin chưa đọc" :
                s.Status == "OPEN" ? "Chờ xử lý" : "Đang trao đổi", s.CreatedAtUtc)).ToList();

        var reviewAccess = await db.UserClaims.AnyAsync(c => c.UserId == actor.UserId &&
            c.ClaimType == Reviews.SqlReviewAccess.Capability && c.ClaimValue == "1", ct);
        if (reviewAccess)
        {
            var lowStars = await db.InAppNotifications.CountAsync(n => n.RecipientUserId == actor.UserId &&
                n.NotificationType == "REVIEW_LOW_STAR" && !n.IsRead, ct);
            if (lowStars > 0) support.Add(new("Đánh giá cần chú ý", $"{lowStars} thông báo chưa đọc",
                "/Staff/Reviews", "Kiểm tra phản hồi", null));
        }

        var entries = await db.CareLogs.CountAsync(c => c.PerformedByUserId == actor.UserId &&
            c.PerformedAtUtc >= lower && c.PerformedAtUtc < upper, ct);
        var handoffs = await db.StayRecords.CountAsync(s => s.CheckedOutByUserId == actor.UserId &&
            s.CheckedOutAtUtc >= lower && s.CheckedOutAtUtc < upper, ct);
        var shifts = await db.Set<GroomingShift>().AsNoTracking().Where(s => s.StaffUserId == actor.UserId &&
                s.EndsAtUtc > now.UtcDateTime && s.StartsAtUtc < upper.AddDays(7))
            .OrderBy(s => s.StartsAtUtc).ThenBy(s => s.Id).Take(14)
            .Select(s => new DashboardShift(s.StartsAtUtc, s.EndsAtUtc, s.IsUnavailable)).ToArrayAsync(ct);
        var first = lower.AddDays(-6);
        var dailyCare = await db.CareLogs.AsNoTracking().Where(c => c.PerformedByUserId == actor.UserId &&
                c.PerformedAtUtc >= first && c.PerformedAtUtc < upper)
            .GroupBy(c => c.PerformedAtUtc.AddHours(7).Date).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => DateOnly.FromDateTime(x.Key), x => x.Count, ct);
        var dailyStay = await db.StayRecords.AsNoTracking().Where(s => s.CheckedOutByUserId == actor.UserId &&
                s.CheckedOutAtUtc >= first && s.CheckedOutAtUtc < upper)
            .GroupBy(s => s.CheckedOutAtUtc!.Value.AddHours(7).Date).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => DateOnly.FromDateTime(x.Key), x => x.Count, ct);
        var dailySpa = await db.Set<GroomingEvent>().AsNoTracking().Where(e => e.ActorUserId == actor.UserId &&
                e.Kind == GroomingEventKind.HandedOver && e.OccurredAtUtc >= first && e.OccurredAtUtc < upper)
            .GroupBy(e => e.OccurredAtUtc.AddHours(7).Date).Select(g => new { g.Key, Count = g.Select(x => x.AppointmentId).Distinct().Count() })
            .ToDictionaryAsync(x => DateOnly.FromDateTime(x.Key), x => x.Count, ct);
        var week = Enumerable.Range(-6, 7).Select(i => today.AddDays(i)).Select(day =>
            new StaffDayWork(day, dailyCare.GetValueOrDefault(day), dailyStay.GetValueOrDefault(day) + dailySpa.GetValueOrDefault(day))).ToArray();
        return new StaffDashboard(name, today, timeline.OrderByDescending(t => t.State == "Quá hạn")
            .ThenBy(t => t.AtUtc == null).ThenBy(t => t.AtUtc).Take(8).ToArray(), inProgress, support, entries, handoffs)
        {
            ArrivalQueue = arrivalTotal, DepartureQueue = departureTotal, SpaQueue = spaTotal,
            CareTotal = careTotal, UrgentCare = urgentTotal, SupportTotal = supportTotal, UnreadSupport = unreadTotal,
            Shifts = shifts, Week = week, Notices = await Notices(actor, ct)
        };
    }

    private static string Due(DateTime? atUtc, DateOnly date, DateTimeOffset now) =>
        date < AnalyticsPeriod.HotelDate(now) || atUtc < now.UtcDateTime ? "Quá hạn" :
        atUtc <= now.UtcDateTime.AddHours(1) ? "Sắp đến giờ" : "Trong ngày";
}
