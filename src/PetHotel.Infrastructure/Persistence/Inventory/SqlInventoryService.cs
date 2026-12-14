using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Catalog;
namespace PetHotel.Infrastructure.Persistence.Inventory;

public sealed class SqlInventoryService(IServiceScopeFactory scopes,InventoryWriteScope writes,TimeProvider time):IInventoryAdminService,IInventoryOperationsReader
{
    public static TypeInput Input(RoomType x)=>new(x.Code,x.Name,x.Slug,x.ShortSummary,x.Description,x.TargetSpecies,x.MinWeightKg,x.MaxWeightKg,x.MaxCombinedWeightKg,x.MaxHeightCm,x.AreaSqm,x.LengthCm,x.WidthCm,x.HeightCm,x.MaxSlotsPerRoom,x.SuitabilityNote,x.DisplayOrder);
    public static TypeData Data(RoomType x)=>new(x.Id,Input(x),x.IsActive,x.IsPublished,InventoryWriteScope.Rv(x.RowVersion));
    public static RoomTypeConstraints Constraints(RoomType x)=>new(x.Id,x.TargetSpecies,x.MinWeightKg,x.MaxWeightKg,x.MaxSlotsPerRoom,x.MaxCombinedWeightKg,x.MaxHeightCm,x.AreaSqm,x.LengthCm,x.WidthCm,x.HeightCm,InventoryWriteScope.Rv(x.RowVersion));
    private static InventoryResult Invalid(string message="Vui lòng kiểm tra các trường đã nhập.")=>new(422,message);
    private static InventoryResult Conflict(string message)=>new(409,message);
    private static bool Reason(string? value)=>InventoryRules.Clean(value,500,true,true)&&value!.Trim().Length>=10;
    private async Task Require(AppDbContext db,InventoryActor actor,CancellationToken ct){if(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct))throw new UnauthorizedAccessException();}
    public Task<InventoryForm> Form(InventoryActor actor,string action,Guid root,CancellationToken ct=default,string? expectedVersion=null)=>writes.Form(actor,action,root,ct,expectedVersion);
    public async Task<InventoryOverview> Overview(InventoryActor actor,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);
        var types=await db.RoomTypes.AsNoTracking().Where(x=>x.IsActive).GroupBy(x=>1).Select(g=>new{Total=g.Count(),Published=g.Count(x=>x.IsPublished)}).SingleOrDefaultAsync(ct);
        var states=await db.Rooms.AsNoTracking().Where(x=>x.IsActive).GroupBy(x=>x.OperationalStatus).Select(g=>new{Status=g.Key,Count=g.Count()}).ToDictionaryAsync(x=>x.Status,x=>x.Count,ct);
        var missing=await db.Rooms.AsNoTracking().CountAsync(x=>x.IsActive&&(x.FloorOrZone==null||x.FloorOrZone.Trim()==""),ct);
        var cleaning=await RoomProjection(db,new(Status:"CLEANING",Size:5),ct);
        var blocks=await MaintenanceProjection(db,new(Size:5),ct);
        return new(types?.Total??0,types?.Published??0,states.Values.Sum(),states.GetValueOrDefault("CLEANING"),states.GetValueOrDefault("MAINTENANCE"),states.GetValueOrDefault("OUT_OF_SERVICE"),missing,cleaning.Items,blocks.Items);
    }
    public async Task<WorkspacePage<TypeWorkspaceItem>> SearchTypes(InventoryActor actor,TypeWorkspaceQuery query,CancellationToken ct=default)
    {
        if(!InventoryRules.Paging(query.Page,query.Size)||!InventoryWorkspaceQueries.Species(query.Species)||query.Publication is not(null or "PUBLISHED" or "UNPUBLISHED"))throw new ArgumentException();
        var search=InventoryWorkspaceQueries.Search(query.Search);
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);
        var q=db.RoomTypes.AsNoTracking().Where(x=>query.IncludeRetired||x.IsActive);
        if(search is not null)q=q.Where(x=>x.Name.Contains(search)||x.Code.Contains(search));
        if(query.Species is not null)q=q.Where(x=>x.TargetSpecies==query.Species);
        if(query.Publication is not null)q=q.Where(x=>x.IsPublished==(query.Publication=="PUBLISHED"));
        var total=await q.CountAsync(ct);
        var rows=await q.OrderBy(x=>x.DisplayOrder).ThenBy(x=>x.Id).Skip((query.Page-1)*query.Size).Take(query.Size).ToArrayAsync(ct);
        var ids=rows.Select(x=>x.Id).ToArray();
        var units=await db.Rooms.AsNoTracking().Where(x=>ids.Contains(x.RoomTypeId)).GroupBy(x=>x.RoomTypeId).Select(g=>new{Id=g.Key,Total=g.Count(),Active=g.Count(x=>x.IsActive)}).ToDictionaryAsync(x=>x.Id,ct);
        var images=await(from p in db.RoomTypeMedias.AsNoTracking() join a in CatalogQueries.Assets(db) on p.MediaAssetId equals a.Id where ids.Contains(p.RoomTypeId) orderby p.IsPrimary descending,p.SortOrder,p.Id select new{p.Id,p.RoomTypeId}).ToArrayAsync(ct);
        var photos=images.GroupBy(x=>x.RoomTypeId).ToDictionary(g=>g.Key,g=>new{Total=g.Count(),First=g.First().Id});
        return new(rows.Select(x=>new TypeWorkspaceItem(Data(x),units.GetValueOrDefault(x.Id)?.Total??0,units.GetValueOrDefault(x.Id)?.Active??0,photos.GetValueOrDefault(x.Id)?.Total??0,photos.GetValueOrDefault(x.Id)?.First)).ToArray(),total,query.Page,query.Size);
    }
    public async Task<WorkspacePage<RoomWorkspaceItem>> SearchRooms(InventoryActor actor,RoomWorkspaceQuery query,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);return await RoomProjection(db,query,ct);
    }
    private static async Task<WorkspacePage<RoomWorkspaceItem>> RoomProjection(AppDbContext db,RoomWorkspaceQuery query,CancellationToken ct)
    {
        if(!InventoryRules.Paging(query.Page,query.Size)||!InventoryWorkspaceQueries.Species(query.Species)||!InventoryWorkspaceQueries.RoomStatus(query.Status)||!InventoryRules.Clean(query.Zone,50)||query.TypeId==Guid.Empty)throw new ArgumentException();
        var search=InventoryWorkspaceQueries.Search(query.Search);var zone=string.IsNullOrWhiteSpace(query.Zone)?null:query.Zone.Trim();
        var q=from r in db.Rooms.AsNoTracking() join t in db.RoomTypes.AsNoTracking() on r.RoomTypeId equals t.Id where query.IncludeRetired||r.IsActive select new{Room=r,Type=t};
        if(search is not null)q=q.Where(x=>x.Room.RoomCode.Contains(search)||x.Type.Name.Contains(search)||x.Room.FloorOrZone!=null&&x.Room.FloorOrZone.Contains(search));
        if(query.TypeId is {} id)q=q.Where(x=>x.Room.RoomTypeId==id);
        if(query.Species is not null)q=q.Where(x=>x.Type.TargetSpecies==query.Species);
        if(zone is not null)q=q.Where(x=>x.Room.FloorOrZone==zone);
        if(query.Status is not null)q=q.Where(x=>x.Room.OperationalStatus==query.Status);
        var total=await q.CountAsync(ct);
        var rows=await q.OrderBy(x=>x.Room.RoomCode).ThenBy(x=>x.Room.Id).Skip((query.Page-1)*query.Size).Take(query.Size)
            .Select(x=>new{x.Room.Id,x.Room.RoomTypeId,x.Type.Name,x.Room.RoomCode,x.Room.FloorOrZone,x.Room.SlotCapacity,x.Room.OperationalStatus,x.Room.IsActive,x.Room.RowVersion,x.Type.TargetSpecies,x.Type.MaxSlotsPerRoom,TypeActive=x.Type.IsActive}).ToArrayAsync(ct);
        var thumbnails=await RoomThumbnails(db,rows.Select(x=>x.RoomTypeId).Distinct().ToArray(),false,ct);
        return new(rows.Select(x=>new RoomWorkspaceItem(new(x.Id,x.RoomTypeId,x.Name,x.RoomCode,x.FloorOrZone,x.SlotCapacity,x.OperationalStatus,x.IsActive,InventoryWriteScope.Rv(x.RowVersion),null,[]){ThumbnailId=thumbnails.GetValueOrDefault(x.RoomTypeId)},x.TargetSpecies,x.MaxSlotsPerRoom,x.TypeActive)).ToArray(),total,query.Page,query.Size);
    }
    public async Task<WorkspacePage<MaintenanceWorkspaceItem>> MaintenanceQueue(InventoryActor actor,MaintenanceWorkspaceQuery query,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);return await MaintenanceProjection(db,query,ct);
    }
    private static async Task<WorkspacePage<MaintenanceWorkspaceItem>> MaintenanceProjection(AppDbContext db,MaintenanceWorkspaceQuery query,CancellationToken ct)
    {
        if(!InventoryRules.Paging(query.Page,query.Size)||!InventoryWorkspaceQueries.BlockStatus(query.Status)||query.TypeId==Guid.Empty||query.From>query.To)throw new ArgumentException();
        var search=InventoryWorkspaceQueries.Search(query.Search);
        var q=from b in db.RoomMaintenanceBlocks.AsNoTracking() join r in db.Rooms.AsNoTracking() on b.RoomId equals r.Id join t in db.RoomTypes.AsNoTracking() on r.RoomTypeId equals t.Id select new{Block=b,Room=r,Type=t};
        if(!query.IncludeHistory)q=q.Where(x=>x.Room.IsActive&&(x.Block.Status=="SCHEDULED"||x.Block.Status=="IN_PROGRESS"));
        if(search is not null)q=q.Where(x=>x.Room.RoomCode.Contains(search)||x.Type.Name.Contains(search));
        if(query.TypeId is {} id)q=q.Where(x=>x.Type.Id==id);
        if(query.Status is not null)q=q.Where(x=>x.Block.Status==query.Status);
        if(query.From is {} from)q=q.Where(x=>x.Block.EndDate>from);
        if(query.To is {} to)q=q.Where(x=>x.Block.StartDate<=to);
        var total=await q.CountAsync(ct);
        var rows=await q.OrderBy(x=>x.Block.StartDate).ThenBy(x=>x.Block.Id).Skip((query.Page-1)*query.Size).Take(query.Size).Select(x=>new MaintenanceWorkspaceItem(new(x.Block.Id,x.Room.Id,x.Block.BlockType,x.Block.StartDate,x.Block.EndDate,x.Block.Status,null),x.Room.RoomCode,x.Type.Id,x.Type.Name,x.Room.IsActive)).ToArrayAsync(ct);
        return new(rows,total,query.Page,query.Size);
    }
    public async Task<TypeAmenityWorkspace?> TypeAmenities(InventoryActor actor,Guid? typeId,int page=1,int size=20,bool includeInactive=false,CancellationToken ct=default)
    {
        if(!InventoryRules.Paging(page,size)||typeId==Guid.Empty)throw new ArgumentException();
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);
        var type=typeId is {} key?await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==key,ct):null;if(typeId is not null&&type is null)return null;
        var q=db.Amenities.AsNoTracking().Where(x=>includeInactive||x.IsActive);
        var total=await q.CountAsync(ct);
        var rows=await q.OrderByDescending(a=>db.RoomTypeAmenities.Any(l=>l.RoomTypeId==typeId&&l.AmenityId==a.Id)).ThenBy(x=>x.Name).ThenBy(x=>x.Id).Skip((page-1)*size).Take(size).ToArrayAsync(ct);
        var ids=rows.Select(x=>x.Id).ToArray();var links=await db.RoomTypeAmenities.AsNoTracking().Where(x=>x.RoomTypeId==typeId&&ids.Contains(x.AmenityId)).ToDictionaryAsync(x=>x.AmenityId,ct);
        var linked=typeId is null?0:await db.RoomTypeAmenities.CountAsync(x=>x.RoomTypeId==typeId,ct);
        var version=await writes.Version(db,Guid.Empty,false,ct);
        return new(type is null?null:Data(type),new(rows.Select(x=>new AmenityWorkspaceItem(new(x.Id,new(x.Code,x.Name,x.Category,x.IconKey,x.IsFilterable,x.IsActive),version),links.ContainsKey(x.Id),links.GetValueOrDefault(x.Id)?.Note)).ToArray(),total,page,size),linked);
    }
    public async Task<InventoryPage> List(InventoryActor actor,int page=1,int size=20,CancellationToken ct=default,Guid? typeId=null,int roomPage=1,bool includeRetired=false)
    {
        if(!InventoryRules.Paging(page,size)||!InventoryRules.Paging(roomPage,size))throw new ArgumentException("Phân trang không hợp lệ.");
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);
        var typeQuery=db.RoomTypes.AsNoTracking().Where(x=>(typeId==null||x.Id==typeId)&&(includeRetired||x.IsActive));
        var types=await typeQuery.OrderBy(x=>x.DisplayOrder).ThenBy(x=>x.Id).Skip((page-1)*size).Take(size).ToArrayAsync(ct);
        var ids=types.Select(x=>x.Id).ToArray();var roomQuery=db.Rooms.AsNoTracking().Where(x=>ids.Contains(x.RoomTypeId));
        var rooms=await roomQuery.OrderBy(x=>x.RoomCode).ThenBy(x=>x.Id).Skip((roomPage-1)*size).Take(size).ToArrayAsync(ct);
        return new(types.Select(Data).ToArray(),await RoomRows(db,rooms,false,ct),await typeQuery.CountAsync(ct),page,size,await roomQuery.CountAsync(ct),roomPage,typeId,includeRetired);
    }
    public async Task<TypeData?> Type(InventoryActor actor,Guid id,CancellationToken ct=default)
    {await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);var row=await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);return row is null?null:Data(row);}
    public async Task<RoomData?> Room(InventoryActor actor,Guid id,CancellationToken ct=default)
    {await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);var row=await db.Rooms.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);return row is null?null:(await RoomRows(db,[row],false,ct))[0];}
    public async Task<InventoryPage?> Rooms(InventoryActor actor,Guid? typeId=null,string? zone=null,string? status=null,int page=1,int size=20,CancellationToken ct=default)
    {
        if(!InventoryRules.Paging(page,size)||!InventoryRules.Clean(zone,50)||status is not(null or "AVAILABLE" or "CLEANING" or "MAINTENANCE" or "OUT_OF_SERVICE"))throw new ArgumentException();
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();if(actor.Role!="STAFF"||!await writes.Authorized(db,actor,false,ct))return null;
        var q=db.Rooms.AsNoTracking().Where(x=>x.IsActive);if(typeId is {} t)q=q.Where(x=>x.RoomTypeId==t);if(zone is not null)q=q.Where(x=>x.FloorOrZone==zone);if(status is not null)q=q.Where(x=>x.OperationalStatus==status);
        var count=await q.CountAsync(ct);var rows=await q.OrderBy(x=>x.RoomCode).ThenBy(x=>x.Id).Skip((page-1)*size).Take(size).ToArrayAsync(ct);
        return new([],await RoomRows(db,rows,true,ct),count,page,size);
    }
    private static async Task<IReadOnlyList<RoomData>> RoomRows(AppDbContext db,Room[] rows,bool staff,CancellationToken ct)
    {
        var ids=rows.Select(x=>x.Id).ToArray();var typeIds=rows.Select(x=>x.RoomTypeId).Distinct().ToArray();
        var names=await db.RoomTypes.Where(x=>typeIds.Contains(x.Id)).ToDictionaryAsync(x=>x.Id,x=>x.Name,ct);
        var blocks=await db.RoomMaintenanceBlocks.AsNoTracking().Where(x=>ids.Contains(x.RoomId)).OrderBy(x=>x.StartDate).ThenBy(x=>x.Id).ToArrayAsync(ct);
        var thumbnails=await RoomThumbnails(db,typeIds,staff,ct);
        return rows.Select(x=>new RoomData(x.Id,x.RoomTypeId,names[x.RoomTypeId],x.RoomCode,x.FloorOrZone,x.SlotCapacity,x.OperationalStatus,x.IsActive,staff?"":InventoryWriteScope.Rv(x.RowVersion),staff?null:x.Notes,blocks.Where(b=>b.RoomId==x.Id).Select(b=>new BlockData(b.Id,b.RoomId,b.BlockType,b.StartDate,b.EndDate,b.Status,staff?null:b.Reason)).ToArray()){ThumbnailId=thumbnails.GetValueOrDefault(x.RoomTypeId)}).ToArray();
    }
    private static async Task<Dictionary<Guid,Guid?>> RoomThumbnails(AppDbContext db,Guid[] typeIds,bool publicOnly,CancellationToken ct)
    {
        if(typeIds.Length==0)return [];
        var photos=await(from photo in db.RoomTypeMedias.AsNoTracking()
                         join asset in CatalogQueries.Assets(db) on photo.MediaAssetId equals asset.Id
                         join type in db.RoomTypes.AsNoTracking() on photo.RoomTypeId equals type.Id
                         where typeIds.Contains(type.Id)&&(!publicOnly||type.IsActive&&type.IsPublished)
                         orderby photo.IsPrimary descending,photo.SortOrder,photo.Id
                         select new{photo.RoomTypeId,photo.Id,photo.Caption}).ToArrayAsync(ct);
        return photos.Where(x=>!publicOnly||PetHotel.Infrastructure.Application.Catalog.CatalogSource.Valid(PetHotel.Infrastructure.Application.Catalog.CatalogSource.Kind(x.Caption)))
            .GroupBy(x=>x.RoomTypeId).ToDictionary(g=>g.Key,g=>(Guid?)g.First().Id);
    }
    internal static IQueryable<RoomAllocationNight> EffectiveNights(AppDbContext db,DateOnly today)=>from n in db.RoomAllocationNights join a in db.RoomAllocations on n.RoomAllocationId equals a.Id where a.AllocationStatus=="ACTIVE"&&a.EffectiveToDate>today&&n.StayDate>=today&&n.StayDate>=a.AllocatedFromDate&&n.StayDate<a.EffectiveToDate select n;
    internal static IQueryable<StayRecord> OpenStays(AppDbContext db)=>db.StayRecords.Where(x=>x.CheckedOutAtUtc==null||x.StayStatus=="CHECKED_IN"||x.StayStatus=="INTERRUPTED_MEDICAL"||x.SettlementConfirmedAtCheckout!=true);
    internal static async Task<bool> Used(AppDbContext db,Guid[] rooms,DateOnly today,CancellationToken ct)=>await OpenStays(db).AnyAsync(x=>rooms.Contains(x.AssignedRoomId),ct)||await EffectiveNights(db,today).AnyAsync(x=>rooms.Contains(x.RoomId),ct)||await db.RoomAllocations.AnyAsync(x=>rooms.Contains(x.RoomId)&&x.AllocationStatus=="ACTIVE"&&x.EffectiveToDate>today,ct);
    private static void Assign(RoomType x,TypeInput v){x.Name=v.Name;x.ShortSummary=v.ShortSummary;x.Description=v.Description;x.MinWeightKg=v.MinWeightKg;x.MaxWeightKg=v.MaxWeightKg;x.MaxCombinedWeightKg=v.MaxCombinedWeightKg;x.MaxHeightCm=v.MaxHeightCm;x.AreaSqm=v.AreaSqm;x.LengthCm=v.LengthCm;x.WidthCm=v.WidthCm;x.HeightCm=v.HeightCm;x.MaxSlotsPerRoom=v.MaxSlotsPerRoom;x.SuitabilityNote=v.SuitabilityNote;x.DisplayOrder=v.DisplayOrder;}
    public Task<InventoryResult> SaveType(InventoryActor actor,Guid? id,TypeInput input,string intent,CancellationToken ct=default)
    {
        var v=input with{Code=InventoryRules.Text(input.Code).ToUpperInvariant(),Slug=InventoryRules.Text(input.Slug).ToLowerInvariant(),Name=InventoryRules.Text(input.Name),ShortSummary=InventoryRules.Text(input.ShortSummary),Description=InventoryRules.Text(input.Description),TargetSpecies=InventoryRules.Text(input.TargetSpecies),SuitabilityNote=InventoryRules.Optional(input.SuitabilityNote)};
        var errors=InventoryRules.Validate(v);if(errors.Count>0)return Task.FromResult(new InventoryResult(422,"Kiểm tra thông số loại phòng.",Errors:errors));
        return writes.Write(actor,id is null?"INV_TYPE_CREATED":"INV_TYPE_UPDATED",id??Guid.Empty,intent,v,"RoomType",null,async(db,c)=>
        {
            var row=id is {} key?await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==key,c):null;if(id is not null&&row is null)return new(404);
            if(row is null){row=new(){Code=v.Code,Slug=v.Slug,TargetSpecies=v.TargetSpecies,IsActive=true,IsPublished=false,CreatedAtUtc=time.GetUtcNow().UtcDateTime};Assign(row,v);row.UpdatedAtUtc=row.CreatedAtUtc;db.RoomTypes.Add(row);return new(303,Id:row.Id);}
            if(!row.IsActive)return Conflict("Loại phòng đã ngừng sử dụng.");
            if(row.Code!=v.Code||row.Slug!=v.Slug||row.TargetSpecies!=v.TargetSpecies)return Invalid("Mã, đường dẫn và loài không được đổi sau khi tạo.");
            if(Input(row)==v)return new(303,Id:row.Id);
            if(await db.Rooms.AnyAsync(x=>x.RoomTypeId==row.Id&&x.SlotCapacity>v.MaxSlotsPerRoom,c))return Conflict("Sức chứa loại phòng thấp hơn một phòng con.");
            var old=Input(row);var physical=old with{Name=v.Name,ShortSummary=v.ShortSummary,Description=v.Description,SuitabilityNote=v.SuitabilityNote,DisplayOrder=v.DisplayOrder,MaxSlotsPerRoom=v.MaxSlotsPerRoom};
            if(physical!=v&&await Used(db,await db.Rooms.Where(x=>x.RoomTypeId==row.Id).Select(x=>x.Id).ToArrayAsync(c),InventoryRules.Today(time),c))return Conflict("Không đổi thông số vật lý khi còn lượt lưu trú hoặc phân phòng hiệu lực.");
            Assign(row,v);writes.Touch(db,row);return new(303,Id:row.Id);
        },ct);
    }
    public Task<InventoryResult> SaveRoom(InventoryActor actor,Guid? id,RoomInput input,string intent,CancellationToken ct=default)
    {
        if((input.FloorOrZone??"").Any(char.IsControl))return Task.FromResult(Invalid("Khu vực không được chứa ký tự điều khiển."));
        var v=input with{RoomCode=InventoryRules.Text(input.RoomCode).ToUpperInvariant(),FloorOrZone=InventoryRules.Zone(input.FloorOrZone),Notes=InventoryRules.Optional(input.Notes)};
        if(!InventoryRules.Code(v.RoomCode)||!InventoryRules.Clean(v.FloorOrZone,50,true)||!InventoryRules.Clean(v.Notes,500,false,true)||v.SlotCapacity is <1 or >10)return Task.FromResult(Invalid());
        return writes.Write(actor,id is null?"INV_ROOM_CREATED":"INV_ROOM_UPDATED",id??v.RoomTypeId,intent,v,"Room",null,async(db,c)=>
        {
            var row=id is {} key?await db.Rooms.SingleOrDefaultAsync(x=>x.Id==key,c):null;if(id is not null&&row is null)return new(404);
            var type=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==v.RoomTypeId,c);if(type is null||!type.IsActive)return new(404);
            if(v.SlotCapacity>type.MaxSlotsPerRoom)return Invalid("Sức chứa phòng vượt cấu hình loại phòng.");
            var zones=await(from r in db.Rooms join t in db.RoomTypes on r.RoomTypeId equals t.Id where r.IsActive&&r.Id!=(id??Guid.Empty)&&t.TargetSpecies!=type.TargetSpecies select r.FloorOrZone).ToArrayAsync(c);
            if(zones.Any(z=>InventoryRules.Zone(z)==v.FloorOrZone))return new(409,"Khu vực này đang dành cho loài khác. Hãy bố trí khu chó và khu mèo riêng biệt.",ErrorCode:"CROSS_SPECIES_ZONE");
            if(row is null){row=new(){RoomTypeId=type.Id,RoomCode=v.RoomCode,FloorOrZone=v.FloorOrZone,SlotCapacity=v.SlotCapacity,Notes=v.Notes,OperationalStatus="OUT_OF_SERVICE",IsActive=true,CreatedAtUtc=time.GetUtcNow().UtcDateTime,UpdatedAtUtc=time.GetUtcNow().UtcDateTime};db.Rooms.Add(row);writes.Touch(db,type);return new(303,Id:row.Id);}
            if(!row.IsActive)return Conflict("Phòng đã ngừng sử dụng.");if(row.RoomCode!=v.RoomCode)return Invalid("Mã phòng không được thay đổi.");
            if(row.RoomTypeId==v.RoomTypeId&&row.FloorOrZone==v.FloorOrZone&&row.SlotCapacity==v.SlotCapacity&&row.Notes==v.Notes)return new(303,Id:row.Id);
            if(row.RoomTypeId!=v.RoomTypeId&&(await db.RoomAllocations.AnyAsync(x=>x.RoomId==row.Id,c)||await db.StayRecords.AnyAsync(x=>x.AssignedRoomId==row.Id,c)))return Conflict("Phòng có lịch sử; không thể đổi loại.");
            var today=InventoryRules.Today(time);
            if(row.FloorOrZone!=v.FloorOrZone&&await Used(db,[row.Id],today,c))return Conflict("Không đổi khu khi phòng còn được sử dụng.");
            var live=await OpenStays(db).CountAsync(x=>x.AssignedRoomId==row.Id,c);
            var future=await EffectiveNights(db,today).Where(x=>x.RoomId==row.Id).GroupBy(x=>x.StayDate).Select(g=>new{Count=g.Count(),Max=g.Max(x=>x.SlotNumber)}).ToArrayAsync(c);
            if(!InventoryRules.CanShrink(v.SlotCapacity,live,future.Select(x=>(x.Count,x.Max))))return Conflict("Sức chứa mới không đủ cho phân phòng hiện có.");
            if(row.RoomTypeId!=type.Id)
            {
                var oldType=await db.RoomTypes.SingleAsync(x=>x.Id==row.RoomTypeId,c);writes.Touch(db,oldType);
                if(oldType.IsPublished&&!await db.Rooms.AnyAsync(x=>x.Id!=row.Id&&x.RoomTypeId==oldType.Id&&x.IsActive&&x.OperationalStatus!="OUT_OF_SERVICE"&&x.FloorOrZone!=null&&x.FloorOrZone!="",c))oldType.IsPublished=false;
            }
            row.RoomTypeId=type.Id;row.FloorOrZone=v.FloorOrZone;row.SlotCapacity=v.SlotCapacity;row.Notes=v.Notes;writes.Touch(db,row);writes.Touch(db,type);return new(303,Id:row.Id);
        },ct,(_,_)=>Task.FromResult(new[]{v.RoomTypeId}));
    }
    public Task<InventoryResult> TypeAction(InventoryActor actor,Guid id,string action,string intent,string? reason=null,CancellationToken ct=default)
    {
        if(action is not("Publish" or "Unpublish" or "Retire"))return Task.FromResult(new InventoryResult(400));
        if(action=="Retire"&&!Reason(reason))return Task.FromResult(Invalid("Lý do từ 10–500 ký tự."));
        return writes.Write(actor,"INV_TYPE_"+(action=="Publish"?"PUBLISHED":action=="Unpublish"?"UNPUBLISHED":"RETIRED"),id,intent,new{action,reason},"RoomType",reason,async(db,c)=>
        {
            var row=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==id,c);if(row is null)return new(404);
            if(action=="Publish"){if(row.IsPublished)return new(303,Id:id);if((await CatalogQueries.Findings(db,row,c)).Count>0)return Invalid("Chưa đủ điều kiện: cần thông số, phòng có khu hợp lệ và ảnh đã xác nhận nguồn.");row.IsPublished=true;}
            else if(action=="Unpublish"){if(!row.IsPublished)return new(303,Id:id);row.IsPublished=false;}
            else{if(!row.IsActive)return new(303,Id:id);var rooms=await db.Rooms.Where(x=>x.RoomTypeId==id).ToArrayAsync(c);if(rooms.Any(x=>x.IsActive)||await Used(db,rooms.Select(x=>x.Id).ToArray(),InventoryRules.Today(time),c))return Conflict("Cần ngừng các phòng và xử lý nghĩa vụ lưu trú trước.");row.IsActive=false;row.IsPublished=false;}
            writes.Touch(db,row);return new(303,Id:id);
        },ct);
    }
    public Task<InventoryResult> RoomAction(InventoryActor actor,Guid id,string action,string intent,string? reason=null,bool inspected=false,CancellationToken ct=default)
    {
        if(action is not("Ready" or "Clean" or "OOS" or "Retire"))return Task.FromResult(new InventoryResult(400));
        if((action is "OOS" or "Retire")&&!Reason(reason)||action=="Ready"&&!inspected)return Task.FromResult(Invalid("Xác nhận kiểm tra hoặc nhập lý do từ 10–500 ký tự."));
        var status=action switch{"Ready"=>"AVAILABLE","Clean"=>"CLEANING",_=>"OUT_OF_SERVICE"};
        return writes.Write(actor,"INV_ROOM_"+(action=="Ready"?"READY":action=="Clean"?"CLEANING":action=="Retire"?"RETIRED":"UPDATED"),id,intent,new{action,reason,inspected},"Room",reason,async(db,c)=>
        {
            var room=await db.Rooms.SingleOrDefaultAsync(x=>x.Id==id,c);if(room is null)return new(404);if(!room.IsActive)return Conflict("Phòng đã ngừng sử dụng.");
            var today=InventoryRules.Today(time);if(await OpenStays(db).AnyAsync(x=>x.AssignedRoomId==id,c))return Conflict("Phòng đang có lượt lưu trú chưa hoàn tất.");
            if(action is "OOS" or "Retire"&&await Used(db,[id],today,c))return Conflict("Phòng có phân bổ hiệu lực trong tương lai.");
            if(await db.RoomMaintenanceBlocks.AnyAsync(x=>x.RoomId==id&&(x.Status=="IN_PROGRESS"||x.Status=="SCHEDULED"&&x.StartDate<=today&&today<x.EndDate),c))return Conflict("Cần xử lý phiếu bảo trì hiện tại trước.");
            if(action=="Ready")
            {
                if(!InventoryRules.Clean(room.FloorOrZone,50,true)||InventoryRules.Zone(room.FloorOrZone).Length>50)return Invalid("Phòng cần khu vực hợp lệ.");
                var species=await db.RoomTypes.Where(x=>x.Id==room.RoomTypeId).Select(x=>x.TargetSpecies).SingleAsync(c);
                var zones=await(from r in db.Rooms join t in db.RoomTypes on r.RoomTypeId equals t.Id where r.IsActive&&r.Id!=id&&t.TargetSpecies!=species select r.FloorOrZone).ToArrayAsync(c);
                if(zones.Any(x=>InventoryRules.Zone(x)==InventoryRules.Zone(room.FloorOrZone)))return new(409,"Khu vực này đang dành cho loài khác. Hãy bố trí khu chó và khu mèo riêng biệt.",ErrorCode:"CROSS_SPECIES_ZONE");
            }
            if(room.OperationalStatus==status&&action!="Retire")return new(303,Id:id);
            room.OperationalStatus=status;if(action=="Retire")room.IsActive=false;writes.Touch(db,room);
            var type=await db.RoomTypes.SingleAsync(x=>x.Id==room.RoomTypeId,c);writes.Touch(db,type);
            if(type.IsPublished&&!await db.Rooms.AnyAsync(x=>x.Id!=id&&x.RoomTypeId==type.Id&&x.IsActive&&x.OperationalStatus!="OUT_OF_SERVICE"&&x.FloorOrZone!=null&&x.FloorOrZone!="",c)&&status=="OUT_OF_SERVICE")type.IsPublished=false;
            return new(303,Id:id);
        },ct);
    }
    public Task<InventoryResult> Block(InventoryActor actor,Guid roomId,Guid? blockId,string action,BlockInput? input,string intent,bool inspected=false,CancellationToken ct=default)
    {
        if(input is not null)input=input with{BlockType=InventoryRules.Text(input.BlockType),Reason=InventoryRules.Text(input.Reason)};
        if(action is not("Schedule" or "Edit" or "Start" or "Complete" or "Cancel"))return Task.FromResult(new InventoryResult(400));
        if(action is "Schedule" or "Edit"&&(input is null||!InventoryRules.BlockTypes.Contains(input.BlockType)||input.EndDate<=input.StartDate||!InventoryRules.Clean(input.Reason,500,true,true)))return Task.FromResult(Invalid());
        if(action=="Complete"&&!inspected)return Task.FromResult(Invalid("Cần xác nhận kiểm tra sau bảo trì."));
        return writes.Write(actor,"INV_BLOCK_"+(action switch{"Schedule"=>"SCHEDULED","Edit"=>"SCHEDULED","Start"=>"STARTED","Complete"=>"COMPLETED",_=>"CANCELLED"}),roomId,intent,new{blockId,action,input,inspected},"RoomMaintenanceBlock",input?.Reason,async(db,c)=>
        {
            var room=await db.Rooms.SingleOrDefaultAsync(x=>x.Id==roomId,c);if(room is null)return new(404);if(!room.IsActive)return Conflict("Phòng đã ngừng sử dụng.");
            var block=blockId is {} bid?await db.RoomMaintenanceBlocks.SingleOrDefaultAsync(x=>x.Id==bid&&x.RoomId==roomId,c):null;if(action!="Schedule"&&block is null)return new(404);
            if(action is "Edit" or "Cancel"&&block!.Status!="SCHEDULED"||action=="Start"&&block!.Status!="SCHEDULED"||action=="Complete"&&block!.Status!="IN_PROGRESS")return Conflict("Trạng thái phiếu không cho phép thao tác này.");
            var start=input?.StartDate??block!.StartDate;var end=input?.EndDate??block!.EndDate;var today=InventoryRules.Today(time);
            if(action=="Start"&&(today<start||today>=end))return Invalid("Chỉ bắt đầu trong khoảng ngày của phiếu.");
            if(action is "Schedule" or "Edit" or "Start")
            {
                var timedStays = from allocation in db.RoomAllocations
                    join item in db.BookingPetItems on allocation.BookingPetItemId equals item.Id
                    join booking in db.Bookings on item.BookingId equals booking.Id
                    where allocation.RoomId == roomId && allocation.AllocationStatus == "ACTIVE" &&
                        booking.TimedDepartureLocal != null && allocation.AllocatedFromDate < end && start < allocation.EffectiveToDate
                    select allocation.Id;
                if(await OpenStays(db).AnyAsync(x=>x.AssignedRoomId==roomId,c)||await db.RoomAllocationNights.AnyAsync(x=>x.RoomId==roomId&&x.StayDate>=start&&x.StayDate<end,c)||await timedStays.AnyAsync(c)||await db.RoomMaintenanceBlocks.AnyAsync(x=>x.RoomId==roomId&&x.Id!=(blockId??Guid.Empty)&&(x.Status=="SCHEDULED"||x.Status=="IN_PROGRESS")&&x.StartDate<end&&start<x.EndDate,c))return Conflict("Khoảng bảo trì trùng phân phòng, phiếu khác hoặc còn lượt lưu trú mở.");
            }
            if(action=="Schedule"){block=new(){RoomId=roomId,BlockType=input!.BlockType,StartDate=start,EndDate=end,Reason=input.Reason,Status="SCHEDULED",CreatedByUserId=actor.Id,CreatedAtUtc=time.GetUtcNow().UtcDateTime};db.RoomMaintenanceBlocks.Add(block);}
            else if(action=="Edit"){if(block!.BlockType==input!.BlockType&&block.StartDate==start&&block.EndDate==end&&block.Reason==input.Reason)return new(303,Id:block.Id);block.BlockType=input.BlockType;block.StartDate=start;block.EndDate=end;block.Reason=input.Reason;}
            else if(action=="Start"){block!.Status="IN_PROGRESS";room.OperationalStatus="MAINTENANCE";}
            else if(action=="Complete"){block!.Status="COMPLETED";block.CompletedAtUtc=time.GetUtcNow().UtcDateTime;room.OperationalStatus="CLEANING";}
            else block!.Status="CANCELLED";
            writes.Touch(db,room);writes.Touch(db,await db.RoomTypes.SingleAsync(x=>x.Id==room.RoomTypeId,c));return new(303,Id:block!.Id);
        },ct);
    }
    public async Task<IReadOnlyList<AmenityData>> Amenities(InventoryActor actor,CancellationToken ct=default)
    {await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Require(db,actor,ct);var version=await writes.Version(db,Guid.Empty,false,ct);return(await db.Amenities.AsNoTracking().OrderBy(x=>x.Code).ToArrayAsync(ct)).Select(x=>new AmenityData(x.Id,new(x.Code,x.Name,x.Category,x.IconKey,x.IsFilterable,x.IsActive),version)).ToArray();}
    public Task<InventoryResult> SaveAmenity(InventoryActor actor,Guid? id,AmenityInput v,string intent,CancellationToken ct=default)
    {
        v=v with{Code=InventoryRules.Text(v.Code).ToUpperInvariant(),Name=InventoryRules.Text(v.Name),Category=InventoryRules.Text(v.Category),IconKey=InventoryRules.Optional(v.IconKey)};
        if(!InventoryRules.Code(v.Code,50)||!InventoryRules.Clean(v.Name,100,true)||!InventoryRules.AmenityCategories.Contains(v.Category)||v.IconKey is not null&&!InventoryRules.Icons.Contains(v.IconKey))return Task.FromResult(Invalid());
        return writes.Write(actor,"INV_AMENITY_CHANGED",id??Guid.Empty,intent,v,"Amenity",null,async(db,c)=>
        {
            var row=id is {} key?await db.Amenities.SingleOrDefaultAsync(x=>x.Id==key,c):null;if(id is not null&&row is null)return new(404);
            if(row is null){row=new(){Code=v.Code};db.Amenities.Add(row);}else if(row.Code!=v.Code)return Invalid("Mã tiện nghi không được đổi.");
            if(id is not null&&new AmenityInput(row.Code,row.Name,row.Category,row.IconKey,row.IsFilterable,row.IsActive)==v)return new(303,Id:row.Id);
            row.Name=v.Name;row.Category=v.Category;row.IconKey=v.IconKey;row.IsFilterable=v.IsFilterable;row.IsActive=v.IsActive;
            var types=await(from link in db.RoomTypeAmenities join t in db.RoomTypes on link.RoomTypeId equals t.Id where link.AmenityId==row.Id orderby t.Id select t).ToArrayAsync(c);foreach(var type in types)writes.Touch(db,type);
            return new(303,Id:row.Id);
        },ct,(db,c)=>db.RoomTypeAmenities.Where(x=>x.AmenityId==(id??Guid.Empty)).Select(x=>x.RoomTypeId).ToArrayAsync(c));
    }
    public Task<InventoryResult> LinkAmenity(InventoryActor actor,Guid typeId,Guid amenityId,bool linked,string? note,string intent,CancellationToken ct=default)
    {
        note=InventoryRules.Optional(note);
        if(!InventoryRules.Clean(note,200))return Task.FromResult(Invalid());
        return writes.Write(actor,"INV_LINKS_CHANGED",typeId,intent,new{amenityId,linked,note},"RoomType",null,async(db,c)=>
        {
            var type=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==typeId,c);var amenity=await db.Amenities.SingleOrDefaultAsync(x=>x.Id==amenityId,c);if(type is null||amenity is null)return new(404);
            if(linked&&!amenity.IsActive)return Invalid("Tiện nghi đã ngừng sử dụng; không thể gắn mới.");
            var row=await db.RoomTypeAmenities.SingleOrDefaultAsync(x=>x.RoomTypeId==typeId&&x.AmenityId==amenityId,c);
            if(linked)
            {
                if(row is not null&&row.Note==note)return new(303,Id:typeId);
                if(row is not null)
                {
                    // G4 junction permissions deliberately allow INSERT/DELETE, not UPDATE.
                    // The write scope already holds the inventory lock and transaction;
                    // replacement and its audit either commit together or roll back together.
                    var removed=await db.RoomTypeAmenities.Where(x=>x.RoomTypeId==typeId&&x.AmenityId==amenityId).ExecuteDeleteAsync(c);
                    if(removed!=1)return Conflict("Tiện nghi đã thay đổi. Hãy tải lại trước khi lưu.");
                    db.Entry(row).State=EntityState.Detached;
                }
                db.RoomTypeAmenities.Add(new(){RoomTypeId=typeId,AmenityId=amenityId,Note=note});
            }
            else{if(row is null)return new(303,Id:typeId);db.RoomTypeAmenities.Remove(row);}
            writes.Touch(db,type);return new(303,Id:typeId);
        },ct);
    }
}
