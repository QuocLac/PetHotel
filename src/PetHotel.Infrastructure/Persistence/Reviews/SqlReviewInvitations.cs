using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public sealed class SqlReviewInvitations(AppDbContext db, TimeProvider clock, IApplicationLockManager locks,
    SqlReviewEligibilityReader eligibility)
{
    internal static string Target(ReviewSource source) => source == ReviewSource.Spa ? "REVIEW_SPA" : "REVIEW_STAY";
    internal static IQueryable<ReviewInvitation> For(AppDbContext db, ReviewSource source, Guid id) =>
        db.ReviewInvitations.Where(i => source == ReviewSource.Spa ? i.AppointmentId == id : i.BookingId == id);

    internal static async Task StayCompleted(AppDbContext db, Booking booking, BookingPetItem currentItem,
        StayRecord currentStay, DateTime now, CancellationToken ct)
    {
        // Called inside the existing checkout transaction, before SaveChanges. Merge the
        // in-memory final item/stay with persisted evidence instead of querying stale state.
        var items = (await db.BookingPetItems.AsNoTracking().Where(i => i.BookingId == booking.Id && i.Id != currentItem.Id)
            .ToArrayAsync(ct)).Append(currentItem).ToArray();
        var ids = items.Select(i => i.Id).ToArray();
        var stays = (await db.StayRecords.AsNoTracking().Where(s => ids.Contains(s.BookingPetItemId) && s.Id != currentStay.Id)
            .ToArrayAsync(ct)).Append(currentStay).ToArray();
        var grooming = await db.Set<GroomingAppointment>().AsNoTracking().Include(a => a.Lines).Include(a => a.Events)
            .AsSplitQuery().Where(a => a.BookingPetItemId.HasValue && ids.Contains(a.BookingPetItemId.Value)).ToArrayAsync(ct);
        var custody = grooming.Any(a => a.HandedOverAtUtc is null && (a.CheckedInAtUtc != null ||
            a.Status is GroomingStatus.ReadyForPickup or GroomingStatus.Interrupted));
        if (ReviewRules.StayEligibleAt(booking, items, stays, custody) is not DateTime eligibleAt) return;
        var served = items.Where(i => i.StayItemStatus == "CHECKED_OUT").ToArray();
        var servedIds = served.Select(i => i.Id).ToArray();
        var roomIds = stays.Select(s => s.AssignedRoomId).Distinct().ToArray();
        var types = await db.Rooms.AsNoTracking().Where(r => roomIds.Contains(r.Id)).Select(r => r.RoomTypeId).Distinct().ToArrayAsync(ct);
        var allocationTypes = await (from a in db.RoomAllocations.AsNoTracking() join room in db.Rooms.AsNoTracking() on a.RoomId equals room.Id
            where servedIds.Contains(a.BookingPetItemId) select room.RoomTypeId).Distinct().ToArrayAsync(ct);
        Guid? type = types.Length == 1 && allocationTypes.Length == 1 && types[0] == allocationTypes[0] ? types[0] : null;
        var petIds = served.Select(i => i.PetId).ToArray();
        var pets = await db.Pets.AsNoTracking().Where(p => petIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.Species }).ToArrayAsync(ct);
        await Ensure(db, ReviewSource.Stay, booking.Id, booking.CustomerId, eligibleAt, type, JsonSerializer.Serialize(new
        { version = 1, capturedAtUtc = now, eligibleAtUtc = eligibleAt, booking.BookingCode,
            booking.ActualCheckInAtUtc, booking.ActualCheckOutAtUtc, actualRoomTypeId = type, pets }), now, ct);
        var addonIds = grooming.Where(a => a.BookingAddonItemId.HasValue).Select(a => a.BookingAddonItemId!.Value).ToArray();
        var addons = await db.BookingAddonItems.AsNoTracking().Where(a => addonIds.Contains(a.Id)).ToArrayAsync(ct);
        foreach (var spa in grooming)
        {
            var item = served.SingleOrDefault(i => i.Id == spa.BookingPetItemId && i.PetId == spa.PetId && i.CustomerId == spa.CustomerId);
            if (item is null || !addons.Any(a => a.Id == spa.BookingAddonItemId && a.BookingPetItemId == item.Id)) continue;
            if (ReviewRules.GroomingEligibleAt(spa, booking, eligibleAt) is DateTime spaEligible)
                await EnsureSpa(db, spa, spaEligible, now, ct);
        }
    }

    internal static async Task SpaCompleted(AppDbContext db, GroomingAppointment row, DateTime now, CancellationToken ct)
    {
        if (row.BookingPetItemId.HasValue || row.BookingAddonItemId.HasValue) return;
        // The operational write includes lines but not events; load the recorded start evidence.
        await db.Entry(row).Collection(a => a.Events).LoadAsync(ct);
        if (ReviewRules.GroomingEligibleAt(row, null, null) is DateTime eligible)
            await EnsureSpa(db, row, eligible, now, ct);
    }

    private static Task EnsureSpa(AppDbContext db, GroomingAppointment row, DateTime eligible, DateTime now, CancellationToken ct) =>
        Ensure(db, ReviewSource.Spa, row.Id, row.CustomerId, eligible, null, JsonSerializer.Serialize(new
        {
            version = 1, capturedAtUtc = now, eligibleAtUtc = eligible, row.PetId, row.PetName, row.StartsAtUtc,
            row.WorkEndedAtUtc, row.HandedOverAtUtc, row.BookingPetItemId,
            services = row.Lines.Select(l => new { l.ServiceId, l.Name, l.Components, status = l.Status.ToString() }).ToArray()
        }), now, ct);

    private static async Task Ensure(AppDbContext db, ReviewSource source, Guid id, Guid customerId,
        DateTime eligible, Guid? type, string snapshot, DateTime now, CancellationToken ct)
    {
        if (await For(db, source, id).AnyAsync(ct) || db.ReviewInvitations.Local.Any(i => source == ReviewSource.Spa ? i.AppointmentId == id : i.BookingId == id)) return;
        var existing = source == ReviewSource.Spa ? await db.GroomingReviews.AnyAsync(r => r.AppointmentId == id, ct) :
            await db.StayReviews.AnyAsync(r => r.BookingId == id, ct);
        var invite = new ReviewInvitation { Id = Guid.NewGuid(), BookingId = source == ReviewSource.Stay ? id : null,
            AppointmentId = source == ReviewSource.Spa ? id : null, CustomerId = customerId, RoomTypeId = type,
            EligibleAtUtc = eligible, DeadlineUtc = eligible.AddDays(ReviewRules.SubmissionDays), ServiceSnapshotJson = snapshot,
            StoppedAtUtc = existing ? now : null };
        db.ReviewInvitations.Add(invite);
        if (existing) return;
        var owner = await db.CustomerProfiles.AsNoTracking().Where(c => c.Id == customerId).Select(c => c.UserId).SingleAsync(ct);
        if (await db.Users.AnyAsync(u => u.Id == owner && u.AccountStatus == "ACTIVE", ct))
            Notice(db, invite, owner, source, id, 1, now);
    }

    private static void Notice(AppDbContext db, ReviewInvitation invite, Guid owner, ReviewSource source,
        Guid id, int stage, DateTime now)
    {
        var kind = stage switch { 1 => "REVIEW_INVITE", 2 => "REVIEW_REMINDER", _ => "REVIEW_LAST_CHANCE" };
        db.InAppNotifications.Add(new() { RecipientUserId = owner, NotificationType = kind, Priority = "NORMAL",
            Title = stage == 1 ? "Chia sẻ trải nghiệm tại MyPet" : stage == 2 ? "Bạn có muốn đánh giá dịch vụ?" : "Sắp hết hạn gửi đánh giá",
            MessageBody = "Bạn có thể đánh giá dịch vụ đã hoàn thành. Đánh giá là tự nguyện.",
            TargetEntityType = Target(source), TargetEntityId = id.ToString("D"),
            DeduplicationKey = $"review:invite:{invite.Id:N}:{stage}", CreatedAtUtc = now });
        invite.Stage = stage;
    }

    public async Task Tick(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!locked.IsAcquired) return;
        var rows = await db.ReviewInvitations.Where(i => i.StoppedAtUtc == null && i.OptedOutAtUtc == null &&
            (i.DeadlineUtc <= now || i.Stage == 0 && i.EligibleAtUtc <= now ||
             i.Stage < 2 && i.EligibleAtUtc.AddDays(3) <= now || i.Stage < 3 && i.DeadlineUtc.AddDays(-2) <= now))
            .OrderBy(i => i.DeadlineUtc).ThenBy(i => i.Id).Take(30).ToArrayAsync(ct);
        foreach (var invite in rows)
        {
            if (invite.DeadlineUtc <= now) { invite.StoppedAtUtc = now; continue; }
            var source = invite.BookingId.HasValue ? ReviewSource.Stay : ReviewSource.Spa;
            var id = (invite.BookingId ?? invite.AppointmentId)!.Value;
            var user = await db.CustomerProfiles.Where(c => c.Id == invite.CustomerId).Select(c => c.UserId).SingleAsync(ct);
            var state = source == ReviewSource.Spa ? await eligibility.Grooming(user, id, ct) : await eligibility.Stay(user, id, ct);
            if (state?.CanSubmit != true) { invite.StoppedAtUtc = now; continue; }
            int stage = ReviewInvitationRules.DueStage(invite.EligibleAtUtc, now, invite.Stage, false);
            if (stage > 0) Notice(db, invite, user, source, id, stage, now);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<ReviewLifecycleResult> OptOut(Guid user, ReviewSource source, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!locked.IsAcquired) return new(locked.HttpStatusCode ?? 503, "Vui lòng thử lại.");
        var owner = await eligibility.ActiveCustomer(user, ct);
        var invite = owner.HasValue ? await For(db, source, id).SingleOrDefaultAsync(i => i.CustomerId == owner, ct) : null;
        if (invite is null) return new(404, "Không tìm thấy lời mời.");
        if (invite.OptedOutAtUtc is null)
        {
            invite.OptedOutAtUtc = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return new(200, "Đã tắt nhắc đánh giá cho dịch vụ này.");
    }
}
