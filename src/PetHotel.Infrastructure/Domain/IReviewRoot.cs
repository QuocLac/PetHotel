namespace PetHotel.Infrastructure.Domain;

public interface IReviewRoot
{
    Guid Id { get; }
    Guid CustomerId { get; }
    byte Rating { get; set; }
    string? Title { get; set; }
    string Comment { get; set; }
    string ModerationStatus { get; set; }
    Guid? ModeratedByUserId { get; set; }
    DateTime? ModeratedAtUtc { get; set; }
    string? ModerationReason { get; set; }
    string? StaffPublicReply { get; set; }
    DateTime? RepliedAtUtc { get; set; }
    int? ReplyRevisionNumber { get; set; }
    DateTime CreatedAtUtc { get; }
    DateTime UpdatedAtUtc { get; set; }
    int LatestRevisionNumber { get; set; }
    int? PublishedRevisionNumber { get; set; }
    DateTime? PublishedAtUtc { get; set; }
    DateTime? WithdrawnAtUtc { get; set; }
    byte[] RowVersion { get; }
}
