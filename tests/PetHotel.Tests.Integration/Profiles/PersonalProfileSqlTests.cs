using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Security.Auth;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Persistence.Profiles;
using PetHotel.Infrastructure.Integrations.Email;

namespace PetHotel.Tests.Integration.Profiles;

[Collection("Avatar owned SQL")]
public sealed class PersonalProfileSqlTests
{
    internal static async Task<string> Snapshot(AvatarFixture f,Guid id,bool securityOnly=false)
    {
        await using var c=new SqlConnection(f.Guard.Connection);await c.OpenAsync();await f.Guard.Verify(c);using var cmd=c.CreateCommand();
        cmd.CommandText=securityOnly?"SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',CONCAT((SELECT Email,NormalizedEmail,UserName,NormalizedUserName,PasswordHash,SecurityStamp,AccountStatus,LockoutEnd,AccessFailedCount,TwoFactorEnabled FROM dbo.AspNetUsers WHERE Id=@id FOR JSON PATH,INCLUDE_NULL_VALUES),(SELECT * FROM dbo.AspNetUserRoles WHERE UserId=@id FOR JSON PATH))),2)":"SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',CONCAT((SELECT * FROM dbo.AspNetUsers WHERE Id=@id FOR JSON PATH,INCLUDE_NULL_VALUES),(SELECT * FROM dbo.StaffProfile WHERE UserId=@id FOR JSON PATH,INCLUDE_NULL_VALUES),(SELECT * FROM dbo.AuditLog WHERE EntityId=CONVERT(nvarchar(36),@id) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES))),2)";
        cmd.Parameters.AddWithValue("@id",id);return (string)(await cmd.ExecuteScalarAsync())!;
    }
    [ProfileSqlFact] public async Task ApprovedPersonalContactUpdatePersistsAtomically()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();
        foreach(var a in f.Accounts.Where(a=>a.Role!="CUSTOMER"))
        {
            await f.Update(a.Id,u=>u.PhoneNumberConfirmed=true);var before=await Snapshot(f,a.Id,true);var p=(await f.Profiles().Read(a.ProfileActor()))!;
            Assert.Equal(200,(await f.Profiles().Update(a.ProfileActor(),new("  Nguye\u0302\u0303n A\u0301nh  ","+84 (90) 123-45.67",p.PersonalVersionDigest))).Status);
            var after=(await f.Profiles().Read(a.ProfileActor()))!;Assert.Equal("Nguyễn Ánh",after.FullName);Assert.Equal("+84901234567",after.PhoneNumber);Assert.Equal(before,await Snapshot(f,a.Id,true));
            await using var s=f.Host.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AppDbContext>();Assert.False((await db.Users.SingleAsync(u=>u.Id==a.Id)).PhoneNumberConfirmed);
            var audit=await db.AuditLogs.SingleAsync(x=>x.ActorUserId==a.Id&&x.ActionCode=="ACCOUNT_PROFILE_UPDATED");Assert.Equal("Updated FullName, PhoneNumber",audit.Summary);Assert.Equal(a.Role,audit.ActorRoleSnapshot);Assert.Equal(64,audit.IpAddressHash?.Length);Assert.Equal("profile-synthetic-test",audit.CorrelationId);
            Assert.NotEqual(p.PersonalVersionDigest,after.PersonalVersionDigest);Assert.NotEqual(p.AvatarVersionDigest,after.AvatarVersionDigest);
            await f.Update(a.Id,u=>u.PhoneNumberConfirmed=true);
            Assert.Equal(200,(await f.Profiles().Update(a.ProfileActor(),new("Tên mới, số liên hệ giữ nguyên",after.PhoneNumber,after.PersonalVersionDigest))).Status);
            await using var verifyScope=f.Host.Services.CreateAsyncScope();Assert.True((await verifyScope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u=>u.Id==a.Id)).PhoneNumberConfirmed);
            await f.Update(a.Id,u=>{u.PhoneNumber="+84 (90) 123-45.67";u.PhoneNumberConfirmed=true;});var legacy=(await f.Profiles().Read(a.ProfileActor()))!;
            Assert.Equal(200,(await f.Profiles().Update(a.ProfileActor(),new(legacy.FullName,legacy.PhoneNumber,legacy.PersonalVersionDigest))).Status);
            await using var legacyScope=f.Host.Services.CreateAsyncScope();var canonical=await legacyScope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u=>u.Id==a.Id);Assert.Equal("+84901234567",canonical.PhoneNumber);Assert.True(canonical.PhoneNumberConfirmed);
        }
    }
    [ProfileSqlTheory][InlineData("bad-name")][InlineData("bad-phone")]
    public async Task ValidationFailurePreservesEveryPersistedField(string caseId)
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[1];var p=(await f.Profiles().Read(a.ProfileActor()))!;var before=await Snapshot(f,a.Id);
        var result=await f.Profiles().Update(a.ProfileActor(),new(caseId=="bad-name"?"\n":"Hợp lệ",caseId=="bad-phone"?"123":null,p.PersonalVersionDigest));Assert.Equal(422,result.Status);Assert.Equal(before,await Snapshot(f,a.Id));
    }
    [ProfileSqlFact] public async Task NoOpAndReplayHaveTruthfulOutcomes()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[1];var p=(await f.Profiles().Read(a.ProfileActor()))!;var before=await Snapshot(f,a.Id);
        Assert.Equal(200,(await f.Profiles().Update(a.ProfileActor(),new(p.FullName,p.PhoneNumber,p.PersonalVersionDigest))).Status);Assert.Equal(before,await Snapshot(f,a.Id));
        Assert.Equal(200,(await f.Profiles().Update(a.ProfileActor(),new("Tên mới",null,p.PersonalVersionDigest))).Status);var saved=await Snapshot(f,a.Id);
        Assert.Equal(409,(await f.Profiles().Update(a.ProfileActor(),new("Không ghi đè",null,p.PersonalVersionDigest))).Status);Assert.Equal(saved,await Snapshot(f,a.Id));
    }
    [ProfileSqlFact] public async Task ProfileAuditFailureRollsBackFlushedData()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[1];var p=(await f.Profiles().Read(a.ProfileActor()))!;var before=await Snapshot(f,a.Id);
        f.Fault.FailAfterFlush=true;var result=await f.Profiles().Update(a.ProfileActor(),new("Không được lưu","12345678",p.PersonalVersionDigest));f.Fault.FailAfterFlush=false;
        Assert.Equal(503,result.Status);Assert.Equal(before,await Snapshot(f,a.Id));Assert.Equal(200,(await f.Profiles().Update(a.ProfileActor(),new("Được lưu",null,p.PersonalVersionDigest))).Status);
    }
    [ProfileSqlFact] public async Task MissingEmploymentAndOffDutyAreTruthful()
    {
        await using var f=ProfileTestFixture.Create(true);await f.Initialize();var admin=f.Accounts[2];Assert.Null((await f.Profiles().Read(admin.ProfileActor()))!.Employment);
        var staff=f.Accounts[1];await using(var s=f.Host.Services.CreateAsyncScope()){var db=s.ServiceProvider.GetRequiredService<AppDbContext>();var row=await db.StaffProfiles.SingleAsync(x=>x.UserId==staff.Id);row.IsActiveDuty=false;await db.SaveChangesAsync();}
        var p=(await f.Profiles().Read(staff.ProfileActor()))!;Assert.False(p.Employment!.IsActiveDuty);Assert.Equal(200,(await f.Profiles().Update(staff.ProfileActor(),new("Nhân viên nghỉ nhận việc",null,p.PersonalVersionDigest))).Status);
        await using var scope=f.Host.Services.CreateAsyncScope();Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().StaffProfiles.AnyAsync(x=>x.UserId==admin.Id));
    }
    [ProfileSqlFact] public async Task ProfileReadRejectsForgedRolesRevokedStampAndInactiveActor()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[1];var actor=a.ProfileActor();var p=(await f.Profiles().Read(actor))!;
        Assert.Null(await f.Profiles().Read(actor with{Role="ADMIN"}));Assert.Null(await f.Profiles().Read(actor with{Stamp="stale"}));
        Assert.Equal(403,(await f.Profiles().Update(f.Accounts[0].ProfileActor(),new("Không được lưu",null,p.PersonalVersionDigest))).Status);
        await f.Update(a.Id,u=>u.LockoutEnd=DateTimeOffset.UtcNow.AddMinutes(5));Assert.Null(await f.Profiles().Read(actor));Assert.Equal(403,(await f.Profiles().Update(actor,new("Không được lưu",null,p.PersonalVersionDigest))).Status);
        await f.Update(a.Id,u=>{u.LockoutEnd=null;u.AccountStatus="DEACTIVATED";u.DeactivatedAtUtc=DateTime.UtcNow;});Assert.Null(await f.Profiles().Read(actor));
    }
    [ProfileSqlTheory][InlineData("LOCKED")][InlineData("DEACTIVATED")]
    public async Task PrivateAvatarHistoryAccessMatchesPolicy(string targetStatus)
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[0];using var stream=new MemoryStream(AvatarImageTests.Picture());Assert.Equal(200,(await f.Service.Replace(a.Actor,(await f.Service.Profile(a.Actor))!.Version,stream,"fixture.png","image/png")).Status);
        await f.Update(a.Id,u=>{u.AccountStatus=targetStatus;if(targetStatus=="DEACTIVATED")u.DeactivatedAtUtc=DateTime.UtcNow;});Assert.Null(await f.Profiles().Read(a.ProfileActor()));Assert.NotNull(await f.Service.Image(f.Accounts[2].Actor,a.Id));await Assert.ThrowsAsync<AvatarDeniedException>(()=>f.Service.Image(f.Accounts[1].Actor,a.Id));
    }
    [ProfileSqlTheory][InlineData(false)][InlineData(true)]
    public async Task FreshActorIsRecheckedAfterLock(bool profileFirst)
    {
        await using var f=new AdminSqlFixture(ProfileSqlEnvelope.Load());await f.Initialize();var id=await f.Create();var stamp=(string)(await f.Sql("SELECT SecurityStamp FROM dbo.AspNetUsers WHERE Id=@id",id))!;var actor=new ProfileActor(id,stamp,"STAFF","127.0.0.1","profile-race");
        var service=new PetHotel.Infrastructure.Persistence.Profiles.SqlPersonalProfileService(f.Host.Services.GetRequiredService<IServiceScopeFactory>(),f.Host.Services.GetRequiredService<TimeProvider>());var p=(await service.Read(actor))!;var managed=(await f.Service.Detail(f.ActorA,id))!;f.Race.Enabled=true;
        Task<int> Run(string tag,Func<Task<int>> action)=>Task.Run(async()=>{f.Race.Tag.Value=tag;return await action();});
        Task<int> Update()=>UpdateCore();async Task<int> UpdateCore()=>(await service.Update(actor,new("Tên mới sau khóa",null,p.PersonalVersionDigest))).Status;
        async Task<int> Lock()=>(await f.Service.Mutate(f.ActorA,new(id,"Lock","Profile race verification",ExpectedVersion:managed.Version))).Status;
        var first=Run("first",profileFirst?Update:Lock);await f.Race.Held.Task.WaitAsync(TimeSpan.FromSeconds(4));var second=Run("second",profileFirst?Lock:Update);await f.Race.Trying.Task.WaitAsync(TimeSpan.FromSeconds(4));f.Race.Release.TrySetResult();
        Assert.Equal(profileFirst?200:303,await first);Assert.Equal(profileFirst?409:403,await second);
        var final=(await f.Service.Detail(f.ActorA,id))!;Assert.Equal(profileFirst?"ACTIVE":"LOCKED",final.Status);Assert.Equal(profileFirst?"Tên mới sau khóa":managed.FullName,final.FullName);
    }
    [ProfileSqlFact] public async Task ProfileEditDoesNotRenewAuthenticationOriginAndSurvivesAppRestart()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[1];using var b=new Browser(f.Host.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
        using var login=await b.Post("Login",new(){["Email"]=a.Email,["Password"]=a.Password});Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
        var options=f.Host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SessionSecurity.Scheme);var before=options.TicketDataFormat.Unprotect(b.AuthCookie!)!;var security=await Snapshot(f,a.Id,true);
        var form=await PersonalProfileHttpTests.Form(b);using var updated=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",form);Assert.Equal(HttpStatusCode.SeeOther,updated.StatusCode);
        var after=options.TicketDataFormat.Unprotect(b.AuthCookie!)!;Assert.Equal(before.Properties.IssuedUtc,after.Properties.IssuedUtc);Assert.Equal(before.Properties.ExpiresUtc,after.Properties.ExpiresUtc);Assert.Equal(before.Properties.Items,after.Properties.Items);Assert.Equal(security,await Snapshot(f,a.Id,true));
        await f.Restart();var p=(await f.Profiles().Read(a.ProfileActor()))!;Assert.Equal("Nguyễn Ánh",p.FullName);Assert.Equal("+84901234567",p.PhoneNumber);
        using var restarted=new Browser(f.Host.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));using var relogin=await restarted.Post("Login",new(){["Email"]=a.Email,["Password"]=a.Password});Assert.Equal(HttpStatusCode.Redirect,relogin.StatusCode);using var page=await restarted.Send(HttpMethod.Get,"/Account/Profile");Assert.Equal(HttpStatusCode.OK,page.StatusCode);
    }
    [ProfileSqlFact] public async Task ProfileEnvelopeRejectsWrongTargetBeforeOpening()
    {
        var e=ProfileSqlEnvelope.Load();using var primary=new SqlConnection("Server=.;Database=PetHotel;Integrated Security=True;Encrypt=True;TrustServerCertificate=True");Assert.Throws<InvalidOperationException>(()=>e.BeforeOpen(primary));using var other=new SqlConnection("Server=localhost,14333;Database=PetHotel;Integrated Security=True");Assert.Throws<InvalidOperationException>(()=>e.BeforeOpen(other));
        Assert.Equal(System.Data.ConnectionState.Closed,primary.State);Assert.Equal(System.Data.ConnectionState.Closed,other.State);
    }
    [ProfileSqlFact] public async Task MissingRoleCannotReadOrMutateOwnProfile()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var a=f.Accounts[1];var p=(await f.Profiles().Read(a.ProfileActor()))!;
        await using(var s=f.Host.Services.CreateAsyncScope()){var db=s.ServiceProvider.GetRequiredService<AppDbContext>();File.AppendAllText(Path.Combine(f.Guard.Root,"synthetic-ledger.txt"),$"beforeOwnedRoleRemoval={a.Id:D}\n");db.UserRoles.Remove(await db.UserRoles.SingleAsync(x=>x.UserId==a.Id));await db.SaveChangesAsync();}
        var before=await Snapshot(f,a.Id);Assert.Null(await f.Profiles().Read(a.ProfileActor()));Assert.Equal(403,(await f.Profiles().Update(a.ProfileActor(),new("Không được lưu",null,p.PersonalVersionDigest))).Status);Assert.Equal(before,await Snapshot(f,a.Id));
    }
    [ProfileSqlFact] public async Task InterruptedRequestDoesNotInventPersistenceOutcome()
    {
        var fault=new ProfileCommitFault();await using var f=new AvatarFixture(ProfileSqlEnvelope.Load(),commitFault:fault);await f.Initialize();var a=f.Accounts[1];var p=(await f.Profiles().Read(a.ProfileActor()))!;var before=await Snapshot(f,a.Id);
        using(var canceled=new CancellationTokenSource()){canceled.Cancel();Assert.Equal(499,(await f.Profiles().Update(a.ProfileActor(),new("Hủy",null,p.PersonalVersionDigest),canceled.Token)).Status);}Assert.Equal(before,await Snapshot(f,a.Id));
        fault.AfterCommit=true;var result=await f.Profiles().Update(a.ProfileActor(),new("Đã commit nhưng mất phản hồi",null,p.PersonalVersionDigest));Assert.Equal(503,result.Status);Assert.Contains("tải lại",result.Message);
        var actual=(await f.Profiles().Read(a.ProfileActor()))!;Assert.Equal("Đã commit nhưng mất phản hồi",actual.FullName);var persisted=await Snapshot(f,a.Id);Assert.Equal(409,(await f.Profiles().Update(a.ProfileActor(),new("Không tự ghi lại",null,p.PersonalVersionDigest))).Status);Assert.Equal(persisted,await Snapshot(f,a.Id));
    }
    [ProfileSqlTheory][InlineData(false)][InlineData(true)]
    public async Task ProfileAvatarAdminRacesPreserveFreshState(bool avatarFirst)
    {
        var envelope=ProfileSqlEnvelope.Load();var store=new AvatarFaultStore(Path.Combine(envelope.Root,"files",Guid.NewGuid().ToString("N")));
        await using var f=new AdminSqlFixture(envelope,s=>s.Replace(ServiceDescriptor.Singleton<IAvatarStore>(store)));await f.Initialize();var id=await f.Create();var stamp=(string)(await f.Sql("SELECT SecurityStamp FROM dbo.AspNetUsers WHERE Id=@id",id))!;
        var actor=new ProfileActor(id,stamp,"STAFF","127.0.0.1","profile-avatar-race");var profile=new SqlPersonalProfileService(f.Host.Services.GetRequiredService<IServiceScopeFactory>(),f.Host.Services.GetRequiredService<TimeProvider>());
        var avatars=new SqlAvatarService(f.Host.Services.GetRequiredService<IServiceScopeFactory>(),store,f.Host.Services.GetRequiredService<IAvatarImageProcessor>(),f.Host.Services.GetRequiredService<TimeProvider>(),f.Host.Services.GetRequiredService<ILogger<SqlAvatarService>>());
        var p=(await profile.Read(actor))!;var adminVersion=(await f.Service.Detail(f.ActorA,id))!.Version;f.Race.Enabled=true;
        async Task<int> Contact()=>(await profile.Update(actor,new("Hồ sơ đồng thời",null,p.PersonalVersionDigest))).Status;
        async Task<int> Image(){using var stream=new MemoryStream(AvatarImageTests.Picture());return(await avatars.Replace(new(id,stamp,"STAFF"),p.AvatarVersionDigest,stream,"fixture.png","image/png")).Status;}
        Task<int> Run(string tag,Func<Task<int>> action)=>Task.Run(async()=>{f.Race.Tag.Value=tag;return await action();});
        var first=Run("first",avatarFirst?Image:Contact);await f.Race.Held.Task.WaitAsync(TimeSpan.FromSeconds(4));var second=Run("second",avatarFirst?Contact:Image);await f.Race.Trying.Task.WaitAsync(TimeSpan.FromSeconds(4));f.Race.Release.TrySetResult();Assert.Equal(200,await first);Assert.Equal(409,await second);f.Race.Enabled=false;
        var final=(await profile.Read(actor))!;Assert.Equal(avatarFirst,final.HasAvatar);if(!avatarFirst)Assert.Equal("Hồ sơ đồng thời",final.FullName);
        Assert.Equal(409,(await f.Service.Mutate(f.ActorA,new(id,"UpdateStaffProfile",JobTitle:"Stale must not save",ExpectedVersion:adminVersion))).Status);
        Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AuditLog WHERE EntityId=CONVERT(nvarchar(36),@id) AND ActionCode LIKE 'ACCOUNT_%'",id)));
    }
    [ProfileSqlTheory][InlineData("Login",false)][InlineData("Login",true)][InlineData("Reset",false)][InlineData("Reset",true)]
    public async Task ProfileAndLoginResetRacesKeepBothCommittedChanges(string operation,bool authFirst)
    {
        using var sink=new InMemoryEmailCaptureSink();await using var f=new AdminSqlFixture(ProfileSqlEnvelope.Load(),s=>s.Replace(ServiceDescriptor.Singleton<IEmailSenderPort>(sink)));await f.Initialize();var input=f.Input();var id=(await f.Service.Create(f.ActorA,input)).TargetId!.Value;var stamp=(string)(await f.Sql("SELECT SecurityStamp FROM dbo.AspNetUsers WHERE Id=@id",id))!;
        var actor=new ProfileActor(id,stamp,"STAFF");var service=new SqlPersonalProfileService(f.Host.Services.GetRequiredService<IServiceScopeFactory>(),f.Host.Services.GetRequiredService<TimeProvider>());var p=(await service.Read(actor))!;
        async Task<T> Access<T>(Func<IAccountAccess,Task<T>> run){await using var s=f.Host.Services.CreateAsyncScope();return await run(s.ServiceProvider.GetRequiredService<IAccountAccess>());}
        await Access(async a=>{await a.Forgot(input.Email!,"::1",default);return true;});var token=sink.Take(id);
        f.TargetRace.Target=id;f.TargetRace.Email=input.Email;f.TargetRace.Active=true;
        async Task<int> Auth()=>operation=="Login"?(await Access(a=>a.Login(input.Email!,f.Password,"::1",default)) is null?401:200):(await Access(a=>a.Reset(input.Email!,token,f.Password+"R2","::1",default))?200:409);
        async Task<int> Contact()=>(await service.Update(actor,new("Tên không bị AUTH ghi đè",null,p.PersonalVersionDigest))).Status;
        var first=authFirst?Auth():Contact();await f.TargetRace.Held.Task.WaitAsync(TimeSpan.FromSeconds(4));var second=authFirst?Contact():Auth();await f.TargetRace.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(4));f.TargetRace.Release.TrySetResult();Assert.Equal(200,await first);Assert.Equal(authFirst?(operation=="Login"?409:403):200,await second);f.TargetRace.Active=false;
        Assert.Equal(authFirst?p.FullName:"Tên không bị AUTH ghi đè",(await f.Service.Detail(f.ActorA,id))!.FullName);
    }
    [ProfileSqlFact] public async Task SqlBackedOverpostingAndRoleMatrixDoNotWriteOtherFields()
    {
        await using var f=ProfileTestFixture.Create();await f.Initialize();var target=f.Accounts[1];
        foreach(var a in f.Accounts)
        {
            using var b=new Browser(f.Host.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));using var login=await b.Post("Login",new(){["Email"]=a.Email,["Password"]=a.Password});Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
            foreach(var role in new[]{"Customer","Staff","Admin"}){using var r=await b.Send(HttpMethod.Get,"/Home/"+role);if(a.Role==role.ToUpperInvariant())Assert.Equal(200,(int)r.StatusCode);else if(r.StatusCode==HttpStatusCode.Redirect){Assert.Contains("/Account/AccessDenied",r.Headers.Location!.OriginalString);using var denial=await b.Send(HttpMethod.Get,r.Headers.Location.PathAndQuery);Assert.Equal(403,(int)denial.StatusCode);}else Assert.Equal(403,(int)r.StatusCode);}
            using var managed=await b.Send(HttpMethod.Get,"/Admin/Users/"+target.Id);Assert.Equal(a.Role=="ADMIN"?200:403,(int)managed.StatusCode);
            if(a.Role!="STAFF")continue;
            foreach(var field in new[]{"Email","NormalizedEmail","UserName","PasswordHash","SecurityStamp","ConcurrencyStamp","Role","Status","PhoneNumberConfirmed","StaffCode","JobTitle","HiredDate","IsActiveDuty","CreatedByUserId","UserId"})
            {var form=await PersonalProfileHttpTests.Form(b);var before=await Snapshot(f,a.Id);form[field]="forbidden";using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",form);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);Assert.Equal(before,await Snapshot(f,a.Id));}
        }
    }
}
