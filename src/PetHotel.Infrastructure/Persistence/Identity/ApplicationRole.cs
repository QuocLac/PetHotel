using Microsoft.AspNetCore.Identity;

namespace PetHotel.Infrastructure.Persistence.Identity;

public sealed class ApplicationRole : IdentityRole<Guid>
{
    public string? Description { get; set; }
    public bool IsSystemRole { get; set; } = true;
}
