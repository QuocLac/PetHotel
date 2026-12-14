using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Inventory;
using PetHotel.Infrastructure.Persistence.Locking;
using Microsoft.EntityFrameworkCore.Storage;
using SkiaSharp;
namespace PetHotel.Tests.Integration.Inventory;

[Collection("G01 Development SQL")]
public sealed class InventoryDevelopmentSqlTests
{
    private const string Reason="Thay đổi dữ liệu mô phỏng theo GO G01.";
    internal static PetPhotoUpload Photo(string file="g01-image.png")
    {using var bitmap=new SKBitmap(360,240);using(var canvas=new SKCanvas(bitmap)){canvas.Clear(new SKColor(59,111,83));}using var image=SKImage.FromBitmap(bitmap);using var data=image.Encode(SKEncodedImageFormat.Png,90);return new(new MemoryStream(data.ToArray()),file,"image/png");}
    private static async Task Ready(InventoryDevelopmentFixture f,RoomData room)=>Assert.Equal(303,(await f.Inventory.RoomAction(f.Admin,room.Id,"Ready",await f.Intent("INV_ROOM_READY",room.Id),reason:"",inspected:true)).Status);
    private static async Task Upload(InventoryDevelopmentFixture f,Guid type)=>Assert.Equal(303,(await f.Media.Upload(f.Admin,type,[Photo()],"ILLUSTRATION","Phòng mô phỏng, không phải phòng kinh doanh",true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",type))).Status);
    [G01DevelopmentFact]
    public async Task RealDevelopmentCreationReadinessPublicationPublicPrivacyAndRetirement()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var room=await f.NewRoom(t,cap:1);
        Assert.Equal("OUT_OF_SERVICE",room.Status);Assert.Equal(1,room.Capacity);
        Assert.Equal(422,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        await Ready(f,room);await Upload(f,t.Id);
        Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        var detail=await f.Catalog.Detail(t.Value.Slug);Assert.NotNull(detail);Assert.Equal("Ảnh tham khảo",Assert.Single(detail.Type.Photos).Source);Assert.Empty(detail.Rates);Assert.Contains(detail.Gaps,g=>g.Kind=="NO_RATE");
        var photo=Assert.Single(detail.Type.Photos);Assert.Equal(200,(await f.Media.Image(photo.Id,false)).Status);Assert.Equal(404,(await f.Media.Image(Guid.NewGuid(),false)).Status);
        await using(var db=f.Fresh()){var persisted=await db.RoomTypes.AsNoTracking().SingleAsync(x=>x.Id==t.Id);Assert.True(persisted.IsPublished);Assert.True(await db.AuditLogs.AnyAsync(x=>x.ActionCode=="INV_TYPE_PUBLISHED"&&x.EntityId==t.Id.ToString()));}
        Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Unpublish",await f.Intent("INV_TYPE_UNPUBLISHED",t.Id))).Status);Assert.Null(await f.Catalog.Detail(t.Value.Slug));Assert.Equal(404,(await f.Media.Image(photo.Id,false)).Status);
        Assert.Equal(303,(await f.Inventory.RoomAction(f.Admin,room.Id,"Retire",await f.Intent("INV_ROOM_RETIRED",room.Id),Reason)).Status);Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Retire",await f.Intent("INV_TYPE_RETIRED",t.Id),Reason)).Status);
        Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,null,t.Value with{Code=t.Value.Code.ToLowerInvariant(),Slug=t.Value.Slug.ToUpperInvariant()},await f.Intent("INV_TYPE_CREATED",Guid.Empty))).Status);
        await using(var db=f.Fresh()){Assert.False((await db.Rooms.SingleAsync(x=>x.Id==room.Id)).IsActive);Assert.False((await db.RoomTypes.SingleAsync(x=>x.Id==t.Id)).IsActive);}
    }
    [G01DevelopmentFact]
    public async Task FreshActorStaffDutyMalformedExpiredIntentAndImmutableIdentityAreEnforced()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var room=await f.NewRoom(t);
        Assert.Equal(400,(await f.Inventory.SaveType(f.Admin,t.Id,t.Value,"malformed")).Status);
        var token=await f.Intent("INV_TYPE_UPDATED",t.Id);var intent=JsonSerializer.Deserialize<InventoryIntent>(token)!;
        Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,t.Id,t.Value,JsonSerializer.Serialize(intent with{Expires=f.Clock.Now.AddSeconds(-1)}))).Status);
        Assert.Equal(403,(await f.Inventory.SaveType(f.Admin with{Stamp="revoked"},t.Id,t.Value,token)).Status);
        Assert.Equal(403,(await f.Inventory.SaveType(f.Staff,t.Id,t.Value,JsonSerializer.Serialize(intent with{ActorId=f.Staff.Id}))).Status);
        Assert.Equal(422,(await f.Inventory.SaveType(f.Admin,t.Id,t.Value with{Code=t.Value.Code+"X"},token)).Status);
        var reader=f.Provider.GetRequiredService<IInventoryOperationsReader>();var staff=await reader.Rooms(f.Staff);Assert.NotNull(staff);var row=Assert.Single(staff.Rooms,x=>x.Id==room.Id);Assert.Null(row.Notes);Assert.Empty(row.Version);
        await using(var db=f.Trusted()){var profile=await db.StaffProfiles.SingleAsync(x=>x.UserId==f.Staff.Id);profile.IsActiveDuty=false;await db.SaveChangesAsync();}
        Assert.Null(await reader.Rooms(f.Staff));Assert.Null(await reader.Rooms(f.Customer));
    }
    [G01DevelopmentFact]
    public async Task DuplicateCreateReplayNoOpChangedPayloadStaleAndFrozenClockAreDistinct()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var value=f.TypeInput();var create=await f.Intent("INV_TYPE_CREATED",Guid.Empty);
        var first=await f.Inventory.SaveType(f.Admin,null,value,create);Assert.Equal(303,first.Status);f.OwnedTypes.Add(first.Id!.Value);
        Assert.Equal(first.Id,(await f.Inventory.SaveType(f.Admin,null,value,create)).Id);
        Assert.Equal(first.Id,(await f.Inventory.SaveType(f.Admin,null,value with{Code=value.Code.ToLowerInvariant(),Slug=value.Slug.ToUpperInvariant()},create)).Id);
        Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,null,value with{Name="Nội dung khác"},create)).Status);
        Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,null,value,await f.Intent("INV_TYPE_CREATED",Guid.Empty))).Status);
        var before=(await f.Inventory.Type(f.Admin,first.Id.Value))!;var update=await f.Intent("INV_TYPE_UPDATED",before.Id);
        Assert.Equal(303,(await f.Inventory.SaveType(f.Admin,before.Id,before.Value,update)).Status);Assert.Equal(before.Version,(await f.Inventory.Type(f.Admin,before.Id))!.Version);
        var secondUpdate=await f.Intent("INV_TYPE_UPDATED",before.Id);
        var results=await Task.WhenAll(f.Inventory.SaveType(f.Admin,before.Id,before.Value with{Name="Tên một"},update),f.Inventory.SaveType(f.Admin,before.Id,before.Value with{Name="Tên hai"},secondUpdate));
        Assert.Single(results,x=>x.Status==303);Assert.Single(results,x=>x.Status==409);Assert.NotEqual(before.Version,(await f.Inventory.Type(f.Admin,before.Id))!.Version);
        await Assert.ThrowsAsync<IOException>(()=>f.Inventory.Form(f.Admin,"INV_TYPE_UPDATED",before.Id,expectedVersion:before.Version));
        await using var db=f.Fresh();Assert.Equal(1,await db.RoomTypes.CountAsync(x=>x.Code==value.Code));Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode=="INV_TYPE_CREATED"));Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode=="INV_TYPE_UPDATED"));
    }
    [G01DevelopmentFact]
    public async Task SameClockAmenityAbaAndParentChildChangesInvalidatePreviews()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var input=new AmenityInput(f.RunTag+"-A","Không khí sạch","CLIMATE","leaf",true,true);
        var create=await f.Inventory.SaveAmenity(f.Admin,null,input,await f.Intent("INV_AMENITY_CHANGED",Guid.Empty));Assert.Equal(303,create.Status);var id=create.Id!.Value;
        var stale=await f.Intent("INV_AMENITY_CHANGED",id);var before=await f.Intent("INV_TYPE_UPDATED",t.Id);
        Assert.Equal(303,(await f.Inventory.LinkAmenity(f.Admin,t.Id,id,true,"Có kiểm chứng",await f.Intent("INV_LINKS_CHANGED",t.Id))).Status);
        Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,t.Id,t.Value,before)).Status);
        Assert.Equal(303,(await f.Inventory.SaveAmenity(f.Admin,id,input with{Name="Không khí dịu"},stale)).Status);
        Assert.Equal(303,(await f.Inventory.SaveAmenity(f.Admin,id,input,await f.Intent("INV_AMENITY_CHANGED",id))).Status);
        Assert.Equal(409,(await f.Inventory.SaveAmenity(f.Admin,id,input with{Name="Gửi từ biểu mẫu cũ"},stale)).Status);
        Assert.Equal(303,(await f.Inventory.LinkAmenity(f.Admin,t.Id,id,false,null,await f.Intent("INV_LINKS_CHANGED",t.Id))).Status);
        await using var db=f.Fresh();Assert.True(await db.Amenities.AnyAsync(x=>x.Id==id));Assert.False(await db.RoomTypeAmenities.AnyAsync(x=>x.RoomTypeId==t.Id&&x.AmenityId==id));
    }
    [G01DevelopmentFact]
    public async Task PriceRaceLookupReplacementAndReferencedSnapshotsRemainImmutable()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var room=await f.NewRoom(t);await Ready(f,room);await Upload(f,t.Id);
        Assert.Equal("TYPE_UNAVAILABLE",(await f.Provider.GetRequiredService<IPriceLookupReader>().Lookup(new(t.Id,20,InventoryRules.Today(f.Clock)))).Status);Assert.Null(await f.Catalog.Constraints(t.Id));
        Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        var day=InventoryRules.Today(f.Clock);var row=new RateInput("Giá cũ",0,20.01m,400000,120000);var a=await f.Intent("PRICE_RATE_CREATED",t.Id);var b=await f.Intent("PRICE_RATE_CREATED",t.Id);
        var results=await Task.WhenAll(f.Pricing.Add(f.Admin,t.Id,row,day.AddDays(-2),null,a),f.Pricing.Add(f.Admin,t.Id,row,day.AddDays(-2),null,b));Assert.Single(results,x=>x.Status==303);Assert.Single(results,x=>x.Status==409);
        var old=Assert.Single((await f.Pricing.Rates(f.Admin,t.Id))!.Rates);var requested=await f.Provider.GetRequiredService<IPriceLookupReader>().Lookup(new(t.Id,20,day));Assert.Equal(400000,requested.BaseVnd);
        var booking=await f.SeedObligation(room,day.AddDays(-2),1,live:false,tierId:old.Id,completed:true);
        Assert.Equal(303,(await f.Pricing.Replace(f.Admin,t.Id,[row with{Name="Giá mới",Base=450000,Shared=150000}],day.AddDays(3),null,Reason,await f.Intent("PRICE_SET_REPLACED",t.Id))).Status);
        await using var db=f.Fresh();var persisted=await db.RoomPricingTiers.AsNoTracking().SingleAsync(x=>x.Id==old.Id);Assert.False(persisted.IsActive);Assert.Equal(400000,persisted.PricePerNightVnd);Assert.Null(persisted.EffectiveTo);Assert.Equal(day.AddDays(-2),persisted.EffectiveFrom);
        Assert.Equal(3,await db.RoomPricingTiers.CountAsync(x=>x.RoomTypeId==t.Id));var item=await db.BookingPetItems.AsNoTracking().SingleAsync(x=>x.Id==booking.Item);Assert.Equal(old.Id,item.AppliedPricingTierId);Assert.Equal(400000,item.QuotedBaseNightlyRate);Assert.Equal(120000,item.QuotedSharedNightlyRate);
        Assert.Equal(400000,(await f.Provider.GetRequiredService<IPriceLookupReader>().Lookup(new(t.Id,20,day.AddDays(2)))).BaseVnd);Assert.Equal(450000,(await f.Provider.GetRequiredService<IPriceLookupReader>().Lookup(new(t.Id,20,day.AddDays(3)))).BaseVnd);
    }
    [G01DevelopmentFact]
    public async Task RateRetirementFlushAuditAndUnknownCommitHaveAtomicOrReplaySafeOutcomes()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var day=InventoryRules.Today(f.Clock);var row=new RateInput("Giá thử",0,20.01m,400000,120000);
        Assert.Equal(303,(await f.Pricing.Add(f.Admin,t.Id,row,day,null,await f.Intent("PRICE_RATE_CREATED",t.Id))).Status);var before=(await f.Pricing.Rates(f.Admin,t.Id))!;
        foreach(var point in new[]{"AfterRateRetirement","AfterFlush","BeforeAudit","BeforeCommit"})
        {f.Observer.FailAt=point;var token=await f.Intent("PRICE_SET_REPLACED",t.Id);Assert.Equal(503,(await f.Pricing.Replace(f.Admin,t.Id,[row with{Base=500000}],day.AddDays(2),null,Reason,token)).Status);f.Observer.FailAt=null;var fresh=(await f.Pricing.Rates(f.Admin,t.Id))!;Assert.Equal(before.Type.Version,fresh.Type.Version);Assert.Equal(before.Rates,fresh.Rates);}
        var unknown=await f.Intent("PRICE_SET_REPLACED",t.Id);f.Observer.FailAt="AfterCommit";Assert.Equal(503,(await f.Pricing.Replace(f.Admin,t.Id,[row with{Base=500000}],day.AddDays(2),null,Reason,unknown)).Status);f.Observer.FailAt=null;Assert.Equal(303,(await f.Pricing.Replace(f.Admin,t.Id,[row with{Base=500000}],day.AddDays(2),null,Reason,unknown)).Status);
        await using var db=f.Fresh();Assert.Equal(3,await db.RoomPricingTiers.CountAsync(x=>x.RoomTypeId==t.Id));Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode=="PRICE_SET_REPLACED"));
    }
    [G01DevelopmentFact]
    public async Task ShrinkUsesFutureSparseSlotsAndPastHistoryWithoutRewritingAllocations()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var r=await f.NewRoom(t);var day=InventoryRules.Today(f.Clock);
        var past=await f.SeedObligation(r,day.AddDays(-2),3,completed:true);await f.SeedObligation(r,day.AddDays(-2),1,live:true);await f.SeedObligation(r,day.AddDays(-2),2,live:true);await f.SeedObligation(r,day.AddDays(2),1);await f.SeedObligation(r,day.AddDays(2),2);
        var input=new RoomInput(t.Id,r.Code,r.Zone!,2);Assert.Equal(303,(await f.Inventory.SaveRoom(f.Admin,r.Id,input,await f.Intent("INV_ROOM_UPDATED",r.Id))).Status);
        Assert.Equal(409,(await f.Inventory.SaveRoom(f.Admin,r.Id,input with{SlotCapacity=1},await f.Intent("INV_ROOM_UPDATED",r.Id))).Status);
        Assert.Equal(422,(await f.Inventory.SaveRoom(f.Admin,r.Id,input with{SlotCapacity=0},await f.Intent("INV_ROOM_UPDATED",r.Id))).Status);
        Assert.Equal(409,(await f.Inventory.SaveRoom(f.Admin,r.Id,input with{FloorOrZone=r.Zone+"-NEW"},await f.Intent("INV_ROOM_UPDATED",r.Id))).Status);
        await using(var db=f.Fresh()){Assert.Equal(3,(await db.RoomAllocationNights.SingleAsync(x=>x.RoomAllocationId==past.Allocation)).SlotNumber);Assert.Equal(2,(await db.Rooms.SingleAsync(x=>x.Id==r.Id)).SlotCapacity);}
        var sparse=await f.NewRoom(t,"SPARSE");await f.SeedObligation(sparse,day.AddDays(3),3);Assert.Equal(409,(await f.Inventory.SaveRoom(f.Admin,sparse.Id,new(t.Id,sparse.Code,sparse.Zone!,2),await f.Intent("INV_ROOM_UPDATED",sparse.Id))).Status);
        var next=await f.NewType("OTHER");Assert.Equal(409,(await f.Inventory.SaveRoom(f.Admin,r.Id,input with{RoomTypeId=next.Id},await f.Intent("INV_ROOM_UPDATED",r.Id))).Status);
        Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,t.Id,t.Value with{AreaSqm=1.5m},await f.Intent("INV_TYPE_UPDATED",t.Id))).Status);
        Assert.Equal(409,(await f.Inventory.RoomAction(f.Admin,r.Id,"Retire",await f.Intent("INV_ROOM_RETIRED",r.Id),Reason)).Status);
    }
    [G01DevelopmentFact]
    public async Task OpenOverstayBlocksShrinkRetirementAndEvenFutureMaintenanceWithoutPredictedCheckout()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var r=await f.NewRoom(t);var day=InventoryRules.Today(f.Clock);await f.SeedObligation(r,day.AddDays(-2),1,live:true);await f.SeedObligation(r,day.AddDays(-2),2,live:true);
        Assert.Equal(409,(await f.Inventory.SaveRoom(f.Admin,r.Id,new(t.Id,r.Code,r.Zone!,1),await f.Intent("INV_ROOM_UPDATED",r.Id))).Status);
        Assert.Equal(409,(await f.Inventory.Block(f.Admin,r.Id,null,"Schedule",new("DEEP_CLEANING",day.AddDays(20),day.AddDays(21),Reason),await f.Intent("INV_BLOCK_SCHEDULED",r.Id))).Status);
        Assert.Equal(409,(await f.Inventory.RoomAction(f.Admin,r.Id,"OOS",await f.Intent("INV_ROOM_UPDATED",r.Id),Reason)).Status);
    }
    [G01DevelopmentFact]
    public async Task MaintenanceAdjacencyOverlapLifecycleAndCrossSpeciesZoneAreProtected()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var r=await f.NewRoom(t);var day=InventoryRules.Today(f.Clock);await f.SeedObligation(r,day.AddDays(3),1);
        var block=new BlockInput("DEEP_CLEANING",day,day.AddDays(3),Reason);var created=await f.Inventory.Block(f.Admin,r.Id,null,"Schedule",block,await f.Intent("INV_BLOCK_SCHEDULED",r.Id));Assert.Equal(303,created.Status);
        Assert.Equal(409,(await f.Inventory.Block(f.Admin,r.Id,null,"Schedule",block with{StartDate=day.AddDays(2),EndDate=day.AddDays(4)},await f.Intent("INV_BLOCK_SCHEDULED",r.Id))).Status);
        Assert.Equal(303,(await f.Inventory.Block(f.Admin,r.Id,created.Id,"Start",null,await f.Intent("INV_BLOCK_STARTED",r.Id))).Status);
        f.Clock.Now=f.Clock.Now.AddDays(4);Assert.Equal("MAINTENANCE",(await f.Inventory.Room(f.Admin,r.Id))!.Status);
        Assert.Equal(303,(await f.Inventory.Block(f.Admin,r.Id,created.Id,"Complete",null,await f.Intent("INV_BLOCK_COMPLETED",r.Id),true)).Status);Assert.Equal("CLEANING",(await f.Inventory.Room(f.Admin,r.Id))!.Status);await Ready(f,r);
        var cat=await f.NewType("CAT","CAT");Assert.Equal(409,(await f.Inventory.SaveRoom(f.Admin,null,new(cat.Id,f.RunTag+"-CATROOM",r.Zone!.ToLowerInvariant()),await f.Intent("INV_ROOM_CREATED",cat.Id))).Status);
    }
    [G01DevelopmentFact]
    public async Task MediaBatchPrimaryRollbackSoftRemovalAndPublicParentChecksAreAtomic()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var r=await f.NewRoom(t);await Ready(f,r);
        Assert.Equal(422,(await f.Media.Upload(f.Admin,t.Id,[Photo(),new(new MemoryStream("<svg/>"u8.ToArray()),"invalid.svg","image/svg+xml")],"ILLUSTRATION",null,true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id))).Status);Assert.Empty((await f.Media.List(f.Admin,t.Id))!.Photos);
        await Upload(f,t.Id);Assert.Equal(303,(await f.Media.Upload(f.Admin,t.Id,[Photo("second.png")],"ACTUAL","Ảnh thử đã khai nguồn",true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id))).Status);
        var rows=(await f.Media.List(f.Admin,t.Id))!.Photos;var first=Assert.Single(rows,x=>x.Primary);var second=Assert.Single(rows,x=>!x.Primary);
        f.Observer.FailAt="AfterPrimaryClear";Assert.Equal(503,(await f.Media.Change(f.Admin,t.Id,second.Id,"Primary",null,null,false,0,await f.Intent("PUB_ROOM_PHOTO_PRIMARY",t.Id))).Status);f.Observer.FailAt=null;Assert.Equal(first.Id,Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos,x=>x.Primary).Id);
        Assert.Equal(303,(await f.Media.Change(f.Admin,t.Id,second.Id,"Primary",null,null,false,0,await f.Intent("PUB_ROOM_PHOTO_PRIMARY",t.Id))).Status);Assert.Equal(second.Id,Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos,x=>x.Primary).Id);
        Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        var image=await f.Media.Image(second.Id,false);Assert.Equal(200,image.Status);using var decoded=SKBitmap.Decode(image.Bytes);Assert.True(decoded.Width<=1280&&decoded.Height<=1280);Assert.Equal(404,(await f.Media.Image(second.Id,false,f.Admin,Guid.NewGuid())).Status);
        foreach(var p in rows)Assert.Equal(303,(await f.Media.Change(f.Admin,t.Id,p.Id,"Remove",null,null,false,0,await f.Intent("PUB_ROOM_PHOTO_REMOVED",t.Id))).Status);
        Assert.Null(await f.Catalog.Detail(t.Value.Slug));Assert.Equal(404,(await f.Media.Image(second.Id,false)).Status);
        await using var db=f.Fresh();Assert.Equal(2,await db.RoomTypeMedias.CountAsync(x=>x.RoomTypeId==t.Id));Assert.False((await db.RoomTypes.SingleAsync(x=>x.Id==t.Id)).IsPublished);Assert.All(await(from p in db.RoomTypeMedias join a in db.MediaAssets on p.MediaAssetId equals a.Id where p.RoomTypeId==t.Id select a).ToArrayAsync(),a=>Assert.Equal("SOFT_DELETED",a.LifecycleStatus));
    }
    [G01DevelopmentFact]
    public async Task SurchargeReplacementKeepsOldCodePayloadAndCreatesBoundedBridges()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var day=InventoryRules.Today(f.Clock);var v=new SurchargeInput(f.RunTag+"-SC",f.RunTag+" phụ thu mô phỏng","OTHER","FIXED_AMOUNT",1000,null,day,null,new(8,0),new(9,0),"Không phải phụ thu kinh doanh",true);
        var first=await f.Pricing.Surcharge(f.Admin,null,v,"Create","",await f.Intent("PRICE_SURCHARGE_CREATED",Guid.Empty));Assert.Equal(303,first.Status);
        Assert.Equal(409,(await f.Pricing.Surcharge(f.Admin,null,v with{Code=f.RunTag+"-SC2"},"Create","",await f.Intent("PRICE_SURCHARGE_CREATED",Guid.Empty))).Status);
        var replacement=v with{Code=f.RunTag+"-SC3",From=day.AddDays(2),To=day.AddDays(4),Flat=2000};Assert.Equal(303,(await f.Pricing.Surcharge(f.Admin,first.Id,replacement,"Replace",Reason,await f.Intent("PRICE_SURCHARGE_REPLACED",first.Id!.Value))).Status);
        await using var db=f.Fresh();var old=await db.SurchargeRules.SingleAsync(x=>x.Id==first.Id);Assert.Equal(v.Code,old.Code);Assert.Equal(1000,old.FlatAmountVnd);Assert.Null(old.AppliesToDate);Assert.False(old.IsActive);Assert.Equal(3,await db.SurchargeRules.CountAsync(x=>x.IsActive&&x.Name.StartsWith(f.RunTag+" ")));
    }
    [G01DevelopmentFact]
    public async Task MediaConfirmedRollbackCleansOnlyNewFilesUnknownCommitRetainsAndReplayDeduplicates()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var token=await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id);
        f.Observer.FailAt="AfterFlush";var rollback=await f.Media.Upload(f.Admin,t.Id,[Photo("sensitive-original-canary.png")],"ILLUSTRATION","Ảnh thử",true,token);Assert.Equal(503,rollback.Status);Assert.False(rollback.CommitUnknown);f.Observer.FailAt=null;
        Assert.Empty((await f.Media.List(f.Admin,t.Id))!.Photos);Assert.Empty(Directory.GetFiles(f.MediaRoot,"*",SearchOption.AllDirectories));
        f.Observer.FailAt="AfterCommit";var unknown=await f.Media.Upload(f.Admin,t.Id,[Photo("sensitive-original-canary.png")],"ILLUSTRATION","Ảnh thử",true,token);Assert.Equal(503,unknown.Status);Assert.True(unknown.CommitUnknown);f.Observer.FailAt=null;
        Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos);Assert.Equal(2,Directory.GetFiles(f.MediaRoot,"*",SearchOption.AllDirectories).Length);
        Assert.Equal(303,(await f.Media.Upload(f.Admin,t.Id,[Photo("sensitive-original-canary.png")],"ILLUSTRATION","Ảnh thử",true,token)).Status);Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos);Assert.Equal(2,Directory.GetFiles(f.MediaRoot,"*",SearchOption.AllDirectories).Length);
        await using var db=f.Fresh();var audits=await db.AuditLogs.Where(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode=="PUB_ROOM_PHOTO_UPLOADED").ToArrayAsync();var audit=Assert.Single(audits);Assert.DoesNotContain("canary",JsonSerializer.Serialize(audit),StringComparison.OrdinalIgnoreCase);Assert.NotNull(audit.IpAddressHash);Assert.Equal(64,audit.CorrelationId!.Length);
    }
    [G01DevelopmentFact]
    public async Task MediaBatchLimitsSourceClassificationAndSortOverflowRejectWithoutPartialMetadata()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();
        Assert.Equal(422,(await f.Media.Upload(f.Admin,t.Id,[Photo()],"ACTUAL",null,false,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id))).Status);
        Assert.Equal(422,(await f.Media.Upload(f.Admin,t.Id,Enumerable.Range(0,6).Select(_=>Photo()).ToArray(),"ILLUSTRATION",null,true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id))).Status);
        for(var batch=0;batch<4;batch++)Assert.Equal(303,(await f.Media.Upload(f.Admin,t.Id,Enumerable.Range(0,5).Select(_=>Photo()).ToArray(),"ILLUSTRATION",null,true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id))).Status);
        Assert.Equal(20,(await f.Media.List(f.Admin,t.Id))!.Photos.Count);Assert.Equal(422,(await f.Media.Upload(f.Admin,t.Id,[Photo()],"ILLUSTRATION",null,true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id))).Status);
        await using var db=f.Fresh();Assert.Equal(20,await db.RoomTypeMedias.CountAsync(x=>x.RoomTypeId==t.Id));
    }
    [G01DevelopmentFact]
    public async Task CapacityVersusMaintenanceBothArrivalOrdersInvalidateTheOtherForm()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var day=InventoryRules.Today(f.Clock);
        for(var order=0;order<2;order++)
        {
            var room=await f.NewRoom(t,"ORDER"+order);var capacity=await f.Intent("INV_ROOM_UPDATED",room.Id);var maintenance=await f.Intent("INV_BLOCK_SCHEDULED",room.Id);var value=new RoomInput(t.Id,room.Code,room.Zone!,2);var block=new BlockInput("DEEP_CLEANING",day.AddDays(2),day.AddDays(3),Reason);
            var first=order==0?await f.Inventory.SaveRoom(f.Admin,room.Id,value,capacity):await f.Inventory.Block(f.Admin,room.Id,null,"Schedule",block,maintenance);
            var second=order==0?await f.Inventory.Block(f.Admin,room.Id,null,"Schedule",block,maintenance):await f.Inventory.SaveRoom(f.Admin,room.Id,value,capacity);
            Assert.Equal(303,first.Status);Assert.Equal(409,second.Status);var fresh=(await f.Inventory.Room(f.Admin,room.Id))!;Assert.Equal(order==0?2:3,fresh.Capacity);Assert.Equal(order==0?0:1,fresh.Blocks.Count);Assert.NotEqual(room.Version,fresh.Version);
        }
    }
    [G01DevelopmentFact]
    public async Task PublicationVersusLastImageRemovalBothArrivalOrdersNeverExposeGhostMedia()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();
        for(var order=0;order<2;order++)
        {
            var t=await f.NewType("MEDIA"+order);await Ready(f,await f.NewRoom(t,"MROOM"+order));await Upload(f,t.Id);var photo=Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos);
            var publish=await f.Intent("INV_TYPE_PUBLISHED",t.Id);var remove=await f.Intent("PUB_ROOM_PHOTO_REMOVED",t.Id);
            var first=order==0?await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",publish):await f.Media.Change(f.Admin,t.Id,photo.Id,"Remove",null,null,false,0,remove);
            var second=order==0?await f.Media.Change(f.Admin,t.Id,photo.Id,"Remove",null,null,false,0,remove):await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",publish);
            Assert.Equal(303,first.Status);Assert.Equal(409,second.Status);Assert.Equal(order==0?200:404,(await f.Media.Image(photo.Id,false)).Status);Assert.Equal(order==0,(await f.Inventory.Type(f.Admin,t.Id))!.Published);
        }
    }
    [G01DevelopmentFact]
    public async Task RevokedAdminWaitingOnActualInventoryLockCannotWriteAfterLockRelease()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var type=await f.NewType();var token=await f.Intent("INV_TYPE_UPDATED",type.Id);
        await using var held=f.Trusted();await held.Database.OpenConnectionAsync();await using var tx=await held.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        await using(var command=held.Database.GetDbConnection().CreateCommand()){command.Transaction=tx.GetDbTransaction();command.CommandText="DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'pethotel:inventory',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=5000,@DbPrincipal=N'public'; SELECT @r;";Assert.True(Convert.ToInt32(await command.ExecuteScalarAsync())>=0);}
        var reached=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);f.Observer.Callback=(point,_)=>{if(point=="BeforeLocks")reached.TrySetResult();return Task.CompletedTask;};
        var write=f.Inventory.SaveType(f.Admin,type.Id,type.Value with{Name="Không được lưu sau thu hồi"},token);await reached.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await using(var setup=f.Trusted()){var actor=await setup.Users.SingleAsync(x=>x.Id==f.Admin.Id);actor.SecurityStamp=Guid.NewGuid().ToString("N");await setup.SaveChangesAsync();}
        await tx.CommitAsync();Assert.Equal(403,(await write).Status);
        await using var db=f.Fresh();Assert.Equal(type.Value.Name,(await db.RoomTypes.SingleAsync(x=>x.Id==type.Id)).Name);Assert.False(await db.AuditLogs.AnyAsync(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode=="INV_TYPE_UPDATED"));
    }
    [G01DevelopmentFact]
    public async Task ApplicationLockFailuresUseExactStatusAndDeadlockRetriesHaveFreshContexts()
    {
        foreach(var code in new[]{-1,-2,-3,-999})
        {
            var contexts=new List<Guid>();await using var f=new InventoryDevelopmentFixture{LockFactory=db=>{contexts.Add(db.ContextId.InstanceId);return new FailedLocks(code);}};await f.Initialize();
            var result=await f.Inventory.SaveType(f.Admin,null,f.TypeInput(),await f.Intent("INV_TYPE_CREATED",Guid.Empty));Assert.Equal(code==-2?499:code==-999?500:503,result.Status);Assert.Equal(code==-3?3:1,contexts.Distinct().Count());
            await using var db=f.Fresh();Assert.False(await db.RoomTypes.AnyAsync(x=>x.Code.StartsWith(f.RunTag+"-")));Assert.False(await db.AuditLogs.AnyAsync(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode.StartsWith("INV_")));
        }
    }
    private sealed class FailedLocks(int code):IApplicationLockManager
    {
        public Task<ApplicationLockResult> AcquireAsync(ApplicationLockResource r,int timeoutMilliseconds=5000,CancellationToken cancellationToken=default)=>Task.FromResult(ApplicationLockResult.FromFailureCode(r.Name,code));
        public Task<ApplicationLockResult> AcquireMultipleAsync(IReadOnlyCollection<ApplicationLockResource> resources,int timeoutMilliseconds=5000,CancellationToken cancellationToken=default)=>AcquireAsync(ApplicationLockResource.Inventory,timeoutMilliseconds,cancellationToken);
    }
    [G01DevelopmentFact]
    public async Task FiftyOnePublishedProductsHaveStableBoundedServerPagingWithoutForeignProjection()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var owned=new HashSet<Guid>();
        for(var i=0;i<51;i++)
        {
            var t=await f.NewType("PAGE"+i.ToString("D2"));owned.Add(t.Id);var room=await f.NewRoom(t,"PR"+i.ToString("D2"),1);await Ready(f,room);await Upload(f,t.Id);Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        }
        var first=await f.Catalog.List(page:1,size:50);var last=await f.Catalog.List(page:2,size:50);Assert.Equal(51,first.Total);Assert.Equal(50,first.Items.Count);Assert.Single(last.Items);Assert.Equal(51,first.Items.Concat(last.Items).Select(x=>x.Id).Distinct().Count());Assert.All(first.Items.Concat(last.Items),x=>Assert.Contains(x.Id,owned));
        var repeat=await f.Catalog.List(page:1,size:50);Assert.Equal(first.Items.Select(x=>x.Id),repeat.Items.Select(x=>x.Id));
        var direct=await f.Catalog.ById(last.Items[0].Id);Assert.NotNull(direct);Assert.Equal(last.Items[0].Slug,direct.Type.Slug);
        var inventory=await f.Inventory.List(f.Admin,1,20);Assert.True(inventory.Types.Count<=20&&inventory.Rooms.Count<=20);var staff=await f.Provider.GetRequiredService<IInventoryOperationsReader>().Rooms(f.Staff,size:50);Assert.NotNull(staff);Assert.Equal(50,staff.Rooms.Count);
        await f.Receipt("PAGING_51",new{PublicCount=first.Total,FirstPage=first.Items.Select(x=>x.Id),SecondPage=last.Items.Select(x=>x.Id),StableSqlOrder=true,Bound=50});
    }
    [G01DevelopmentFact]
    public async Task PrivatePetMediaCannotBeStreamedEvenWhenMaliciouslyLinkedToPublishedType()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();await Ready(f,await f.NewRoom(t));await Upload(f,t.Id);Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        var actor=new PetActor(f.Customer.Id,f.Customer.Stamp,"CUSTOMER",f.RunTag);var pets=f.Provider.GetRequiredService<IPetProfileService>();var contacts=await f.Provider.GetRequiredService<IEmergencyContactService>().ListContacts(actor);var created=await pets.Create(actor,new("Bé mô phỏng G01","DOG","UNKNOWN",5),contacts.Data!.Version);Assert.Equal(200,created.Status);f.TrackPet(created.Data!.Id);
        var media=f.Provider.GetRequiredService<IPetMediaService>();var list=await media.List(actor,created.Data.Id);Assert.Equal(200,(await media.Upload(actor,created.Data.Id,list.Data!.Version,[Photo()],"Ảnh thú cưng riêng tư",false)).Status);var privatePhoto=Assert.Single((await media.List(actor,created.Data.Id)).Data!.Items);
        Assert.Equal(200,(await media.Image(actor,created.Data.Id,privatePhoto.Id,false)).Status);Assert.Equal(404,(await f.Media.Image(privatePhoto.Id,false)).Status);
        Guid badLink;
        await using(var setup=f.Trusted()){var link=new RoomTypeMedia{RoomTypeId=t.Id,MediaAssetId=privatePhoto.Id,Caption="[ACTUAL] Invalid private source test",SortOrder=99,IsPrimary=false};setup.RoomTypeMedias.Add(link);badLink=link.Id;await setup.SaveChangesAsync();}
        Assert.Equal(404,(await f.Media.Image(badLink,false)).Status);Assert.Equal(404,(await f.Media.Image(badLink,false,f.Admin,t.Id)).Status);Assert.Equal(200,(await media.Image(actor,created.Data.Id,privatePhoto.Id,false)).Status);Assert.DoesNotContain((await f.Catalog.Detail(t.Value.Slug))!.Type.Photos,x=>x.Id==badLink);
    }
    [G01DevelopmentFact]
    public async Task PhysicalKernelTieBreakMatchesActualSqlUniqueidentifierOrdering()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var first=Guid.Parse("00000001-0000-0000-0000-000000000000");var second=Guid.Parse("00000000-0000-0000-0000-000000000001");await using var db=f.Fresh();await db.Database.OpenConnectionAsync();await using var q=db.Database.GetDbConnection().CreateCommand();q.CommandText="SELECT TOP(1) Id FROM (SELECT @a AS Id UNION ALL SELECT @b) x ORDER BY Id";q.Parameters.Add(new Microsoft.Data.SqlClient.SqlParameter("@a",System.Data.SqlDbType.UniqueIdentifier){Value=first});q.Parameters.Add(new Microsoft.Data.SqlClient.SqlParameter("@b",System.Data.SqlDbType.UniqueIdentifier){Value=second});var expected=(Guid)(await q.ExecuteScalarAsync())!;
        var owner=Guid.NewGuid();var now=new DateTime(2026,11,9,0,0,0,DateTimeKind.Unspecified);var result=PricingRules.Physical([new(owner,Guid.NewGuid(),first,400000,120000,5,null,now),new(owner,Guid.NewGuid(),second,400000,150000,5,null,now)]);Assert.Equal(expected,Assert.Single(result.Items,x=>x.BaseAnchor).ItemId);Assert.Equal(550000,result.Total);
    }
    [G01DevelopmentFact]
    public async Task PublishPrerequisitesUnusedRetypeInactiveCapacityAndLegacyPhotoSourcesFailClosed()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var room=await f.NewRoom(t);
        Assert.Equal(422,(await f.Inventory.SaveRoom(f.Admin,null,new(t.Id,f.RunTag+"-TOOBIG",room.Zone!,4),await f.Intent("INV_ROOM_CREATED",t.Id))).Status);
        await Ready(f,room);Assert.Equal(422,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        await Upload(f,t.Id);var media=Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos);
        await using(var setup=f.Trusted()){var legacy=await setup.RoomTypeMedias.SingleAsync(x=>x.Id==media.Id);legacy.Caption="Nguồn cũ chưa xác nhận";await setup.SaveChangesAsync();}
        Assert.Equal(422,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        Assert.Equal(303,(await f.Media.Change(f.Admin,t.Id,media.Id,"Classify","ILLUSTRATION","Đã rà soát nguồn ảnh",true,0,await f.Intent("PUB_ROOM_PHOTO_UPDATED",t.Id))).Status);
        Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        var next=await f.NewType("RETYPE");Assert.Equal(303,(await f.Inventory.SaveRoom(f.Admin,room.Id,new(next.Id,room.Code,room.Zone!,3),await f.Intent("INV_ROOM_UPDATED",room.Id))).Status);Assert.False((await f.Inventory.Type(f.Admin,t.Id))!.Published);Assert.Equal(next.Id,(await f.Inventory.Room(f.Admin,room.Id))!.TypeId);
        Assert.Equal(303,(await f.Inventory.RoomAction(f.Admin,room.Id,"Retire",await f.Intent("INV_ROOM_RETIRED",room.Id),Reason)).Status);Assert.Equal(409,(await f.Inventory.SaveType(f.Admin,next.Id,next.Value with{MaxSlotsPerRoom=2},await f.Intent("INV_TYPE_UPDATED",next.Id))).Status);
        var noRoom=await f.NewType("NOUNIT");await Upload(f,noRoom.Id);Assert.Equal(422,(await f.Inventory.TypeAction(f.Admin,noRoom.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",noRoom.Id))).Status);
    }
    [G01DevelopmentFact]
    public async Task MaintenanceOverlapRaceFutureStartCancellationAndInactiveAmenitySemantics()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var room=await f.NewRoom(t);var day=InventoryRules.Today(f.Clock);var input=new BlockInput("DEEP_CLEANING",day.AddDays(2),day.AddDays(3),Reason);
        var first=await f.Intent("INV_BLOCK_SCHEDULED",room.Id);var second=await f.Intent("INV_BLOCK_SCHEDULED",room.Id);var race=await Task.WhenAll(f.Inventory.Block(f.Admin,room.Id,null,"Schedule",input,first),f.Inventory.Block(f.Admin,room.Id,null,"Schedule",input,second));Assert.Single(race,x=>x.Status==303);Assert.Single(race,x=>x.Status==409);var block=race.Single(x=>x.Status==303).Id;
        Assert.Equal(422,(await f.Inventory.Block(f.Admin,room.Id,block,"Start",null,await f.Intent("INV_BLOCK_STARTED",room.Id))).Status);
        Assert.Equal(303,(await f.Inventory.Block(f.Admin,room.Id,block,"Cancel",null,await f.Intent("INV_BLOCK_CANCELLED",room.Id))).Status);Assert.Equal(409,(await f.Inventory.Block(f.Admin,room.Id,block,"Cancel",null,await f.Intent("INV_BLOCK_CANCELLED",room.Id))).Status);
        var amenity=new AmenityInput(f.RunTag+"-INACTIVE","Tiện nghi tạm ngừng","COMFORT",null,true,false);var created=await f.Inventory.SaveAmenity(f.Admin,null,amenity,await f.Intent("INV_AMENITY_CHANGED",Guid.Empty));Assert.Equal(303,created.Status);Assert.Equal(422,(await f.Inventory.LinkAmenity(f.Admin,t.Id,created.Id!.Value,true,null,await f.Intent("INV_LINKS_CHANGED",t.Id))).Status);
    }
    [G01DevelopmentFact]
    public async Task UnpublishWithLiveStayDoesNotChangeAnyExistingStayOrBookingSnapshot()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var room=await f.NewRoom(t);await Ready(f,room);await Upload(f,t.Id);Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);
        var own=await f.SeedObligation(room,InventoryRules.Today(f.Clock).AddDays(-2),1,live:true);
        async Task<string> Snapshot(){await using var db=f.Fresh();return InventoryWriteScope.Digest(new{Booking=await db.Bookings.AsNoTracking().SingleAsync(x=>x.Id==own.Booking),Item=await db.BookingPetItems.AsNoTracking().SingleAsync(x=>x.Id==own.Item),Stay=await db.StayRecords.AsNoTracking().SingleAsync(x=>x.BookingPetItemId==own.Item),Allocation=await db.RoomAllocations.AsNoTracking().SingleAsync(x=>x.Id==own.Allocation)});}
        var before=await Snapshot();var photo=Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos);Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Unpublish",await f.Intent("INV_TYPE_UNPUBLISHED",t.Id))).Status);Assert.Equal(before,await Snapshot());Assert.Null(await f.Catalog.Detail(t.Value.Slug));Assert.Equal(404,(await f.Media.Image(photo.Id,false)).Status);
    }
    [G01DevelopmentFact]
    public async Task ActualAuditConstraintFailureRollsBackAlreadyFlushedBusinessData()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();var token=await f.Intent("INV_TYPE_UPDATED",t.Id);
        var brokenAuditActor=f.Admin with{IpKey=null};var result=await f.Inventory.SaveType(brokenAuditActor,t.Id,t.Value with{Name="Không được lưu thiếu nhật ký"},token);Assert.Equal(503,result.Status);Assert.False(result.CommitUnknown);
        var current=(await f.Inventory.Type(f.Admin,t.Id))!;Assert.Equal(t.Value,current.Value);Assert.Equal(t.Version,current.Version);await using var db=f.Fresh();Assert.False(await db.AuditLogs.AnyAsync(x=>x.ActorUserId==f.Admin.Id&&x.ActionCode=="INV_TYPE_UPDATED"));
    }
    [G01DevelopmentFact]
    public async Task PublicImageMissingAndUnavailableStorageHaveDistinctSafeOutcomes()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();await Ready(f,await f.NewRoom(t));await Upload(f,t.Id);Assert.Equal(303,(await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id))).Status);var photo=Assert.Single((await f.Media.List(f.Admin,t.Id))!.Photos);
        foreach(var status in new[]{404,503})
        {
            var service=new PetHotel.Infrastructure.Persistence.Catalog.SqlCatalogMediaService(f.Provider.GetRequiredService<IServiceScopeFactory>(),f.Provider.GetRequiredService<InventoryWriteScope>(),new ReadFaultStore(status),f.Provider.GetRequiredService<IPetImageProcessor>(),f.Clock);
            var result=await service.Image(photo.Id,false);Assert.Equal(status,result.Status);Assert.Null(result.Bytes);
        }
        Assert.Equal(200,(await f.Media.Image(photo.Id,false)).Status);
    }
    private sealed class ReadFaultStore(int status):IRoomCatalogMediaStore
    {
        public Task<string> Write(ProcessedPetPhoto p,CancellationToken ct)=>throw new InvalidOperationException("Read-only fault seam.");
        public Task<byte[]?> Read(string reference,bool thumbnail,CancellationToken ct)=>status==404?Task.FromResult<byte[]?>(null):Task.FromException<byte[]?>(new IOException("Controlled storage outage."));
        public Task Delete(string reference,CancellationToken ct)=>throw new InvalidOperationException("Read-only fault seam.");
    }
}
