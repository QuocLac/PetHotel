namespace PetHotel.Infrastructure.Domain;

public enum PriceService { All, Stay, Spa, Addon }
public enum PriceAdjustment { Percent, Amount, FixedPrice }

public sealed class BusinessPriceProgram
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public PriceService Service { get; set; }
    public List<BusinessPriceTarget> Targets { get; set; } = [];
    public string? Species { get; set; }
    public decimal? MinWeightKg { get; set; }
    public decimal? MaxWeightKg { get; set; }
    public int? MinMinutes { get; set; }
    public int? MaxMinutes { get; set; }
    public int? MinPets { get; set; }
    public int? MaxPets { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int Weekdays { get; set; } = 127;
    public TimeOnly? FromTime { get; set; }
    public TimeOnly? ToTime { get; set; }
    public PriceAdjustment Adjustment { get; set; }
    public decimal Value { get; set; }
    public int Priority { get; set; }
    public bool Stackable { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? StoppedAtUtc { get; set; }
    public string? StopReason { get; set; }
}

public sealed class BusinessPriceTarget
{
    public Guid ProgramId { get; set; }
    public Guid CatalogId { get; set; }
}
