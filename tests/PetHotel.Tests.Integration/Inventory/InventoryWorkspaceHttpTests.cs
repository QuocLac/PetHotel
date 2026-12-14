using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Inventory;

// Only the independent denial-audit sink is doubled; there is no in-memory SQL provider.
internal sealed class WorkspaceDenialAuditDouble:SaveChangesInterceptor
{
    public List<(string? Role,string? Target)> Events{get;}=[];
    public int Captured=>Events.Count;
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
    {
        var entries=eventData.Context!.ChangeTracker.Entries().Where(x=>x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        if(entries.Length!=1||entries[0].State!=EntityState.Added||entries[0].Entity is not AuditLog{ActionCode:"AUTHZ_ADMIN_ACCESS_DENIED"})throw new InvalidOperationException("Only the denial-audit success sink may be doubled by this host.");
        var audit=(AuditLog)entries[0].Entity;Events.Add((audit.ActorRoleSnapshot,audit.EntityId));return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
    }
}

// HTTP contract/presentation evidence only. This host cannot establish SQL persistence or browser usability.
internal sealed class WorkspaceCatalogStub(InventoryHttpStub inventory):IPublicRoomCatalogReader,ICatalogMediaService
{
    public List<CatalogPhoto> Photos{get;}=[];
    public IReadOnlyList<string> Findings{get;set;}=["Chưa có ảnh công khai đã xác nhận nguồn và quyền sử dụng."];
    private PublicRoomType PublicType(TypeData type)=>new(type.Id,type.Value.Name,type.Value.Slug,type.Value.ShortSummary,type.Value.Description,type.Value.SuitabilityNote,new(type.Id,type.Value.TargetSpecies,type.Value.MinWeightKg,type.Value.MaxWeightKg,type.Value.MaxSlotsPerRoom,type.Value.MaxCombinedWeightKg,type.Value.MaxHeightCm,type.Value.AreaSqm,type.Value.LengthCm,type.Value.WidthCm,type.Value.HeightCm,type.Version),[],Photos.Select(p=>p with{Source=CatalogSource.KindLabel(p.Source)}).ToArray());
    public Task<PublicCatalogPage> List(string? species=null,int page=1,int size=20,CancellationToken ct=default)=>Task.FromResult(new PublicCatalogPage([],0,page,size,species));
    public Task<PublicRoomDetail?> Detail(string slug,DateOnly? date=null,CancellationToken ct=default)=>Task.FromResult<PublicRoomDetail?>(null);
    public Task<PublicRoomDetail?> ById(Guid id,DateOnly? date=null,CancellationToken ct=default)=>Task.FromResult<PublicRoomDetail?>(null);
    public async Task<PublicRoomDetail?> Preview(InventoryActor actor,Guid id,DateOnly? date=null,CancellationToken ct=default)
    {var type=await inventory.Type(actor,id,ct);return type is null?null:new(PublicType(type),[],[],date??new DateOnly(2026,11,9),[],true,Findings);}
    public Task<RoomTypeConstraints?> Constraints(Guid id,CancellationToken ct=default)=>Task.FromResult<RoomTypeConstraints?>(null);
    async Task<CatalogMediaPage?> ICatalogMediaService.List(InventoryActor actor,Guid typeId,CancellationToken ct)
    {var type=await inventory.Type(actor,typeId,ct);return type is null?null:new(type,Photos);}
    public Task<CatalogImageResult> Image(Guid photoId,bool thumb,InventoryActor? actor=null,Guid? typeId=null,CancellationToken ct=default)=>Task.FromResult(new CatalogImageResult(404));
    public Task<InventoryResult> Upload(InventoryActor actor,Guid typeId,IReadOnlyList<PetPhotoUpload> files,string source,string? caption,bool rights,string intent,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(303,Id:typeId));
    public Task<InventoryResult> Change(InventoryActor actor,Guid typeId,Guid photoId,string action,string? source,string? caption,bool rights,int order,string intent,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(303,Id:typeId));
}

internal sealed class WorkspacePricingStub(InventoryHttpStub inventory):IPricingAdminService
{
    public RateInput? SavedRate;public IReadOnlyList<RateInput>? Replacement;public int Writes;public DateOnly? LastDate;
    public async Task<PricingPage?> Rates(InventoryActor actor,Guid typeId,DateOnly? date=null,CancellationToken ct=default)
    {LastDate=date;var type=await inventory.Type(actor,typeId,ct);return type is null?null:new(type,[],[],date??new DateOnly(2026,11,9));}
    public Task<IReadOnlyList<SurchargeRow>> Surcharges(InventoryActor actor,CancellationToken ct=default)=>Task.FromResult<IReadOnlyList<SurchargeRow>>([]);
    public Task<InventoryResult> Add(InventoryActor actor,Guid typeId,RateInput row,DateOnly from,DateOnly? to,string intent,CancellationToken ct=default)
    {Writes++;SavedRate=row;return Task.FromResult(new InventoryResult(PricingRules.ValidRate(row,inventory.T.Value.MinWeightKg,inventory.T.Value.MaxWeightKg)?303:422,Id:typeId));}
    public Task<InventoryResult> Replace(InventoryActor actor,Guid typeId,IReadOnlyList<RateInput> rows,DateOnly from,DateOnly? to,string reason,string intent,CancellationToken ct=default)
    {Writes++;Replacement=rows;return Task.FromResult(new InventoryResult(303,Id:typeId));}
    public Task<InventoryResult> Retire(InventoryActor actor,Guid typeId,Guid tierId,string reason,string intent,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(303,Id:typeId));
    public Task<InventoryResult> Surcharge(InventoryActor actor,Guid? id,SurchargeInput input,string action,string reason,string intent,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(303,Id:id));
}

public sealed class InventoryWorkspaceHttpTests
{
    private static AuthHost Host(InventoryHttpStub inventory,WorkspaceCatalogStub? media=null,WorkspacePricingStub? pricing=null,WorkspaceDenialAuditDouble? denial=null)
    {
        media??=new(inventory);pricing??=new(inventory);denial??=new();
        return new(s=>{s.Replace(ServiceDescriptor.Scoped<IAdminService>(_=>new AdminReadStub()));s.Replace(ServiceDescriptor.Scoped<IInventoryAdminService>(_=>inventory));s.Replace(ServiceDescriptor.Scoped<IInventoryOperationsReader>(_=>inventory));s.Replace(ServiceDescriptor.Scoped<IPublicRoomCatalogReader>(_=>media));s.Replace(ServiceDescriptor.Scoped<ICatalogMediaService>(_=>media));s.Replace(ServiceDescriptor.Scoped<IPricingAdminService>(_=>pricing));s.AddDbContext<AppDbContext>(o=>o.AddInterceptors(denial));});
    }
    private static string[] Anchors(string html)=>Regex.Matches(html,"<a\\b[^>]*>",RegexOptions.IgnoreCase).Select(x=>WebUtility.HtmlDecode(x.Value)).ToArray();
    private static bool CurrentLink(string html,string href)=>Anchors(html).Any(x=>x.Contains("href=\""+href+"\"",StringComparison.Ordinal)&&x.Contains("aria-current=\"page\"",StringComparison.Ordinal));
    private static Dictionary<string,string> RateForm(string html)=>new(){["Intent"]=InventoryHttpTests.Value(html,"Intent"),["__RequestVerificationToken"]=InventoryHttpTests.Value(html,"__RequestVerificationToken"),["Name"]="Giá lưu trú một bé",["Min"]="0",["Max"]="10",["Base"]="450000",["Shared"]="",["From"]="2026-11-09",["Rows"]="1",["FormAction"]="Save"};

