using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Security.Auth;
namespace PetHotel.Tests.Integration.Admin;

[Collection("ADM001 owned SQL")]
public sealed class AdminAuthRegressionTests
{
    [AdminSqlFact]
    public async Task PublicRegistrationRemainsCustomerOnlyAndAdminGetPostDenialsAreAudited()
    {
        await using var f=new AdminSqlFixture();await f.Initialize();var email=f.Input().Email!;using var b=f.Host.Browser();
        using var register=await b.Post("Register",new(){["Email"]=email,["FullName"]="ADM001 customer regression",["Password"]=f.Password,["ConfirmPassword"]=f.Password,["AcceptPrivacyPolicy"]="true",["PrivacyPolicyVersion"]="v1.0",["MarketingPolicyVersion"]="v1.0",["Role"]="ADMIN",["IsAdmin"]="true"});
        Assert.Equal(HttpStatusCode.Redirect,register.StatusCode);var found=await f.Service.Users(f.ActorA,new(Q:email));var customer=Assert.Single(found.Items);Assert.Equal("CUSTOMER",customer.Role);Assert.True(customer.HasCustomerProfile);
        using var customerBrowser=await f.Login(email);using var page=await customerBrowser.Send(HttpMethod.Get,"/Home/Customer");Assert.Equal(HttpStatusCode.OK,page.StatusCode);
        var snapshot=await f.Snapshot(customer.Id);Assert.Equal(409,(await f.Service.Mutate(f.ActorA,new(customer.Id,"ChangeRole","ADM001 customer boundary","ADMIN"))).Status);Assert.Equal(snapshot,await f.Snapshot(customer.Id));
        var staff=f.Input();var created=await f.Service.Create(f.ActorA,staff);using var staffBrowser=await f.Login(staff.Email!);
        foreach(var client in new[]{customerBrowser,staffBrowser})foreach(var method in new[]{HttpMethod.Get,HttpMethod.Post}){using var denied=await client.Send(method,"/Admin/Users");Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);}
        Assert.Equal(2,Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTHZ_ADMIN_ACCESS_DENIED' AND LEN(IpAddressHash)=64",customer.Id)));
        using var anonymous=f.Host.Browser();using var challenge=await anonymous.Send(HttpMethod.Get,"/Admin/Users");Assert.Equal(HttpStatusCode.Redirect,challenge.StatusCode);
    }
    [AdminSqlFact]
    public async Task RealSqlSessionRetainsEightHourRenewalAndTwelveHourCap()
    {
        var clock=new TestClock();await using var f=new AdminSqlFixture(s=>{s.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock));s.PostConfigure<CookieAuthenticationOptions>(SessionSecurity.Scheme,o=>o.TimeProvider=clock);});await f.Initialize();
        using var b=await f.Login(f.EmailA);
        foreach(var (minutes,renew) in new[]{(230,false),(240,false),(270,true),(540,true),(720,false),(721,false)})
        {
            clock.Offset=TimeSpan.FromMinutes(minutes);using var response=await b.Send(HttpMethod.Get,"/Home/Admin");Assert.Equal(minutes>=720?HttpStatusCode.Redirect:HttpStatusCode.OK,response.StatusCode);
            if(minutes<720)Assert.Equal(renew?1:0,Browser.AuthHeaders(response).Length);else Assert.Null(b.AuthCookie);
        }
    }
    [AdminSqlFact]
    public async Task ResetLockoutGenericAllAndOldCookieFreshnessRemainSqlBacked()
    {
        using var sink=new InMemoryEmailCaptureSink();await using var f=new AdminSqlFixture(s=>s.Replace(ServiceDescriptor.Singleton<IEmailSenderPort>(sink)));await f.Initialize();var input=f.Input();var created=await f.Service.Create(f.ActorA,input);var id=created.TargetId!.Value;using var target=await f.Login(input.Email!);
        async Task<T> Access<T>(Func<IAccountAccess,Task<T>> work){await using var scope=f.Host.Services.CreateAsyncScope();return await work(scope.ServiceProvider.GetRequiredService<IAccountAccess>());}
        await Access(async a=>{await a.Forgot(input.Email!,"::1",default);return true;});var token=sink.Take(id);
        Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"Lock","ADM001 reset lock regression"))).Status);
        Assert.False(await Access(a=>a.Reset(input.Email!,token,f.Password+"R2","::1",default)));
        Assert.Equal(303,(await f.Service.Mutate(f.ActorA,new(id,"Unlock","ADM001 reset unlock regression"))).Status);
        await Access(async a=>{await a.Forgot(input.Email!,"::1",default);return true;});token=sink.Take(id);
        var outcomes=await Task.WhenAll(Access(a=>a.Reset(input.Email!,token,f.Password+"R2","::1",default)),Access(a=>a.Reset(input.Email!,token,f.Password+"R2","::1",default)));Assert.Single(outcomes,x=>x);
        using var old=await target.Send(HttpMethod.Get,"/Home/Staff");Assert.Equal(HttpStatusCode.Redirect,old.StatusCode);
        Assert.Null(await Access(a=>a.Login(input.Email!,f.Password,"::1",default)));
        Assert.NotNull(await Access(a=>a.Login(input.Email!,f.Password+"R2","::1",default)));
        for(var i=0;i<5;i++)Assert.Null(await Access(a=>a.Login(input.Email!,"invalid","::1",default)));
        Assert.Null(await Access(a=>a.Login(input.Email!,f.Password+"R2","::1",default)));
        using var missing=f.Host.Browser();using var absent=await missing.Post("Login",new(){["Email"]="adm001-missing@example.invalid",["Password"]="Invalid984"});using var locked=f.Host.Browser();using var denial=await locked.Post("Login",new(){["Email"]=input.Email!,["Password"]=f.Password+"R2"});
        Assert.Contains("Email hoặc mật khẩu không chính xác.",WebUtility.HtmlDecode(await absent.Content.ReadAsStringAsync()));Assert.Contains("Email hoặc mật khẩu không chính xác.",WebUtility.HtmlDecode(await denial.Content.ReadAsStringAsync()));
    }
    [AdminSqlTheory][InlineData("Login",false)][InlineData("Login",true)][InlineData("Reset",false)][InlineData("Reset",true)]
    public async Task AdminAndLoginResetRacesPreserveFreshStateInBothOrders(string operation,bool authFirst)
    {
        using var sink=new InMemoryEmailCaptureSink();await using var f=new AdminSqlFixture(s=>s.Replace(ServiceDescriptor.Singleton<IEmailSenderPort>(sink)));await f.Initialize();var input=f.Input();var created=await f.Service.Create(f.ActorA,input);var id=created.TargetId!.Value;using var oldBrowser=await f.Login(input.Email!);
        async Task<T> Access<T>(Func<IAccountAccess,Task<T>> run){await using var scope=f.Host.Services.CreateAsyncScope();return await run(scope.ServiceProvider.GetRequiredService<IAccountAccess>());}
        await Access(async a=>{await a.Forgot(input.Email!,"::1",default);return true;});var token=sink.Take(id);
        var before=await f.Sql("SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',PasswordHash),2) FROM dbo.AspNetUsers WHERE Id=@id",id);
        f.TargetRace.Target=id;f.TargetRace.Email=input.Email;f.TargetRace.Active=true;
        async Task<int> Auth()=>operation=="Login"?(await Access(a=>a.Login(input.Email!,f.Password,"::1",default)) is null?401:303):(await Access(a=>a.Reset(input.Email!,token,f.Password+"R2","::1",default))?303:409);
        async Task<int> Admin()=> (await f.Service.Mutate(f.ActorA,new(id,"Lock","ADM001 AUTH race verification"))).Status;
        var first=authFirst?Auth():Admin();await f.TargetRace.Held.Task.WaitAsync(TimeSpan.FromSeconds(4));var second=authFirst?Admin():Auth();await f.TargetRace.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(4));f.TargetRace.Release.TrySetResult();
        Assert.Equal(303,await first);Assert.Equal(authFirst?303:operation=="Login"?401:409,await second);f.TargetRace.Active=false;
        Assert.Equal("LOCKED",(await f.Service.Detail(f.ActorA,id))!.Status);var after=await f.Sql("SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',PasswordHash),2) FROM dbo.AspNetUsers WHERE Id=@id",id);
        if(authFirst&&operation=="Reset")Assert.NotEqual(before,after);else Assert.Equal(before,after);
        using var revoked=await oldBrowser.Send(HttpMethod.Get,"/Home/Staff");Assert.Equal(HttpStatusCode.Redirect,revoked.StatusCode);
    }
}
