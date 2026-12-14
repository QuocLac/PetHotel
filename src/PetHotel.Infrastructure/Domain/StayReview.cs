namespace PetHotel.Infrastructure.Domain;

public sealed class StayReview : IReviewRoot
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? RoomTypeId { get; set; }
    public byte Rating { get; set; }
    public string? Title { get; set; }
    public string Comment { get; set; } = string.Empty;
    public string ModerationStatus { get; set; } = "PENDING";
    public Guid? ModeratedByUserId { get; set; }
    public DateTime? ModeratedAtUtc { get; set; }
    public string? ModerationReason { get; set; }
    public string? StaffPublicReply { get; set; }
    public DateTime? RepliedAtUtc { get; set; }
    public int? ReplyRevisionNumber { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    // Version 0 is a legacy review without fabricated revision history.
    public int LatestRevisionNumber { get; set; }
    public int? PublishedRevisionNumber { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? WithdrawnAtUtc { get; set; }
    public string? ServiceSnapshotJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
