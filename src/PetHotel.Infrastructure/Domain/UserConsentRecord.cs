namespace PetHotel.Infrastructure.Domain;

public sealed class UserConsentRecord
{
    public Guid Id { get; set; }
    public long ConsentSequence { get; set; }
    public Guid UserId { get; set; }
    public string ConsentType { get; set; } = string.Empty;
    public string PolicyEntryCode { get; set; } = string.Empty;
    public string PolicyVersion { get; set; } = string.Empty;
    public bool IsGranted { get; set; }
    public string SourceChannel { get; set; } = string.Empty;
    public string? IpAddressHash { get; set; }
    public string? IpHashKeyVersion { get; set; }
    public DateTime ActionAtUtc { get; set; }
}
