using PetHotel.Infrastructure.Application.Pets;

namespace PetHotel.Web.Areas.Staff.Models.Pets;

public sealed class StaffPetForm
{
    [System.ComponentModel.DataAnnotations.Range(1,1000)]
    public int Page { get; set; } = 1;
    public string? PetCode { get; set; }
    public string? Reason { get; set; }
    public string? WorkKind { get; set; }
    public Guid? WorkId { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Version { get; set; }
    public string? OwnerVersion { get; set; }
    public WorkLink Link() => new(WorkKind, WorkId);
}
public sealed record StaffPetPage(StaffPetForm Form, PetData? Pet = null, string? Message = null);
