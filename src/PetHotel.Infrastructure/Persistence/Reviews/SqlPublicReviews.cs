using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Reviews;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public sealed record PublicReview(Guid Id, ReviewSource Source, byte Rating, string? Title, string Comment,
    DateTime SubmittedAtUtc, DateTime? PublishedAtUtc, string? Reply, bool ReplyForEarlierVersion)
{
    public bool VerifiedExperience { get; init; }
    public IReadOnlyList<Guid> PhotoIds { get; init; } = [];
}
public sealed record PublicReviewPage(IReadOnlyList<PublicReview> Items, ReviewRatingSummary Summary, int Page, int PageSize);

/// <summary>Only visible content under post-moderation, without private customer or service source identifiers.
/// Room-specific results require captured actual room and allocation evidence.</summary>
public sealed class SqlPublicReviews(AppDbContext db)
{
    private sealed class VisibleReview
    {
        public Guid Id { get; init; }
        public Guid? RevisionId { get; init; }
        public ReviewSource Source { get; init; }
        public byte Rating { get; init; }
        public string? Title { get; init; }
        public string Comment { get; init; } = "";
        public DateTime SubmittedAtUtc { get; init; }
        public DateTime? PublishedAtUtc { get; init; }
        public string? Reply { get; init; }
        public bool VerifiedExperience { get; init; }
        public bool ReplyForEarlierVersion { get; init; }
    }

    private IQueryable<VisibleReview> Visible(ReviewSource? source, Guid? roomTypeId)
    {
        var stay = from root in db.StayReviews.AsNoTracking()
                   join revision in db.ReviewRevisions.AsNoTracking()
                     on new { RootId = (Guid?)root.Id, Number = root.PublishedRevisionNumber }
                     equals new { RootId = revision.StayReviewId, Number = (int?)revision.RevisionNumber }
                   where root.WithdrawnAtUtc == null && root.ModerationStatus == PublicStatus &&
                         revision.ModerationStatus == PublicStatus && (!roomTypeId.HasValue || root.RoomTypeId == roomTypeId)
                   select new VisibleReview { Id = root.Id, RevisionId = (Guid?)revision.Id, Source = ReviewSource.Stay, Rating = revision.Rating, Title = revision.Title, Comment = revision.Comment,
                       SubmittedAtUtc = revision.CreatedAtUtc, PublishedAtUtc = root.PublishedAtUtc, Reply = root.StaffPublicReply,
                       VerifiedExperience = root.ServiceSnapshotJson != null, ReplyForEarlierVersion = root.StaffPublicReply != null && root.ReplyRevisionNumber != root.PublishedRevisionNumber };
        var legacy = from root in db.StayReviews.AsNoTracking()
                     where root.LatestRevisionNumber == 0 && root.PublishedRevisionNumber == null &&
                           root.WithdrawnAtUtc == null && root.ModerationStatus == PublicStatus && !roomTypeId.HasValue
                     select new VisibleReview { Id = root.Id, RevisionId = (Guid?)null, Source = ReviewSource.Stay, Rating = root.Rating, Title = root.Title, Comment = root.Comment,
                         SubmittedAtUtc = root.CreatedAtUtc, PublishedAtUtc = root.ModeratedAtUtc, Reply = root.StaffPublicReply,
                         VerifiedExperience = false, ReplyForEarlierVersion = false };
        var spa = from root in db.GroomingReviews.AsNoTracking()
                  join revision in db.ReviewRevisions.AsNoTracking()
                    on new { RootId = (Guid?)root.Id, Number = root.PublishedRevisionNumber }
                    equals new { RootId = revision.GroomingReviewId, Number = (int?)revision.RevisionNumber }
                  where root.WithdrawnAtUtc == null && root.ModerationStatus == PublicStatus &&
                        revision.ModerationStatus == PublicStatus && !roomTypeId.HasValue
                  select new VisibleReview { Id = root.Id, RevisionId = (Guid?)revision.Id, Source = ReviewSource.Spa, Rating = revision.Rating, Title = revision.Title, Comment = revision.Comment,
                      SubmittedAtUtc = revision.CreatedAtUtc, PublishedAtUtc = root.PublishedAtUtc, Reply = root.StaffPublicReply,
                       VerifiedExperience = root.ServiceSnapshotJson != null, ReplyForEarlierVersion = root.StaffPublicReply != null && root.ReplyRevisionNumber != root.PublishedRevisionNumber };
        return source switch
        {
            ReviewSource.Stay => stay.Concat(legacy),
            ReviewSource.Spa => spa,
            null => stay.Concat(legacy).Concat(spa),
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
    }

    public async Task<PublicReviewPage> Read(ReviewSource? source, int page, int pageSize, CancellationToken ct, Guid? roomTypeId = null, int? stars = null)
    {
        var query = Visible(source, roomTypeId);
        page = Math.Clamp(page, 1, 100_000);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var groups = await query.GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.LongCount() }).ToListAsync(ct);
        var counts = groups.ToDictionary(g => (int)g.Rating, g => g.Count);
        var summary = new ReviewRatingSummary(counts.GetValueOrDefault(1), counts.GetValueOrDefault(2),
            counts.GetValueOrDefault(3), counts.GetValueOrDefault(4), counts.GetValueOrDefault(5));
        var filtered = stars.HasValue ? query.Where(r => r.Rating == stars.Value) : query;
        var rows = await filtered.OrderByDescending(r => r.PublishedAtUtc ?? r.SubmittedAtUtc)
            .ThenByDescending(r => r.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .ToArrayAsync(ct);
        var revisions = rows.Where(r => r.RevisionId.HasValue).Select(r => r.RevisionId!.Value).ToArray();
        var links = await db.ReviewRevisionMedia.AsNoTracking().Where(l => revisions.Contains(l.RevisionId))
            .OrderBy(l => l.Position).Select(l => new { l.RevisionId, l.MediaId }).ToArrayAsync(ct);
        var photos = links.ToLookup(l => l.RevisionId, l => l.MediaId);
        var items = rows.Select(r => new PublicReview(r.Id, r.Source, r.Rating, r.Title, r.Comment, r.SubmittedAtUtc, r.PublishedAtUtc, r.Reply, r.ReplyForEarlierVersion)
            { VerifiedExperience = r.VerifiedExperience, PhotoIds = r.RevisionId is Guid id ? photos[id].ToArray() : [] }).ToArray();
        return new(items, summary, page, pageSize);
    }

