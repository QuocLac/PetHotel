using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

internal static class SqlReviewAttention
{
    internal static async Task Once(AppDbContext db, ReviewSource source, Guid sourceId, Guid reviewId, byte rating,
        DateTime now, CancellationToken ct)
    {
        if (rating > 2) return;
        var entity = source == ReviewSource.Spa ? "GroomingReview" : "StayReview";
        var key = reviewId.ToString("D");
        if (await db.AuditLogs.AnyAsync(a => a.ActionCode == "REVIEW_LOW_STAR_ALERTED" && a.EntityType == entity && a.EntityId == key, ct)) return;
        var recipients = await (from u in db.Users.AsNoTracking() join m in db.UserRoles on u.Id equals m.UserId
            join role in db.Roles on m.RoleId equals role.Id
            where u.AccountStatus == "ACTIVE" && (u.LockoutEnd == null || u.LockoutEnd <= new DateTimeOffset(now)) &&
                db.UserRoles.Count(x => x.UserId == u.Id) == 1 &&
                (role.NormalizedName == "ADMIN" || role.NormalizedName == "STAFF" &&
                    db.StaffProfiles.Any(s => s.UserId == u.Id && s.IsActiveDuty) &&
                    db.UserClaims.Any(c => c.UserId == u.Id && c.ClaimType == SqlReviewAccess.Capability && c.ClaimValue == "1"))
            select u.Id).Distinct().ToArrayAsync(ct);
        foreach (var recipient in recipients)
            db.InAppNotifications.Add(new() { RecipientUserId = recipient, NotificationType = "REVIEW_LOW_STAR", Priority = "HIGH",
                Title = "Trải nghiệm cần quan tâm", MessageBody = "Khách hàng đã chia sẻ trải nghiệm 1–2 sao. Hãy phản hồi phù hợp; không yêu cầu sửa điểm.",
                TargetEntityType = SqlReviewInvitations.Target(source), TargetEntityId = sourceId.ToString("D"),
                DeduplicationKey = $"review:low:{reviewId:N}", CreatedAtUtc = now });
        db.AuditLogs.Add(new() { ActorType = "SYSTEM", ActionCode = "REVIEW_LOW_STAR_ALERTED", EntityType = entity,
            EntityId = key, Summary = "Ghi nhận đánh giá thấp, không thay đổi khả năng công khai.", OccurredAtUtc = now });
    }
}
