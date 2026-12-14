using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Auth;
namespace PetHotel.Tests.Integration.Admin;
public sealed class AdminBrowserFactAttribute:FactAttribute
{
    public AdminBrowserFactAttribute(){if(Environment.GetEnvironmentVariable("ADM001_SQL_GO")!="human-signed"||Environment.GetEnvironmentVariable("ADM001_BROWSER_PIPE") is null)Skip="Requires complete ADM S1-S4 gate and private current-user browser IPC; no production fault endpoint.";}
}
[Collection("ADM001 owned SQL")]
public sealed class AdminBrowserTests
{
    [AdminBrowserFact]
    public async Task ServeGuardedCloneForActualPlaywrightAndVerifyFreshSqlTargets()
    {
        await using var f=new AdminSqlFixture();f.Host.UseKestrel(0);f.Host.StartServer();f.Host.Native=true;await f.Initialize();
        var staff=f.Input();var r=await f.Service.Create(f.ActorA,staff);Assert.Equal(303,r.Status);
        var customer=f.Input();await using(var scope=f.Host.Services.CreateAsyncScope())
        {Assert.Null(await scope.ServiceProvider.GetRequiredService<IAccountAccess>().Register(new(customer.Email!,"ADM001 browser customer",null,f.Password,true,"v1.0",false,null),"::1",default));}
        var customerRow=Assert.Single((await f.Service.Users(f.ActorA,new(Q:customer.Email))).Items);Assert.Equal("CUSTOMER",customerRow.Role);
        await using var pipe=new NamedPipeServerStream(Environment.GetEnvironmentVariable("ADM001_BROWSER_PIPE")!,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(3));
        using var writer=new StreamWriter(pipe,leaveOpen:true){AutoFlush=true};using var reader=new StreamReader(pipe,leaveOpen:true);
        var missingProfile=await f.Sql("SELECT TOP(1) u.Id FROM dbo.AspNetUsers u JOIN dbo.AspNetUserRoles ur ON ur.UserId=u.Id JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId LEFT JOIN dbo.StaffProfile p ON p.UserId=u.Id WHERE r.Name='STAFF' AND p.Id IS NULL");Assert.IsType<Guid>(missingProfile);
        await writer.WriteLineAsync(JsonSerializer.Serialize(new{url=f.Host.ClientOptions.BaseAddress.ToString(),missingProfileId=(Guid)missingProfile!,accounts=new[]{new{Role="ADMIN",Email=f.EmailA,Password=f.Password,Id=f.A},new{Role="STAFF",Email=staff.Email!,Password=f.Password,Id=r.TargetId!.Value},new{Role="CUSTOMER",Email=customer.Email!,Password=f.Password,Id=customerRow.Id}}}));
        using var response=JsonDocument.Parse(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(8))??"{}");Assert.Equal("done",response.RootElement.GetProperty("Status").GetString());
        var verified=new List<object>();
        foreach(var target in response.RootElement.GetProperty("Targets").EnumerateArray())
        {
            var id=target.GetProperty("id").GetGuid();var actual=await f.Service.Detail(f.ActorB,id);Assert.NotNull(actual);Assert.Equal(target.GetProperty("role").GetString(),actual.Role);Assert.Equal(target.GetProperty("status").GetString(),actual.Status);Assert.Equal(target.GetProperty("code").GetString(),actual.StaffCode);Assert.Equal(target.GetProperty("fullName").GetString(),actual.FullName);Assert.Equal(f.A,actual.CreatedByUserId);Assert.NotNull(actual.ProfileId);
            Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetUserRoles WHERE UserId=@id",id)));
            Assert.Equal(1,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AuditLog WHERE EntityId=CONVERT(nvarchar(36),@id) AND ActionCode='ADM_USER_CREATED' AND LEN(IpAddressHash)=64",id)));
            if(actual.Status=="DEACTIVATED"){Assert.False(actual.IsActiveDuty);Assert.NotNull(actual.DeactivatedAtUtc);Assert.Equal("ADM001 updated title",actual.JobTitle);}
            verified.Add(new{Role=actual.Role,Status=actual.Status,OneRole=true,ProfileAndCreatorCorrect=true,CreatedAuditAndHmac=true});
        }
        File.WriteAllText(Path.Combine(f.Guard.Root,"browser-sql-receipt.json"),JsonSerializer.Serialize(new{Target=f.Guard.Clone,Guid=f.Guard.Guid,FreshRead=true,Rows=verified}));
        var rows=await f.Service.Users(f.ActorB,new(Q:"ADM001",PageSize:100));Assert.True(rows.Total>=4);
        var self=await f.Service.Detail(f.ActorB,f.A);Assert.Equal("ADM001 self-profile verified",self!.JobTitle);Assert.False(self.IsActiveDuty);Assert.EndsWith("S",self.StaffCode);Assert.Equal("ADMIN",self.Role);Assert.Equal("ACTIVE",self.Status);
        Assert.Equal(3,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetRoles WHERE IsSystemRole=1")));
    }
}
