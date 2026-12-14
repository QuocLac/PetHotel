namespace PetHotel.Infrastructure.Domain;

public sealed class AddonService
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string TargetSpecies { get; set; } = string.Empty;
    public string PricingUnit { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public decimal? MinWeightKg { get; set; }
    public decimal? MaxWeightKg { get; set; }
    public bool IsPubliclyVisible { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
