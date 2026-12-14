using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public sealed record ReviewQueueRow(ReviewSource Source, Guid SourceId, string Label, DateTime Date, Guid? ReviewId,
    byte? Rating, string? Status, bool Withdrawn, bool Replied)
{
    public ReviewEligibility? Eligibility { get; init; }
}
public sealed record ReviewQueue(IReadOnlyList<ReviewQueueRow> Items, int Page, bool More);
public sealed record ReviewVersion(int Number, byte Rating, string? Title, string Comment, string Status, DateTime CreatedAtUtc);
public sealed record ReviewWorkspaceDetail(ReviewSource Source, Guid SourceId, string Label, ReviewEligibility? Eligibility,
    Guid? ReviewId, byte? Rating, string? Title, string? Comment, string? Status, string? Reason, bool Withdrawn,
    string? Version, int LatestRevision, int? PublishedRevision, string? Reply, int? ReplyRevision,
    bool CanEdit, IReadOnlyList<ReviewVersion> Revisions)
{
    public IReadOnlyList<Guid> PhotoIds { get; init; } = [];
    public bool CanOptOut { get; init; }
    public IReadOnlyList<ReviewReportItem> Reports { get; init; } = [];
    public IReadOnlyList<ReviewTicketItem> Tickets { get; init; } = [];
}
public sealed class SqlReviewWorkspace(AppDbContext db, TimeProvider clock, SqlReviewEligibilityReader eligibility, SqlReviewAccess access, SqlReviewFollowUp followUp)
{
    public async Task<ReviewQueue?> List(Guid actor, string role, ReviewSource? source, int page, CancellationToken ct, string? filter = null)
    {
        var customer = role == "CUSTOMER" ? await eligibility.ActiveCustomer(actor, ct) : null;
        if (role == "CUSTOMER" ? !customer.HasValue : !await access.Operator(actor, role, ct)) return null;
        const int size = 20; page = Math.Clamp(page, 1, 10000);
        var stays = from booking in db.Bookings.AsNoTracking()
                    join review in db.StayReviews.AsNoTracking() on booking.Id equals review.BookingId into reviews
                    from review in reviews.DefaultIfEmpty()
                    where role == "CUSTOMER" ? booking.CustomerId == customer && (booking.BookingStatus == "CHECKED_OUT" || review != null)
                        : review != null && (role == "ADMIN" || review.WithdrawnAtUtc == null && review.ModerationStatus == PublicStatus)
                    select new { Source = ReviewSource.Stay, SourceId = booking.Id, Label = role == "STAFF" ? "Lưu trú" : booking.BookingCode,
                        Date = booking.ActualCheckOutAtUtc ?? booking.UpdatedAtUtc, ReviewId = (Guid?)review!.Id,
                        Rating = (byte?)review.Rating, Status = (string?)review.ModerationStatus,
                        Withdrawn = review.WithdrawnAtUtc != null, Replied = review.StaffPublicReply != null };
        var spa = from appointment in db.Set<GroomingAppointment>().AsNoTracking()
                  join review in db.GroomingReviews.AsNoTracking() on appointment.Id equals review.AppointmentId into reviews
                  from review in reviews.DefaultIfEmpty()
                  where role == "CUSTOMER" ? appointment.CustomerId == customer &&
                      (appointment.HandedOverAtUtc != null || review != null)
                      : review != null && (role == "ADMIN" || review.WithdrawnAtUtc == null && review.ModerationStatus == PublicStatus)
                  select new { Source = ReviewSource.Spa, SourceId = appointment.Id, Label = "Spa & chăm sóc lông",
                      Date = appointment.HandedOverAtUtc ?? appointment.StartsAtUtc, ReviewId = (Guid?)review!.Id,
                      Rating = (byte?)review.Rating, Status = (string?)review.ModerationStatus,
                      Withdrawn = review.WithdrawnAtUtc != null, Replied = review.StaffPublicReply != null };
        var query = source switch { ReviewSource.Stay => stays, ReviewSource.Spa => spa, null => stays.Concat(spa),
            _ => throw new ArgumentOutOfRangeException(nameof(source)) };
        query = filter switch
        {
            "submitted" => query.Where(x => x.ReviewId != null),
            "pending" or "expired" => query.Where(x => x.ReviewId == null),
            "low" => query.Where(x => x.Rating <= 2 && !x.Withdrawn && x.Status == PublicStatus),
            "unanswered" => query.Where(x => !x.Replied && !x.Withdrawn && x.Status == PublicStatus),
            "answered" => query.Where(x => x.Replied && !x.Withdrawn && x.Status == PublicStatus),
            "hidden" => query.Where(x => !x.Withdrawn && x.Status == "REJECTED_HIDDEN"),
            "withdrawn" => query.Where(x => x.Withdrawn),
            "reported" => query.Where(x => db.ReviewReports.Any(p => p.Status == "OPEN" &&
                db.ReviewRevisions.Any(v => v.Id == p.ReviewRevisionId &&
                    (x.Source == ReviewSource.Spa ? v.GroomingReviewId == x.ReviewId : v.StayReviewId == x.ReviewId)))),
            _ => query
        };
        var ordered = query.OrderByDescending(x => x.Date).ThenByDescending(x => x.SourceId);
        var items = new List<ReviewQueueRow>();
        // Historical records without snapshots are evaluated against actual completion.
        var skip = (page - 1) * size;
        var eligibilityFilter = filter is "pending" or "expired";
        var offset = eligibilityFilter ? 0 : skip;
        if (!eligibilityFilter) skip = 0;
        while (items.Count <= size)
        {
            var batch = await ordered.Skip(offset).Take(40).ToArrayAsync(ct);
            if (batch.Length == 0) break;
            offset += batch.Length;
            foreach (var x in batch)
            {
                ReviewEligibility? state = null;
                if (role == "CUSTOMER" && !x.ReviewId.HasValue)
                    state = x.Source == ReviewSource.Spa ? await eligibility.Grooming(actor, x.SourceId, ct) : await eligibility.Stay(actor, x.SourceId, ct);
                if (filter == "pending" && state?.State != ReviewEligibilityState.Eligible ||
                    filter == "expired" && state?.State != ReviewEligibilityState.Expired) continue;
                if (skip > 0) { skip--; continue; }
                items.Add(new ReviewQueueRow(x.Source, x.SourceId, x.Label, x.Date, x.ReviewId, x.Rating, x.Status, x.Withdrawn, x.Replied)
                    { Eligibility = state });
                if (items.Count > size) break;
            }
            if (batch.Length < 40) break;
        }
        return new(items.Take(size).ToArray(), page, items.Count > size);
    }

