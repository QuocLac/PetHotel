using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public enum ReviewSource { Stay, Spa }
public sealed record ReviewSubmitResult(int Status, string Message, Guid? ReviewId = null);

/// <summary>Verified submission and attachment publication in one SQL transaction.</summary>
public sealed class SqlReviewWriter(AppDbContext db, TimeProvider clock, IApplicationLockManager locks,
    SqlReviewEligibilityReader eligibility, SqlReviewMedia media)
{
    public async Task<ReviewSubmitResult> Submit(Guid userId, ReviewSource source, Guid sourceId,
        int rating, string? comment, CancellationToken ct, string? title = null, ReviewPhotoInput? photos = null)
    {
        if (sourceId == Guid.Empty || source is not (ReviewSource.Stay or ReviewSource.Spa))
            return new(404, "Không tìm thấy dịch vụ.");
        if (!ReviewRules.ValidRating(rating) || !ReviewRules.ValidComment(comment) || !ValidTitle(title))
            return new(422, "Chọn từ 1 đến 5 sao và nhập tối đa 1500 ký tự.");

        var spa = source == ReviewSource.Spa;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var acquired = await locks.AcquireMultipleAsync([ApplicationLockResource.AdminInvariant, ApplicationLockResource.ForReview(sourceId, spa)], cancellationToken: ct);
        if (!acquired.IsAcquired) return new(acquired.HttpStatusCode ?? 503, "Chưa thể lưu đánh giá, vui lòng thử lại.");

        var owner = await eligibility.ActiveCustomer(userId, ct);
        if (owner is not Guid customerId) return new(404, "Không tìm thấy dịch vụ.");
        var state = spa ? await eligibility.Grooming(userId, sourceId, ct) : await eligibility.Stay(userId, sourceId, ct);
        if (state is null) return new(404, "Không tìm thấy dịch vụ.");
        if (state.State == ReviewEligibilityState.Submitted)
        {
            var existing = spa
                ? await db.GroomingReviews.AsNoTracking().Where(r => r.AppointmentId == sourceId && r.CustomerId == customerId)
                    .Select(r => r.Id).SingleAsync(ct)
                : await db.StayReviews.AsNoTracking().Where(r => r.BookingId == sourceId && r.CustomerId == customerId)
                    .Select(r => r.Id).SingleAsync(ct);
            await transaction.CommitAsync(ct);
            return new(200, "Bạn đã gửi đánh giá cho dịch vụ này.", existing);
        }
        if (!state.CanSubmit) return new(409, "Dịch vụ chưa đủ điều kiện hoặc đã hết hạn đánh giá.");

        var now = clock.GetUtcNow().UtcDateTime;
        if (!ReviewRules.Evaluate(state.EligibleAtUtc, false, now).CanSubmit)
            return new(409, "Đã hết hạn đánh giá.");
        var prepared = await media.Prepare(photos, ct);
        if (prepared.Status != 200) return new(prepared.Status, prepared.Message);
        var id = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        var invitation = await SqlReviewInvitations.For(db, source, sourceId).SingleOrDefaultAsync(i => i.CustomerId == customerId, ct);
        if (invitation is not null) invitation.StoppedAtUtc = now;
        title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        var text = ReviewRules.NormalizeComment(comment);
        if (spa)
        {
            var a = await db.Set<GroomingAppointment>().AsNoTracking().Include(x => x.Lines)
                .SingleAsync(x => x.Id == sourceId && x.CustomerId == customerId, ct);
            var snapshot = JsonSerializer.Serialize(new
            {
                version = 1, capturedAtUtc = now, eligibleAtUtc = state.EligibleAtUtc,
                a.PetId, a.PetName, a.StartsAtUtc, a.WorkEndedAtUtc, a.HandedOverAtUtc, a.BookingPetItemId,
                services = a.Lines.OrderBy(x => x.Id)
                    .Select(x => new { x.ServiceId, x.Name, x.Components, status = x.Status.ToString() }).ToArray()
            });
            db.GroomingReviews.Add(new()
            {
                Id = id, AppointmentId = sourceId, CustomerId = customerId, Rating = (byte)rating,
                Title = title, Comment = text, LatestRevisionNumber = 1, PublishedRevisionNumber = 1,
                PublishedAtUtc = now, ModerationStatus = PublicStatus, ServiceSnapshotJson = invitation?.ServiceSnapshotJson ?? snapshot,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        else
        {
            var b = await db.Bookings.AsNoTracking().SingleAsync(x => x.Id == sourceId && x.CustomerId == customerId, ct);
            var items = await db.BookingPetItems.AsNoTracking().Where(x => x.BookingId == sourceId &&
                x.StayItemStatus == "CHECKED_OUT").OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.PetId, x.PetSpeciesSnapshot }).ToArrayAsync(ct);
            var served = items.Select(x => x.Id).ToArray();
            var types = await (from stay in db.StayRecords.AsNoTracking() join room in db.Rooms.AsNoTracking() on stay.AssignedRoomId equals room.Id
                where served.Contains(stay.BookingPetItemId) && stay.StayStatus == "CHECKED_OUT" select room.RoomTypeId).Distinct().ToArrayAsync(ct);
            var allocationTypes = await (from allocation in db.RoomAllocations.AsNoTracking() join room in db.Rooms.AsNoTracking() on allocation.RoomId equals room.Id
                where served.Contains(allocation.BookingPetItemId) select room.RoomTypeId).Distinct().ToArrayAsync(ct);
            // Conservative attribution: mixed/unknown actual room or allocation history is overall only.
            Guid? actualType = types.Length == 1 && allocationTypes.Length == 1 && allocationTypes[0] == types[0] ? types[0] : null;
            var snapshot = JsonSerializer.Serialize(new
            {
                version = 1, capturedAtUtc = now, eligibleAtUtc = state.EligibleAtUtc,
                b.BookingCode, b.ActualCheckInAtUtc, b.ActualCheckOutAtUtc, actualRoomTypeId = actualType, pets = items.Select(i => new { i.PetId, i.PetSpeciesSnapshot })
            });
            db.StayReviews.Add(new()
            {
                Id = id, BookingId = sourceId, CustomerId = customerId, RoomTypeId = invitation is null ? actualType : invitation.RoomTypeId, Rating = (byte)rating,
                Title = title, Comment = text, LatestRevisionNumber = 1, PublishedRevisionNumber = 1,
                PublishedAtUtc = now, ModerationStatus = PublicStatus, ServiceSnapshotJson = invitation?.ServiceSnapshotJson ?? snapshot,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        db.ReviewRevisions.Add(new()
        {
            Id = revisionId, StayReviewId = spa ? null : id, GroomingReviewId = spa ? id : null,
            RevisionNumber = 1, Rating = (byte)rating, Title = title, Comment = text, ModerationStatus = PublicStatus,
            CreatedByUserId = userId, CreatedAtUtc = now
        });
        await media.Attach(revisionId, null, photos, prepared.Images, now, ct);
        db.InAppNotifications.Add(new() { RecipientUserId = userId, NotificationType = "REVIEW_SUBMITTED", Priority = "NORMAL",
            Title = "Đã đăng đánh giá", MessageBody = "Cảm ơn bạn đã chia sẻ trải nghiệm tại MyPet.",
            TargetEntityType = SqlReviewInvitations.Target(source), TargetEntityId = sourceId.ToString("D"),
            DeduplicationKey = $"review:submitted:{id:N}", CreatedAtUtc = now });
        db.AuditLogs.Add(new()
        {
            ActorType = "USER", ActorUserId = userId, ActorRoleSnapshot = "CUSTOMER",
            OccurredAtUtc = now, ActionCode = "REVIEW_SUBMITTED", EntityType = spa ? "GroomingReview" : "StayReview",
            EntityId = id.ToString("D"), Summary = "Đã đăng công khai đánh giá dịch vụ, phiên bản 1."
        });
        await SqlReviewAttention.Once(db, source, sourceId, id, (byte)rating, now, ct);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new(201, "Đã đăng đánh giá.", id);
        }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return new(409, "Dịch vụ đã có đánh giá hoặc đang được xử lý. Vui lòng tải lại.");
        }
    }
}
