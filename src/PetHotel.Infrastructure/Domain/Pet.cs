namespace PetHotel.Infrastructure.Domain;

public sealed class Pet
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string PetCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string? Breed { get; set; }
    public string Sex { get; set; } = string.Empty;
    public bool? IsNeutered { get; set; }
    public DateOnly? BirthDate { get; set; }
    public int? EstimatedAgeMonths { get; set; }
    public decimal WeightKg { get; set; }
    public string? CoatColor { get; set; }
    public string? MicrochipNumber { get; set; }
    public Guid? AvatarMediaAssetId { get; set; }
    public Guid? PreferredEmergencyContactId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