    [Fact]
    public async Task TypeHubIsReadFirstWithFiveNativeContextDestinationsAndSeparateEditor()
    {
        var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains(service.T.Value.Name,html);
        foreach(var link in new[]{$"/Admin/Inventory/Types/{service.TypeId}/Edit",$"/Admin/Inventory/Rooms?typeId={service.TypeId}",$"/Admin/Inventory/Types/{service.TypeId}/Photos",$"/Admin/Pricing?typeId={service.TypeId}",$"/Admin/Inventory/Types/{service.TypeId}/Publication"})Assert.Contains(link,html);
        Assert.DoesNotContain($"action=\"/Admin/Inventory/Types/{service.TypeId}\"",html);
        Assert.DoesNotContain("role=\"tablist\"",html);
        Assert.True(CurrentLink(html,$"/Admin/Inventory/Types/{service.TypeId}"),"Type overview must identify its current native navigation link.");
        using var editor=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}/Edit");Assert.Equal(HttpStatusCode.OK,editor.StatusCode);var form=await editor.Content.ReadAsStringAsync();Assert.Contains($"action=\"/Admin/Inventory/Types/{service.TypeId}\"",form);Assert.NotEmpty(InventoryHttpTests.Value(form,"Intent"));
    }

    [Fact]
    public async Task TypeListForwardsAllFiltersToOneBoundedServerPage()
    {
        var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,"/Admin/Inventory/Types?q=Ph%C3%B2ng&species=DOG&publication=UNPUBLISHED&includeRetired=true&page=2&size=10");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Equal(new TypeWorkspaceQuery("Phòng","DOG","UNPUBLISHED",true,2,10),service.LastTypeQuery);
        Assert.Contains("name=\"q\"",await response.Content.ReadAsStringAsync());Assert.Null(service.SavedType);
    }

    [Fact]
    public async Task RoomRosterFindsUnitWhoseTypeIsBeyondTheFirstTypePage()
    {
        var service=new InventoryHttpStub();for(var i=0;i<51;i++)service.ExtraTypes.Add(service.T with{Id=Guid.NewGuid(),Value=service.T.Value with{Code=$"ROOMTYPE-{i:D2}",Name=$"Loại phòng {i:D2}",DisplayOrder=i+1}});
        var last=service.ExtraTypes[^1];service.ExtraRooms.Add(service.R with{Id=Guid.NewGuid(),TypeId=last.Id,TypeName=last.Value.Name,Code="ROOM-LATE",Status="CLEANING"});
        await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,"/Admin/Inventory/Rooms?q=ROOM-LATE&status=CLEANING&species=DOG&page=1&size=10");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains("ROOM-LATE",html);Assert.Contains(last.Value.Name,html);Assert.Equal("ROOM-LATE",service.LastRoomQuery!.Search);Assert.Equal("CLEANING",service.LastRoomQuery.Status);Assert.Null(service.SavedRoom);
    }

    [Fact]
    public async Task MaintenanceQueuePreservesDateTypeStateAndHistoryFilters()
    {
        var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Maintenance?q=ROOM&typeId={service.TypeId}&status=COMPLETED&from=2026-11-09&to=2026-11-12&history=true&page=2&size=10");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Equal(new MaintenanceWorkspaceQuery("ROOM",service.TypeId,"COMPLETED",new(2026,11,9),new(2026,11,12),true,2,10),service.LastMaintenanceQuery);
    }

    [Theory]
    [InlineData("/Admin/Inventory/Types?q=a&q=b")]
    [InlineData("/Admin/Inventory/Types?species=BIRD")]
    [InlineData("/Admin/Inventory/Types?publication=VISIBLE")]
    [InlineData("/Admin/Inventory/Types?page=0")]
    [InlineData("/Admin/Inventory/Types?size=51")]
    [InlineData("/Admin/Inventory/Types?ownerId=forged")]
    [InlineData("/Admin/Inventory/Rooms?status=VACANT")]
    [InlineData("/Admin/Inventory/Rooms?typeId=not-a-guid")]
    [InlineData("/Admin/Inventory/Rooms?returnUrl=https%3A%2F%2Fexample.invalid")]
    [InlineData("/Admin/Inventory/Maintenance?from=2026-11-12&to=2026-11-09")]
    [InlineData("/Admin/Inventory/Maintenance?status=READY")]
    [InlineData("/Admin/Inventory/Maintenance?history=true&history=false")]
    public async Task WorkspaceQueriesRejectMalformedDuplicatesAndProtectedParameters(string path)
    {
        var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();using var response=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Null(service.SavedRoom);Assert.Null(service.SavedType);
    }

    [Fact]
    public async Task WorkspaceSearchRejectsOverlongAndControlCharactersWithoutReturningRows()
    {
        var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        foreach(var query in new[]{new string('x',151),"Phòng\nA"}){using var response=await browser.Send(HttpMethod.Get,"/Admin/Inventory/Types?q="+Uri.EscapeDataString(query));Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.DoesNotContain("G01-HTTP",await response.Content.ReadAsStringAsync());}
    }

    [Fact]
    public async Task WorkspaceBackendOutageIsServiceUnavailableRatherThanAnEmptySuccess()
    {
        var service=new InventoryHttpStub{Down=true};await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        foreach(var path in new[]{"/Admin/Inventory","/Admin/Inventory/Types","/Admin/Inventory/Rooms","/Admin/Inventory/Maintenance",$"/Admin/Inventory/Types/{service.TypeId}",$"/Admin/Inventory/Types/{service.TypeId}/Edit"}){using var response=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);}
    }

    [Theory]
    [InlineData("CUSTOMER")]
    [InlineData("STAFF")]
    public async Task NonAdminCannotReadNewManagementWorkspaces(string role)
    {
        var service=new InventoryHttpStub();var denial=new WorkspaceDenialAuditDouble();await using var host=Host(service,denial:denial);host.Accounts.User=host.Accounts.User with{Role=role};using var browser=host.Browser();await browser.Login();
        foreach(var path in new[]{"/Admin/Inventory/Types","/Admin/Inventory/Rooms","/Admin/Inventory/Maintenance",$"/Admin/Inventory/Types/{service.TypeId}",$"/Admin/Inventory/Types/{service.TypeId}/Edit",$"/Admin/Inventory/Types/{service.TypeId}/Publication"}){using var response=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Forbidden,response.StatusCode);}
        Assert.Equal(0,service.ReadCalls);
        Assert.Equal(6,denial.Captured);
        Assert.All(denial.Events,e=>{Assert.Equal(role,e.Role);Assert.Equal("/Admin",e.Target);});
    }

    [Fact]
    public async Task AnonymousAndRevokedSessionsChallengeWithoutRenderingWorkspaceData()
    {
        var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();
        foreach(var path in new[]{"/Admin/Inventory/Types","/Admin/Inventory/Rooms","/Admin/Inventory/Maintenance"}){using var response=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("/Account/Login",response.Headers.Location!.OriginalString);}
        await browser.Login();host.Accounts.Valid=false;using var revoked=await browser.Send(HttpMethod.Get,"/Admin/Inventory/Types");Assert.Equal(HttpStatusCode.Redirect,revoked.StatusCode);Assert.DoesNotContain("Phòng tiếng Việt",WebUtility.HtmlDecode(await revoked.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task PublicationChecklistLinksToExistingFixTasksWithoutMakingPriceMandatory()
    {
        var service=new InventoryHttpStub();var catalog=new WorkspaceCatalogStub(service);await using var host=Host(service,catalog);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}/Publication");Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(catalog.Findings[0],html);Assert.Contains($"/Admin/Inventory/Types/{service.TypeId}/Photos",html);Assert.Contains($"/Admin/Pricing?typeId={service.TypeId}",html);Assert.DoesNotContain("name=\"RequirePrice\"",html);Assert.DoesNotContain("name=\"IgnoreReadiness\"",html);
    }

    [Fact]
    public async Task GalleryHasOneSelectedInspectorAndNativeSelectionWithoutForeignPhotoAccess()
    {
        var service=new InventoryHttpStub();var catalog=new WorkspaceCatalogStub(service);for(var i=0;i<6;i++)catalog.Photos.Add(new(Guid.NewGuid(),$"Góc nghỉ {i}","ILLUSTRATION",i==0,i));
        await using var host=Host(service,catalog);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}/Photos?photoId={catalog.Photos[4].Id}");Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains("Góc nghỉ 4",html);
        var photoForms=Regex.Matches(html,"<form\\b[^>]*>",RegexOptions.IgnoreCase).Select(x=>WebUtility.HtmlDecode(x.Value)).Count(x=>x.Contains($"/Types/{service.TypeId}/Photos",StringComparison.Ordinal));Assert.InRange(photoForms,1,5);Assert.Contains("photoId="+catalog.Photos[0].Id,html);
        using var foreign=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}/Photos?photoId={Guid.NewGuid()}");Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);
    }

    [Theory]
    [InlineData(409,false)]
    [InlineData(503,false)]
    [InlineData(503,true)]
    public async Task FailedSaveKeepsDraftAndOriginalIntentForExplicitRecovery(int status,bool unknown)
    {
        var service=new InventoryHttpStub{Result=status,CommitUnknown=unknown};await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();using var page=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}/Edit");Assert.Equal(HttpStatusCode.OK,page.StatusCode);
        var form=InventoryHttpTests.TypeForm(await page.Content.ReadAsStringAsync());form["Name"]="Bản nhập cần giữ nguyên";var intent=form["Intent"];using var response=await browser.Send(HttpMethod.Post,$"/Admin/Inventory/Types/{service.TypeId}",form);Assert.Equal((HttpStatusCode)status,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Equal(intent,InventoryHttpTests.Value(html,"Intent"));Assert.Contains("Bản nhập cần giữ nguyên",WebUtility.HtmlDecode(html));Assert.DoesNotContain("CommitUnknown",html);Assert.DoesNotContain("OperationId",html);Assert.Contains($"/Admin/Inventory/Types/{service.TypeId}",html);if(status==503)Assert.Equal("5",response.Headers.RetryAfter!.ToString());
    }

    [Fact]
    public async Task SemanticErrorsHaveFieldLinksAndRetainPostedValues()
    {
        var service=new InventoryHttpStub{Result=422,FieldErrors=new Dictionary<string,string>{{"AreaSqm","Diện tích phải lớn hơn không."}}};await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();using var page=await browser.Send(HttpMethod.Get,"/Admin/Inventory/Types/New");var form=InventoryHttpTests.TypeForm(await page.Content.ReadAsStringAsync());form["AreaSqm"]="0";using var response=await browser.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",form);Assert.Equal(HttpStatusCode.UnprocessableEntity,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains("Diện tích phải lớn hơn không.",html);Assert.Contains("href=\"#AreaSqm\"",html);Assert.Equal("0",InventoryHttpTests.Value(html,"AreaSqm"));Assert.Equal(form["Intent"],InventoryHttpTests.Value(html,"Intent"));
    }

    [Theory]
    [InlineData("Khoảng bảo trì trùng phân phòng, phiếu khác hoặc còn lượt lưu trú mở.")]
    [InlineData("Dữ liệu đã thay đổi. Hãy tải lại trước khi lưu.")]
    [InlineData("Tên đã được dùng: <script>alert('x')</script>")]
    public async Task BusinessConflictExplainsTheActualReasonWithoutDiscardingTheDraftOrRenderingMarkup(string reason)
    {
        var service=new InventoryHttpStub{Result=409,ResultMessage=reason};await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();
        using var page=await browser.Send(HttpMethod.Get,$"/Admin/Inventory/Types/{service.TypeId}/Edit");var form=InventoryHttpTests.TypeForm(await page.Content.ReadAsStringAsync());form["Name"]="Bản nhập cần đối chiếu";
        using var response=await browser.Send(HttpMethod.Post,$"/Admin/Inventory/Types/{service.TypeId}",form);Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);var html=await response.Content.ReadAsStringAsync();var text=WebUtility.HtmlDecode(html);
        Assert.Contains(reason,text);Assert.Contains("Chưa thể lưu thay đổi",text);Assert.Contains("Bản nhập cần đối chiếu",text);Assert.Equal(form["Intent"],InventoryHttpTests.Value(html,"Intent"));Assert.DoesNotContain("<script>alert",html);
    }

    [Theory]
    [InlineData("TYPE_MAX","2",20.01)]
    [InlineData("BELOW","10",10)]
    public async Task PricingUpperBoundAdapterMapsOnlyTypeMaximumToInclusiveSentinel(string kind,string supplied,double expected)
    {
        var service=new InventoryHttpStub();var pricing=new WorkspacePricingStub(service);await using var host=Host(service,pricing:pricing);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();var path=$"/Admin/Pricing/Types/{service.TypeId}/Tiers/New";using var page=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,page.StatusCode);var form=RateForm(await page.Content.ReadAsStringAsync());form["UpperBoundKind"]=kind;form["Max"]=supplied;using var response=await browser.Send(HttpMethod.Post,path,form);Assert.Equal(HttpStatusCode.SeeOther,response.StatusCode);Assert.Equal((decimal)expected,pricing.SavedRate!.Max);Assert.Null(pricing.SavedRate.Shared);
    }

    [Fact]
    public async Task PricingRejectsUnknownUpperBoundAndFractionalMoneyBeforeDispatch()
    {
        var service=new InventoryHttpStub();var pricing=new WorkspacePricingStub(service);await using var host=Host(service,pricing:pricing);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();var path=$"/Admin/Pricing/Types/{service.TypeId}/Tiers/New";
        foreach(var pair in new[]{("UpperBoundKind","UNKNOWN"),("Base","1e3"),("Base","100.50")}){using var page=await browser.Send(HttpMethod.Get,path);var form=RateForm(await page.Content.ReadAsStringAsync());form["UpperBoundKind"]="TYPE_MAX";form[pair.Item1]=pair.Item2;using var response=await browser.Send(HttpMethod.Post,path,form);Assert.Equal(HttpStatusCode.UnprocessableEntity,response.StatusCode);Assert.Null(pricing.SavedRate);}
        Assert.Equal(0,pricing.Writes);
    }

    [Fact]
    public async Task PricingSharedZeroRemainsExplicitZeroRatherThanMissingConfiguration()
    {
        var service=new InventoryHttpStub();var pricing=new WorkspacePricingStub(service);await using var host=Host(service,pricing:pricing);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();var path=$"/Admin/Pricing/Types/{service.TypeId}/Tiers/New";using var page=await browser.Send(HttpMethod.Get,path);var form=RateForm(await page.Content.ReadAsStringAsync());form["UpperBoundKind"]="TYPE_MAX";form["Shared"]="0";form["ConfirmZero"]="true";form["Reason"]="Miễn phí bé ở cùng theo chính sách minh họa";using var response=await browser.Send(HttpMethod.Post,path,form);Assert.Equal(HttpStatusCode.SeeOther,response.StatusCode);Assert.Equal(0m,pricing.SavedRate!.Shared);Assert.True(pricing.SavedRate.ConfirmZero);
    }

    [Fact]
    public async Task ReplacementRowsCanBeAddedAndRemovedWithoutJavascriptOrAWrite()
    {
        var service=new InventoryHttpStub();var pricing=new WorkspacePricingStub(service);await using var host=Host(service,pricing:pricing);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();var path=$"/Admin/Pricing/Types/{service.TypeId}/Tiers/Replace";using var page=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=await page.Content.ReadAsStringAsync();var form=new Dictionary<string,string>{["Intent"]=InventoryHttpTests.Value(html,"Intent"),["__RequestVerificationToken"]=InventoryHttpTests.Value(html,"__RequestVerificationToken"),["Rows"]="1",["Rows[0].Name"]="Mức nhập chưa lưu",["Rows[0].Min"]="0",["Rows[0].Max"]="10",["Rows[0].UpperBoundKind"]="BELOW",["Rows[0].Base"]="450000",["Rows[0].Shared"]="",["From"]="2026-11-09",["FormAction"]="AddRow"};
        using var added=await browser.Send(HttpMethod.Post,path,form);Assert.Equal(HttpStatusCode.OK,added.StatusCode);html=await added.Content.ReadAsStringAsync();Assert.Equal("2",InventoryHttpTests.Value(html,"Rows"));Assert.Equal(form["Intent"],InventoryHttpTests.Value(html,"Intent"));Assert.Equal("Mức nhập chưa lưu",InventoryHttpTests.Value(html,"Rows[0].Name"));Assert.Contains("name=\"Rows[1].Min\"",html);Assert.Equal(0,pricing.Writes);
        form["Rows"]="2";form["FormAction"]="RemoveRow";using var removed=await browser.Send(HttpMethod.Post,path,form);Assert.Equal(HttpStatusCode.OK,removed.StatusCode);html=await removed.Content.ReadAsStringAsync();Assert.Equal("1",InventoryHttpTests.Value(html,"Rows"));Assert.Equal(form["Intent"],InventoryHttpTests.Value(html,"Intent"));Assert.Equal("Mức nhập chưa lưu",InventoryHttpTests.Value(html,"Rows[0].Name"));Assert.DoesNotContain("name=\"Rows[1].Min\"",html);Assert.Equal(0,pricing.Writes);
    }

    [Fact]
    public async Task ReplacementAdapterKeepsPartialBandAndMapsOnlyFinalTypeMaximum()
    {
        var service=new InventoryHttpStub();var pricing=new WorkspacePricingStub(service);await using var host=Host(service,pricing:pricing);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var browser=host.Browser();await browser.Login();var path=$"/Admin/Pricing/Types/{service.TypeId}/Tiers/Replace";using var page=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=await page.Content.ReadAsStringAsync();var form=new Dictionary<string,string>{["Intent"]=InventoryHttpTests.Value(html,"Intent"),["__RequestVerificationToken"]=InventoryHttpTests.Value(html,"__RequestVerificationToken"),["Rows"]="2",["From"]="2026-11-09",["Reason"]="Điều chỉnh bảng giá minh họa cho giai đoạn mới",["FormAction"]="Save"};
        for(var i=0;i<2;i++){form[$"Rows[{i}].Name"]="Khoảng "+i;form[$"Rows[{i}].Min"]=i==0?"0":"10";form[$"Rows[{i}].Max"]=i==0?"10":"2";form[$"Rows[{i}].UpperBoundKind"]=i==0?"BELOW":"TYPE_MAX";form[$"Rows[{i}].Base"]="450000";form[$"Rows[{i}].Shared"]="";}
        using var response=await browser.Send(HttpMethod.Post,path,form);Assert.Equal(HttpStatusCode.SeeOther,response.StatusCode);Assert.NotNull(pricing.Replacement);Assert.Equal(2,pricing.Replacement.Count);Assert.Equal(10,pricing.Replacement[0].Max);Assert.Equal(20.01m,pricing.Replacement[1].Max);Assert.All(pricing.Replacement,r=>Assert.Null(r.Shared));
    }
}
