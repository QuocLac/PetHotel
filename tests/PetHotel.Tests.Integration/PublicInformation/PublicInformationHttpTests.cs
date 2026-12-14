using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.PublicInformation;

internal sealed class InformationStub : IPublicInformationReader
{
    public bool Down, Empty;
    public PublicPolicy Notice = new("G02_SUPPORT_PURPOSE", "v1.0", "Cách MyPet hỗ trợ bạn", "Dùng thông tin liên hệ để xử lý yêu cầu, không dùng để tiếp thị.", "PRIVACY", "SERVICE_POLICY", DateTime.UtcNow, true);
    public PublicInformationSnapshot Snapshot => new(new("MyPet", "Thành phố Hồ Chí Minh", "08:00–20:00", new(14,0), new(12,0), null, null, null, null, null, null), Empty ? [] : [Notice,new("PRIVACY_POLICY","v1.0","Quyền riêng tư","Thông tin riêng tư <script>alert('x')</script>\n"+new string('Á',3900),"PRIVACY","PRIVACY_POLICY",DateTime.UtcNow,true)], Empty ? null : Notice, ["PHONE_CALL","EMAIL"]);
    public Task<PublicInformationSnapshot> Read(CancellationToken ct=default) => Down ? throw new TimeoutException() : Task.FromResult(Snapshot);
    public Task<PublicPolicy?> Policy(string code,string? version=null,CancellationToken ct=default) => Down ? throw new TimeoutException() : Task.FromResult<PublicPolicy?>(Empty || version=="draft" ? null : Snapshot.Policies.FirstOrDefault(x=>x.Code==code) is {} row ? row with{Version=version??row.Version,Current=version is null||version==row.Version} : null);
}
public sealed class PublicInformationHttpTests
{
    internal static AuthHost Host(InformationStub info) => new(s=>s.Replace(ServiceDescriptor.Scoped<IPublicInformationReader>(_=>info)));
    [Theory][InlineData("/About")][InlineData("/Policies")][InlineData("/Policies/PRIVACY_POLICY")]
    public async Task PublishedInformationIsReadableWithoutAuthenticationAndUsesExistingDesign(string path)
    {
        await using var h=Host(new());using var b=h.Browser();using var response=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var raw=await response.Content.ReadAsStringAsync();var html=WebUtility.HtmlDecode(raw);Assert.Contains("/css/mypet/public-information.css",html);Assert.Contains("/Contact",html);Assert.DoesNotContain("ws-demo-note mp-container\" aria-label",html);Assert.DoesNotContain("<script>alert",raw);Assert.DoesNotContain("src=\"https://maps",html);Assert.DoesNotContain("Đặt ngay",html);
    }
    [Fact]public async Task PublishedPolicyHistoryReadsInFullAndDraftDoesNotAppear()
    {
        await using var host = Host(new());
        using var browser = host.Browser();
        using var history = await browser.Send(HttpMethod.Get, "/Policies/PRIVACY_POLICY/v0.9");
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        var raw = await history.Content.ReadAsStringAsync();
        var text = WebUtility.HtmlDecode(raw);
        Assert.Contains("&lt;script&gt;", raw);
        Assert.Contains(new string('Á', 3900), text);
        Assert.Contains("Đây là chính sách áp dụng trước đây.", text);
        Assert.Contains("href=\"/Policies/PRIVACY_POLICY\">Xem chính sách hiện hành</a>", text);
        using var draft = await browser.Send(HttpMethod.Get, "/Policies/PRIVACY_POLICY/draft");
        Assert.Equal(HttpStatusCode.NotFound, draft.StatusCode);
        using var privacy = await browser.Send(HttpMethod.Get, "/Home/Privacy");
        Assert.Equal(HttpStatusCode.Redirect, privacy.StatusCode);
        Assert.Equal("/Policies/PRIVACY_POLICY", privacy.Headers.Location!.OriginalString);
    }
    [Fact]
    public async Task CurrentPolicyTitleUsesTheCustomerLabelWithoutRewritingApprovedContent()
    {
        var info = new InformationStub();
        info.Notice = info.Notice with { Title = "Cách MyPet hỗ trợ bạn (Phiên bản v1.0)" };
        await using var host = Host(info);
        using var browser = host.Browser();
        foreach (var (path, heading) in new[] { ("/Policies", "h2"), ("/Policies/G02_SUPPORT_PURPOSE", "h1") })
        {
            using var response = await browser.Send(HttpMethod.Get, path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains($"<{heading}>Cách MyPet hỗ trợ bạn</{heading}>", html);
            Assert.DoesNotContain("Cách MyPet hỗ trợ bạn (Phiên bản", html);
        }
        Assert.EndsWith("(Phiên bản v1.0)", info.Notice.Title);
    }
    [Fact]public async Task MissingContentAndSqlOutageDoNotInventFacts()
    {
        var info=new InformationStub{Empty=true};await using var h=Host(info);using var b=h.Browser();using var empty=await b.Send(HttpMethod.Get,"/About");Assert.Equal(HttpStatusCode.OK,empty.StatusCode);Assert.Contains("Thông tin lưu trú đang được cập nhật",WebUtility.HtmlDecode(await empty.Content.ReadAsStringAsync()));info.Down=true;using var outage=await b.Send(HttpMethod.Get,"/About");Assert.Equal(HttpStatusCode.ServiceUnavailable,outage.StatusCode);
    }
}
