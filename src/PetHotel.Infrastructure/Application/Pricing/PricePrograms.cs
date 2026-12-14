using System.Text.Json;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Pricing;

public sealed record PriceContext(PriceService Service, Guid CatalogId, DateOnly Day, TimeOnly? Time,
    string Species, decimal Weight, int Minutes, int Pets);

public sealed record AppliedPriceProgram(Guid Id, string Name, decimal Before, decimal After);

public sealed record AgreedUnitPrice(Guid BaseVersion, decimal Original, decimal Amount,
    IReadOnlyList<AppliedPriceProgram> Programs)
{
    public string Snapshot() => JsonSerializer.Serialize(this);

    public static AgreedUnitPrice? Read(string? snapshot)
    {
        if (string.IsNullOrEmpty(snapshot)) return null;
        try { return JsonSerializer.Deserialize<AgreedUnitPrice>(snapshot); }
        catch (JsonException) { return null; }
    }
}

public static class PricePrograms
{
    public static bool Valid(BusinessPriceProgram program) =>
        program.Name is { Length: >= 2 and <= 120 } &&
        Enum.IsDefined(program.Service) && Enum.IsDefined(program.Adjustment) &&
        program.Targets.Count <= 50 && program.Targets.All(target => target.CatalogId != Guid.Empty) &&
        program.Targets.Select(t => t.CatalogId).Distinct().Count() == program.Targets.Count &&
        (program.Service != PriceService.All || program.Targets.Count == 0) &&
        program.Species is null or "DOG" or "CAT" &&
        program.MinWeightKg is null or > 0 and <= 200 && program.MaxWeightKg is null or > 0 and <= 200 &&
        (program.MinWeightKg is null || program.MaxWeightKg is null || program.MinWeightKg <= program.MaxWeightKg) &&
        (program.MinWeightKg is null || decimal.Round(program.MinWeightKg.Value, 2) == program.MinWeightKg) &&
        (program.MaxWeightKg is null || decimal.Round(program.MaxWeightKg.Value, 2) == program.MaxWeightKg) &&
        program.MinMinutes is null or >= 1 and <= 525_600 && program.MaxMinutes is null or >= 1 and <= 525_600 &&
        (program.MinMinutes is null || program.MaxMinutes is null || program.MinMinutes <= program.MaxMinutes) &&
        program.MinPets is null or >= 1 and <= 10 && program.MaxPets is null or >= 1 and <= 10 &&
        (program.MinPets is null || program.MaxPets is null || program.MinPets <= program.MaxPets) &&
        program.From <= program.To && program.To.DayNumber - program.From.DayNumber <= 730 &&
        program.Weekdays is >= 1 and <= 127 && (program.FromTime is null || program.ToTime is null || program.FromTime < program.ToTime) &&
        program.Priority is >= 0 and <= 1000 &&
        (program.Adjustment == PriceAdjustment.Percent
            ? program.Value is >= -100 and <= 300 && program.Value != 0 && decimal.Round(program.Value, 2) == program.Value
            : decimal.Truncate(program.Value) == program.Value && program.Value is >= -1_000_000_000m and <= 1_000_000_000m &&
              (program.Adjustment == PriceAdjustment.FixedPrice
                  ? program.Value >= 0 && !program.Stackable : program.Value != 0));

    public static bool Matches(BusinessPriceProgram p, PriceContext c) =>
        (p.Service == PriceService.All || p.Service == c.Service) &&
        (p.Targets.Count == 0 || p.Targets.Any(t => t.CatalogId == c.CatalogId)) &&
        c.Day >= p.From && c.Day <= p.To && (p.Weekdays & (1 << (int)c.Day.DayOfWeek)) != 0 &&
        (p.FromTime is null || c.Time >= p.FromTime) && (p.ToTime is null || c.Time < p.ToTime) &&
        (p.Species is null || p.Species == c.Species) &&
        (p.MinWeightKg is null || c.Weight >= p.MinWeightKg) && (p.MaxWeightKg is null || c.Weight <= p.MaxWeightKg) &&
        (p.MinMinutes is null || c.Minutes >= p.MinMinutes) && (p.MaxMinutes is null || c.Minutes <= p.MaxMinutes) &&
        (p.MinPets is null || c.Pets >= p.MinPets) && (p.MaxPets is null || c.Pets <= p.MaxPets);