    internal async Task<QualitySummary> Measure(AnalyticsPeriod period, string service, CancellationToken ct)
    {
        var lower = period.StartUtc;
        var upper = period.EndUtc;
        var source = service == "stay" ? ReviewSource.Stay : service == "spa" ? ReviewSource.Spa : (ReviewSource?)null;
        var visible = Visible(source, null).Where(r => (r.PublishedAtUtc ?? r.SubmittedAtUtc) >= lower &&
            (r.PublishedAtUtc ?? r.SubmittedAtUtc) < upper);
        var groups = await visible.GroupBy(r => r.Rating)
            .Select(g => new { Rating = (int)g.Key, Count = g.Count(), Replied = g.Count(r => r.Reply != null) }).ToArrayAsync(ct);
        var stars = Enumerable.Range(1, 5).Select(n =>
        {
            var row = groups.SingleOrDefault(g => g.Rating == n);
            return new StarCount(n, row?.Count ?? 0, row?.Replied ?? 0);
        }).ToArray();
        var trend = await visible.GroupBy(r => new { r.Source, Day = (r.PublishedAtUtc ?? r.SubmittedAtUtc).AddHours(7).Date })
            .Select(g => new { g.Key.Day, g.Key.Source, Count = g.Count(), Average = g.Average(r => (decimal)r.Rating) })
            .ToArrayAsync(ct);
        var stay = db.StayReviews.AsNoTracking();
        var spa = db.GroomingReviews.AsNoTracking();
        var hidden = (source == ReviewSource.Spa ? 0 : await stay.CountAsync(r => r.ModerationStatus == "HIDDEN" &&
            r.ModeratedAtUtc >= lower && r.ModeratedAtUtc < upper, ct)) +
            (source == ReviewSource.Stay ? 0 : await spa.CountAsync(r => r.ModerationStatus == "HIDDEN" &&
            r.ModeratedAtUtc >= lower && r.ModeratedAtUtc < upper, ct));
        var withdrawn = (source == ReviewSource.Spa ? 0 : await stay.CountAsync(r => r.WithdrawnAtUtc >= lower && r.WithdrawnAtUtc < upper, ct)) +
            (source == ReviewSource.Stay ? 0 : await spa.CountAsync(r => r.WithdrawnAtUtc >= lower && r.WithdrawnAtUtc < upper, ct));
        var reports = await (from report in db.Set<PetHotel.Infrastructure.Domain.ReviewReport>().AsNoTracking()
            join revision in db.ReviewRevisions on report.ReviewRevisionId equals revision.Id
            where report.CreatedAtUtc >= lower && report.CreatedAtUtc < upper &&
                (source == null || source == ReviewSource.Stay && revision.StayReviewId != null ||
                 source == ReviewSource.Spa && revision.GroomingReviewId != null)
            select report.Id).CountAsync(ct);
        var linked = await (from link in db.Set<PetHotel.Infrastructure.Domain.ReviewSupportLink>().AsNoTracking()
            join request in db.SupportRequests on link.SupportRequestId equals request.Id
            where request.CreatedAtUtc >= lower && request.CreatedAtUtc < upper &&
                (source == null || source == ReviewSource.Stay && link.StayReviewId != null ||
                 source == ReviewSource.Spa && link.GroomingReviewId != null)
            select link.SupportRequestId).Distinct().CountAsync(ct);
        return new(stars, trend.OrderBy(x => x.Day).Select(x => new ReviewTrend(DateOnly.FromDateTime(x.Day),
            x.Source == ReviewSource.Stay ? "stay" : "spa", x.Count, x.Average)).ToArray(), hidden, withdrawn, reports, linked);
    }
}
