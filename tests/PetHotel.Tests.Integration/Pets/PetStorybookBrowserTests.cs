using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Tests.Integration.Profiles;

namespace PetHotel.Tests.Integration.Pets;

[Collection("PET001 Development SQL")]
public sealed class PetStorybookBrowserTests
{
    [PetDevelopmentWebFact]
    public async Task RealSqlStorybookMediaAndConservatoryForPlaywright()
    {
        var root=Path.GetFullPath(Environment.GetEnvironmentVariable("MYPET_STORYBOOK_BROWSER_OUTPUT")??throw new InvalidOperationException("Fresh Storybook browser directory required."));
        if(!root.StartsWith(@"D:\PetHotel\Dev\Storybook-20261107\",StringComparison.OrdinalIgnoreCase)||File.Exists(Path.Combine(root,"complete.txt")))throw new InvalidOperationException("Fresh task-owned receipt required.");
        await using var f=new PetDevelopmentFixture();await f.Initialize();var pet=await f.NewPet();var other=await f.NewPet(f.Other);var contact=await f.NewContact();
        var owner=(await f.Contacts.ListContacts(f.Customer)).Data!;
        Assert.Equal(200,(await f.Contacts.Preferred(f.Customer,pet.Id,contact.Id,pet.Version,owner.Version)).Status);
        pet=(await f.Pets.Detail(f.Customer,pet.Id)).Data!.Pet;
        Assert.Equal(200,(await f.Pets.Update(f.Customer,pet.Id,new("Mây — nhật ký kiểm thử","CAT","FEMALE",4.5m,"Mèo nhà",false,EstimatedAgeMonths:18,CoatColor:"Vàng trắng",PreferredContactId:contact.Id),pet.Version)).Status);
        var longPet=await f.NewPet();var longName=string.Join(" ",Enumerable.Repeat("Nguyễn Ánh yêu thương",6))[..100];
        Assert.Equal(200,(await f.Pets.Update(f.Customer,longPet.Id,new(longName,"DOG","UNKNOWN",5m,Breed:new string('ấ',100),CoatColor:new string('ẫ',80)),longPet.Version)).Status);
        var storage=Path.Combine(root,"private","photos");
        await using var host=new PetDevelopmentHost(f.Runtime,storage);host.UseKestrel(0);host.StartServer();
        using var scope=host.Services.CreateScope();var media=scope.ServiceProvider.GetRequiredService<IPetMediaService>();
        var env=host.Services.GetRequiredService<IWebHostEnvironment>();
        // Licensed file uploaded by this tagged synthetic owner, not a production/default pet portrait.
        await using(var portrait=File.OpenRead(Path.Combine(env.WebRootPath,"images","design-demo","cat-window.jpg")))
        {var page=(await media.List(f.Customer,pet.Id)).Data!;Assert.Equal(200,(await media.Upload(f.Customer,pet.Id,page.Version,[new(portrait,"licensed-fixture.jpg","image/jpeg")],"Ảnh kiểm thử có giấy phép Pexels; tài khoản synthetic.",true)).Status);}
        for(var count=1;count<101;count+=5)
        {
            var streams=Enumerable.Range(0,Math.Min(5,101-count)).Select(_=>new MemoryStream(AvatarImageTests.Picture())).ToArray();
            try{var page=(await media.List(f.Customer,pet.Id)).Data!;Assert.Equal(200,(await media.Upload(f.Customer,pet.Id,page.Version,streams.Select(s=>new PetPhotoUpload(s,"fixture.png","image/png")).ToArray(),string.Join(" ",Enumerable.Repeat("Kỷ niệm kiểm thử tiếng Việt có dấu",15))[..500],false)).Status);}
            finally{foreach(var stream in streams)stream.Dispose();}
        }
        Directory.CreateDirectory(Path.Combine(root,"private"));
        await File.WriteAllBytesAsync(Path.Combine(root,"private","upload.png"),AvatarImageTests.Picture(width:800,height:600));
        await File.WriteAllTextAsync(Path.Combine(root,"private","session.json"),JsonSerializer.Serialize(new{endpoint=host.ClientOptions.BaseAddress.AbsoluteUri,f.Emails,f.Password,f.RunTag,petId=pet.Id,longPetId=longPet.Id,foreignPetId=other.Id,customerId=f.CustomerId,uploadFile=Path.Combine(root,"private","upload.png")}));
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(30));
        while(!File.Exists(Path.Combine(root,"complete.txt")))await Task.Delay(500,timeout.Token);
        Assert.Equal("PASS",(await File.ReadAllTextAsync(Path.Combine(root,"complete.txt"))).Trim());
        using var result=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"result.json")));Assert.False(result.RootElement.TryGetProperty("error",out _));
        Assert.All(result.RootElement.GetProperty("checks").EnumerateArray(),check=>Assert.True(check.GetProperty("pass").GetBoolean(),check.GetProperty("id").GetString()));
        await using var db=await f.Fresh();var saved=await db.Pets.AsNoTracking().SingleAsync(p=>p.Id==pet.Id&&p.CustomerId==f.CustomerId);
        var expected=result.RootElement.GetProperty("expectedMediaTotal").GetInt32();
        var actual=await (from p in db.Set<PetPhoto>() join a in db.MediaAssets on p.MediaAssetId equals a.Id where p.PetId==pet.Id&&a.LifecycleStatus=="ACTIVE" select p).CountAsync();
        Assert.Equal(expected,actual);Assert.Equal(result.RootElement.GetProperty("coverPhotoId").GetGuid(),saved.AvatarMediaAssetId);
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.ActorUserId==f.Customer.UserId&&a.EntityId==pet.Id.ToString()&&a.ActionCode=="PET_AVATAR_UPLOADED"));
        Assert.Equal(f.OtherId,await db.Pets.Where(p=>p.Id==other.Id).Select(p=>p.CustomerId).SingleAsync());
        var created=result.RootElement.GetProperty("createdPetId").GetGuid();var createdContact=result.RootElement.GetProperty("createdContactId").GetGuid();
        var createdRow=await db.Pets.AsNoTracking().SingleAsync(p=>p.Id==created&&p.CustomerId==f.CustomerId);
        Assert.Equal("Nắng — lưu khi tắt JavaScript",createdRow.Name);Assert.True(createdRow.IsActive);Assert.Equal(createdContact,createdRow.PreferredEmergencyContactId);
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.EntityId==created.ToString()&&a.ActionCode=="PET_ARCHIVED"));
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.EntityId==created.ToString()&&a.ActionCode=="PET_RESTORED"));
        await File.WriteAllTextAsync(Path.Combine(root,"fresh-sql.json"),JsonSerializer.Serialize(new{Result="PASS",Target="./PetHotel",Runtime="pethotel_app",ExpectedPhotos=expected,ActualActivePhotos=actual,AvatarPersisted=true,ForeignOwnerPreserved=true,AuditPersisted=true,SourceRoot=env.ContentRootPath,f.RunTag}));
    }
}
