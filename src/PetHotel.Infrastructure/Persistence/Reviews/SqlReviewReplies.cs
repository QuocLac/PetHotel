using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public sealed record ReviewResponder(Guid UserId, string Name, bool Granted);
public sealed class SqlReviewReplies(AppDbContext db, TimeProvider clock, IApplicationLockManager locks, SqlReviewAccess access)
{
    public async Task<IReadOnlyList<ReviewResponder>?> Staff(Guid admin, CancellationToken ct)
    {
        if (!await access.Role(admin, "ADMIN", ct)) return null;
        return await (from u in db.Users.AsNoTracking()
            where u.AccountStatus == "ACTIVE" && db.StaffProfiles.Any(s => s.UserId == u.Id && s.IsActiveDuty) &&
                db.UserRoles.Count(m => m.UserId == u.Id) == 1 &&
                (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id
                 where m.UserId == u.Id && r.NormalizedName == "STAFF" select m).Any()
            orderby u.FullName, u.Id
            select new ReviewResponder(u.Id, u.FullName, db.UserClaims.Any(c => c.UserId == u.Id &&
                c.ClaimType == SqlReviewAccess.Capability && c.ClaimValue == "1"))).Take(200).ToArrayAsync(ct);
    }

    public async Task<ReviewLifecycleResult> Grant(Guid admin, Guid staff, bool enabled, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!locked.IsAcquired) return new(locked.HttpStatusCode ?? 503, "Vui lòng thử lại.");
        if (!await access.Role(admin, "ADMIN", ct)) return new(403, "Không có quyền cấp quyền.");
        if (enabled && !await access.Role(staff, "STAFF", ct)) return new(422, "Nhân viên không đủ điều kiện.");
        var claims = await db.UserClaims.Where(c => c.UserId == staff && c.ClaimType == SqlReviewAccess.Capability).ToArrayAsync(ct);
        if (claims.Length == 0 && !enabled || claims.Length == 1 && enabled && claims[0].ClaimValue == "1")
            return new(200, "Quyền đã đúng.");
        db.UserClaims.RemoveRange(claims);
        if (enabled) db.UserClaims.Add(new IdentityUserClaim<Guid> { UserId = staff, ClaimType = SqlReviewAccess.Capability, ClaimValue = "1" });
        db.AuditLogs.Add(new() { ActorType = "USER", ActorRoleSnapshot = "ADMIN", ActorUserId = admin,
            ActionCode = enabled ? "REVIEW_RESPONDER_GRANTED" : "REVIEW_RESPONDER_REVOKED", EntityType = "ApplicationUser",
            EntityId = staff.ToString("D"), Summary = "Thay đổi quyền phản hồi đánh giá.", OccurredAtUtc = clock.GetUtcNow().UtcDateTime });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(200, "Đã cập nhật quyền phản hồi.");
    }

    public async Task<ReviewLifecycleResult> Reply(Guid actor, string role, ReviewSource source, Guid sourceId,
        byte[] token, int version, string? text, CancellationToken ct)
    {
        var body = text?.Trim();
        if (body is not { Length: > 0 and <= 1000 } || token is not { Length: 8 })
            return new(422, "Phản hồi phải từ 1–1.000 ký tự.");
        if (sourceId == Guid.Empty || source is not (ReviewSource.Stay or ReviewSource.Spa)) return new(404, "Không tìm thấy.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireMultipleAsync([ApplicationLockResource.AdminInvariant,
            ApplicationLockResource.ForReview(sourceId, source == ReviewSource.Spa)], cancellationToken: ct);
        if (!locked.IsAcquired) return new(locked.HttpStatusCode ?? 503, "Vui lòng thử lại.");
        if (!await access.Operator(actor, role, ct)) return new(403, "Không có quyền phản hồi.");
        IReviewRoot? root;
        if (source == ReviewSource.Spa) root = await db.GroomingReviews.SingleOrDefaultAsync(r => r.AppointmentId == sourceId, ct);
        else root = await db.StayReviews.SingleOrDefaultAsync(r => r.BookingId == sourceId, ct);
        if (root is null || root.WithdrawnAtUtc.HasValue || root.ModerationStatus != PublicStatus)
            return new(404, "Không tìm thấy đánh giá công khai.");
        if (!root.RowVersion.SequenceEqual(token) || root.PublishedRevisionNumber != version)
            return new(409, "Phiên bản đánh giá đã thay đổi.");
        var revision = await db.ReviewRevisions.AsNoTracking().SingleOrDefaultAsync(r => r.RevisionNumber == version &&
            (source == ReviewSource.Spa ? r.GroomingReviewId == root.Id : r.StayReviewId == root.Id), ct);
        if (revision?.ModerationStatus != PublicStatus) return new(409, "Không có phiên bản công khai.");
        var now = clock.GetUtcNow().UtcDateTime;
        var first = root.StaffPublicReply is null;
        root.StaffPublicReply = body;
        root.RepliedAtUtc = now;
        root.ReplyRevisionNumber = version;
        root.UpdatedAtUtc = now;
        db.Entry((object)root).Property(nameof(IReviewRoot.UpdatedAtUtc)).IsModified = true;
        db.AuditLogs.Add(new() { ActorType = "USER", ActorUserId = actor, ActorRoleSnapshot = role,
            ActionCode = first ? "REVIEW_REPLIED" : "REVIEW_REPLY_UPDATED", EntityType = source == ReviewSource.Spa ? "GroomingReview" : "StayReview",
            EntityId = root.Id.ToString("D"), Summary = $"Phản hồi chính thức cho phiên bản {version}.", OccurredAtUtc = now });
        var customer = await db.CustomerProfiles.Where(c => c.Id == root.CustomerId).Select(c => c.UserId).SingleAsync(ct);
        db.InAppNotifications.Add(new() { RecipientUserId = customer, NotificationType = first ? "REVIEW_REPLIED" : "REVIEW_REPLY_UPDATED",
            Title = "MyPet đã phản hồi đánh giá", MessageBody = "Mở đánh giá của bạn để xem phản hồi.", Priority = "NORMAL",
            TargetEntityType = SqlReviewInvitations.Target(source), TargetEntityId = sourceId.ToString("D"), CreatedAtUtc = now });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { await tx.RollbackAsync(ct); return new(409, "Dữ liệu đã thay đổi."); }
        return new(200, "Đã lưu phản hồi chính thức.", root.LatestRevisionNumber, root.RowVersion);
    }
}
