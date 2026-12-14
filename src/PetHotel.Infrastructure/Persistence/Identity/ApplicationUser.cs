using Microsoft.AspNetCore.Identity;

namespace PetHotel.Infrastructure.Persistence.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public string? AvatarStorageKey { get; set; }
    public string AccountStatus { get; set; } = "ACTIVE";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? DeactivatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}
