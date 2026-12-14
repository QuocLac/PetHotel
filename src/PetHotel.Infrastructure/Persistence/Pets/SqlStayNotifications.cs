using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Persistence.Support;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlStayNotifications(AppDbContext db, TimeProvider clock)
{
    internal static void Add(AppDbContext db, Guid recipient, string kind, Guid source, Guid bookingId,
        Guid? itemId, string title, string message, DateTime now, string priority = "NORMAL")
    {
        db.InAppNotifications.Add(new()
        {
            RecipientUserId = recipient, NotificationType = kind, Priority = priority, Title = title, MessageBody = message,
            TargetEntityType = itemId.HasValue ? "STAY_ITEM" : "BOOKING",
            TargetEntityId = itemId?.ToString("D") ?? bookingId.ToString("D"),
            DeduplicationKey = $"{kind}:{source:N}", CreatedAtUtc = now
        });
    }

    internal static async Task Owner(AppDbContext db, Booking booking, string kind, Guid source, Guid? itemId,
        string title, string message, DateTime now, CancellationToken ct)
    {
        var recipient = await db.CustomerProfiles.Where(c => c.Id == booking.CustomerId).Select(c => c.UserId).SingleAsync(ct);
        Add(db, recipient, kind, source, booking.Id, itemId, title, message, now);
    }

    public async Task<NotificationPage> List(Guid userId, string role, int page, bool unread, CancellationToken ct)
    {
        const int size = 15;
        var all = db.InAppNotifications.AsNoTracking().Where(n => n.RecipientUserId == userId);
        var unreadCount = await all.CountAsync(n => !n.IsRead, ct);
        var list = unread ? all.Where(n => !n.IsRead) : all;
        var total = unread ? unreadCount : await list.CountAsync(ct);
        var pages = Math.Max(1, (total - 1) / size + 1);
        page = Math.Clamp(page, 1, pages);
        var rows = await list.OrderByDescending(n => n.CreatedAtUtc).ThenBy(n => n.Id)
            .Skip((page - 1) * size).Take(size).ToArrayAsync(ct);
        var bookingIds = rows.Where(n => n.TargetEntityType == "BOOKING").Select(TargetId).OfType<Guid>().ToArray();
        var itemIds = rows.Where(n => n.TargetEntityType == "STAY_ITEM").Select(TargetId).OfType<Guid>().ToArray();
        var visible = db.Bookings.AsNoTracking();
        visible = role switch
        {
            "CUSTOMER" => visible.Where(b => db.CustomerProfiles.Any(c => c.Id == b.CustomerId && c.UserId == userId)),
            "STAFF" => visible.Where(b => b.ResponsibleStaffUserId == userId &&
                (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN" || b.BookingStatus == "CHECKED_OUT") &&
                db.StaffProfiles.Any(s => s.UserId == userId && s.IsActiveDuty)),
            "ADMIN" => visible,
            _ => visible.Where(_ => false)
        };
        var bookings = await visible.Where(b => bookingIds.Contains(b.Id)).Select(b => b.Id).ToArrayAsync(ct);
        var items = await (from item in db.BookingPetItems join b in visible on item.BookingId equals b.Id
            where itemIds.Contains(item.Id) && (item.StayItemStatus == "CHECKED_IN" || item.StayItemStatus == "CHECKED_OUT")
            select new { item.Id, item.BookingId }).ToDictionaryAsync(x => x.Id, x => x.BookingId, ct);
        var groomingIds = rows.Where(n => n.TargetEntityType == "GROOMING").Select(TargetId).OfType<Guid>().ToArray();
        Guid[] grooming = groomingIds.Length == 0 || role != "CUSTOMER" ? [] :
            await db.Set<GroomingAppointment>().AsNoTracking().Where(a => groomingIds.Contains(a.Id) &&
                db.CustomerProfiles.Any(c => c.Id == a.CustomerId && c.UserId == userId)).Select(a => a.Id).ToArrayAsync(ct);
        var supportIds = rows.Where(n => n.TargetEntityType == "SupportRequest").Select(TargetId).OfType<Guid>().ToArray();
        Guid[] support = supportIds.Length == 0 ? [] :
            await SqlSupportService.Visible(db, userId, role).Where(t => supportIds.Contains(t.Id))
                .Select(t => t.Id).ToArrayAsync(ct);
        var reviewStayIds = rows.Where(n => n.TargetEntityType == "REVIEW_STAY").Select(TargetId).OfType<Guid>().ToArray();
        var reviewSpaIds = rows.Where(n => n.TargetEntityType == "REVIEW_SPA").Select(TargetId).OfType<Guid>().ToArray();
        var responder = role == "STAFF" && await new SqlReviewAccess(db, clock).Responder(userId, ct);
        Guid[] reviewStay = reviewStayIds.Length == 0 ? [] : await db.Bookings.AsNoTracking().Where(b => reviewStayIds.Contains(b.Id) &&
            (role == "ADMIN" || role == "CUSTOMER" && db.CustomerProfiles.Any(c => c.Id == b.CustomerId && c.UserId == userId) ||
             responder && db.StayReviews.Any(r => r.BookingId == b.Id && r.WithdrawnAtUtc == null && r.ModerationStatus == "APPROVED_PUBLIC"))).Select(b => b.Id).ToArrayAsync(ct);
        Guid[] reviewSpa = reviewSpaIds.Length == 0 ? [] : await db.Set<GroomingAppointment>().AsNoTracking().Where(a => reviewSpaIds.Contains(a.Id) &&
            (role == "ADMIN" || role == "CUSTOMER" && db.CustomerProfiles.Any(c => c.Id == a.CustomerId && c.UserId == userId) ||
             responder && db.GroomingReviews.Any(r => r.AppointmentId == a.Id && r.WithdrawnAtUtc == null && r.ModerationStatus == "APPROVED_PUBLIC"))).Select(a => a.Id).ToArrayAsync(ct);
        var result = rows.Select(n =>
        {
            var id = TargetId(n);
            if (id is Guid review && (n.TargetEntityType == "REVIEW_STAY" && reviewStay.Contains(review) || n.TargetEntityType == "REVIEW_SPA" && reviewSpa.Contains(review)))
                return new StayNotification(n.Id, n.Title, n.MessageBody, n.Priority, n.CreatedAtUtc, n.IsRead, null, null)
                    { ReviewSourceId = review, ReviewKind = n.TargetEntityType == "REVIEW_STAY" ? "stay" : "spa" };
            if (id is Guid ticket && n.TargetEntityType == "SupportRequest" && support.Contains(ticket))
                return new StayNotification(n.Id, n.Title, n.MessageBody, n.Priority, n.CreatedAtUtc, n.IsRead, null, null)
                    { SupportRequestId = ticket };
            if (id is Guid appointment && n.TargetEntityType == "GROOMING" && grooming.Contains(appointment))
                return new StayNotification(n.Id, n.Title, n.MessageBody, n.Priority, n.CreatedAtUtc, n.IsRead, null, null)
                    { GroomingAppointmentId = appointment };
            if (id is Guid item && n.TargetEntityType == "STAY_ITEM" && items.TryGetValue(item, out var booking))
                return new StayNotification(n.Id, n.Title, n.MessageBody, n.Priority, n.CreatedAtUtc, n.IsRead, booking, item);
            return new StayNotification(n.Id, n.Title, n.MessageBody, n.Priority, n.CreatedAtUtc, n.IsRead,
                id.HasValue && n.TargetEntityType == "BOOKING" && bookings.Contains(id.Value) ? id : null, null);
        }).ToArray();
        return new(page, pages, unreadCount, unread, result);
    }

    public async Task<bool> Read(Guid userId, Guid id, CancellationToken ct)
    {
        var query = db.InAppNotifications.Where(n => n.Id == id && n.RecipientUserId == userId);
        var now = clock.GetUtcNow().UtcDateTime;
        var changed = await query.Where(n => !n.IsRead).ExecuteUpdateAsync(s => s
            .SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAtUtc, now), ct);
        return changed > 0 || await query.AnyAsync(ct);
    }

    private static Guid? TargetId(InAppNotification row) => Guid.TryParse(row.TargetEntityId, out var id) ? id : null;
}
