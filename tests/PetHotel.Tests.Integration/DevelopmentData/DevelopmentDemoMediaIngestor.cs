using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Pets;
using SkiaSharp;
using static PetHotel.Tests.Integration.DevelopmentData.DevelopmentDemoDataRunner;

namespace PetHotel.Tests.Integration.DevelopmentData;

/// <summary>Downloads only already reviewed source URLs; all ingestion still uses the existing upload services.</summary>
public static class DevelopmentDemoMediaIngestor
{
    private const int MaxBytes=2*1024*1024;
    private static string RawPath(string root,JsonElement slot)
    {
        var key=Key(slot);if(!Regex.IsMatch(key,"^[A-Z0-9-]{1,64}$"))throw new InvalidDataException("Invalid media slot filename.");
        return Path.Combine(Path.GetFullPath(root),key+".image");
    }

    public static async Task Prepare(DevelopmentDemoDataManifest manifest,string rawDirectory,IPetImageProcessor processor,CancellationToken ct=default)
    {
        var errors=manifest.ValidateStructure().Concat(manifest.ValidateAcquisition()).ToArray();
        if(errors.Length!=0)throw new InvalidDataException("Source/license/assignment/series evidence is incomplete: "+string.Join(";",errors.Take(8)));
        Directory.CreateDirectory(rawDirectory);
        using var handler=new HttpClientHandler{AllowAutoRedirect=false};using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(25)};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MyPet-Development-Licensed-Media/1.0");
        var processedHashes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var slot in manifest.Rows("mediaSlots"))
        {
            var path=RawPath(rawDirectory,slot);
            if(!File.Exists(path))
            {
                var uri=new Uri(Text(slot,"DownloadUrl")!);
                if(uri.Scheme!="https"||uri.Host is not("images.pexels.com" or "images.unsplash.com" or "upload.wikimedia.org" or "thumb.wikimedia.org"))throw new InvalidDataException("Only reviewed platform media hosts may be downloaded.");
                using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct);
                // A redirect, access denial or rate limit is evidence to resolve, never a reason to evade it.
                if(response.StatusCode!=HttpStatusCode.OK||response.Content.Headers.ContentLength>MaxBytes)throw new IOException("Source download is unavailable or too large: "+Key(slot)+" HTTP "+(int)response.StatusCode);
                await using var source=await response.Content.ReadAsStreamAsync(ct);await using var buffer=new MemoryStream();var chunk=new byte[32768];int read;
                while((read=await source.ReadAsync(chunk,ct))!=0){if(buffer.Length+read>MaxBytes)throw new InvalidDataException("Source exceeds 2 MiB: "+Key(slot));await buffer.WriteAsync(chunk.AsMemory(0,read),ct);}
                var raw=buffer.ToArray();ValidateBytes(slot,raw);var pending=path+".pending";await File.WriteAllBytesAsync(pending,raw,ct);File.Move(pending,path);
            }
            var bytes=await File.ReadAllBytesAsync(path,ct);ValidateBytes(slot,bytes);
            await using var input=new MemoryStream(bytes,false);var image=await processor.Process(new(input,Key(slot)+Extension(bytes),ContentType(bytes)),ct);
            var hash=Convert.ToHexString(SHA256.HashData(image.Image));
            if(!processedHashes.Add(hash))throw new InvalidDataException("Different source IDs collapse into the same processed image: "+Key(slot));
        }
    }

    public static IReadOnlyList<string> ValidateBytes(JsonElement slot,byte[] bytes)
    {
        var errors=new List<string>();var key=Key(slot);
        if(bytes.Length==0||bytes.Length>MaxBytes||Number(slot,"RawBytes")!=bytes.Length)errors.Add("RAW_LENGTH:"+key);
        if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(Text(slot,"SourceSha256"),StringComparison.OrdinalIgnoreCase))errors.Add("RAW_SHA256:"+key);
        try
        {
            using var data=SKData.CreateCopy(bytes);using var codec=SKCodec.Create(data);
            if(codec is null||codec.EncodedFormat is not(SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)||codec.FrameCount>1||codec.Info.Width<=0||codec.Info.Height<=0||codec.Info.Width>4096||codec.Info.Height>4096||(long)codec.Info.Width*codec.Info.Height>4*1024*1024)errors.Add("RAW_IMAGE_BOUNDS:"+key);
            else if(Number(slot,"RawWidth")!=codec.Info.Width||Number(slot,"RawHeight")!=codec.Info.Height)errors.Add("RAW_DIMENSION_PROVENANCE:"+key);
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException){errors.Add("RAW_IMAGE_DECODE:"+key);}
        if(errors.Count!=0)throw new InvalidDataException(string.Join(";",errors));
        return errors;
    }

    internal static async Task Ingest(DevelopmentDemoDataRunner run,JsonElement slot,CancellationToken ct)
    {
        var key=Key(slot);var room=Text(slot,"Category")=="ROOM_TYPE_PUBLIC";
        if(run.State.Ids.ContainsKey("MediaAsset:"+key))return;
        var bytes=await File.ReadAllBytesAsync(RawPath(run.RawDirectory,slot),ct);ValidateBytes(slot,bytes);
        var processor=run.Provider.GetRequiredService<IPetImageProcessor>();
        await using var probe=new MemoryStream(bytes,false);var processed=await processor.Process(new(probe,key+Extension(bytes),ContentType(bytes)),ct);var processedHash=Convert.ToHexString(SHA256.HashData(processed.Image));
        var entity=Text(slot,"Entity")!;Guid assetId;Guid photoId;
        if(room)
        {
            var type=run.Id("RoomType",entity);var service=run.Provider.GetRequiredService<ICatalogMediaService>();
            await run.InventoryStep("Photo:"+key,"PUB_ROOM_PHOTO_UPLOADED",type,async intent=>
            {
                await using var input=new MemoryStream(bytes,false);
                return await service.Upload(run.Admin,type,[new(input,key+Extension(bytes),ContentType(bytes))],"ILLUSTRATION",Caption(slot,185),true,intent,ct);
            },null,ct);
            await using var db=run.Fresh();var match=await(from p in db.RoomTypeMedias.AsNoTracking() join a in db.MediaAssets.AsNoTracking() on p.MediaAssetId equals a.Id where p.RoomTypeId==type&&a.Sha256Checksum==processedHash&&a.AssetCategory=="ROOM_TYPE_PUBLIC"&&a.UploadedByUserId==run.Admin.Id select new{p.Id,p.MediaAssetId}).SingleAsync(ct);assetId=match.MediaAssetId;photoId=match.Id;
        }
        else
        {
            (assetId,photoId)=await run.Delegated(async authority=>
            {
            var pet=run.Id("Pet",entity);var plan=run.Manifest.Rows("pets").Single(x=>Key(x)==entity);var actor=await run.OwnerActor(Text(plan,"owner")!,"Photo:"+key,ct);
            var service=run.Provider.GetRequiredService<IPetMediaService>();
            var action=Flag(slot,"SetAvatar")?"PET_AVATAR_UPLOADED":"PET_PHOTOS_UPLOADED";
            await using(var db=run.Fresh())
            {
                var audits=await db.AuditLogs.AsNoTracking().CountAsync(x=>x.ActorUserId==actor.UserId&&x.ActionCode==action&&x.CorrelationId==actor.Correlation&&x.EntityId==pet.ToString("D"),ct);
                if(audits>1)throw new InvalidOperationException("Private media operation has duplicate audit correlations.");
                if(audits==0)
                {
                    var list=await service.List(actor,pet,ct:ct);Demand(list.Status);await using var input=new MemoryStream(bytes,false);
                    var result=await service.Upload(actor,pet,list.Data!.Version,[new(input,key+Extension(bytes),ContentType(bytes))],Caption(slot,500),Flag(slot,"SetAvatar"),ct);Demand(result.Status);
                }
            }
            await using(var db=run.Fresh())
            {
                if(!await db.AuditLogs.AsNoTracking().AnyAsync(x=>x.ActorUserId==actor.UserId&&x.ActionCode==action&&x.CorrelationId==actor.Correlation&&x.EntityId==pet.ToString("D"),ct))throw new IOException("Private media commit is not proven; stop rather than uploading a duplicate.");
                var owner=await db.Pets.AsNoTracking().Where(x=>x.Id==pet).Select(x=>x.CustomerId).SingleAsync(ct);
                var mappedAsset=await(from p in db.Set<PetHotel.Infrastructure.Domain.PetPhoto>().AsNoTracking() join a in db.MediaAssets.AsNoTracking() on p.MediaAssetId equals a.Id where p.PetId==pet&&a.OwnerCustomerId==owner&&a.UploadedByUserId==actor.UserId&&a.Sha256Checksum==processedHash&&a.VisibilityScope=="OWNER_AND_STAFF"&&a.StorageProvider=="LOCAL_PRIVATE_PET" select a.Id).SingleAsync(ct);
                await run.RecordDelegatedMedia(authority,key,mappedAsset,actor.UserId,ct);return (mappedAsset,mappedAsset);
            }
            },ct);
        }
        run.State.Ids["MediaAsset:"+key]=assetId;run.State.Ids[(room?"RoomTypeMedia:":"PetPhoto:")+key]=photoId;await run.Save(ct);
    }

    private static string Caption(JsonElement slot,int maximum)
    {
        var text=(Text(slot,"Category")=="ROOM_TYPE_PUBLIC"?"Ảnh tham khảo; không phải cơ sở MyPet. ":"Hồ sơ demo; không phải thú cưng khách hàng thật. ")+(Text(slot,"IllustratedIndividual") is {} individual?"Ảnh tham khảo cá thể "+individual+"; không ngụ ý chứng thực MyPet. ":"")+(Text(slot,"AssignmentNote") is {} note?note+" ":"")+Text(slot,"Creator")+" / "+Text(slot,"Platform")+" · DEMO-H01-V1";
        if(text.Length>maximum)throw new InvalidDataException("Attribution caption is too long: "+Key(slot));return text;
    }
    private static string ContentType(byte[] bytes)=>bytes.Length>=8&&bytes[0]==0x89&&bytes[1]==0x50?"image/png":"image/jpeg";
    private static string Extension(byte[] bytes)=>ContentType(bytes)=="image/png"?".png":".jpg";
}
