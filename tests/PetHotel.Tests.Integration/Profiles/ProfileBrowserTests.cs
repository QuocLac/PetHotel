using System.IO.Pipes;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Tests.Integration.Profiles;

[Collection("Avatar owned SQL")]
public sealed class ProfileBrowserTests
{
    [ProfileBrowserFact]
    public async Task RealSqlProfileAndAvatarSurviveAppRestartWithRoleAndBrowserEvidence()
    {
        await using var f=new AvatarFixture(ProfileSqlEnvelope.Load(),missingAdminEmployment:true);
        f.Host.UseKestrel(0);f.Host.StartServer();await f.Initialize();
        var png=Path.Combine(f.Guard.Root,"profile-browser.png");var jpeg=Path.Combine(f.Guard.Root,"profile-browser.jpg");await File.WriteAllBytesAsync(png,AvatarImageTests.Picture());await File.WriteAllBytesAsync(jpeg,AvatarImageTests.Picture(SkiaSharp.SKEncodedImageFormat.Jpeg));
        await using var pipe=new NamedPipeServerStream(Environment.GetEnvironmentVariable("PETHOTEL_PROFILE_PIPE")!,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(2));using var writer=new StreamWriter(pipe,leaveOpen:true){AutoFlush=true};using var reader=new StreamReader(pipe,leaveOpen:true);
        await writer.WriteLineAsync(JsonSerializer.Serialize(new{url=f.Host.ClientOptions.BaseAddress.ToString(),png,jpeg,accounts=f.Accounts.Select(a=>new{a.Id,a.Role,a.Email,a.Password})}));
        var deadline=DateTimeOffset.UtcNow.AddMinutes(15);var restarted=false;
        while(DateTimeOffset.UtcNow<deadline)
        {
            using var message=JsonDocument.Parse(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(10))??"{}");var status=message.RootElement.GetProperty("Status").GetString();
            if(status=="storage-fail"||status=="storage-ok"){f.Store.FailWrite=status=="storage-fail";await writer.WriteLineAsync("{\"ok\":true}");continue;}
            if(status=="restart")
            {
                foreach(var a in f.Accounts)Assert.NotNull(await f.Key(a.Id));
                await f.Host.DisposeAsync();f.Host=new(f.Guard,f.Fault,f.Files,f.Store);f.Host.UseKestrel(0);f.Host.StartServer();restarted=true;
                await writer.WriteLineAsync(JsonSerializer.Serialize(new{url=f.Host.ClientOptions.BaseAddress.ToString()}));continue;
            }
            Assert.Equal("done",status);Assert.True(restarted);
            var rows=new List<object>();
            foreach(var a in f.Accounts)
            {
                var p=(await f.Profiles().Read(a.ProfileActor()))!;Assert.NotNull(p);Assert.True(p.HasAvatar);Assert.NotNull(await f.Service.Image(a.Actor,a.Id));
                await using var s=f.Host.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AppDbContext>();Assert.Single(await db.UserRoles.Where(x=>x.UserId==a.Id).ToListAsync());Assert.False(db.Database.HasPendingModelChanges());
                Assert.True(await db.AuditLogs.AnyAsync(x=>x.ActorUserId==a.Id&&x.ActionCode=="ACCOUNT_AVATAR_UPDATED"));
                if(a.Role!="CUSTOMER")Assert.True(await db.AuditLogs.AnyAsync(x=>x.ActorUserId==a.Id&&x.ActionCode=="ACCOUNT_PROFILE_UPDATED"));
                if(a.Role=="ADMIN")Assert.Null(p.Employment);
                rows.Add(new{a.Id,a.Role,Active=p.Status=="ACTIVE",OneRole=true,HasAvatar=p.HasAvatar,AvatarQueryable=true,HasEmployment=p.Employment is not null,Name=p.FullName});
            }
            await File.WriteAllTextAsync(Path.Combine(f.Guard.Root,"profile-browser-sql-receipt.json"),JsonSerializer.Serialize(new{Target=f.Guard.Clone,CloneGuid=f.Guard.CloneGuid,Restarted=true,RealIdentity=true,ModelDrift=false,Rows=rows},new JsonSerializerOptions{WriteIndented=true}));return;
        }
        Assert.Fail("Browser harness deadline reached");
    }
}