    public static bool Conflicts(BusinessPriceProgram a, BusinessPriceProgram b) =>
        a.Priority == b.Priority && SharesScope(a, b);

    internal static bool SharesScope(BusinessPriceProgram a, BusinessPriceProgram b)
    {
        if ((a.Weekdays & b.Weekdays) == 0 ||
            a.Service != PriceService.All && b.Service != PriceService.All && a.Service != b.Service ||
            a.Targets.Count > 0 && b.Targets.Count > 0 &&
                !a.Targets.Select(t => t.CatalogId).Intersect(b.Targets.Select(t => t.CatalogId)).Any() ||
            a.Species is not null && b.Species is not null && a.Species != b.Species ||
            !Overlap(a.MinWeightKg, a.MaxWeightKg, b.MinWeightKg, b.MaxWeightKg) ||
            !Overlap(a.MinMinutes, a.MaxMinutes, b.MinMinutes, b.MaxMinutes) ||
            !Overlap(a.MinPets, a.MaxPets, b.MinPets, b.MaxPets) ||
            (a.FromTime ?? TimeOnly.MinValue).Ticks >= (b.ToTime?.Ticks ?? TimeSpan.TicksPerDay) ||
            (b.FromTime ?? TimeOnly.MinValue).Ticks >= (a.ToTime?.Ticks ?? TimeSpan.TicksPerDay))
            return false;
        var start = a.From >= b.From ? a.From : b.From;
        var end = a.To <= b.To ? a.To : b.To;
        return Enumerable.Range(0, Math.Max(0, Math.Min(7, end.DayNumber - start.DayNumber + 1)))
            .Any(offset => (a.Weekdays & b.Weekdays & (1 << (int)start.AddDays(offset).DayOfWeek)) != 0);
    }

    private static bool Overlap(decimal? a, decimal? b, decimal? c, decimal? d) =>
        (a ?? 0) <= (d ?? decimal.MaxValue) && (c ?? 0) <= (b ?? decimal.MaxValue);

    public static AgreedUnitPrice? Apply(Guid version, decimal original, PriceContext context,
        IEnumerable<BusinessPriceProgram> programs)
    {
        var eligible = programs.Where(p => Matches(p, context)).OrderByDescending(p => p.Priority).ThenBy(p => p.Id).ToArray();
        var selected = eligible.Length == 0 || !eligible[0].Stackable
            ? eligible.Take(1) : eligible.Where(p => p.Stackable);
        var amount = original;
        var applied = new List<AppliedPriceProgram>();
        foreach (var program in selected)
        {
            var adjusted = Adjust(amount, program);
            if (adjusted is not decimal next) return null;
            applied.Add(new(program.Id, program.Name, amount, next));
            amount = next;
        }
        return new(version, original, amount, applied);
    }

    internal static bool CanStack(decimal original, IEnumerable<BusinessPriceProgram> possibilities)
    {
        var low = original;
        var high = original;
        foreach (var policy in possibilities.Where(x => x.Stackable).OrderByDescending(x => x.Priority).ThenBy(x => x.Id))
        {
            var lower = Adjust(low, policy);
            var upper = Adjust(high, policy);
            if (!lower.HasValue || !upper.HasValue) return false;
            low = Math.Min(low, lower.Value);
            high = Math.Max(high, upper.Value);
        }
        return true;
    }

    public static decimal? Adjust(decimal amount, BusinessPriceProgram program)
    {
        var next = program.Adjustment switch
        {
            PriceAdjustment.Percent => decimal.Round(amount * (1 + program.Value / 100), 0, MidpointRounding.AwayFromZero),
            PriceAdjustment.Amount => amount + program.Value,
            PriceAdjustment.FixedPrice => program.Value,
            _ => -1m
        };
        return PricingRules.Money(next) ? next : null;
    }
}
