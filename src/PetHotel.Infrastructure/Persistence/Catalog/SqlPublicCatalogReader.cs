using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Inventory;
using PetHotel.Infrastructure.Persistence.Pricing;
namespace PetHotel.Infrastructure.Persistence.Catalog;

public static class CatalogQueries
{
    public static IQueryable<MediaAsset> Assets(AppDbContext db)=>db.MediaAssets.Where(x=>x.LifecycleStatus=="ACTIVE"&&x.AssetCategory=="ROOM_TYPE_PUBLIC"&&x.VisibilityScope=="PUBLIC"&&x.MediaKind=="IMAGE"&&x.OwnerCustomerId==null&&x.StorageProvider=="LOCAL_ROOM_CATALOG");
    public static IQueryable<RoomTypeMedia> Photos(AppDbContext db,Guid type)=>from p in db.RoomTypeMedias join a in Assets(db) on p.MediaAssetId equals a.Id where p.RoomTypeId==type select p;
    public static async Task<IReadOnlyList<string>> Findings(AppDbContext db,RoomType type,CancellationToken ct)
    {
        var errors=new List<string>();if(!type.IsActive)errors.Add("Loại phòng đã ngừng sử dụng.");if(InventoryRules.Validate(SqlInventoryService.Input(type)).Count>0)errors.Add("Thông tin hoặc thông số loại phòng chưa hợp lệ.");
        var zones=await db.Rooms.AsNoTracking().Where(x=>x.RoomTypeId==type.Id&&x.IsActive&&x.OperationalStatus!="OUT_OF_SERVICE").Select(x=>x.FloorOrZone).ToArrayAsync(ct);
        if(!zones.Any(x=>InventoryRules.Clean(x,50,true)&&InventoryRules.Zone(x).Length<=50))errors.Add("Chưa có phòng vận hành với khu hợp lệ.");
        if(!(await Photos(db,type.Id).Select(x=>x.Caption).ToArrayAsync(ct)).Any(x=>CatalogSource.Valid(CatalogSource.Kind(x))))errors.Add("Chưa có ảnh công khai đã xác nhận nguồn và quyền sử dụng.");
        return errors;
    }
    public static async Task<bool> Public(AppDbContext db,RoomType type,CancellationToken ct)=>type.IsActive&&type.IsPublished&&(await Findings(db,type,ct)).Count==0;
    public static async Task<PublicRoomType> Project(AppDbContext db,RoomType type,CancellationToken ct)
    {
        var names=await(from l in db.RoomTypeAmenities join a in db.Amenities on l.AmenityId equals a.Id where l.RoomTypeId==type.Id&&a.IsActive orderby a.Name,a.Id select a.Name).ToArrayAsync(ct);
        var photos=await Photos(db,type.Id).AsNoTracking().OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id).ToArrayAsync(ct);
        return new(type.Id,type.Name,type.Slug,type.ShortSummary,type.Description,type.SuitabilityNote,SqlInventoryService.Constraints(type),names,photos.Where(x=>CatalogSource.Valid(CatalogSource.Kind(x.Caption))).Select(x=>new CatalogPhoto(x.Id,CatalogSource.Caption(x.Caption),CatalogSource.Label(x.Caption),x.IsPrimary,x.SortOrder)).ToArray());
    }
}
public sealed class SqlPublicCatalogReader(IServiceScopeFactory scopes,InventoryWriteScope writes,TimeProvider time):IPublicRoomCatalogReader
{
    public async Task<PublicCatalogPage> List(string? species=null,int page=1,int size=20,CancellationToken ct=default)
    {
        if(!InventoryRules.Paging(page,size)||species is not(null or "DOG" or "CAT"))throw new ArgumentException();
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var candidates=await db.RoomTypes.AsNoTracking().Where(x=>x.IsActive&&x.IsPublished&&(species==null||x.TargetSpecies==species)).OrderBy(x=>x.DisplayOrder).ThenBy(x=>x.Id).ToArrayAsync(ct);
        var eligible=new List<RoomType>();foreach(var type in candidates)if(await CatalogQueries.Public(db,type,ct))eligible.Add(type);
        var items=new List<PublicRoomType>();foreach(var type in eligible.Skip((page-1)*size).Take(size))items.Add(await CatalogQueries.Project(db,type,ct));
        return new(items,eligible.Count,page,size,species);
    }
    public async Task<PublicRoomDetail?> Detail(string slug,DateOnly? date=null,CancellationToken ct=default)
    {
        if(!InventoryRules.Clean(slug,140,true))return null;await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id=await db.RoomTypes.AsNoTracking().Where(x=>x.Slug==slug).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync(ct);return id is {} key?await Read(key,date,null,ct):null;
    }
    public Task<PublicRoomDetail?> Preview(InventoryActor actor,Guid id,DateOnly? date=null,CancellationToken ct=default)=>Read(id,date,actor,ct);
    public Task<PublicRoomDetail?> ById(Guid id,DateOnly? date=null,CancellationToken ct=default)=>Read(id,date,null,ct);
    public async Task<PublicRoomType?> FindType(Guid id, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var type = await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive && x.IsPublished, ct);
        return type is not null && await CatalogQueries.Public(db, type, ct) ? await CatalogQueries.Project(db, type, ct) : null;
    }
    private async Task<PublicRoomDetail?> Read(Guid id,DateOnly? date,InventoryActor? actor,CancellationToken ct)
    {
        for(var attempt=0;attempt<2;attempt++)
        {
            await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if(actor is not null&&(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct)))throw new UnauthorizedAccessException();
            var type=await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(type is null)return null;
            var findings=await CatalogQueries.Findings(db,type,ct);if(actor is null&&(!type.IsPublished||findings.Count>0))return null;
            var dto=await CatalogQueries.Project(db,type,ct);var day=date??InventoryRules.Today(time);
            var rates=(await db.RoomPricingTiers.AsNoTracking().Where(x=>x.RoomTypeId==id&&x.IsActive).OrderBy(x=>x.EffectiveFrom).ThenBy(x=>x.MinWeightKg).ThenBy(x=>x.Id).ToArrayAsync(ct)).Select(PricingReadQueries.Data).ToArray();
            var surchargeBefore=await writes.Version(db,Guid.Empty,false,ct);
            var surcharges=(await db.SurchargeRules.AsNoTracking().Where(x=>x.IsActive&&x.IsPubliclyListed&&(x.AppliesToDate==null||x.AppliesToDate>=day)).OrderBy(x=>x.RuleCategory).ThenBy(x=>x.Id).ToArrayAsync(ct)).Select(x=>new SurchargeRow(x.Id,PricingReadQueries.Input(x),true,"")).ToArray();
            var current=await db.RoomTypes.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.RowVersion).SingleAsync(ct);
            if(type.RowVersion.SequenceEqual(current)&&surchargeBefore==await writes.Version(db,Guid.Empty,false,ct))return new(dto,rates,PricingRules.Coverage(type.MinWeightKg,type.MaxWeightKg,rates,day),day,surcharges,actor is not null,findings);
        }
        throw new IOException("CATALOG_CHANGED");
    }
    public async Task<RoomTypeConstraints?> Constraints(Guid id,CancellationToken ct=default)
    {await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();var type=await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.IsActive,ct);return type is null||!await CatalogQueries.Public(db,type,ct)?null:SqlInventoryService.Constraints(type);}
}
