namespace PetHotel.Infrastructure.Domain;
public sealed class ReviewSupportLink
{
    public Guid Id { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid? StayReviewId { get; set; }
    public Guid? GroomingReviewId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
