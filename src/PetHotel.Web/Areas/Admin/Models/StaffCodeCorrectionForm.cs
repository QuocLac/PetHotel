namespace PetHotel.Web.Areas.Admin.Models;

// Only NewStaffCode, ExpectedStaffCode, and Reason are accepted from form posts.
// Caller identity, role, target status and security stamps always come from server.
public sealed class StaffCodeCorrectionForm
{
    public string? ExpectedStaffCode { get; set; }
    public string? NewStaffCode { get; set; }
    public string? Reason { get; set; }
}

public sealed class StaffCodeCorrectionPage
{
    public Guid TargetUserId { get; set; }
    public string FullName { get; set; } = "";
    public string CurrentStaffCode { get; set; } = "";
    public string AccountStatus { get; set; } = "";
    public bool IsReadOnly { get; set; }
    public StaffCodeCorrectionForm Form { get; set; } = new();
}
