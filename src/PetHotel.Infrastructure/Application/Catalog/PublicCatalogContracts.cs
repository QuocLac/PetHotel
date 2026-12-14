using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
namespace PetHotel.Infrastructure.Application.Catalog;
public sealed record CatalogPhoto(Guid Id,string Caption,string Source,bool Primary,int Order);
public sealed record PublicRoomType(Guid Id,string Name,string Slug,string Summary,string Description,string? Suitability,RoomTypeConstraints Constraints,IReadOnlyList<string> Amenities,IReadOnlyList<CatalogPhoto> Photos);
public sealed record PublicCatalogPage(IReadOnlyList<PublicRoomType> Items,int Total,int Page,int Size,string? Species);
public sealed record PublicRoomDetail(PublicRoomType Type,IReadOnlyList<RateRow> Rates,IReadOnlyList<CoverageGap> Gaps,DateOnly ReferenceDate,IReadOnlyList<SurchargeRow> Surcharges,bool Preview=false,IReadOnlyList<string>? Findings=null)
{
    public IReadOnlyList<CoverageGap> CurrentGaps=>Gaps.Where(g=>g.From<=ReferenceDate&&(g.To is null||ReferenceDate<=g.To)).ToArray();
    public IReadOnlyList<RateTableRow> Table=>CurrentGaps.Any(g=>g.Kind=="AMBIGUOUS_RATE")?[]:Rates.Where(r=>r.Active&&r.From<=ReferenceDate&&(r.To is null||ReferenceDate<=r.To)&&r.Min<=Type.Constraints.MaxWeightInclusive&&r.Max>Type.Constraints.MinWeightInclusive).Select(r=>r.Display(Type.Constraints.MinWeightInclusive,Type.Constraints.MaxWeightInclusive)).ToArray();
}
public interface IPublicRoomCatalogReader
{
    Task<PublicCatalogPage> List(string? species=null,int page=1,int size=20,CancellationToken ct=default);
    Task<PublicRoomDetail?> Detail(string slug,DateOnly? date=null,CancellationToken ct=default);
    Task<PublicRoomDetail?> ById(Guid id,DateOnly? date=null,CancellationToken ct=default);
    async Task<PublicRoomType?> FindType(Guid id, CancellationToken ct = default) => (await ById(id, null, ct))?.Type;
    Task<PublicRoomDetail?> Preview(InventoryActor actor,Guid id,DateOnly? date=null,CancellationToken ct=default);
    Task<RoomTypeConstraints?> Constraints(Guid id,CancellationToken ct=default);
}
