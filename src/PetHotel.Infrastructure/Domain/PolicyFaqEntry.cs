namespace PetHotel.Infrastructure.Domain;

public sealed class PolicyFaqEntry
{
    public Guid Id { get; set; }
    public string EntryCode { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TitleOrQuestion { get; set; } = string.Empty;
    public string ApprovedBodyOrAnswer { get; set; } = string.Empty;
    public string VersionTag { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
    public bool IsCurrentVersion { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
