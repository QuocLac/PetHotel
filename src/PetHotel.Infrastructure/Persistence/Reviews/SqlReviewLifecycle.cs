using System.Data;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public enum ReviewDecision { Hide, Restore }
public enum ReviewViolation { Privacy, HarassmentOrAbuse, SpamOrFraud, IllegalOrUnsafeContent, UnrelatedContent }
public sealed record ReviewLifecycleResult(int Status, string Message, int? LatestRevision = null, byte[]? RowVersion = null);

/// <summary>Mutations share the submission lock and reject stale row versions.</summary>
public sealed class SqlReviewLifecycle(AppDbContext db, TimeProvider clock,
    IApplicationLockManager locks, SqlReviewEligibilityReader eligibility, SqlReviewAccess access, SqlReviewMedia media)
{
    public Task<ReviewLifecycleResult> Edit(Guid userId, ReviewSource source, Guid sourceId,
        byte[] expectedVersion, int rating, string? title, string? comment, CancellationToken ct, ReviewPhotoInput? photos = null)
    {
        if (!ReviewRules.ValidRating(rating) || !ReviewRules.ValidComment(comment) || !ValidTitle(title))
            return Task.FromResult(new ReviewLifecycleResult(422, "Nội dung đánh giá không hợp lệ."));
        return Mutate(userId, source, sourceId, expectedVersion, false, async (root, now) =>
        {
            if (!ReviewRules.CanEdit(root.CreatedAtUtc, now, root.WithdrawnAtUtc.HasValue))
                return new(409, "Đã hết hạn chỉnh sửa hoặc đã thu hồi.");
            var prepared = await media.Prepare(photos, ct);
            if (prepared.Status != 200) return new(prepared.Status, prepared.Message);
            MaterializeLegacy(root, source);
            var previous = await FindRevision(root, source, root.LatestRevisionNumber, ct);
            if (previous is null) return new(409, "Không tìm thấy phiên bản trước.");
            var number = checked(root.LatestRevisionNumber + 1);
            var revision = NewRevision(root, source, number, (byte)rating,
                string.IsNullOrWhiteSpace(title) ? null : title.Trim(), ReviewRules.NormalizeComment(comment), userId, now);
            revision.ModerationStatus = PublicStatus;
            db.ReviewRevisions.Add(revision);
            await media.Attach(revision.Id, previous.Id, photos, prepared.Images, now, ct);
            root.LatestRevisionNumber = number;
            root.PublishedRevisionNumber = number;
            root.Rating = revision.Rating;
            root.Title = revision.Title;
            root.Comment = revision.Comment;
            // Editing cannot bypass an explicit moderation restriction.
            var hidden = IsHiddenAfterEdit(root.ModerationStatus);
            root.PublishedAtUtc = hidden ? null : now;
            if (!hidden)
            {
                SetRoot(root, PublicStatus, null, null, null);
                await SqlReviewAttention.Once(db, source, sourceId, root.Id, revision.Rating, now, ct);
            }
            Audit(root, source, userId, false, now, "REVIEW_EDITED", null);
            return new(200, hidden
                ? "Đã lưu chỉnh sửa. Đánh giá vẫn bị ẩn cho đến khi xử lý vi phạm."
                : "Đã cập nhật đánh giá công khai.");
        }, ct);
    }

    public Task<ReviewLifecycleResult> Withdraw(Guid userId, ReviewSource source, Guid sourceId,
        byte[] expectedVersion, CancellationToken ct) =>
        Mutate(userId, source, sourceId, expectedVersion, false, (root, now) =>
        {
            if (root.WithdrawnAtUtc.HasValue)
                return Task.FromResult(new ReviewLifecycleResult(409, "Đã thu hồi."));
            root.WithdrawnAtUtc = now;
            Audit(root, source, userId, false, now, "REVIEW_WITHDRAWN", null);
            return Task.FromResult(new ReviewLifecycleResult(200, "Đã thu hồi đánh giá."));
        }, ct);

    public Task<ReviewLifecycleResult> Moderate(Guid userId, ReviewSource source, Guid sourceId,
        byte[] expectedVersion, int expectedRevision, ReviewDecision decision, string? reason, CancellationToken ct,
        ReviewViolation? violation = null)
    {
        var hide = decision == ReviewDecision.Hide;
        if (!Enum.IsDefined(decision) || !ValidReason(reason) ||
            (hide && (!violation.HasValue || !Enum.IsDefined(violation.Value))) || (!hide && violation.HasValue))
            return Task.FromResult(new ReviewLifecycleResult(422, "Cần lý do và loại vi phạm hợp lệ."));
        var note = hide ? $"[{violation}] {reason!.Trim()}" : reason!.Trim();
        if (!ValidReason(note))
            return Task.FromResult(new ReviewLifecycleResult(422, "Lý do vượt quá giới hạn lưu trữ."));
        return Mutate(userId, source, sourceId, expectedVersion, true, async (root, now) =>
        {
            if (!CanChangeVisibility(root.LatestRevisionNumber, expectedRevision, root.ModerationStatus,
                root.WithdrawnAtUtc.HasValue, hide))
                return new(409, "Đánh giá đã thay đổi hoặc không cho phép thao tác này.");
            MaterializeLegacy(root, source);
            var revision = await FindRevision(root, source, root.LatestRevisionNumber, ct);
            if (revision is null) return new(409, "Không tìm thấy phiên bản hiện tại.");
            if (hide)
            {
                if (root.PublishedRevisionNumber != revision.RevisionNumber || revision.ModerationStatus != PublicStatus)
                    return new(409, "Phiên bản công khai không hợp lệ.");
                SetRoot(root, Hidden, userId, now, note);
            }
            else
            {
                // Explicit restoration is allowed only for a hidden, non-withdrawn review.
                // Preserve historical moderation facts in the audit trail.
                revision.ModerationStatus = PublicStatus;
                root.PublishedRevisionNumber = revision.RevisionNumber;
                root.PublishedAtUtc ??= now;
                root.Rating = revision.Rating;
                root.Title = revision.Title;
                root.Comment = revision.Comment;
                SetRoot(root, PublicStatus, userId, now, note);
                await SqlReviewAttention.Once(db, source, sourceId, root.Id, revision.Rating, now, ct);
            }
            Audit(root, source, userId, true, now, "REVIEW_" + decision.ToString().ToUpperInvariant(), note);
            var recipient = await db.CustomerProfiles.Where(c => c.Id == root.CustomerId).Select(c => c.UserId).SingleAsync(ct);
            db.InAppNotifications.Add(new() { RecipientUserId = recipient, NotificationType = hide ? "REVIEW_HIDDEN" : "REVIEW_RESTORED",
                Priority = "NORMAL", Title = hide ? "Đánh giá đã được ẩn" : "Đánh giá đã được khôi phục",
                MessageBody = "Mở đánh giá của bạn để xem trạng thái và lý do.", TargetEntityType = SqlReviewInvitations.Target(source),
                TargetEntityId = sourceId.ToString("D"), CreatedAtUtc = now });
            return new(200, hide ? "Đã ẩn đánh giá vi phạm." : "Đã khôi phục đánh giá.");
        }, ct);
    }

    private async Task<ReviewLifecycleResult> Mutate(Guid userId, ReviewSource source, Guid sourceId,
        byte[] expectedVersion, bool admin, Func<IReviewRoot, DateTime, Task<ReviewLifecycleResult>> action, CancellationToken ct)
    {
        if (sourceId == Guid.Empty || source is not (ReviewSource.Stay or ReviewSource.Spa))
            return new(404, "Không tìm thấy đánh giá.");
        if (expectedVersion is null || expectedVersion.Length != 8)
            return new(422, "Thiếu phiên bản dữ liệu.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var acquired = await locks.AcquireMultipleAsync([ApplicationLockResource.AdminInvariant,
            ApplicationLockResource.ForReview(sourceId, source == ReviewSource.Spa)], cancellationToken: ct);
        if (!acquired.IsAcquired) return new(acquired.HttpStatusCode ?? 503, "Vui lòng thử lại.");
        Guid? owner = null;
        if (admin)
        {
            if (!await access.Role(userId, "ADMIN", ct))
                return new(403, "Không có quyền kiểm duyệt.");
        }
        else
        {
            owner = await eligibility.ActiveCustomer(userId, ct);
            if (!owner.HasValue) return new(404, "Không tìm thấy đánh giá.");
        }
        IReviewRoot? root;
        if (source == ReviewSource.Spa)
            root = await db.GroomingReviews.SingleOrDefaultAsync(r => r.AppointmentId == sourceId &&
                (admin || r.CustomerId == owner), ct);
        else
            root = await db.StayReviews.SingleOrDefaultAsync(r => r.BookingId == sourceId &&
                (admin || r.CustomerId == owner), ct);
        if (root is null) return new(404, "Không tìm thấy đánh giá.");
        if (!root.RowVersion.SequenceEqual(expectedVersion)) return new(409, "Dữ liệu đã thay đổi.");
        var now = clock.GetUtcNow().UtcDateTime;
        var result = await action(root, now);
        if (result.Status != 200)
        {
            db.ChangeTracker.Clear();
            return result;
        }
        root.UpdatedAtUtc = now;
        // Even decisions that only change a revision must invalidate the root form token.
        db.Entry((object)root).Property(nameof(IReviewRoot.UpdatedAtUtc)).IsModified = true;
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result with { LatestRevision = root.LatestRevisionNumber, RowVersion = root.RowVersion.ToArray() };
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return new(409, "Dữ liệu đã thay đổi.");
        }
    }

    private void MaterializeLegacy(IReviewRoot root, ReviewSource source)
    {
        if (source != ReviewSource.Stay || root.LatestRevisionNumber != 0) return;
        var revision = NewRevision(root, source, 1, root.Rating, root.Title, root.Comment, null, root.CreatedAtUtc);
        revision.ModerationStatus = root.ModerationStatus;
        revision.ModeratedAtUtc = root.ModeratedAtUtc;
        revision.ModeratedByUserId = root.ModeratedByUserId;
        revision.ModerationReason = root.ModerationReason;
        db.ReviewRevisions.Add(revision);
        root.LatestRevisionNumber = 1;
        if (root.ModerationStatus == PublicStatus)
        {
            root.PublishedRevisionNumber = 1;
            root.PublishedAtUtc = root.ModeratedAtUtc;
        }
    }

    private async Task<ReviewRevision?> FindRevision(IReviewRoot root, ReviewSource source, int number, CancellationToken ct)
    {
        var local = db.ReviewRevisions.Local.SingleOrDefault(r => r.RevisionNumber == number &&
            (source == ReviewSource.Spa ? r.GroomingReviewId == root.Id : r.StayReviewId == root.Id));
        return local ?? await db.ReviewRevisions.SingleOrDefaultAsync(r => r.RevisionNumber == number &&
            (source == ReviewSource.Spa ? r.GroomingReviewId == root.Id : r.StayReviewId == root.Id), ct);
    }

    private static ReviewRevision NewRevision(IReviewRoot root, ReviewSource source, int number, byte rating,
        string? title, string comment, Guid? author, DateTime now) => new()
    {
        Id = Guid.NewGuid(), StayReviewId = source == ReviewSource.Stay ? root.Id : null,
        GroomingReviewId = source == ReviewSource.Spa ? root.Id : null, RevisionNumber = number,
        Rating = rating, Title = title, Comment = comment, CreatedByUserId = author, CreatedAtUtc = now
    };

    private static void SetRoot(IReviewRoot root, string status, Guid? actor, DateTime? now, string? reason)
    {
        root.ModerationStatus = status;
        root.ModeratedByUserId = actor;
        root.ModeratedAtUtc = now;
        root.ModerationReason = reason;
    }

    private void Audit(IReviewRoot root, ReviewSource source, Guid actor, bool admin, DateTime now,
        string action, string? reason) => db.AuditLogs.Add(new()
    {
        ActorType = "USER", ActorUserId = actor, ActorRoleSnapshot = admin ? "ADMIN" : "CUSTOMER",
        OccurredAtUtc = now, ActionCode = action, EntityType = source == ReviewSource.Spa ? "GroomingReview" : "StayReview",
        EntityId = root.Id.ToString("D"), Summary = $"Đánh giá dịch vụ, phiên bản {root.LatestRevisionNumber}.", Reason = reason
    });
}