    public async Task<ReviewWorkspaceDetail?> Detail(Guid actor, string role, ReviewSource source, Guid sourceId, CancellationToken ct)
    {
        var customer = role == "CUSTOMER" ? await eligibility.ActiveCustomer(actor, ct) : null;
        if (role == "CUSTOMER" ? !customer.HasValue : !await access.Operator(actor, role, ct)) return null;
        if (source is not (ReviewSource.Stay or ReviewSource.Spa)) return null;
        var state = role == "CUSTOMER" ? source == ReviewSource.Spa
            ? await eligibility.Grooming(actor, sourceId, ct) : await eligibility.Stay(actor, sourceId, ct) : null;
        if (role == "CUSTOMER" && state is null) return null;
        IReviewRoot? root;
        string label;
        if (source == ReviewSource.Spa)
        {
            label = "Spa & chăm sóc lông";
            root = await db.GroomingReviews.AsNoTracking().SingleOrDefaultAsync(r => r.AppointmentId == sourceId &&
                (role != "CUSTOMER" || r.CustomerId == customer), ct);
        }
        else
        {
            label = role == "STAFF" ? "Lưu trú" : await db.Bookings.AsNoTracking().Where(x => x.Id == sourceId)
                .Select(x => x.BookingCode).SingleOrDefaultAsync(ct) ?? "Lưu trú";
            root = await db.StayReviews.AsNoTracking().SingleOrDefaultAsync(r => r.BookingId == sourceId &&
                (role != "CUSTOMER" || r.CustomerId == customer), ct);
        }
        if (root is null)
        {
            if (role != "CUSTOMER") return null;
            var canOptOut = await SqlReviewInvitations.For(db, source, sourceId).AnyAsync(i => i.CustomerId == customer && i.StoppedAtUtc == null && i.OptedOutAtUtc == null, ct);
            return new(source, sourceId, label, state, null, null, null, null, null, null,
                false, null, 0, null, null, null, false, []) { CanOptOut = canOptOut };
        }
        if (role == "STAFF" && (root.WithdrawnAtUtc.HasValue || root.ModerationStatus != PublicStatus)) return null;
        var revisions = await db.ReviewRevisions.AsNoTracking().Where(r => source == ReviewSource.Spa ? r.GroomingReviewId == root.Id : r.StayReviewId == root.Id)
            .Where(r => role != "STAFF" || r.RevisionNumber == root.PublishedRevisionNumber)
            .OrderByDescending(r => r.RevisionNumber).Take(100)
            .Select(r => new ReviewVersion(r.RevisionNumber, r.Rating, r.Title, r.Comment, r.ModerationStatus, r.CreatedAtUtc)).ToArrayAsync(ct);
        var photoIds = await (from revision in db.ReviewRevisions.AsNoTracking()
            join link in db.ReviewRevisionMedia.AsNoTracking() on revision.Id equals link.RevisionId
            where (source == ReviewSource.Spa ? revision.GroomingReviewId == root.Id : revision.StayReviewId == root.Id) &&
                revision.RevisionNumber == root.LatestRevisionNumber
            orderby link.Position select link.MediaId).ToArrayAsync(ct);
        return new(source, sourceId, label, state, root.Id, root.Rating, root.Title, root.Comment, root.ModerationStatus,
            role == "STAFF" ? null : root.ModerationReason, root.WithdrawnAtUtc.HasValue, Convert.ToBase64String(root.RowVersion),
            root.LatestRevisionNumber, root.PublishedRevisionNumber, root.StaffPublicReply, root.ReplyRevisionNumber,
            role == "CUSTOMER" && ReviewRules.CanEdit(root.CreatedAtUtc, clock.GetUtcNow().UtcDateTime, root.WithdrawnAtUtc.HasValue), revisions) { PhotoIds = photoIds,
            Reports = role == "ADMIN" ? await followUp.Reports(source, root.Id, ct) : [],
            Tickets = await followUp.Tickets(actor, role, source, root.Id, ct) };
    }
}
