using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Inventory;
namespace PetHotel.Infrastructure.Persistence.Catalog;

public sealed class SqlCatalogMediaService(IServiceScopeFactory scopes,InventoryWriteScope writes,IRoomCatalogMediaStore store,IPetImageProcessor processor,TimeProvider time):ICatalogMediaService
{
    private static bool Caption(string? value)=>InventoryRules.Clean(value,185);
    public async Task<CatalogMediaPage?> List(InventoryActor actor,Guid typeId,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct))throw new UnauthorizedAccessException();
        var type=await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==typeId,ct);if(type is null)return null;
        var photos=await CatalogQueries.Photos(db,typeId).AsNoTracking().OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id).ToArrayAsync(ct);
        return new(SqlInventoryService.Data(type),photos.Select(x=>new CatalogPhoto(x.Id,CatalogSource.Caption(x.Caption),CatalogSource.Kind(x.Caption),x.IsPrimary,x.SortOrder)).ToArray());
    }
    public async Task<CatalogImageResult> Image(Guid photoId,bool thumb,InventoryActor? actor=null,Guid? typeId=null,CancellationToken ct=default)
    {
        try
        {
            await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if(actor is not null&&(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct)))return new(403);
            var data=await(from p in db.RoomTypeMedias.AsNoTracking() join a in CatalogQueries.Assets(db) on p.MediaAssetId equals a.Id join t in db.RoomTypes.AsNoTracking() on p.RoomTypeId equals t.Id where p.Id==photoId&&(typeId==null||p.RoomTypeId==typeId) select new{Photo=p,Asset=a,Type=t}).SingleOrDefaultAsync(ct);
            if(data is null||actor is null&&(!CatalogSource.Valid(CatalogSource.Kind(data.Photo.Caption))||!await CatalogQueries.Public(db,data.Type,ct)))return new(404);
            var bytes=await store.Read(data.Asset.StorageObjectKey,thumb,ct);if(bytes is null)return new(404);
            // Check the publication/version again after I/O so an in-flight unpublish fails closed.
            if(actor is null){var latest=await db.RoomTypes.AsNoTracking().SingleAsync(x=>x.Id==data.Type.Id,ct);if(!latest.RowVersion.SequenceEqual(data.Type.RowVersion)||!await CatalogQueries.Public(db,latest,ct))return new(404);}
            return new(200,bytes);
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or Microsoft.Data.SqlClient.SqlException or TimeoutException){return new(503);}
    }
    public async Task<InventoryResult> Upload(InventoryActor actor,Guid typeId,IReadOnlyList<PetPhotoUpload> files,string source,string? caption,bool rights,string intent,CancellationToken ct=default)
    {
        if(!rights||!CatalogSource.Valid(source)||!Caption(caption)||files.Count is <1 or >5)return new(422,"Chọn tối đa 5 ảnh JPEG/PNG, nguồn ảnh và xác nhận quyền sử dụng.");
        // Preflight before expensive decode/file writes; the authoritative check is repeated under lock.
        await using(var pre=scopes.CreateAsyncScope()){var db=pre.ServiceProvider.GetRequiredService<AppDbContext>();if(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct))return new(403);}
        var processed=new List<ProcessedPetPhoto>();var keys=new List<string>();InventoryResult result;
        try
        {
            foreach(var file in files)processed.Add(await processor.Process(file,ct));
            foreach(var photo in processed)keys.Add(await store.Write(photo,ct));
        }
        catch(Exception e)when(e is ArgumentException or AvatarInvalidException){await Cleanup(keys);return new(422,"Ảnh không hợp lệ; cần JPEG/PNG tĩnh, tối đa 2 MiB và 4 megapixel.");}
        catch(AvatarBusyException){await Cleanup(keys);return new(503,"Bộ xử lý ảnh đang bận. Hãy thử lại.");}
        catch(OperationCanceledException){await Cleanup(keys);return new(499,"Lượt tải đã hủy; chưa ghi ảnh vào danh mục.");}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){await Cleanup(keys);return new(503,"Kho ảnh tạm thời chưa sẵn sàng.");}
        var hashes=processed.Select(p=>Convert.ToHexString(SHA256.HashData(p.Image))).ToArray();
        result=await writes.Write(actor,"PUB_ROOM_PHOTO_UPLOADED",typeId,intent,new{source,caption,rights,hashes},"RoomType",null,async(db,c)=>
        {
            var type=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==typeId&&x.IsActive,c);if(type is null)return new(404);
            var photos=await CatalogQueries.Photos(db,typeId).ToArrayAsync(c);if(photos.Length+files.Count>20)return new(422,"Mỗi loại phòng có tối đa 20 ảnh đang dùng.");
            var order=photos.Length==0?0L:(long)photos.Max(x=>x.SortOrder)+1;if(order>int.MaxValue-files.Count)return new(422,"Thứ tự ảnh vượt giới hạn.");
            for(var i=0;i<processed.Count;i++)
            {
                var asset=new MediaAsset{UploadedByUserId=actor.Id,AssetCategory="ROOM_TYPE_PUBLIC",VisibilityScope="PUBLIC",MediaKind="IMAGE",StorageProvider="LOCAL_ROOM_CATALOG",StorageObjectKey=keys[i],OriginalFileName="room-catalog.jpg",ContentType="image/jpeg",SizeBytes=processed[i].Image.LongLength,Sha256Checksum=hashes[i],LifecycleStatus="ACTIVE",CreatedAtUtc=time.GetUtcNow().UtcDateTime};db.MediaAssets.Add(asset);
                db.RoomTypeMedias.Add(new(){RoomTypeId=typeId,MediaAssetId=asset.Id,Caption=CatalogSource.Encode(source,caption),SortOrder=(int)order+i,IsPrimary=photos.All(x=>!x.IsPrimary)&&i==0});
            }
            writes.Touch(db,type);return new(303,Id:typeId);
        },ct);
        if(!result.CommitUnknown) // Unknown commit retains files; confirmed outcomes clean only unreferenced new keys.
        {
            await using var check=scopes.CreateAsyncScope();var db=check.ServiceProvider.GetRequiredService<AppDbContext>();
            try{var referenced=await db.MediaAssets.AsNoTracking().Where(x=>keys.Contains(x.StorageObjectKey)).Select(x=>x.StorageObjectKey).ToArrayAsync(CancellationToken.None);await Cleanup(keys.Except(referenced));}catch(Microsoft.Data.SqlClient.SqlException){/* Retain on uncertain verification. */}
        }
        return result;
    }
    private async Task Cleanup(IEnumerable<string> keys){foreach(var key in keys)try{await store.Delete(key,CancellationToken.None);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* Owned uncommitted file is retained for a later bounded cleanup. */}}
    public Task<InventoryResult> Change(InventoryActor actor,Guid typeId,Guid photoId,string action,string? source,string? caption,bool rights,int order,string intent,CancellationToken ct=default)
    {
        if(action is not("Primary" or "Move" or "Caption" or "Classify" or "Remove"))return Task.FromResult(new InventoryResult(400));
        if(!Caption(caption)||order<0||action=="Classify"&&(!rights||!CatalogSource.Valid(source)))return Task.FromResult(new InventoryResult(422,"Nguồn ảnh, chú thích hoặc thứ tự chưa hợp lệ."));
        var audit=action=="Remove"?"PUB_ROOM_PHOTO_REMOVED":action=="Primary"?"PUB_ROOM_PHOTO_PRIMARY":"PUB_ROOM_PHOTO_UPDATED";
        return writes.Write(actor,audit,typeId,intent,new{photoId,action,source,caption,rights,order},"RoomType",null,async(db,c)=>
        {
            var type=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==typeId,c);var photos=await CatalogQueries.Photos(db,typeId).OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id).ToArrayAsync(c);var photo=photos.SingleOrDefault(x=>x.Id==photoId);if(type is null||photo is null)return new(404);
            if(action=="Primary")
            {
                if(photo.IsPrimary)return new(303,Id:typeId);foreach(var p in photos.Where(x=>x.IsPrimary))p.IsPrimary=false;
                await db.SaveChangesAsync(c);await writes.Point("AfterPrimaryClear",c);photo.IsPrimary=true;
            }
            else if(action=="Move"){if(photo.SortOrder==order)return new(303,Id:typeId);photo.SortOrder=order;}
            else if(action=="Remove")
            {
                var asset=await db.MediaAssets.SingleAsync(x=>x.Id==photo.MediaAssetId,c);asset.LifecycleStatus="SOFT_DELETED";asset.DeletedAtUtc=time.GetUtcNow().UtcDateTime;photo.IsPrimary=false;
                await db.SaveChangesAsync(c);await writes.Point("AfterPrimaryClear",c);
                var remaining=photos.Where(x=>x.Id!=photoId&&CatalogSource.Valid(CatalogSource.Kind(x.Caption))).ToArray();
                if(remaining.Length==0)type.IsPublished=false;else if(photos.All(x=>!x.IsPrimary))remaining[0].IsPrimary=true;
            }
            else
            {
                var kind=action=="Classify"?source:CatalogSource.Kind(photo.Caption);if(!CatalogSource.Valid(kind))return new(422,"Cần xác nhận nguồn ảnh trước.");var encoded=CatalogSource.Encode(kind!,caption);if(encoded==photo.Caption)return new(303,Id:typeId);photo.Caption=encoded;
            }
            writes.Touch(db,type);return new(303,Id:typeId);
        },ct);
    }
}
