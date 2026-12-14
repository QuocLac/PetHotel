using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Integrations.Media;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Tests.Integration.Profiles;

namespace PetHotel.Tests.Integration.Pets;

[Collection("PET001 Development SQL")]
public sealed class PetMediaSqlTests
{
    private static SqlPetMediaService Service(PetDevelopmentFixture f,IPetMediaStore store,IPetImageProcessor images) => new(f.Provider.GetRequiredService<IServiceScopeFactory>(),store,images,TimeProvider.System,f.Observer,NullLogger<SqlPetMediaService>.Instance);
    private static string Root(PetDevelopmentFixture f) => Path.Combine(@"D:\PetHotel\Dev\Storybook-20261107\private","media-"+f.RunTag);
    private static async Task<PetResult<bool>> Upload(IPetMediaService service,PetActor actor,Guid pet,string version,int count=1,bool avatar=false,string? caption=null)
    {
        var streams=Enumerable.Range(0,count).Select(_=>new MemoryStream(AvatarImageTests.Picture(width:480,height:320))).ToArray();
        try{return await service.Upload(actor,pet,version,streams.Select(s=>new PetPhotoUpload(s,"bé.png","image/png")).ToArray(),caption,avatar);}
        finally{foreach(var stream in streams)stream.Dispose();}
    }
    [PetDevelopmentFact]
    public async Task RealSqlPetAlbumAvatarOwnerIsolationReloadAndRemovalPersistAtomically()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();var pet=await f.NewPet();
        using var validator=new AvatarImageProcessor();using var processor=new PetImageProcessor(validator);var store=new LocalPetMediaStore(Root(f),true,AppContext.BaseDirectory);var service=Service(f,store,processor);
        var page=(await service.List(f.Customer,pet.Id)).Data!;
        Assert.Equal(200,(await Upload(service,f.Customer,pet.Id,page.Version,2,caption:"Ngày đầu — nắng rất dịu, bé thật vui.")).Status);
        var album=(await service.List(f.Customer,pet.Id)).Data!;Assert.Equal(2,album.Total);var photo=album.Items[0];
        Assert.Equal(200,(await service.SelectAvatar(f.Customer,pet.Id,photo.Id,album.Version)).Status);
        await using(var db=await f.Fresh())
        {
            Assert.Equal(photo.Id,await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.AvatarMediaAssetId).SingleAsync());
            Assert.Equal(2,await db.Set<PetPhoto>().CountAsync(p=>p.PetId==pet.Id));
            Assert.True(await db.MediaAssets.AnyAsync(a=>a.Id==photo.Id&&a.OwnerCustomerId==f.CustomerId&&a.LifecycleStatus=="ACTIVE"));
            Assert.Equal(1,await db.AuditLogs.CountAsync(a=>a.EntityId==pet.Id.ToString()&&a.CorrelationId==f.RunTag&&a.ActionCode=="PET_AVATAR_SELECTED"));
        }
        var restarted=Service(f,new LocalPetMediaStore(Root(f),true,AppContext.BaseDirectory),processor);
        Assert.NotEmpty((await restarted.Image(f.Customer,pet.Id,photo.Id,false)).Data!);
        Assert.NotEmpty((await restarted.Image(f.Customer,pet.Id,photo.Id,true)).Data!);
        Assert.Equal(404,(await restarted.Image(f.Other,pet.Id,photo.Id,true)).Status);
        Assert.Equal(404,(await restarted.List(f.Other,pet.Id)).Status);
        Assert.Equal(403,(await restarted.Image(f.Staff,pet.Id,photo.Id,false)).Status);
        Assert.Equal(403,(await restarted.List(f.Customer with{Stamp="revoked"},pet.Id)).Status);
        Assert.Equal(409,(await restarted.Remove(f.Customer,pet.Id,photo.Id,page.Version)).Status);
        album=(await restarted.List(f.Customer,pet.Id)).Data!;
        Assert.Equal(404,(await restarted.Remove(f.Other,pet.Id,photo.Id,album.Version)).Status);
        Assert.Equal(200,(await restarted.Remove(f.Customer,pet.Id,photo.Id,album.Version)).Status);
        Assert.Equal(404,(await restarted.Image(f.Customer,pet.Id,photo.Id,false)).Status);
        await using(var db=await f.Fresh())
        {Assert.Null(await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.AvatarMediaAssetId).SingleAsync());Assert.Equal("SOFT_DELETED",await db.MediaAssets.Where(a=>a.Id==photo.Id).Select(a=>a.LifecycleStatus).SingleAsync());}
    }
    [PetDevelopmentFact]
    public async Task RealSqlMediaAfterFlushFailureRollsBackMetadataAvatarAuditAndNewFiles()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();var pet=await f.NewPet();
        using var validator=new AvatarImageProcessor();using var processor=new PetImageProcessor(validator);var store=new LocalPetMediaStore(Root(f),true,AppContext.BaseDirectory);var service=Service(f,store,processor);
        var page=(await service.List(f.Customer,pet.Id)).Data!;f.Observer.FailAfterFlush=true;
        Assert.Equal(503,(await Upload(service,f.Customer,pet.Id,page.Version,avatar:true)).Status);f.Observer.FailAfterFlush=false;
        await using var db=await f.Fresh();Assert.False(await db.Set<PetPhoto>().AnyAsync(p=>p.PetId==pet.Id));
        Assert.False(await db.AuditLogs.AnyAsync(a=>a.EntityId==pet.Id.ToString()&&a.ActionCode=="PET_AVATAR_UPLOADED"));
        Assert.Null(await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.AvatarMediaAssetId).SingleAsync());Assert.Empty(Directory.GetFiles(Root(f)));
    }
    [PetDevelopmentFact]
    public async Task RealSqlConcurrentPhotoUploadsHaveOneWinnerInBothArrivalOrders()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        using var validator=new AvatarImageProcessor();using var processor=new PetImageProcessor(validator);var service=Service(f,new LocalPetMediaStore(Root(f),true,AppContext.BaseDirectory),processor);
        foreach(var captions in new[]{new[]{"first","second"},new[]{"second","first"}})
        {
            var pet=await f.NewPet();var version=(await service.List(f.Customer,pet.Id)).Data!.Version;
            var results=await Task.WhenAll(Upload(service,f.Customer,pet.Id,version,avatar:true,caption:captions[0]),Upload(service,f.Customer,pet.Id,version,avatar:true,caption:captions[1]));
            Assert.Equal(new[]{200,409},results.Select(r=>r.Status).Order());
            var page=(await service.List(f.Customer,pet.Id)).Data!;Assert.Single(page.Items);Assert.True(page.Items[0].IsAvatar);
            await using var db=await f.Fresh();Assert.Equal(1,await db.Set<PetPhoto>().CountAsync(p=>p.PetId==pet.Id));
            Assert.Equal(1,await db.AuditLogs.CountAsync(a=>a.EntityId==pet.Id.ToString()&&a.ActionCode=="PET_AVATAR_UPLOADED"));
        }
    }
    [PetDevelopmentFact]
    public async Task RealSqlAlbumTenFiftyAndOneHundredOnePhotosUseBoundedOrderedPages()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();var pet=await f.NewPet();
        using var validator=new AvatarImageProcessor();using var processor=new PetImageProcessor(validator);var service=Service(f,new LocalPetMediaStore(Root(f),true,AppContext.BaseDirectory),processor);
        int count=0;
        foreach(var checkpoint in new[]{10,50,101})
        {
            while(count<checkpoint){var batch=Math.Min(5,checkpoint-count);var page=(await service.List(f.Customer,pet.Id)).Data!;Assert.Equal(200,(await Upload(service,f.Customer,pet.Id,page.Version,batch,caption:new string('ấ',500))).Status);count+=batch;}
            var first=(await service.List(f.Customer,pet.Id)).Data!;Assert.Equal(checkpoint,first.Total);Assert.Equal(8,first.Items.Count);
            var ids=new List<Guid>();for(var i=1;i<=first.Pages;i++){var page=(await service.List(f.Customer,pet.Id,i)).Data!;Assert.InRange(page.Items.Count,1,8);ids.AddRange(page.Items.Select(p=>p.Id));}
            Assert.Equal(checkpoint,ids.Distinct().Count());Assert.Equal(ids.Take(8),(await service.List(f.Customer,pet.Id)).Data!.Items.Select(p=>p.Id));
        }
        await using var db=await f.Fresh();Assert.Equal(101,await db.Set<PetPhoto>().CountAsync(p=>p.PetId==pet.Id));
    }
}
