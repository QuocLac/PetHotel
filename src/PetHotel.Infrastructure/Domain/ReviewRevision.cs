namespace PetHotel.Infrastructure.Domain;

/// <summary>One immutable customer content version with its moderation result.</summary>
public sealed class ReviewRevision
{
    public Guid Id { get; set; }
    public Guid? StayReviewId { get; set; }
    public Guid? GroomingReviewId { get; set; }
    public int RevisionNumber { get; set; }
    public byte Rating { get; set; }
    public string? Title { get; set; }
    public string Comment { get; set; } = string.Empty;
    public string ModerationStatus { get; set; } = "PENDING";
    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? ModeratedByUserId { get; set; }
    public DateTime? ModeratedAtUtc { get; set; }
    public string? ModerationReason { get; set; }
}
