using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Web.Areas.Admin.Models.Business;

public sealed class PriceProgramForm
{
    public Guid RequestId { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    public PriceService Service { get; set; }
    public Guid[] Targets { get; set; } = [];
    public string Scope { get; set; } = "";
    public bool ScopeValid => Scope switch
    {
        "all" => Targets.Length == 0,
        "selected" => Service != PriceService.All && Targets.Length is >= 1 and <= 50 && Targets.Distinct().Count() == Targets.Length,
        _ => false
    };
    public string? Species { get; set; }
    [ModelBinder(typeof(InvariantDecimalBinder))] public decimal? MinWeightKg { get; set; }
    [ModelBinder(typeof(InvariantDecimalBinder))] public decimal? MaxWeightKg { get; set; }
    public int? MinMinutes { get; set; }
    public int? MaxMinutes { get; set; }
    public int? MinPets { get; set; }
    public int? MaxPets { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int[] Days { get; set; } = [];
    public TimeOnly? FromTime { get; set; }
    public TimeOnly? ToTime { get; set; }
    public PriceAdjustment Adjustment { get; set; }
    [BindRequired, ModelBinder(typeof(InvariantDecimalBinder))] public decimal Value { get; set; }
    public int Priority { get; set; }
    public bool Stackable { get; set; }

    public bool DaysValid => Days.Length is >= 1 and <= 7 && Days.All(d => d is >= 0 and <= 6);

    public BusinessPriceProgram ToProgram() => new()
    {
        Name = Name.Trim(), Service = Service, Targets = Targets.Select(x => new BusinessPriceTarget { CatalogId = x }).ToList(),
        Species = Species, MinWeightKg = MinWeightKg, MaxWeightKg = MaxWeightKg,
        MinMinutes = MinMinutes, MaxMinutes = MaxMinutes, MinPets = MinPets, MaxPets = MaxPets,
        From = From, To = To, Weekdays = Days.Aggregate(0, (mask, day) => mask | (1 << day)),
        FromTime = FromTime, ToTime = ToTime, Adjustment = Adjustment, Value = Value, Priority = Priority, Stackable = Stackable
    };
}

public sealed class RateRevisionForm
{
    public Guid RequestId { get; set; }
    public string Key { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    [BindRequired, ModelBinder(typeof(InvariantDecimalBinder))] public decimal Amount { get; set; }
    public string? Reason { get; set; }
}

public sealed class PromotionForm
{
    public Guid RequestId { get; set; }
    [Required, StringLength(40)] public string Code { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool Percent { get; set; }
    [BindRequired, ModelBinder(typeof(InvariantDecimalBinder))] public decimal Discount { get; set; }
    [ModelBinder(typeof(InvariantDecimalBinder))] public decimal? Cap { get; set; }
    [BindRequired, ModelBinder(typeof(InvariantDecimalBinder))] public decimal Minimum { get; set; }
    public int MinimumNights { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public int? TotalUses { get; set; }
    public int UsesPerCustomer { get; set; }
    public decimal? Budget { get; set; }
    public Guid? RoomTypeId { get; set; }
    public PromotionAudience Audience { get; set; }
    public bool Holiday { get; set; }
    public bool WithPrograms { get; set; }
    public bool Public { get; set; }
    public bool AutoApply { get; set; }

    public PromotionInput ToInput() => new(Code, Name, Description, Percent, Discount, Cap, Minimum, MinimumNights,
        StartsOn, EndsOn, TotalUses, UsesPerCustomer, Budget, RoomTypeId, Audience, Holiday, WithPrograms, Public) { AutoApply = AutoApply };
}

public sealed class OperatingCostForm
{
    public Guid RequestId { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(500)] public string Reference { get; set; } = "";
    public CostCategory Category { get; set; }
    public CostBehavior Behavior { get; set; }
    public CostService Service { get; set; }
    public CostDriver Driver { get; set; }
    [BindRequired, ModelBinder(typeof(InvariantDecimalBinder))] public decimal Amount { get; set; }
    public DateOnly IncurredOn { get; set; }
    public string? FirstMonth { get; set; }
    public string? LastMonth { get; set; }
    public int DueDay { get; set; }

    public Guid? PromotionCodeId { get; set; }
    public CostInput ToInput() => new(Name, Reference, Category, Behavior, Service, Driver, Amount)
    { PromotionCodeId = PromotionCodeId };
}

public sealed record OperatingCostPage(CostRegister Register, DateOnly Today);
public sealed record OperatingCostDetailPage(CostDetail Detail, DateOnly Today);
