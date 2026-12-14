using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Admin;
namespace PetHotel.Tests.Integration.Admin;

[Collection("ADM001 owned SQL")]
public sealed class AdminSqlTests
{
    private const string Reason="ADM001 controlled functional verification";
    [AdminSqlFact]
    public async Task CreateDuplicateProfileLifecycleAndReadFiltersMatchFreshSql()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var service=f.Service;var input=f.Input();var created=await service.Create(f.ActorA,input);Assert.Equal(303,created.Status);var id=created.TargetId!.Value;
        var row=await service.Detail(f.ActorA,id);Assert.NotNull(row);Assert.Equal("STAFF",row.Role);Assert.Equal("ACTIVE",row.Status);Assert.True(row.IsActiveDuty);Assert.Equal(f.A,row.CreatedByUserId);Assert.NotNull(row.ProfileId);
        Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AuditLog WHERE EntityId=CONVERT(nvarchar(36),@id) AND ActionCode='ADM_USER_CREATED' AND LEN(IpAddressHash)=64 AND ActorRoleSnapshot='ADMIN'",id)));
        var duplicate = await service.Create(f.ActorA, input);
        Assert.Equal(409, duplicate.Status);
        var other = await service.Create(f.ActorB, input with { Email = f.Input().Email });
        Assert.Equal(303, other.Status);
        Assert.NotEqual(row.StaffCode, (await service.Detail(f.ActorA, other.TargetId!.Value))!.StaffCode);
        var invalid=await service.Create(f.ActorA,input with{Role="CUSTOMER",StaffCode=f.Input().StaffCode,Email=f.Input().Email});Assert.Equal(422,invalid.Status);
        var query=await service.Users(f.ActorA,new(Q:row!.StaffCode,Role:"STAFF",Status:"ACTIVE",PageSize:1));Assert.Equal(1,query.Total);Assert.Equal(id,Assert.Single(query.Items).Id);
        var snapshot=await f.Snapshot(id);Assert.Equal(422,(await service.Mutate(f.ActorA,new(id,"Lock","short"))).Status);Assert.Equal(snapshot,await f.Snapshot(id));
        Assert.Equal(303,(await service.Mutate(f.ActorA,new(id,"UpdateStaffProfile",JobTitle:"ADM001 updated",IsActiveDuty:false,ExpectedVersion:row.Version))).Status);
        Assert.Equal(409,(await service.Mutate(f.ActorA,new(id,"UpdateStaffProfile",JobTitle:"stale",ExpectedVersion:row.Version))).Status);
        row=await service.Detail(f.ActorA,id);Assert.Equal("ADM001 updated",row!.JobTitle);Assert.False(row.IsActiveDuty);Assert.StartsWith("STF-",row.StaffCode);Assert.Equal(input.Email,row.Email);
        foreach(var action in new[]{"Lock","Unlock"})Assert.Equal(303,(await service.Mutate(f.ActorA,new(id,action,Reason))).Status);
        Assert.False((await service.Detail(f.ActorA,id))!.IsActiveDuty);
        Assert.Equal(303,(await service.Mutate(f.ActorA,new(id,"Deactivate",Reason))).Status);row=await service.Detail(f.ActorA,id);Assert.Equal("DEACTIVATED",row!.Status);Assert.NotNull(row.DeactivatedAtUtc);Assert.False(row.IsActiveDuty);
        foreach(var action in new[]{"Lock","Unlock","Deactivate","ChangeRole","UpdateStaffProfile"})Assert.Equal(409,(await service.Mutate(f.ActorA,new(id,action,Reason,"ADMIN",JobTitle:"illegal"))).Status);
        var audits=await service.Audits(f.ActorA,new(ActionCode:"ADM_ACCOUNT_LOCKED",EntityId:id.ToString()));Assert.Single(audits.Items);Assert.Equal("ADM_ACCOUNT_LOCKED",audits.Items[0].ActionCode);
        Assert.NotNull(await service.Detail(f.ActorA,id));Assert.Null(await service.Detail(f.ActorA,Guid.NewGuid()));
    }
    [AdminSqlFact]
    public async Task LockRoleChangeCorrectionRevokeRealSqlCookiesAndTerminalIsReadOnly()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var input=f.Input();var created=await f.Service.Create(f.ActorA,input);var id=created.TargetId!.Value;using var target=await f.Login(input.Email!);
        using(var own=await target.Send(HttpMethod.Get,"/Home/Staff"))Assert.Equal(HttpStatusCode.OK,own.StatusCode);
        Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"Lock",Reason))).Status);
        using(var expired=await target.Send(HttpMethod.Get,"/Home/Staff"))Assert.Equal(HttpStatusCode.Redirect,expired.StatusCode);
        Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"Unlock",Reason))).Status);
        using(var still=await target.Send(HttpMethod.Get,"/Home/Staff"))Assert.Equal(HttpStatusCode.Redirect,still.StatusCode);
        using var fresh=await f.Login(input.Email!);Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"ChangeRole",Reason,"ADMIN"))).Status);
        using(var revoked=await fresh.Send(HttpMethod.Get,"/Home/Staff"))Assert.Equal(HttpStatusCode.Redirect,revoked.StatusCode);
        using var admin=await f.Login(input.Email!);using(var allowed=await admin.Send(HttpMethod.Get,"/Admin/Users"))Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
        var correction=new SqlStaffCodeCorrectionService(f.Host.Services.GetRequiredService<IServiceScopeFactory>());var row=await f.Service.Detail(f.ActorA,id);var profileId=row!.ProfileId;
        var request=new StaffCodeCorrectionRequest(f.A,f.ActorA.Stamp,id,row.StaffCode,"ADM001-corrected-"+Guid.NewGuid().ToString("N")[..8],Reason,"::1",Guid.NewGuid().ToString("N"));
        Assert.Equal(StaffCodeCorrectionOutcome.Updated,await correction.CorrectAsync(request));var changed=await f.Service.Detail(f.ActorA,id);Assert.Equal(profileId,changed!.ProfileId);Assert.Equal(row.Email,changed.Email);Assert.Equal(row.CreatedByUserId,changed.CreatedByUserId);Assert.Equal(request.NewStaffCode,changed.StaffCode);
        Assert.Equal(StaffCodeCorrectionOutcome.Stale,await correction.CorrectAsync(request with{NewStaffCode="different"}));
        using(var revoked=await admin.Send(HttpMethod.Get,"/Admin/Users"))Assert.Equal(HttpStatusCode.Redirect,revoked.StatusCode);
        Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"Deactivate",Reason))).Status);Assert.Equal(StaffCodeCorrectionOutcome.Terminal,await correction.CorrectAsync(request with{ExpectedStaffCode=changed.StaffCode}));
        Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetUserRoles WHERE UserId=@id",id)));
    }
    [AdminSqlFact]
    public async Task SelfMutationsAreDeniedAndFixedRoleDefinitionsAreReadOnly()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var original=await f.Snapshot(f.A);
        foreach(var action in new[]{"Lock","Deactivate","ChangeRole"})Assert.Equal(409,(await f.Service.Mutate(f.ActorA,new(f.A,action,Reason,"STAFF"))).Status);
        Assert.Equal(original,await f.Snapshot(f.A));Assert.Equal(3,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetRoles WHERE IsSystemRole=1 AND Name IN('CUSTOMER','STAFF','ADMIN')")));
        using var browser=await f.Login(f.EmailA);var token=await browser.Csrf("/Admin/Users");
        using var noCsrf=await browser.Send(HttpMethod.Post,"/Admin/Users/"+f.B+"/Lock",new(){["Reason"]=Reason});Assert.Equal(HttpStatusCode.BadRequest,noCsrf.StatusCode);
        using var get=await browser.Send(HttpMethod.Get,"/Admin/Users/"+f.B+"/Lock");Assert.Equal(HttpStatusCode.MethodNotAllowed,get.StatusCode);
    }
    public static IEnumerable<object[]> CrossOrders()=>from first in new[]{"Lock","Deactivate","ChangeRole"} from second in new[]{"Lock","Deactivate","ChangeRole"} from reverse in new[]{false,true} select new object[]{first,second,reverse};
    [AdminSqlTheory][MemberData(nameof(CrossOrders))]
    public async Task CrossAdminMutationsSerializeInBothOrders(string actionA,string actionB,bool reverse)
    {
        await using var f=new AdminSqlFixture();await f.Initialize();f.Race.Enabled=true;
        var firstActor=reverse?f.ActorB:f.ActorA;var secondActor=reverse?f.ActorA:f.ActorB;
        async Task<AdminResult> Run(string tag,AdminActor actor,Guid target,string action){f.Race.Tag.Value=tag;return await f.Service.Mutate(actor,new(target,action,Reason,"STAFF"));}
        var first=Run("first",firstActor,secondActor.Id,reverse?actionB:actionA);await f.Race.Held.Task.WaitAsync(TimeSpan.FromSeconds(4));
        var second=Run("second",secondActor,firstActor.Id,reverse?actionA:actionB);await f.Race.Trying.Task.WaitAsync(TimeSpan.FromSeconds(4));f.Race.Release.TrySetResult();
        Assert.Equal(303,(await first).Status);Assert.Equal(403,(await second).Status);
        Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetUsers u JOIN dbo.AspNetUserRoles ur ON ur.UserId=u.Id JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.Name='ADMIN' AND u.AccountStatus='ACTIVE'")));
        Assert.Equal(1,Convert.ToInt32(await f.Sql($"SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId IN('{f.A:D}','{f.B:D}') AND ActionCode IN('ADM_ACCOUNT_LOCKED','ADM_ACCOUNT_DEACTIVATED','ADM_ROLE_CHANGED')")));
    }
    [AdminSqlTheory][InlineData("Lock",false)][InlineData("Lock",true)][InlineData("ChangeRole",false)][InlineData("ChangeRole",true)]
    public async Task RevocationAndCreateSerializeInBothOrders(string action,bool createFirst)
    {
        await using var f=new AdminSqlFixture();await f.Initialize();f.Race.Enabled=true;var input=f.Input();
        async Task<AdminResult> Revoke(string tag){f.Race.Tag.Value=tag;return await f.Service.Mutate(f.ActorA,new(f.B,action,Reason,"STAFF"));}
        async Task<AdminResult> Create(string tag){f.Race.Tag.Value=tag;return await f.Service.Create(f.ActorB,input);}
        var first=createFirst?Create("first"):Revoke("first");await f.Race.Held.Task.WaitAsync(TimeSpan.FromSeconds(4));var second=createFirst?Revoke("second"):Create("second");await f.Race.Trying.Task.WaitAsync(TimeSpan.FromSeconds(4));f.Race.Release.TrySetResult();
        Assert.Equal(303,(await first).Status);Assert.Equal(createFirst?303:403,(await second).Status);
        var rows=await f.Service.Users(f.ActorA,new(Q:input.Email));Assert.Equal(createFirst?1:0,rows.Total);
    }
    [AdminSqlTheory][InlineData("role-delete")][InlineData("stamp")][InlineData("audit")]
    public async Task FaultAfterFlushedWriteRollsBackEveryWriteAndReleasesLock(string mode)
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var id=await f.Create();var before=await f.Snapshot(id);f.Faults.Mode=mode;
        await Assert.ThrowsAsync<DbUpdateException>(()=>f.Service.Mutate(f.ActorA,new(id,"ChangeRole",Reason,"ADMIN")));Assert.True(f.Faults.Fired);f.Faults.Mode=null;
        Assert.Equal(before,await f.Snapshot(id));Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"ChangeRole",Reason,"ADMIN"))).Status);Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetUserRoles WHERE UserId=@id",id)));
    }
    [AdminSqlFact]
    public async Task CorrectionDuplicateStaleAndAuditFailureHaveNoPartialWrites()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var id=await f.Create();var other=await f.Create();var a=await f.Service.Detail(f.ActorA,id);var b=await f.Service.Detail(f.ActorA,other);var service=new SqlStaffCodeCorrectionService(f.Host.Services.GetRequiredService<IServiceScopeFactory>());
        var request=new StaffCodeCorrectionRequest(f.A,f.ActorA.Stamp,id,a!.StaffCode,b!.StaffCode,Reason,"::1",Guid.NewGuid().ToString("N"));var before=await f.Snapshot(id);
        Assert.Equal(StaffCodeCorrectionOutcome.Duplicate,await service.CorrectAsync(request));Assert.Equal(before,await f.Snapshot(id));
        request=request with{NewStaffCode="ADM001-CODE-"+Guid.NewGuid().ToString("N")[..8]};f.Faults.Mode="audit";await Assert.ThrowsAsync<DbUpdateException>(()=>service.CorrectAsync(request));Assert.True(f.Faults.Fired);f.Faults.Mode=null;Assert.Equal(before,await f.Snapshot(id));
        Assert.Equal(StaffCodeCorrectionOutcome.Updated,await service.CorrectAsync(request));
    }
    [AdminSqlFact]
    public async Task CorrectionInvalidInputsAndConcurrentDestinationPreserveExactRows()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var a=await f.Create();var b=await f.Create();var rowA=(await f.Service.Detail(f.ActorA,a))!;var rowB=(await f.Service.Detail(f.ActorA,b))!;var service=new SqlStaffCodeCorrectionService(f.Host.Services.GetRequiredService<IServiceScopeFactory>());
        var request=new StaffCodeCorrectionRequest(f.A,f.ActorA.Stamp,a,rowA.StaffCode,"ADM001-destination-"+Guid.NewGuid().ToString("N")[..8],Reason,"::1",Guid.NewGuid().ToString("N"));var before=await f.Snapshot(a);
        foreach(var code in new[]{"", " ",new string('x',33)})Assert.Equal(StaffCodeCorrectionOutcome.InvalidCode,await service.CorrectAsync(request with{NewStaffCode=code}));
        foreach(var reason in new[]{"",new string('x',9),new string('x',501)})Assert.Equal(StaffCodeCorrectionOutcome.InvalidReason,await service.CorrectAsync(request with{Reason=reason}));
        Assert.Equal(StaffCodeCorrectionOutcome.NoChange,await service.CorrectAsync(request with{NewStaffCode=rowA.StaffCode}));Assert.Equal(before,await f.Snapshot(a));
        var other=request with{ActorUserId=f.B,CookieSecurityStamp=f.ActorB.Stamp,TargetUserId=b,ExpectedStaffCode=rowB.StaffCode};var outcomes=await Task.WhenAll(service.CorrectAsync(request),service.CorrectAsync(other));Assert.Single(outcomes,x=>x==StaffCodeCorrectionOutcome.Updated);Assert.Single(outcomes,x=>x==StaffCodeCorrectionOutcome.Duplicate);
        Assert.Equal(rowA.ProfileId,(await f.Service.Detail(f.ActorA,a))!.ProfileId);Assert.Equal(rowB.ProfileId,(await f.Service.Detail(f.ActorA,b))!.ProfileId);
    }
    [AdminSqlTheory][InlineData(-1,503,1)][InlineData(-2,499,1)][InlineData(-3,503,3)][InlineData(-999,500,1)]
    public async Task LockReturnCodesAreClassifiedWithoutAnyMutation(int code,int status,int attempts)
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var id=await f.Create();var before=await f.Snapshot(id);f.Race.ForcedReturnCode=code;f.Race.Calls=0;
        var result=await f.Service.Mutate(f.ActorA,new(id,"Lock",Reason));Assert.Equal(status,result.Status);Assert.Equal(attempts,f.Race.Calls);Assert.Equal(before,await f.Snapshot(id));
    }
    [AdminSqlFact]
    public async Task AuditFiltersAndPagesMatchFreshSqlWithTiedTimestamps()
    {
        var clock=new PetHotel.Tests.Integration.Auth.TestClock();await using var f=new AdminSqlFixture(s=>Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.Replace(s,ServiceDescriptor.Singleton<TimeProvider>(clock)));await f.Initialize();
        for(var i=0;i<3;i++)await f.Create();
        var search=new AuditSearch(FromUtc:clock.Start.UtcDateTime,ToUtc:clock.Start.UtcDateTime,ActionCode:"ADM_USER_CREATED",ActorUserId:f.A,EntityType:"ApplicationUser",PageSize:2);
        var first=await f.Service.Audits(f.ActorA,search);var second=await f.Service.Audits(f.ActorA,search with{Page=2});Assert.Equal(3,first.Total);Assert.Equal(2,first.Items.Count);Assert.Single(second.Items);
        var expected=(string)(await f.Sql("SELECT STRING_AGG(CONVERT(varchar(20),Id),',') WITHIN GROUP(ORDER BY Id DESC) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='ADM_USER_CREATED'",f.A))!;
        Assert.Equal(expected,string.Join(',',first.Items.Concat(second.Items).Select(x=>x.Id)));Assert.All(first.Items.Concat(second.Items),x=>Assert.Equal(clock.Start.UtcDateTime,x.OccurredAtUtc));
    }
    [AdminSqlFact]
    public async Task HttpAuditFailureAfterRoleDeleteReturns503AndRestoresSqlSnapshot()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var id=await f.Create();using var browser=await f.Login(f.EmailA);var path="/Admin/Users/"+id;
        var token=await browser.Csrf(path);using var page=await browser.Send(HttpMethod.Get,path);var html=await page.Content.ReadAsStringAsync();
        var version=System.Text.RegularExpressions.Regex.Match(html,"name=\"Version\" value=\"([^\"]+)\"").Groups[1].Value;Assert.NotEmpty(version);var before=await f.Snapshot(id);f.Faults.Mode="role-delete";
        using var response=await browser.Send(HttpMethod.Post,path+"/ChangeRole",new(){["__RequestVerificationToken"]=token,["Version"]=version,["NewRole"]="ADMIN",["Reason"]=Reason});
        Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);Assert.True(f.Faults.Fired);f.Faults.Mode=null;Assert.Equal(before,await f.Snapshot(id));Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"ChangeRole",Reason,"ADMIN"))).Status);
    }
}
