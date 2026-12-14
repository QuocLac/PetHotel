using System.Net;
using System.Text.RegularExpressions;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetStorybookHttpTests
{
    [Fact]
    public async Task StorybookRendersOrderedChaptersNativeFormsAndAccessibleRealContactWithoutJavascript()
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();
        using var response=await b.Send(HttpMethod.Get,"/Customer/Pets/"+PetComponentService.PetId);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var chapters=Regex.Matches(html,"data-book-chapter=\"([^\"]+)\"").Select(m=>m.Groups[1].Value).ToArray();
        Assert.Equal(new[]{"Bìa nhật ký","Giới thiệu","Câu chuyện của bé","Bé lớn lên từng ngày","Những chuyến phiêu lưu","Sức khỏe và chăm sóc","Album kỷ niệm","Những người luôn ở bên","Hành trình tiếp tục"},chapters);
        Assert.Contains("data-turning-sheet",html);Assert.Contains("data-book-source",html);Assert.Contains("/js/pet-storybook.js?v=",html);Assert.Contains("/js/pet-media.js?v=",html);
        Assert.DoesNotContain("data-pet-tab",html);Assert.DoesNotContain("✦",html);Assert.Contains("tel:0900000001",html);Assert.Contains("Lưu lựa chọn liên hệ",html);
        Assert.Contains("__RequestVerificationToken",html);Assert.Contains("name=\"OwnerVersion\"",html);Assert.Contains("name=\"Version\"",html);Assert.Contains("Những trang đầu đang chờ",html);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }
    [Theory]
    [InlineData("?albumPage=0")][InlineData("?albumPage=1001")][InlineData("?albumPage=no")][InlineData("?albumPage=1&albumPage=2")][InlineData("?CustomerId=forged")]
    public async Task StorybookRejectsForgedAndUnboundedAlbumRequests(string query)
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();using var response=await b.Send(HttpMethod.Get,"/Customer/Pets/"+PetComponentService.PetId+query);Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
    }
    [Theory]
    [InlineData("STAFF")][InlineData("ADMIN")]
    public async Task MediaRemainsCustomerOwnedDespiteOtherAuthenticatedRoles(string role)
    {
        await using var f=new PetComponentFixture(role);using var b=f.Host.Browser();await b.Login();using var response=await b.Send(HttpMethod.Get,$"/Customer/Pets/{PetComponentService.PetId}/Photos/{Guid.NewGuid()}?size=full");
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("/Account/AccessDenied",response.Headers.Location!.OriginalString);
        using var denied=await b.Send(HttpMethod.Get,response.Headers.Location.PathAndQuery);Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);Assert.DoesNotContain("image/jpeg",denied.Content.Headers.ContentType?.ToString()??"");
    }
    [Fact]
    public async Task MediaPostsRequireAntiforgeryAndRejectOwnerAndAssetOverposting()
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();var path="/Customer/Pets/"+PetComponentService.PetId;
        using var missing=await b.Send(HttpMethod.Post,path+"/Avatar",new(){["Version"]="forged"});Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);
        using var page=await b.Send(HttpMethod.Get,path);var html=await page.Content.ReadAsStringAsync();var token=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        foreach(var field in new[]{"CustomerId","PetId","StorageObjectKey","UploadedByUserId","LifecycleStatus","Role"})
        {using var rejected=await b.Send(HttpMethod.Post,path+"/Avatar",new(){["Version"]="forged",["__RequestVerificationToken"]=token,[field]="forged"});Assert.Equal(HttpStatusCode.BadRequest,rejected.StatusCode);}
    }
}
