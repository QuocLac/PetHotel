using PetHotel.Infrastructure.Application.Inventory;
namespace PetHotel.Infrastructure.Application.Pricing;

public sealed record RateInput(string Name,decimal Min,decimal Max,decimal Base,decimal? Shared,bool ConfirmZero=false,string? Reason=null)
{
    public decimal? Hourly { get; init; }
}
public sealed record RateTableRow(string WeightLabel,decimal Base,decimal? Shared)
{
    public decimal? Hourly { get; init; }
}
public sealed record RateRow(Guid Id,Guid TypeId,string Name,decimal Min,decimal Max,decimal Base,decimal? Shared,DateOnly From,DateOnly? To,bool Active)
{
    public decimal? Hourly { get; init; }
    public RateTableRow Display(decimal typeMin,decimal typeMax)
    {var low=Math.Max(Min,typeMin);var high=Math.Min(Max,typeMax);var inclusive=Max>typeMax;var vi=System.Globalization.CultureInfo.GetCultureInfo("vi-VN");return new($"Từ {low.ToString("0.##",vi)} đến {(inclusive?"":"dưới ")}{high.ToString("0.##",vi)} kg",Base,Shared) { Hourly = Hourly };}
}
public sealed record RateLookupRequest(Guid TypeId,decimal WeightKg,DateOnly ArrivalDate,bool RequireSharing=false);
public sealed record RateLookupResult(string Status,Guid TypeId,Guid? TierId,DateOnly ReferenceDate,decimal? BaseVnd=null,decimal? SharedVnd=null,string? TypeVersion=null)
{ public const string Policy="ARRIVAL_DATE_FLAT_STAY"; public bool SharingConfigured=>SharedVnd.HasValue; }
public sealed record CoverageGap(decimal Min,decimal Max,DateOnly From,DateOnly? To,string Kind)
{public string DisplayWeight(decimal typeMax)=>$"{Min:0.##}–{Math.Min(Max,typeMax):0.##} kg";}
public sealed record RateReplacement(IReadOnlyList<Guid> Retire,IReadOnlyList<RateRow> Insert);
public sealed record RoomNightSnapshotMember(Guid CustomerId,Guid BookingId,Guid ItemId,decimal QuotedBase,decimal? QuotedShared,decimal WeightSnapshot,DateTime? ReviewedAtUtc,DateTime SubmittedAtUtc);
public sealed record RoomNightCharge(Guid ItemId,bool BaseAnchor,decimal Amount);
public sealed record RoomNightPriceResult(string Status,decimal? Total,IReadOnlyList<RoomNightCharge> Items);
public sealed record SurchargeInput(string Code,string Name,string Category,string Method,decimal? Flat,decimal? Percent,DateOnly? From,DateOnly? To,TimeOnly? Start,TimeOnly? End,string? Description,bool Listed);
public sealed record SurchargeRow(Guid Id,SurchargeInput Value,bool Active,string Version);
public sealed record PricingPage(TypeData Type,IReadOnlyList<RateRow> Rates,IReadOnlyList<CoverageGap> Gaps,DateOnly ReferenceDate);
public interface IPriceLookupReader { Task<RateLookupResult> Lookup(RateLookupRequest request,CancellationToken ct=default); }
public interface ISurchargeScheduleReader { Task<IReadOnlyList<SurchargeRow>> Schedule(DateOnly referenceDate,CancellationToken ct=default); }
public interface IPricingAdminService
{
    Task<PricingPage?> Rates(InventoryActor actor,Guid typeId,DateOnly? date=null,CancellationToken ct=default);
    Task<IReadOnlyList<SurchargeRow>> Surcharges(InventoryActor actor,CancellationToken ct=default);
    Task<InventoryResult> Add(InventoryActor actor,Guid typeId,RateInput row,DateOnly from,DateOnly? to,string intent,CancellationToken ct=default);
    Task<InventoryResult> Replace(InventoryActor actor,Guid typeId,IReadOnlyList<RateInput> rows,DateOnly from,DateOnly? to,string reason,string intent,CancellationToken ct=default);
    Task<InventoryResult> Retire(InventoryActor actor,Guid typeId,Guid tierId,string reason,string intent,CancellationToken ct=default);
    Task<InventoryResult> Surcharge(InventoryActor actor,Guid? id,SurchargeInput input,string action,string reason,string intent,CancellationToken ct=default);
}
