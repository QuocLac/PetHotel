using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Tests.Integration.Auth;
namespace PetHotel.Tests.Integration.Inventory;

internal sealed class CatalogHttpStub:IPublicRoomCatalogReader
{
    public bool Down,Empty;public int LastPage,LastSize;public Guid Id{get;}=Guid.NewGuid();
    public PublicRoomType T=>new(Id,"Chốn nghỉ của Mây","chon-nghi-cua-may","Một khoảng nghỉ yên tĩnh.","Tiếng Việt đầy đủ dấu, không bị cắt chữ.","Nhân viên kiểm tra sự phù hợp từng bé.",new(Id,"DOG",0,20,3,null,null,2,200,100,180,"v"),["Không khí dễ chịu"],[new(Guid.Parse("12345678-1234-1234-1234-123456789012"),"Ảnh mô phỏng không gian","Ảnh tham khảo",true,0)]);
    public Task<PublicCatalogPage> List(string? species=null,int page=1,int size=20,CancellationToken ct=default)
    {if(Down)throw new TimeoutException();if(!InventoryRules.Paging(page,size)||species is not(null or "DOG" or "CAT"))throw new ArgumentException();LastPage=page;LastSize=size;return Task.FromResult(new PublicCatalogPage(Empty?[]:[T],Empty?0:1,page,size,species));}
    public Task<PublicRoomDetail?> Detail(string slug,DateOnly? date=null,CancellationToken ct=default)
    {if(Down)throw new TimeoutException();var day=date??new DateOnly(2026,11,9);return Task.FromResult<PublicRoomDetail?>(slug!=T.Slug||Empty?null:new(T,[],[new(0,20.01m,day,null,"NO_RATE")],day,[]));}
    public Task<PublicRoomDetail?> Preview(InventoryActor actor,Guid id,DateOnly? date=null,CancellationToken ct=default)=>Detail(T.Slug,date,ct);
    public Task<PublicRoomDetail?> ById(Guid id,DateOnly? date=null,CancellationToken ct=default)=>Detail(id==Id?T.Slug:"missing",date,ct);
    public Task<RoomTypeConstraints?> Constraints(Guid id,CancellationToken ct=default)=>Task.FromResult<RoomTypeConstraints?>(id==Id?T.Constraints:null);
}
public sealed class CatalogPricingHttpTests
{
    private static AuthHost Host(CatalogHttpStub stub)=>new(s=>s.Replace(ServiceDescriptor.Scoped<IPublicRoomCatalogReader>(_=>stub)));
    [Fact]
    public async Task PublicCatalogAndDetailUseDisclosedImagesSpecificationsAndTruthfulNoPrice()
    {
        var stub = new CatalogHttpStub();
        await using var host = Host(stub);
        using var browser = host.Browser();
        using var page = await browser.Send(HttpMethod.Get, "/Rooms");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var catalog = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
        Assert.Contains("Chốn nghỉ của Mây", catalog);
        Assert.Contains("Ảnh tham khảo", catalog);
        Assert.Contains("data-room-fallback=\"/images/mypet/mypet-photo-dog-companion.jpg\"", catalog);
        Assert.Contains("/css/mypet/room-catalog.css", catalog);
        Assert.DoesNotContain("data-pet-mascot", catalog);

        using var detail = await browser.Send(HttpMethod.Get, "/Rooms/" + stub.T.Slug);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var html = WebUtility.HtmlDecode(await detail.Content.ReadAsStringAsync());
        Assert.Contains("Ảnh tham khảo", html);
        Assert.Contains("data-room-fallback=\"/images/mypet/mypet-photo-dog-companion.jpg\"", html);
        Assert.Contains("Chưa công bố giá", html);
        Assert.Contains("Diện tích sàn", html);
        Assert.DoesNotContain("StorageObjectKey", html);
        Assert.DoesNotContain("RoomCode", html);
        Assert.DoesNotContain("Đặt ngay", html);
    }
    [Fact]public async Task PublicPricingUsesArrivalReferenceAndNeverShowsMissingRateAsFree()
    {var stub=new CatalogHttpStub();await using var h=Host(stub);using var b=h.Browser();using var r=await b.Send(HttpMethod.Get,"/Pricing?typeId="+stub.Id+"&arrivalDate=2026-12-01");Assert.Equal(HttpStatusCode.OK,r.StatusCode);var html=WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());Assert.Contains("01/12/2026",html);Assert.Contains("Chưa công bố giá",html);Assert.DoesNotContain("0 ₫",html);Assert.Contains("chưa phải xác nhận đặt phòng",html);}
    [Fact]public async Task EmptyCatalogAndPriceRemainUsableWhileOutageIs503()
    {var stub=new CatalogHttpStub{Empty=true};await using var h=Host(stub);using var b=h.Browser();foreach(var path in new[]{"/Rooms","/Pricing"}){using var r=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.DoesNotContain("<table",await r.Content.ReadAsStringAsync());}stub.Down=true;foreach(var path in new[]{"/Rooms","/Pricing","/Rooms/"+stub.T.Slug}){using var r=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.ServiceUnavailable,r.StatusCode);}}
    [Theory][InlineData("/Rooms?page=0")][InlineData("/Rooms?size=51")][InlineData("/Rooms?species=BIRD")][InlineData("/Rooms?page=1&page=2")][InlineData("/Rooms?ownerId=forged")][InlineData("/Pricing?arrivalDate=bad")][InlineData("/Rooms/chon-nghi-cua-may?photo=invalid")]
    public async Task PublicFiltersRejectMalformedDuplicateAndProtectedParameters(string path)
    {await using var h=Host(new());using var b=h.Browser();using var r=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);}
    [Fact]public async Task ForeignGallerySelectionUnpublishedSlugAndInvalidImageVariantAre404()
    {await using var h=Host(new());using var b=h.Browser();foreach(var path in new[]{"/Rooms/unpublished","/Rooms/chon-nghi-cua-may?photo="+Guid.NewGuid(),"/RoomPhotos/"+Guid.NewGuid()+"/original"}){using var r=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.NotFound,r.StatusCode);}}
    [Fact]public async Task PublicPagingIsForwardedToReaderAndAuthenticatedCatalogRetainsWorkspaceShell()
    {var stub=new CatalogHttpStub();await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="CUSTOMER"};using var b=h.Browser();await b.Login();using var r=await b.Send(HttpMethod.Get,"/Rooms?page=2&size=50");Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal(2,stub.LastPage);Assert.Equal(50,stub.LastSize);Assert.Contains("data-workspace=\"true\"",await r.Content.ReadAsStringAsync());Assert.Contains("workspace-sidebar",await r.Content.ReadAsStringAsync());}
}
