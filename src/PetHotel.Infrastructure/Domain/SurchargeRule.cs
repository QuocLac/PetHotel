namespace PetHotel.Infrastructure.Domain;

public sealed class SurchargeRule
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string RuleCategory { get; set; } = string.Empty;
    public string CalculationMethod { get; set; } = string.Empty;
    public decimal? FlatAmountVnd { get; set; }
    public decimal? RatePercent { get; set; }
    public DateOnly? AppliesFromDate { get; set; }
    public DateOnly? AppliesToDate { get; set; }
    public TimeOnly? TriggerTimeStart { get; set; }
    public TimeOnly? TriggerTimeEnd { get; set; }
    public string? Description { get; set; }
    public bool IsPubliclyListed { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
