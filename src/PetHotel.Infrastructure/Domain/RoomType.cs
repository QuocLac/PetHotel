namespace PetHotel.Infrastructure.Domain;

public sealed class RoomType
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string ShortSummary { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TargetSpecies { get; set; } = string.Empty;
    public decimal MinWeightKg { get; set; }
    public decimal MaxWeightKg { get; set; }
    public decimal? MaxCombinedWeightKg { get; set; }
    public int? MaxHeightCm { get; set; }
    public decimal AreaSqm { get; set; }
    public int? LengthCm { get; set; }
    public int? WidthCm { get; set; }
    public int? HeightCm { get; set; }
    public int MaxSlotsPerRoom { get; set; } = 1;
    public string? SuitabilityNote { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsPublished { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
