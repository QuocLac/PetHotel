using PetHotel.Infrastructure.Application.Admin;
namespace PetHotel.Web.Areas.Admin.Models;
public sealed class StaffCreateForm
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Role { get; set; } = "STAFF";
    public string? JobTitle { get; set; }
    public DateOnly? HiredDate { get; set; }
    public string? InitialPassword { get; set; }
    public StaffCreation Command() => new(FullName,Email,PhoneNumber,Role,null,JobTitle,HiredDate,InitialPassword);
}
public sealed class AdminActionForm
{
    public string? Reason { get; set; }
    public string? NewRole { get; set; }
    public string? JobTitle { get; set; }
    public bool IsActiveDuty { get; set; }
    public string? Version { get; set; }
}
public sealed record UserDetailPage(AdminUser User, string ProtectedVersion, bool IsSelf);
public sealed record UserListPage(PageData<AdminUser> Data, UserSearch Search);
public sealed record AuditListPage(PageData<AdminAudit> Data, AuditSearch Search);
