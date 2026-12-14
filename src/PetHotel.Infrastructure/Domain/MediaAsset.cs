namespace PetHotel.Infrastructure.Domain;

public sealed class MediaAsset
{
    public Guid Id { get; set; }
    public Guid? OwnerCustomerId { get; set; }
    public Guid UploadedByUserId { get; set; }
    public string AssetCategory { get; set; } = string.Empty;
    public string VisibilityScope { get; set; } = string.Empty;
    public string MediaKind { get; set; } = string.Empty;
    public string StorageProvider { get; set; } = string.Empty;
    public string StorageObjectKey { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public string LifecycleStatus { get; set; } = "PENDING_UPLOAD";
    public DateTime? RetentionExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
}
