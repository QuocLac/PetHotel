namespace PetHotel.Infrastructure.Domain;

/// <summary>An immutable ordered attachment to a particular content revision.</summary>
public sealed class ReviewRevisionMedia
{
    public Guid RevisionId { get; set; }
    public Guid MediaId { get; set; }
    public int Position { get; set; }
}
