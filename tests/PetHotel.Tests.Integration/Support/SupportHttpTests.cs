using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.PublicInformation;
using PetHotel.Tests.Integration.Inventory;

namespace PetHotel.Tests.Integration.Support;

internal sealed class SupportStub : ISupportService
{
    public int Writes; public SupportSubmission? LastInput; public SupportActor? LastActor;
    public int LiveWrites;
    public string? LastLiveMessage;
    public int Outcome=303;
    public int ListTotal;
    public Task<SupportResult<SupportForm>> Form(SupportActor a,string action,Guid root,CancellationToken ct=default) => Task.FromResult(new SupportResult<SupportForm>(200,new(JsonSerializer.Serialize(new SupportIntent(Guid.NewGuid(),a.UserId,a.Role,a.Binding,action,root,"version","G02_SUPPORT_PURPOSE","v1.0",DateTimeOffset.UtcNow.AddHours(2))),"version","Nguyễn Ánh","0900000000","anh@example.invalid")));
    public Task<SupportResult<SupportReceipt>> Create(SupportActor a,SupportSubmission input,string intent,CancellationToken ct=default)
    {Writes++;LastInput=input;LastActor=a;return Task.FromResult(Outcome==303?new SupportResult<SupportReceipt>(303,new(Guid.NewGuid(),"HLP-0123456789AB",input.PreferredChannel!,DateTime.UtcNow)):new(Outcome,Message:"Kiểm tra thông tin đã nhập.",Errors:new Dictionary<string,string>{{"ContactPhone","Số điện thoại chưa hợp lệ."}}));}
    public Task<SupportResult<SupportReceipt>> CreateLive(SupportActor a,string? message,bool acknowledged,string intent,CancellationToken ct=default)
    {
        if(!acknowledged || !SupportChatRules.ValidBody(message))return Task.FromResult(new SupportResult<SupportReceipt>(422));
        LiveWrites++;LastActor=a;LastLiveMessage=message;
        return Task.FromResult(new SupportResult<SupportReceipt>(303,new(Guid.NewGuid(),"HLP-0123456789AB","LIVE_CHAT",DateTime.UtcNow)));
    }
    public Task<SupportResult<SupportPage>> List(SupportActor a,SupportFilter f,CancellationToken ct=default)=>Task.FromResult(new SupportResult<SupportPage>(200,new(Enumerable.Range(0,ListTotal).Skip((f.Page-1)*f.Size).Take(f.Size).Select(i=>new SupportRow(Guid.NewGuid(),"HLP-"+i.ToString("D12"),"Nguyễn An",new string('Á',500),"EMAIL","OPEN",DateTime.UtcNow,null,false)).ToArray(),ListTotal,f)));
    public Task<SupportResult<SupportDetail>> Detail(SupportActor a,Guid id,CancellationToken ct=default)=>Task.FromResult(new SupportResult<SupportDetail>(404));
    public Task<SupportResult<IReadOnlyList<SupportStaff>>> Staff(SupportActor a,CancellationToken ct=default)=>Task.FromResult(new SupportResult<IReadOnlyList<SupportStaff>>(403));
    public Task<SupportResult<SupportReceipt>> Change(SupportActor a,Guid id,SupportChange input,string intent,CancellationToken ct=default)=>Task.FromResult(new SupportResult<SupportReceipt>(404));
}
public sealed class SupportHttpTests
{
    [Fact]public async Task PublicRoomAndPricingContextKeepArrivalDateAndVerifiedPublicSelection()
    {
        await using var h=Host(new());using var b=h.Browser();
        foreach(var context in new[]{"ROOMS","PRICING"}){using var response=await b.Send(HttpMethod.Get,"/Contact?context="+context+"&room=chon-nghi-cua-may&arrivalDate=2026-12-15");Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains("arrivalDate=2026-12-15",html);Assert.Contains("15/12/2026",html);Assert.Contains(context=="ROOMS"?"/Rooms/chon-nghi-cua-may?arrivalDate=":"/Pricing?typeId=",html);}
        using var invalid=await b.Send(HttpMethod.Get,"/Contact?context=ROOMS&room=chon-nghi-cua-may&arrivalDate=invalid");Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
    }
    [Fact]public async Task CustomerCannotSubmitTheAdminAssigneeQueueFilter()
    { await using var h=Host(new());using var b=h.Browser();await b.Login();using var response=await b.Send(HttpMethod.Get,"/Customer/Support?assignee="+Guid.NewGuid());Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode); }
    [Fact]public async Task SqlOutageWhileReloadingContactKeepsDraftAndOriginalOperationWithoutReceipt()
    {
        var stub=new SupportStub{Outcome=503};var info=new InformationStub();await using var h=Host(stub,info);using var b=h.Browser();var form=await Form(b);info.Down=true;
        using var response=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form);Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains(form["TopicSummary"],html);Assert.Contains(form["Intent"],html);Assert.Contains("Chưa tải được thông tin tiếp nhận",html);Assert.False(b.Cookies.ContainsKey("MyPet.Support.Receipt"));
    }
    [Fact]public void SupportAdmissionBoundsCapacityAndExpiresWithoutChangingAuthLimits()
    {
        var clock=new TestClock();var admission=new PetHotel.Web.Security.Support.SupportAdmission(clock,new PetHotel.Infrastructure.Application.Auth.AuthFingerprint(new byte[32],"owned-test"));
        for(var i=0;i<4096;i++)Assert.Equal(0,admission.Admit("connection-"+i));Assert.Equal(60,admission.Admit("overflow"));
        for(var i=1;i<10;i++)Assert.Equal(0,admission.Admit("connection-0"));Assert.InRange(admission.Admit("connection-0"),1,60);
        clock.Offset=TimeSpan.FromSeconds(61);Assert.Equal(0,admission.Admit("overflow"));
    }
    [Fact]public async Task HundredRowHttpFixtureUsesServerPaginationWithoutDumpingLongTopics()
    {
        var stub=new SupportStub{ListTotal=100};await using var h=Host(stub);using var b=h.Browser();await b.Login();
        using var page=await b.Send(HttpMethod.Get,"/Customer/Support?page=2&size=20");Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());Assert.Equal(20,Regex.Matches(html,"<article class=\"sp-request\"").Count);Assert.Contains("Trang 2 / 5",html);Assert.Contains("page=3",html);Assert.Contains(new string('Á',500),html);Assert.DoesNotContain("HLP-000000000000",html);
    }
    [Fact]
    public async Task DockHandoffRequiresAuthenticationAndProtectedSubmission()
    {
        var stub = new SupportStub();
        await using var h = Host(stub);
        using var b = h.Browser();
        using(var guest = await b.Send(HttpMethod.Get, "/Customer/Support/Handoff"))
            Assert.Equal(HttpStatusCode.Redirect, guest.StatusCode);
        await b.Login();
        using var options = await b.Send(HttpMethod.Get, "/Customer/Support/Handoff");
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
        Assert.True(options.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await options.Content.ReadAsStringAsync());
        Assert.Equal(0, json.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(0, stub.Writes);
        var form = await Form(b);
        form["Intent"] = json.RootElement.GetProperty("form").GetProperty("intent").GetString()!;
        var token = form["__RequestVerificationToken"];
        form["__RequestVerificationToken"] = "invalid";
        using(var invalid = await b.Send(HttpMethod.Post, "/Customer/Support/Handoff", form))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(0, stub.Writes);
        form["__RequestVerificationToken"] = token;
        using var created = await b.Send(HttpMethod.Post, "/Customer/Support/Handoff", form);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(1, stub.Writes);
        Assert.Equal(h.Accounts.User.Id, stub.LastActor!.UserId);
        using var missing = await b.Send(HttpMethod.Get, "/Customer/Support/Handoff/" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task LiveChatRequiresCustomerCsrfAndConsentButNoContactFields()
    {
        var stub=new SupportStub();await using var h=Host(stub);using var b=h.Browser();
        using(var guest=await b.Send(HttpMethod.Get,"/Customer/Support/Handoff/Live"))Assert.Equal(HttpStatusCode.Redirect,guest.StatusCode);
        await b.Login();
        using var intent=await b.Send(HttpMethod.Get,"/Customer/Support/Handoff/Live");
        Assert.Equal(HttpStatusCode.OK,intent.StatusCode);
        Assert.True(intent.Headers.CacheControl?.NoStore);
        using var json=JsonDocument.Parse(await intent.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.TryGetProperty("phone",out _));
        Assert.False(json.RootElement.TryGetProperty("email",out _));
        var fields=new Dictionary<string,string>{
            ["Intent"]=json.RootElement.GetProperty("intent").GetString()!,
            ["TopicSummary"]="Xin hỗ trợ lịch hẹn",
            ["PurposeAcknowledged"]="true",
            ["__RequestVerificationToken"]=await b.Csrf("/Contact")};
        fields["ContactPhone"]="0900000000";
        using(var overpost=await b.Send(HttpMethod.Post,"/Customer/Support/Handoff/Live",fields))Assert.Equal(HttpStatusCode.BadRequest,overpost.StatusCode);
        fields.Remove("ContactPhone");
        fields.Remove("PurposeAcknowledged");
        using(var noConsent=await b.Send(HttpMethod.Post,"/Customer/Support/Handoff/Live",fields))Assert.Equal(HttpStatusCode.UnprocessableEntity,noConsent.StatusCode);
        Assert.Equal(0,stub.LiveWrites);
        fields["PurposeAcknowledged"]="true";
        using var created=await b.Send(HttpMethod.Post,"/Customer/Support/Handoff/Live",fields);
        Assert.Equal(HttpStatusCode.OK,created.StatusCode);
        Assert.Equal(1,stub.LiveWrites);Assert.Equal(0,stub.Writes);
        Assert.Equal(h.Accounts.User.Id,stub.LastActor!.UserId);Assert.Equal(fields["TopicSummary"],stub.LastLiveMessage);
    }

    private static AuthHost Host(SupportStub support,InformationStub? info=null)=>new(s=>{s.Replace(ServiceDescriptor.Scoped<ISupportService>(_=>support));s.Replace(ServiceDescriptor.Scoped<IPublicInformationReader>(_=>info??new()));s.Replace(ServiceDescriptor.Scoped<IPublicRoomCatalogReader>(_=>new CatalogHttpStub()));});
    private static string Field(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+name+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    internal static async Task<Dictionary<string,string>> Form(Browser browser)
    {
        using var get=await browser.Send(HttpMethod.Get,"/Contact");Assert.Equal(HttpStatusCode.OK,get.StatusCode);var html=await get.Content.ReadAsStringAsync();
        return new(){["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Intent"]=Field(html,"Intent"),["ContactName"]="Nguyễn Ánh",["ContactPhone"]="0900000000",["ContactEmail"]="anh@example.invalid",["PreferredChannel"]="EMAIL",["TopicSummary"]="Tôi muốn hỏi về phòng dành cho mèo.",["PurposeAcknowledged"]="true"};
    }
    [Fact]public async Task GuestNativeSubmitGetsProtectedMinimalReceiptAndNeverExposesContact()
    {
        var stub=new SupportStub();await using var h=Host(stub);using var b=h.Browser();var form=await Form(b);using var post=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form);Assert.Equal(HttpStatusCode.SeeOther,post.StatusCode);Assert.Equal("/Contact/Received",post.Headers.Location!.OriginalString);Assert.Equal("ANONYMOUS",stub.LastActor!.Role);Assert.Null(stub.LastActor.UserId);using var receipt=await b.Send(HttpMethod.Get,"/Contact/Received");Assert.Equal(HttpStatusCode.OK,receipt.StatusCode);var html=WebUtility.HtmlDecode(await receipt.Content.ReadAsStringAsync());Assert.Contains("HLP-0123456789AB",html);Assert.DoesNotContain(form["ContactEmail"],html);Assert.DoesNotContain(form["ContactPhone"],html);Assert.DoesNotContain(form["TopicSummary"],html);Assert.True(receipt.Headers.CacheControl!.NoStore);using var stranger=h.Browser();using var missing=await stranger.Send(HttpMethod.Get,"/Contact/Received");Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
    }
    [Fact]public async Task CustomerSnapshotCanBeEditedAndServerUsesAuthenticatedActor()
    {
        var stub=new SupportStub();await using var h=Host(stub);using var b=h.Browser();await b.Login();var form=await Form(b);form["ContactName"]="Tên người liên hệ mới";using var response=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form);Assert.Equal(HttpStatusCode.SeeOther,response.StatusCode);Assert.Equal(h.Accounts.User.Id,stub.LastActor!.UserId);Assert.Equal("Tên người liên hệ mới",stub.LastInput!.ContactName);using var own=await b.Send(HttpMethod.Get,"/Customer/Support");Assert.Equal(HttpStatusCode.OK,own.StatusCode);
    }
    [Theory][InlineData("CustomerId")][InlineData("TicketCode")][InlineData("Status")][InlineData("AssignedStaffUserId")][InlineData("RelatedBookingId")][InlineData("StaffResolutionNote")][InlineData("SourceContext")]
    public async Task SupportOverpostingRejectsEveryServerOwnedField(string field)
    {var stub=new SupportStub();await using var h=Host(stub);using var b=h.Browser();var form=await Form(b);form[field]="forged";using var r=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);Assert.Equal(0,stub.Writes);}
    [Fact]public async Task CsrfTamperingLargeBodyAndInvalidQueryNeverInvokeTheWriter()
    {
        var stub=new SupportStub();await using var h=Host(stub);using var b=h.Browser();var form=await Form(b);var original=form["__RequestVerificationToken"];form["__RequestVerificationToken"]="bad";using(var r=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form))Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);form["__RequestVerificationToken"]=original;form["Intent"]="bad";using(var r=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form))Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);form["TopicSummary"]=new('a',17000);using(var r=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form))Assert.Equal(HttpStatusCode.RequestEntityTooLarge,r.StatusCode);
        foreach(var url in new[]{"/Contact?returnUrl=https://evil.invalid","/Contact?context=ROOMS&room=missing","/Contact?PetId=forged","/Contact?context=ABOUT&context=ROOMS"}){using var r=await b.Send(HttpMethod.Get,url);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);}Assert.Equal(0,stub.Writes);
    }
    [Fact]public async Task ValidationAndRateLimitKeepNativeDraftAndExplainNextStep()
    {
        var stub=new SupportStub{Outcome=422};await using var h=Host(stub);using var b=h.Browser();var form=await Form(b);using(var invalid=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form)){Assert.Equal(HttpStatusCode.UnprocessableEntity,invalid.StatusCode);var html=WebUtility.HtmlDecode(await invalid.Content.ReadAsStringAsync());Assert.Contains(form["TopicSummary"],html);Assert.Contains("Số điện thoại chưa hợp lệ",html);Assert.Contains(form["Intent"],html);}
        for(var i=0;i<4;i++){using var r=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form);Assert.Equal(HttpStatusCode.UnprocessableEntity,r.StatusCode);}using var limited=await b.Send(HttpMethod.Post,"/Contact/SupportRequests",form);Assert.Equal(HttpStatusCode.TooManyRequests,limited.StatusCode);Assert.NotNull(limited.Headers.RetryAfter);Assert.Contains(form["TopicSummary"],WebUtility.HtmlDecode(await limited.Content.ReadAsStringAsync()));Assert.Equal(5,stub.Writes);
    }
    [Fact]public async Task ContactWithoutExternalDestinationsStillOffersSupportAndPreservesPublicContext()
    {await using var h=Host(new());using var b=h.Browser();using var r=await b.Send(HttpMethod.Get,"/Contact?context=ABOUT");var html=WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Contains("action=\"/Contact/SupportRequests\"",html);Assert.Contains("href=\"/About\"",html);Assert.Contains("14:00",html);Assert.Contains("12:00",html);Assert.DoesNotContain("href=\"tel:",html);Assert.DoesNotContain("href=\"mailto:",html);Assert.DoesNotContain("google.com/maps",html);Assert.DoesNotContain("checked=\"checked\" required",html);}
    [Theory][InlineData("/Customer/Support")][InlineData("/Staff/Support")][InlineData("/Admin/Support")]
    public async Task AnonymousCannotReadRoleQueues(string path)
    {await using var h=Host(new());using var b=h.Browser();using var response=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("/Account/Login",response.Headers.Location!.OriginalString);}
}
