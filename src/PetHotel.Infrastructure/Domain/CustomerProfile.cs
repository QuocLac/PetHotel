namespace PetHotel.Infrastructure.Domain;

public sealed class CustomerProfile
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string? PhoneSecondary { get; set; }
    public string? ZaloPhone { get; set; }
    public string? AddressLine { get; set; }
    public string? District { get; set; }
    public string? City { get; set; }
    public string PreferredContactMethod { get; set; } = "PHONE";
    public string? InternalStaffNote { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
