namespace PetHotel.Infrastructure.Domain;

public sealed class GroomingCategory
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class GroomingService
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public GroomingCategory Category { get; set; } = null!;
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? CoverPath { get; set; }
    public bool IsPackage { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? HotelAddonServiceId { get; set; }
    public List<GroomingRate> Rates { get; set; } = [];
    public List<GroomingPackageItem> Components { get; set; } = [];
}

public sealed class GroomingPackageItem
{
    public Guid PackageId { get; set; }
    public Guid ServiceId { get; set; }
    public GroomingService Service { get; set; } = null!;
}

public sealed class GroomingRate
{
    public Guid Id { get; set; }
    public Guid ServiceId { get; set; }
    public string Species { get; set; } = "";
    public string Coat { get; set; } = "";
    public decimal FromKg { get; set; }
    public decimal? UnderKg { get; set; }
    public decimal Price { get; set; }
    public int Minutes { get; set; }
    public int BufferMinutes { get; set; }
    public bool IsActive { get; set; } = true;
}
