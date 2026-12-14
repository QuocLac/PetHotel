using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Admin.Models.Pets;

public sealed class AdminPetForm : PetForm { public Guid? OwnerId { get; set; } }
public sealed class AdminPetTarget
{
    public Guid? OwnerId { get; set; }
    public string? Reason { get; set; }
    public string? Version { get; set; }
    public string? OwnerVersion { get; set; }
    public Guid? ContactId { get; set; }
}
public sealed class AdminSearchForm
{
    public string? Query { get; set; }
    public string? Reason { get; set; }
    public int Page { get; set; } = 1;
}
public sealed record AdminSearchPage(AdminSearchForm Form, PetHotel.Infrastructure.Application.Pets.PetList? List = null);
