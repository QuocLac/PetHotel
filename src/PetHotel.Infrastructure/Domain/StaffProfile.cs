namespace PetHotel.Infrastructure.Domain;

public sealed class StaffProfile
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string StaffCode { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public bool IsActiveDuty { get; set; } = true;
    public DateOnly? HiredDate { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
