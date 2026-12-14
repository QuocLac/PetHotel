namespace PetHotel.Infrastructure.Domain;

// Pet-owned album relationship; bytes and lifecycle remain in the shared MediaAsset system.
public sealed class PetPhoto
{
    public Guid MediaAssetId { get; set; }
    public Guid PetId { get; set; }
    public string? Caption { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
