namespace PetHotel.Infrastructure.Domain;

public sealed class Amenity
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public bool IsFilterable { get; set; } = true;
    public bool IsActive { get; set; } = true;
}
