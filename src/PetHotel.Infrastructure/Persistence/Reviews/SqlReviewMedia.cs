using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Integrations.Media;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Infrastructure.Persistence.Reviews;

public sealed record ReviewPhotoInput(IReadOnlyList<PetPhotoUpload> Files, bool Replace = false);
public sealed record ReviewPhotoResult(int Status, string Message, IReadOnlyList<ProcessedPetPhoto> Images);

public sealed class SqlReviewMedia(AppDbContext db, ReviewImageProcessor processor)
{
    public async Task<ReviewPhotoResult> Prepare(ReviewPhotoInput? input, CancellationToken ct)
    {
        if (input is null || input.Files.Count == 0) return new(200, "", []);
        if (input.Files.Count > ReviewRules.MaxImages) return new(422, "Tối đa 5 ảnh.", []);
        try
        {
            var images = new List<ProcessedPetPhoto>();
            foreach (var file in input.Files)
            {
                var image = await processor.Process(file, ct);
                if (!AvatarRules.ValidLength(image.Image.Length) || !AvatarRules.ValidLength(image.Thumbnail.Length))
                    return new(422, "Ảnh sau xử lý vượt giới hạn.", []);
                images.Add(image);
            }
            return new(200, "", images);
        }
        catch (AvatarInvalidException e) { return new(422, e.Message, []); }
        catch (AvatarBusyException) { return new(503, "MyPet đang xử lý ảnh khác, vui lòng thử lại.", []); }
    }

    internal async Task Attach(Guid revision, Guid? previous, ReviewPhotoInput? input,
        IReadOnlyList<ProcessedPetPhoto> photos, DateTime now, CancellationToken ct)
    {
        // A text-only edit retains the previous attachments. Supplying new images or
        // explicitly replacing with an empty selection replaces the entire selection.
        if (previous.HasValue && photos.Count == 0 && input?.Replace != true)
        {
            var prior = await db.ReviewRevisionMedia.AsNoTracking().Where(m => m.RevisionId == previous)
                .OrderBy(m => m.Position).ToArrayAsync(ct);
            db.ReviewRevisionMedia.AddRange(prior.Select(m => new ReviewRevisionMedia
                { RevisionId = revision, MediaId = m.MediaId, Position = m.Position }));
            return;
        }
        for (var index = 0; index < photos.Count; index++)
        {
            var id = Guid.NewGuid();
            db.ReviewMedia.Add(new() { Id = id, OriginalRevisionId = revision,
                Image = photos[index].Image, Thumbnail = photos[index].Thumbnail, CreatedAtUtc = now });
            db.ReviewRevisionMedia.Add(new() { RevisionId = revision, MediaId = id, Position = index + 1 });
        }
    }

    internal IQueryable<ReviewRevisionMedia> VisibleLinks() =>
        from link in db.ReviewRevisionMedia.AsNoTracking()
        join revision in db.ReviewRevisions.AsNoTracking() on link.RevisionId equals revision.Id
        where revision.ModerationStatus == PublicStatus &&
            (db.StayReviews.Any(r => r.Id == revision.StayReviewId && r.WithdrawnAtUtc == null &&
                r.ModerationStatus == PublicStatus && r.PublishedRevisionNumber == revision.RevisionNumber) ||
             db.GroomingReviews.Any(r => r.Id == revision.GroomingReviewId && r.WithdrawnAtUtc == null &&
                r.ModerationStatus == PublicStatus && r.PublishedRevisionNumber == revision.RevisionNumber))
        select link;

    public Task<byte[]?> Public(Guid id, bool thumb, CancellationToken ct)
    {
        var visible = VisibleLinks();
        return db.ReviewMedia.AsNoTracking().Where(m => m.Id == id && visible.Any(l => l.MediaId == m.Id))
            .Select(m => thumb ? m.Thumbnail : m.Image).SingleOrDefaultAsync(ct);
    }

    public async Task<byte[]?> Private(Guid user, string role, Guid id, bool thumb,
        SqlReviewAccess access, SqlReviewEligibilityReader eligibility, CancellationToken ct)
    {
        if (role == "STAFF") return await access.Responder(user, ct) ? await Public(id, thumb, ct) : null;
        var owner = role == "CUSTOMER" ? await eligibility.ActiveCustomer(user, ct) : null;
        if (role == "ADMIN" ? !await access.Role(user, role, ct) : !owner.HasValue) return null;
        var q = from media in db.ReviewMedia.AsNoTracking()
                join revision in db.ReviewRevisions.AsNoTracking() on media.OriginalRevisionId equals revision.Id
                where media.Id == id && (role == "ADMIN" ||
                    db.StayReviews.Any(r => r.Id == revision.StayReviewId && r.CustomerId == owner) ||
                    db.GroomingReviews.Any(r => r.Id == revision.GroomingReviewId && r.CustomerId == owner))
                select thumb ? media.Thumbnail : media.Image;
        return await q.SingleOrDefaultAsync(ct);
    }
}
