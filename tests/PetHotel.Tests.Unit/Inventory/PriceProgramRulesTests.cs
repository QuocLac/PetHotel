using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Inventory;

public sealed class PriceProgramRulesTests
{
    private static readonly DateOnly Saturday = new(2026, 11, 28);
    private static readonly Guid Room = Guid.Parse("d266e127-2ed9-423a-aec9-e76d8ec3f612");
    private static readonly Guid Version = Guid.Parse("1a739259-5ed9-4c0b-be38-4646adb62155");

    [Fact]
    public void ScopeRespectsLocalDateWeekdayTimeWeightAndPetCount()
    {
        var rule = Program(PriceAdjustment.Percent, 15, 5);
        rule.Service = PriceService.Stay;
        rule.Targets.Add(new() { CatalogId = Room });
        rule.Weekdays = 1 << (int)DayOfWeek.Saturday;
        rule.Species = "DOG";
        rule.MinWeightKg = 5m;
        rule.MinPets = 2;
        rule.FromTime = new TimeOnly(11, 0);
        rule.ToTime = new TimeOnly(14, 0);
        var context = Context(new(11, 0));
        Assert.True(PricePrograms.Valid(rule));
        var quote = Assert.IsType<AgreedUnitPrice>(PricePrograms.Apply(Version, 200_000m, context, [rule]));
        Assert.Equal(230_000m, quote.Amount);
        Assert.Equal(Version, quote.BaseVersion);
        Assert.Single(quote.Programs, p => p.Id == rule.Id && p.Before == 200_000m && p.After == 230_000m);
        Assert.False(PricePrograms.Matches(rule, context with { Day = Saturday.AddDays(1) }));
        Assert.False(PricePrograms.Matches(rule, context with { Time = new TimeOnly(14, 0) }));
        Assert.False(PricePrograms.Matches(rule, context with { Time = null }));
        Assert.False(PricePrograms.Matches(rule, context with { Weight = 4.99m }));
        Assert.False(PricePrograms.Matches(rule, context with { Pets = 1 }));
        Assert.False(PricePrograms.Matches(rule, context with { Service = PriceService.Spa }));
    }

    [Fact]
    public void ExclusiveWinnerAndCombinableProgramsProduceDeterministicSnapshots()
    {
        var higher = Program(PriceAdjustment.Percent, 10, 10);
        var lower = Program(PriceAdjustment.Amount, -5_000, 8);
        var exclusive = Program(PriceAdjustment.FixedPrice, 50_000, 9);
        var context = Context();
        higher.Stackable = true;
        lower.Stackable = true;
        var combined = PricePrograms.Apply(Version, 200_000, context, [lower, exclusive, higher])!;
        Assert.Equal(215_000, combined.Amount);
        Assert.Equal(new[] { higher.Id, lower.Id }, combined.Programs.Select(x => x.Id));
        Assert.Equal(combined.Snapshot(), PricePrograms.Apply(Version, 200_000, context, [higher, lower, exclusive])!.Snapshot());
        exclusive.Priority = 11;
        Assert.Equal(50_000, PricePrograms.Apply(Version, 200_000, context, [higher, lower, exclusive])?.Amount);
        exclusive.Stackable = true;
        Assert.False(PricePrograms.Valid(exclusive));
    }

    [Fact]
    public void ProgramsRejectNegativePricesAndOnlyConflictAcrossIntersectingScopes()
    {
        var a = Program(PriceAdjustment.Amount, -200, 10);
        var b = Program(PriceAdjustment.Percent, 10, 10);
        Assert.Null(PricePrograms.Apply(Version, 100, Context(), [a]));
        Assert.True(PricePrograms.Conflicts(a, b));
        a.FromTime = new(10, 0);
        a.ToTime = new(11, 0);
        b.FromTime = new(11, 0);
        Assert.False(PricePrograms.Conflicts(a, b));
        b.FromTime = new(10, 59);
        Assert.True(PricePrograms.Conflicts(a, b));
        b.Weekdays = 1 << (int)DayOfWeek.Monday;
        Assert.False(PricePrograms.Conflicts(a, b));
        var rounded = Program(PriceAdjustment.Percent, -50, 1);
        Assert.Equal(51, PricePrograms.Apply(Version, 101, Context(), [rounded])?.Amount);
    }

    [Fact]
    public void RateStatusSeparatesExpirySchedulingAndRetirement()
    {
        Assert.Equal("Đã ngừng", PricingRules.EffectiveStatus(false, Saturday, null, Saturday));
        Assert.Equal("Chưa đến ngày áp dụng", PricingRules.EffectiveStatus(true, Saturday.AddDays(1), null, Saturday));
        Assert.Equal("Đã hết hiệu lực", PricingRules.EffectiveStatus(true, null, Saturday.AddDays(-1), Saturday));
        Assert.Equal("Có hiệu lực", PricingRules.EffectiveStatus(true, Saturday, Saturday, Saturday));
        Assert.Equal("Có hiệu lực", PricingRules.EffectiveStatus(true, null, null, Saturday));
    }

    private static PriceContext Context(TimeOnly? time = null) =>
        new(PriceService.Stay, Room, Saturday, time, "DOG", 5m, 1_440, 2);

    private static BusinessPriceProgram Program(PriceAdjustment kind, decimal amount, int priority) =>
        new() { Id = Guid.NewGuid(), Name = "Chương trình", From = Saturday, To = Saturday.AddDays(1), Adjustment = kind, Value = amount, Priority = priority };
}
