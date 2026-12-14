using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Tests.Integration.Auth;
namespace PetHotel.Tests.Integration.Admin;

// Component-only controller/Razor wiring. This is explicitly NOT real SQL acceptance.
internal sealed class AdminReadStub : IAdminService
{
    public Guid Id {get;}=Guid.NewGuid();
    public Guid ProfileId {get;}=Guid.NewGuid();
    public StaffCreation? LastCreate {get;private set;}
    public bool Down {get;set;}
    public string AuditSummary {get;set;}="<script>unsafe</script>";
    public string AuditReason {get;set;}="Lý do kiểm thử";
    public Task<bool> IsAdmin(AdminActor a,CancellationToken ct=default)=>Task.FromResult(true);
    public AdminUser Row=>new(Id,"Nhân viên ADM001","ui@example.invalid",null,"STAFF","ACTIVE",DateTime.UtcNow,null,null,0,null,ProfileId,"ADM001-UI","Chăm sóc",true,null,Guid.NewGuid(),false,"test-version");
    public Task<PageData<AdminUser>> Users(AdminActor a,UserSearch s,CancellationToken ct=default)=>Down?throw new TimeoutException("Component outage"):Task.FromResult(new PageData<AdminUser>(s.Q=="empty"?[]:[Row],s.Q=="empty"?0:1,s.Page,s.PageSize));
    public Task<AdminUser?> Detail(AdminActor a,Guid id,CancellationToken ct=default)=>Task.FromResult<AdminUser?>(id==Id?Row:null);
    public Task<PageData<AdminAudit>> Audits(AdminActor a,AuditSearch s,CancellationToken ct=default)=>Task.FromResult(new PageData<AdminAudit>([new(1,DateTime.UtcNow,null,"ADMIN","ADM_TEST","ApplicationUser",Id.ToString(),AuditSummary,AuditReason,null)],1,1,25));
    public Task<AdminResult> Create(AdminActor a,StaffCreation i,CancellationToken ct=default){LastCreate=i;return Task.FromResult(new AdminResult(422,"Thông tin chưa hợp lệ."));}
    public Task<AdminResult> Mutate(AdminActor a,AdminMutation i,CancellationToken ct=default)=>Task.FromResult(new AdminResult(409,"Xung đột kiểm thử."));
}
public sealed class AdminHttpTests
{
    [Fact]
    public async Task AdminLandingLoadsScopedStylesAndImplementedNavigation()
    {
        await using var host=new AuthHost();host.Accounts.User=host.Accounts.User with{Role="ADMIN"};
        using var b=host.Browser();await b.Login();using var response=await b.Send(HttpMethod.Get,"/Home/Admin");
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=await response.Content.ReadAsStringAsync();
        Assert.Contains("/css/admin/admin.css",html);Assert.Contains("/js/admin.js",html);
        Assert.Contains("href=\"/Admin/Users\"",html);Assert.Contains("href=\"/Admin/AuditLogs\"",html);
    }
    [Fact]
    public async Task UserAuditLinksDistinguishActorAccountAndStaffProfileTargets()
    {
        var service=new AdminReadStub();await using var host=new AuthHost(s=>s.Replace(ServiceDescriptor.Scoped<IAdminService>(_=>service)));
        host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();
        using var response=await b.Send(HttpMethod.Get,"/Admin/Users/"+service.Id);var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("/Admin/AuditLogs?ActorUserId="+service.Id,html);
        Assert.Contains("/Admin/AuditLogs?EntityType=ApplicationUser&amp;EntityId="+service.Id,html);
        Assert.Contains("/Admin/AuditLogs?EntityType=StaffProfile&amp;EntityId="+service.ProfileId,html);
    }
    [Theory][InlineData(200)][InlineData(500)]
    public async Task AuditDetailsPreserveFullEscapedContentAndNativeCopyFallback(int length)
    {
        var text="Tiếng Việt <script>không chạy</script> "+new string('Ỹ',length);
        var service=new AdminReadStub{AuditSummary=text[..length],AuditReason=text[..length]};
        await using var host=new AuthHost(s=>s.Replace(ServiceDescriptor.Scoped<IAdminService>(_=>service)));
        host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();
        using var response=await b.Send(HttpMethod.Get,"/Admin/AuditLogs?PageSize=100&EntityType=ApplicationUser");
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>không",html);Assert.Contains("&lt;script&gt;",html);
        var summary=System.Text.RegularExpressions.Regex.Match(html,"<textarea[^>]*id=\"audit-summary-1\"[^>]*>(.*?)</textarea>",System.Text.RegularExpressions.RegexOptions.Singleline);
        var reason=System.Text.RegularExpressions.Regex.Match(html,"<textarea[^>]*id=\"audit-reason-1\"[^>]*>(.*?)</textarea>",System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.Equal(service.AuditSummary,WebUtility.HtmlDecode(summary.Groups[1].Value));
        Assert.Equal(service.AuditReason,WebUtility.HtmlDecode(reason.Groups[1].Value));
        Assert.Contains("readonly",summary.Value);Assert.Contains("<details class=\"adm-event-detail\">",html);
        Assert.Contains("data-copy-target=\"audit-reason-1\" hidden",html);
        Assert.Contains("<caption",html);Assert.Contains("scope=\"col\"",html);
        Assert.Contains("Thời điểm (UTC)",WebUtility.HtmlDecode(html));
        Assert.Contains("Không có",WebUtility.HtmlDecode(html));
    }
    [Theory][InlineData("/Admin/Users")][InlineData("/Admin/Users/CreateStaff")][InlineData("/Admin/AuditLogs")][InlineData("/Admin/UnknownRoute")]
    public async Task AnonymousAdminRouteChallengesWithoutPrivateShell(string path)
    {await using var host=new AuthHost();using var b=host.Browser();using var response=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("/Account/Login",response.Headers.Location?.OriginalString);Assert.DoesNotContain("data-testid=\"admin-",await response.Content.ReadAsStringAsync());}
    [Fact] public async Task AdminViewsUseExplicitRazorPathsAndEncodeAuditText()
    {
        var service=new AdminReadStub();await using var host=new AuthHost(s=>s.Replace(ServiceDescriptor.Scoped<IAdminService>(_=>service)));host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();
        foreach(var path in new[]{"/Admin/Users","/Admin/Users/CreateStaff","/Admin/Users/"+service.Id,"/Admin/AuditLogs"}){using var response=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(response.Headers.CacheControl?.NoStore);var html=await response.Content.ReadAsStringAsync();Assert.Contains("/css/admin/admin.css",html);if(path.Contains("AuditLogs")){Assert.Contains("&lt;script&gt;",html);Assert.DoesNotContain("<script>unsafe",html);}}
        using var empty=await b.Send(HttpMethod.Get,"/Admin/Users?Q=empty");Assert.Contains("Không có tài khoản",WebUtility.HtmlDecode(await empty.Content.ReadAsStringAsync()));
        using var missing=await b.Send(HttpMethod.Get,"/Admin/Users/"+Guid.NewGuid());Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        using var invalidDate=await b.Send(HttpMethod.Get,"/Admin/AuditLogs?FromUtc=0001-01-01");Assert.Equal(HttpStatusCode.BadRequest,invalidDate.StatusCode);
        using var validMaximum=await b.Send(HttpMethod.Get,"/Admin/AuditLogs?ToUtc=9999-12-31");Assert.Equal(HttpStatusCode.OK,validMaximum.StatusCode);
        service.Down=true;using var down=await b.Send(HttpMethod.Get,"/Admin/Users");Assert.Equal(HttpStatusCode.ServiceUnavailable,down.StatusCode);Assert.Contains("Tạm thời chưa thể xử lý",WebUtility.HtmlDecode(await down.Content.ReadAsStringAsync()));Assert.NotNull(down.Headers.RetryAfter);
    }
    [Fact] public async Task CreateErrorsNeverEchoPasswordAndMutationRequiresCsrfAndProtectedVersion()
    {
        var service=new AdminReadStub();await using var host=new AuthHost(s=>s.Replace(ServiceDescriptor.Scoped<IAdminService>(_=>service)));host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();
        var secret=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        // Browser.Post prefixes Account; use the native path and valid token explicitly.
        var token=await b.Csrf("/Admin/Users/CreateStaff");using var response=await b.Send(HttpMethod.Post,"/Admin/Users/CreateStaff",new(){["__RequestVerificationToken"]=token,["InitialPassword"]=secret});
        Assert.Equal((HttpStatusCode)422,response.StatusCode);Assert.DoesNotContain(secret,await response.Content.ReadAsStringAsync());
        using var noCsrf=await b.Send(HttpMethod.Post,"/Admin/Users/"+service.Id+"/Lock",new(){["Reason"]="Valid testing reason"});Assert.Equal(HttpStatusCode.BadRequest,noCsrf.StatusCode);
        using var tampered=await b.Send(HttpMethod.Post,"/Admin/Users/"+service.Id+"/Lock",new(){["__RequestVerificationToken"]=token,["Version"]="invalid",["Reason"]="Valid testing reason"});Assert.Equal(HttpStatusCode.Conflict,tampered.StatusCode);
        using var get=await b.Send(HttpMethod.Get,"/Admin/Users/"+service.Id+"/Lock");Assert.Equal(HttpStatusCode.MethodNotAllowed,get.StatusCode);
    }
}
