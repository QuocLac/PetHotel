namespace PetHotel.Infrastructure.Domain;

/// <summary>Re-encoded private review media. Bytes never appear in list projections.</summary>
public sealed class ReviewMedia
{
    public Guid Id { get; set; }
    public Guid OriginalRevisionId { get; set; }
    public byte[] Image { get; set; } = [];
    public byte[] Thumbnail { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
}
