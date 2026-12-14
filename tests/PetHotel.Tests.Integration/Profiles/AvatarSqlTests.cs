using System.Net;
using System.IO.Pipes;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Profiles;

[Collection("Avatar owned SQL")]
public sealed class AvatarSqlTests
{
    [ProfileSqlFact] public async Task AvatarAuditAndFileLifecycleRemainAtomic()
    {
        var fault=new ProfileCommitFault();await using var f=new AvatarFixture(ProfileSqlEnvelope.Load(),commitFault:fault);await f.Initialize();var a=f.Accounts[1];
        Assert.Equal(200,(await Upload(f,a.Actor,(await f.Service.Profile(a.Actor))!.Version)).Status);var old=await f.Key(a.Id);var before=await PersonalProfileSqlTests.Snapshot(f,a.Id);var version=(await f.Service.Profile(a.Actor))!.Version;
        f.Fault.FailAfterFlush=true;await Assert.ThrowsAsync<DbUpdateException>(()=>Upload(f,a.Actor,version));f.Fault.FailAfterFlush=false;Assert.Equal(before,await PersonalProfileSqlTests.Snapshot(f,a.Id));Assert.Single(Directory.GetFiles(f.Files));
        fault.AfterCommit=true;await Assert.ThrowsAsync<IOException>(()=>Upload(f,a.Actor,version));var current=await f.Key(a.Id);Assert.NotEqual(old,current);Assert.Equal(2,Directory.GetFiles(f.Files).Length);Assert.NotNull(await f.Service.Image(a.Actor,a.Id));Assert.Equal(409,(await Upload(f,a.Actor,version)).Status);
        await using var s=f.Host.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AppDbContext>();Assert.Equal(2,await db.AuditLogs.CountAsync(x=>x.ActorUserId==a.Id&&x.ActionCode=="ACCOUNT_AVATAR_UPDATED"));
    }
    private static async Task<AvatarResult> Upload(AvatarFixture f,AvatarActor a,string version)
    {using var stream=new MemoryStream(AvatarImageTests.Picture());return await f.Service.Replace(a,version,stream,"fixture.png","image/png");}
    [AvatarSqlFact]
    public async Task ThreeRolesPersistReplaceDeleteAndKeepIdentitySecurityFields()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();await f.Initialize();
        foreach(var a in f.Accounts)
        {
            var before=await f.Service.Profile(a.Actor);Assert.NotNull(before);Assert.False(before.HasAvatar);
            Assert.Equal(200,(await Upload(f,a.Actor,before.Version)).Status);var first=await f.Key(a.Id);Assert.True(AvatarRules.ValidKey(first));Assert.True(File.Exists(Path.Combine(f.Files,first!)));
            Assert.NotNull(await f.Service.Image(a.Actor,a.Id));
            var middle=(await f.Service.Profile(a.Actor))!;Assert.Equal(200,(await Upload(f,a.Actor,middle.Version)).Status);Assert.NotEqual(first,await f.Key(a.Id));Assert.False(File.Exists(Path.Combine(f.Files,first!)));
            Assert.Equal(200,(await f.Service.Remove(a.Actor,(await f.Service.Profile(a.Actor))!.Version)).Status);Assert.Null(await f.Key(a.Id));Assert.Null(await f.Service.Image(a.Actor,a.Id));
            await using var scope=f.Host.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();var user=await db.Users.SingleAsync(u=>u.Id==a.Id);
            Assert.Equal(a.Actor.Stamp,user.SecurityStamp);Assert.Equal("ACTIVE",user.AccountStatus);Assert.Equal(Microsoft.AspNetCore.Identity.PasswordVerificationResult.Success,new Microsoft.AspNetCore.Identity.PasswordHasher<ApplicationUser>().VerifyHashedPassword(user,user.PasswordHash!,a.Password));
            Assert.Single(await db.UserRoles.Where(ur=>ur.UserId==a.Id).ToListAsync());
        }
        Assert.Empty(Directory.GetFiles(f.Files));
    }
    [AvatarSqlFact]
    public async Task RealSqlRechecksStampActiveStatusAndExactlyOneRoleForPrivateImages()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();await f.Initialize();var owner=f.Accounts[0];var staff=f.Accounts[1];var admin=f.Accounts[2];
        Assert.Equal(200,(await Upload(f,owner.Actor,(await f.Service.Profile(owner.Actor))!.Version)).Status);
        await Assert.ThrowsAsync<AvatarDeniedException>(()=>f.Service.Image(staff.Actor,owner.Id));Assert.NotNull(await f.Service.Image(admin.Actor,owner.Id));
        await Assert.ThrowsAsync<AvatarDeniedException>(()=>f.Service.Image(owner.Actor with{Stamp="invalid"},owner.Id));
        await Assert.ThrowsAsync<AvatarDeniedException>(()=>f.Service.Image(owner.Actor with{Role="ADMIN"},staff.Id));
        await f.Update(owner.Id,u=>u.AccountStatus="LOCKED");Assert.Null(await f.Service.Profile(owner.Actor));
        Assert.Equal(403,(await f.Service.Remove(owner.Actor,new string('A',64))).Status);Assert.NotNull(await f.Key(owner.Id));
        await f.Update(owner.Id,u=>u.AccountStatus="ACTIVE");
        await using var scope=f.Host.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();var staffRole=await db.Roles.Where(r=>r.NormalizedName=="STAFF").Select(r=>r.Id).SingleAsync();db.UserRoles.Add(new(){UserId=owner.Id,RoleId=staffRole});
        await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();Assert.NotNull(await f.Service.Profile(owner.Actor));
        await using var tx=await db.Database.BeginTransactionAsync();db.UserRoles.Remove(await db.UserRoles.SingleAsync(r=>r.UserId==owner.Id));await db.SaveChangesAsync();db.UserRoles.Add(new(){UserId=owner.Id,RoleId=staffRole});await db.SaveChangesAsync();await tx.CommitAsync();
        Assert.Null(await f.Service.Profile(owner.Actor));await Assert.ThrowsAsync<AvatarDeniedException>(()=>f.Service.Image(owner.Actor,owner.Id));
    }
    [AvatarSqlFact]
    public async Task FailedSqlFlushRollsBackReferenceAndRemovesOnlyNewFile()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();await f.Initialize();var a=f.Accounts[0];Assert.Equal(200,(await Upload(f,a.Actor,(await f.Service.Profile(a.Actor))!.Version)).Status);var old=await f.Key(a.Id);var oldBytes=await f.Service.Image(a.Actor,a.Id);var version=(await f.Service.Profile(a.Actor))!.Version;
        f.Fault.FailAfterFlush=true;
        await Assert.ThrowsAsync<DbUpdateException>(()=>Upload(f,a.Actor,version));f.Fault.FailAfterFlush=false;
        Assert.Equal(old,await f.Key(a.Id));Assert.Equal(oldBytes,await f.Service.Image(a.Actor,a.Id));Assert.Single(Directory.GetFiles(f.Files));Assert.Equal(version,(await f.Service.Profile(a.Actor))!.Version);
        using var canceled=new CancellationTokenSource();canceled.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>f.Service.Remove(a.Actor,version,canceled.Token));Assert.Equal(old,await f.Key(a.Id));
    }
    [AvatarSqlFact]
    public async Task ConcurrentStaleFormsCommitOneImageAndPreserveExistingImageOnInvalidUpload()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();await f.Initialize();var a=f.Accounts[0];var version=(await f.Service.Profile(a.Actor))!.Version;
        var results=await Task.WhenAll(Upload(f,a.Actor,version),Upload(f,a.Actor,version));Assert.Equal(new[]{200,409},results.Select(r=>r.Status).Order().ToArray());Assert.Single(Directory.GetFiles(f.Files));var key=await f.Key(a.Id);
        var latest=(await f.Service.Profile(a.Actor))!.Version;using var corrupt=new MemoryStream([1,2,3]);await Assert.ThrowsAsync<AvatarInvalidException>(()=>f.Service.Replace(a.Actor,latest,corrupt,"a.png","image/png"));
        Assert.Equal(key,await f.Key(a.Id));Assert.Single(Directory.GetFiles(f.Files));
    }
    [AvatarSqlFact]
    public async Task StoreFailurePreservesOldImageAndCleanupFailureRetainsUnservedFile()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();await f.Initialize();var a=f.Accounts[0];Assert.Equal(200,(await Upload(f,a.Actor,(await f.Service.Profile(a.Actor))!.Version)).Status);var key=await f.Key(a.Id);var version=(await f.Service.Profile(a.Actor))!.Version;
        f.Store.FailWrite=true;await Assert.ThrowsAsync<IOException>(()=>Upload(f,a.Actor,version));f.Store.FailWrite=false;Assert.Equal(key,await f.Key(a.Id));Assert.Single(Directory.GetFiles(f.Files));
        f.Store.FailDelete=true;Assert.Equal(200,(await f.Service.Remove(a.Actor,version)).Status);Assert.Null(await f.Key(a.Id));Assert.Null(await f.Service.Image(a.Actor,a.Id));Assert.True(File.Exists(Path.Combine(f.Files,key!)));
        f.Store.FailDelete=false;
    }
    [AvatarSqlFact]
    public async Task RestartKeepsRealSqlImageLoginAndAdminProjection()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();await f.Initialize();var a=f.Accounts[0];Assert.Equal(200,(await Upload(f,a.Actor,(await f.Service.Profile(a.Actor))!.Version)).Status);var before=await f.Service.Image(a.Actor,a.Id);
        await f.Restart();Assert.Equal(before,await f.Service.Image(a.Actor,a.Id));
        using var browser=new Browser(f.Host.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
        using var login=await browser.Post("Login",new(){["Email"]=a.Email,["Password"]=a.Password});Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);Assert.NotNull(browser.AuthCookie);
        using var image=await browser.Send(HttpMethod.Get,"/Account/Avatar");Assert.Equal(HttpStatusCode.OK,image.StatusCode);Assert.Equal(before,await image.Content.ReadAsByteArrayAsync());
        var admin=f.Accounts[2];await using var scope=f.Host.Services.CreateAsyncScope();var detail=await scope.ServiceProvider.GetRequiredService<IAdminService>().Detail(new(admin.Id,admin.Actor.Stamp,"::1","avatar-test"),a.Id);Assert.True(detail!.HasAvatar);
    }
    [AvatarBrowserFact]
    public async Task PlaywrightExercisesRealSqlAvatarForThreeRolesAndRestart()
    {
        await using var f=ProfileSqlEnvelope.Enabled ? new AvatarFixture(ProfileSqlEnvelope.Load()) : new AvatarFixture();f.Host.UseKestrel(0);f.Host.StartServer();await f.Initialize();
        await using var pipe=new NamedPipeServerStream(Environment.GetEnvironmentVariable("PETHOTEL_AVATAR_PIPE")!,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(3));using var writer=new StreamWriter(pipe,leaveOpen:true){AutoFlush=true};using var reader=new StreamReader(pipe,leaveOpen:true);
        var png=Path.Combine(f.Guard.Root,"browser-avatar.png");var jpeg=Path.Combine(f.Guard.Root,"browser-avatar.jpg");await File.WriteAllBytesAsync(png,AvatarImageTests.Picture());await File.WriteAllBytesAsync(jpeg,AvatarImageTests.Picture(SkiaSharp.SKEncodedImageFormat.Jpeg));
        await writer.WriteLineAsync(JsonSerializer.Serialize(new{url=f.Host.ClientOptions.BaseAddress.ToString(),png,jpeg,accounts=f.Accounts.Select(a=>new{a.Id,a.Role,a.Email,a.Password})}));
        using var response=JsonDocument.Parse(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(15))??"{}");Assert.Equal("restart",response.RootElement.GetProperty("Status").GetString());
        var keys=new List<string?>();foreach(var account in f.Accounts){keys.Add(await f.Key(account.Id));Assert.NotNull(keys[^1]);}
        await f.Host.DisposeAsync();f.Host=new(f.Guard,f.Fault,f.Files,f.Store);f.Host.UseKestrel(0);f.Host.StartServer();
        await writer.WriteLineAsync(JsonSerializer.Serialize(new{url=f.Host.ClientOptions.BaseAddress.ToString()}));
        using var done=JsonDocument.Parse(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(10))??"{}");Assert.Equal("done",done.RootElement.GetProperty("Status").GetString());
        for(var i=0;i<f.Accounts.Count;i++){Assert.Equal(keys[i],await f.Key(f.Accounts[i].Id));Assert.NotNull(await f.Service.Image(f.Accounts[i].Actor,f.Accounts[i].Id));}
    }
}
