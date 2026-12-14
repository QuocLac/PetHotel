using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;
namespace PetHotel.Tests.Integration.Inventory;

// Controller/Razor double only. Real SQL has its own explicit suite and opt-in.
internal sealed class InventoryHttpStub:IInventoryAdminService,IInventoryOperationsReader
{
    public Guid TypeId{get;}=Guid.NewGuid();public Guid RoomId{get;}=Guid.NewGuid();public TypeInput? SavedType;public RoomInput? SavedRoom;public string? ReceivedIntent;public bool Down;public int Result=303;
    public TypeData T=>new(TypeId,new("G01-HTTP","Phòng tiếng Việt","phong-tieng-viet","Không gian thử nghiệm","Mô tả có dấu tiếng Việt.","DOG",0,20,null,null,2,200,100,180,3,null,0),true,false,"root-version");
    public RoomData R=>new(RoomId,TypeId,T.Value.Name,"G01-ROOM","KHU A",1,"OUT_OF_SERVICE",true,"room-version","Nội bộ",[]);
    public List<TypeData> ExtraTypes{get;}=[];
    public List<RoomData> ExtraRooms{get;}=[];
    public List<AmenityData> AmenityRows{get;}=[];
    public Dictionary<Guid,string?> LinkedAmenities{get;}=[];
    public List<MaintenanceWorkspaceItem> Blocks{get;}=[];
    public TypeWorkspaceQuery? LastTypeQuery;public RoomWorkspaceQuery? LastRoomQuery;public MaintenanceWorkspaceQuery? LastMaintenanceQuery;
    public int ReadCalls;public bool CommitUnknown;public IReadOnlyDictionary<string,string>? FieldErrors;public string ResultMessage="Đã lưu thay đổi.";
    private void ReadGuard(InventoryActor actor){if(Down)throw new TimeoutException();if(actor.Role!="ADMIN")throw new UnauthorizedAccessException();ReadCalls++;}
    private IEnumerable<TypeData> TypeRows=>new[]{T}.Concat(ExtraTypes);
    private IEnumerable<RoomData> RoomRows=>new[]{R}.Concat(ExtraRooms);
    public Task<InventoryOverview> Overview(InventoryActor actor,CancellationToken ct=default)
    {ReadGuard(actor);var rooms=RoomRows.Where(x=>x.Active).ToArray();return Task.FromResult(new InventoryOverview(TypeRows.Count(x=>x.Active),TypeRows.Count(x=>x.Active&&x.Published),rooms.Length,rooms.Count(x=>x.Status=="CLEANING"),rooms.Count(x=>x.Status=="MAINTENANCE"),rooms.Count(x=>x.Status=="OUT_OF_SERVICE"),rooms.Count(x=>string.IsNullOrWhiteSpace(x.Zone)),rooms.Where(x=>x.Status=="CLEANING").Take(5).Select(RoomItem).ToArray(),Blocks.Where(x=>x.RoomActive&&(x.Block.Status is "SCHEDULED" or "IN_PROGRESS")).Take(5).ToArray()));}
    public Task<WorkspacePage<TypeWorkspaceItem>> SearchTypes(InventoryActor actor,TypeWorkspaceQuery query,CancellationToken ct=default)
    {
        ReadGuard(actor);LastTypeQuery=query;var search=InventoryWorkspaceQueries.Search(query.Search);
        if(!InventoryRules.Paging(query.Page,query.Size)||!InventoryWorkspaceQueries.Species(query.Species)||query.Publication is not(null or "PUBLISHED" or "UNPUBLISHED"))throw new ArgumentException();
        var rows=TypeRows.Where(x=>(query.IncludeRetired||x.Active)&&(query.Species is null||x.Value.TargetSpecies==query.Species)&&(query.Publication is null||x.Published==(query.Publication=="PUBLISHED"))&&(search is null||x.Value.Name.Contains(search,StringComparison.OrdinalIgnoreCase)||x.Value.Code.Contains(search,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>x.Value.DisplayOrder).ThenBy(x=>x.Id).ToArray();
        return Task.FromResult(new WorkspacePage<TypeWorkspaceItem>(rows.Skip((query.Page-1)*query.Size).Take(query.Size).Select(x=>new TypeWorkspaceItem(x,RoomRows.Count(r=>r.TypeId==x.Id),RoomRows.Count(r=>r.TypeId==x.Id&&r.Active),0,null)).ToArray(),rows.Length,query.Page,query.Size));
    }
    private RoomWorkspaceItem RoomItem(RoomData row){var type=TypeRows.Single(x=>x.Id==row.TypeId);return new(row,type.Value.TargetSpecies,type.Value.MaxSlotsPerRoom,type.Active);}
    public Task<WorkspacePage<RoomWorkspaceItem>> SearchRooms(InventoryActor actor,RoomWorkspaceQuery query,CancellationToken ct=default)
    {
        ReadGuard(actor);LastRoomQuery=query;var search=InventoryWorkspaceQueries.Search(query.Search);
        if(!InventoryRules.Paging(query.Page,query.Size)||!InventoryWorkspaceQueries.Species(query.Species)||!InventoryWorkspaceQueries.RoomStatus(query.Status)||!InventoryRules.Clean(query.Zone,50)||query.TypeId==Guid.Empty)throw new ArgumentException();
        var rows=RoomRows.Select(RoomItem).Where(x=>(query.IncludeRetired||x.Room.Active)&&(query.TypeId is null||x.Room.TypeId==query.TypeId)&&(query.Species is null||x.Species==query.Species)&&(string.IsNullOrWhiteSpace(query.Zone)||x.Room.Zone==query.Zone.Trim())&&(query.Status is null||x.Room.Status==query.Status)&&(search is null||x.Room.Code.Contains(search,StringComparison.OrdinalIgnoreCase)||x.Room.TypeName.Contains(search,StringComparison.OrdinalIgnoreCase)||x.Room.Zone?.Contains(search,StringComparison.OrdinalIgnoreCase)==true)).OrderBy(x=>x.Room.Code).ThenBy(x=>x.Room.Id).ToArray();
        return Task.FromResult(new WorkspacePage<RoomWorkspaceItem>(rows.Skip((query.Page-1)*query.Size).Take(query.Size).ToArray(),rows.Length,query.Page,query.Size));
    }
    public Task<WorkspacePage<MaintenanceWorkspaceItem>> MaintenanceQueue(InventoryActor actor,MaintenanceWorkspaceQuery query,CancellationToken ct=default)
    {
        ReadGuard(actor);LastMaintenanceQuery=query;var search=InventoryWorkspaceQueries.Search(query.Search);
        if(!InventoryRules.Paging(query.Page,query.Size)||!InventoryWorkspaceQueries.BlockStatus(query.Status)||query.TypeId==Guid.Empty||query.From>query.To)throw new ArgumentException();
        var rows=Blocks.Where(x=>(query.IncludeHistory||x.RoomActive&&(x.Block.Status is "SCHEDULED" or "IN_PROGRESS"))&&(query.TypeId is null||x.TypeId==query.TypeId)&&(query.Status is null||x.Block.Status==query.Status)&&(query.From is null||x.Block.End>query.From)&&(query.To is null||x.Block.Start<=query.To)&&(search is null||x.RoomCode.Contains(search,StringComparison.OrdinalIgnoreCase)||x.TypeName.Contains(search,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>x.Block.Start).ThenBy(x=>x.Block.Id).ToArray();
        return Task.FromResult(new WorkspacePage<MaintenanceWorkspaceItem>(rows.Skip((query.Page-1)*query.Size).Take(query.Size).ToArray(),rows.Length,query.Page,query.Size));
    }
    public Task<TypeAmenityWorkspace?> TypeAmenities(InventoryActor actor,Guid? typeId,int page=1,int size=20,bool includeInactive=false,CancellationToken ct=default)
    {ReadGuard(actor);if(!InventoryRules.Paging(page,size)||typeId==Guid.Empty)throw new ArgumentException();var type=TypeRows.SingleOrDefault(x=>x.Id==typeId);if(typeId is not null&&type is null)return Task.FromResult<TypeAmenityWorkspace?>(null);var rows=AmenityRows.Where(x=>includeInactive||x.Value.IsActive).OrderByDescending(x=>typeId is not null&&LinkedAmenities.ContainsKey(x.Id)).ThenBy(x=>x.Value.Name).ThenBy(x=>x.Id).ToArray();return Task.FromResult<TypeAmenityWorkspace?>(new(type,new(rows.Skip((page-1)*size).Take(size).Select(x=>new AmenityWorkspaceItem(x,typeId is not null&&LinkedAmenities.ContainsKey(x.Id),typeId is null?null:LinkedAmenities.GetValueOrDefault(x.Id))).ToArray(),rows.Length,page,size),typeId is null?0:LinkedAmenities.Count));}
    public Task<InventoryPage> List(InventoryActor actor,int page=1,int size=20,CancellationToken ct=default,Guid? typeId=null,int roomPage=1,bool includeRetired=false)=>Down?throw new TimeoutException():Task.FromResult(new InventoryPage([T],[R],1,page,size));
    public Task<TypeData?> Type(InventoryActor actor,Guid id,CancellationToken ct=default){ReadGuard(actor);return Task.FromResult<TypeData?>(TypeRows.SingleOrDefault(x=>x.Id==id));}
    public Task<RoomData?> Room(InventoryActor actor,Guid id,CancellationToken ct=default){ReadGuard(actor);return Task.FromResult<RoomData?>(RoomRows.SingleOrDefault(x=>x.Id==id));}
    public Task<InventoryForm> Form(InventoryActor actor,string action,Guid root,CancellationToken ct=default,string? expectedVersion=null)=>Task.FromResult(new InventoryForm(JsonSerializer.Serialize(new InventoryIntent(Guid.NewGuid(),actor.Id,action,root,expectedVersion??"test-v",DateTimeOffset.UtcNow.AddHours(2))),expectedVersion??"test-v"));
    public Task<InventoryResult> SaveType(InventoryActor a,Guid? id,TypeInput i,string token,CancellationToken ct=default){SavedType=i;ReceivedIntent=token;return Task.FromResult(new InventoryResult(Result,ResultMessage,Id:id??TypeId,Errors:FieldErrors,CommitUnknown:CommitUnknown));}
    public Task<InventoryResult> SaveRoom(InventoryActor a,Guid? id,RoomInput i,string token,CancellationToken ct=default){SavedRoom=i;return Task.FromResult(new InventoryResult(Result,Id:id??RoomId));}
    public Task<InventoryResult> TypeAction(InventoryActor a,Guid id,string action,string token,string? reason=null,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(Result,Id:id));
    public Task<InventoryResult> RoomAction(InventoryActor a,Guid id,string action,string token,string? reason=null,bool inspected=false,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(Result,Id:id));
    public Task<InventoryResult> Block(InventoryActor a,Guid room,Guid? id,string action,BlockInput? v,string token,bool inspected=false,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(Result,Id:id));
    public Task<IReadOnlyList<AmenityData>> Amenities(InventoryActor a,CancellationToken ct=default)=>Task.FromResult<IReadOnlyList<AmenityData>>([]);
    public Task<InventoryResult> SaveAmenity(InventoryActor a,Guid? id,AmenityInput input,string token,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(Result,Id:id));
    public Task<InventoryResult> LinkAmenity(InventoryActor a,Guid id,Guid amenity,bool linked,string? note,string token,CancellationToken ct=default)=>Task.FromResult(new InventoryResult(Result,Id:id));
    public Task<InventoryPage?> Rooms(InventoryActor a,Guid? id=null,string? zone=null,string? status=null,int page=1,int size=20,CancellationToken ct=default)=>Task.FromResult<InventoryPage?>(a.Role=="STAFF"?new([],[R with{Notes=null,Version=""}],1,page,size):null);
}
public sealed class InventoryHttpTests
{
    internal static AuthHost Host(InventoryHttpStub inventory)=>new(s=>{s.Replace(ServiceDescriptor.Scoped<IAdminService>(_=>new AdminReadStub()));s.Replace(ServiceDescriptor.Scoped<IInventoryAdminService>(_=>inventory));s.Replace(ServiceDescriptor.Scoped<IInventoryOperationsReader>(_=>inventory));});
    internal static Dictionary<string,string> TypeForm(string html)=>new(){["Intent"]=Value(html,"Intent"),["__RequestVerificationToken"]=Value(html,"__RequestVerificationToken"),["Code"]="G01-HTTP",["Name"]="Chốn nghỉ có dấu",["Slug"]="chon-nghi-co-dau",["ShortSummary"]="Thử tiếng Việt",["Description"]="Mô tả thử nghiệm",["TargetSpecies"]="DOG",["MinWeightKg"]="0",["MaxWeightKg"]="20",["AreaSqm"]="2",["MaxSlotsPerRoom"]="3",["DisplayOrder"]="0"};
    internal static string Value(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+Regex.Escape(name)+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    [Fact]public async Task AdminFormProtectsIntentAndAcceptsOnlyTypedWhitelistedFieldsWithPrg()
    {var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Admin/Inventory/Types/New");Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=await page.Content.ReadAsStringAsync();Assert.DoesNotContain("OperationId",html);var form=TypeForm(html);Assert.NotEmpty(form["Intent"]);using var post=await b.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",form);Assert.Equal(HttpStatusCode.SeeOther,post.StatusCode);Assert.Equal("/Admin/Inventory/Types/"+service.TypeId,post.Headers.Location!.OriginalString);Assert.Equal("Chốn nghỉ có dấu",service.SavedType!.Name);Assert.Equal(2,service.SavedType.AreaSqm);Assert.Contains("OperationId",service.ReceivedIntent);}
    [Theory][InlineData("ActorId")][InlineData("IsPublished")][InlineData("RowVersion")][InlineData("StorageObjectKey")]
    public async Task OverpostingIsRejectedBeforeDispatch(string forbidden)
    {var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Admin/Inventory/Types/New");var f=TypeForm(await page.Content.ReadAsStringAsync());f[forbidden]="forged";using var r=await b.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",f);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);Assert.Null(service.SavedType);}
    [Fact]public async Task InvalidCsrfAndTamperedIntentNeverDispatchMutations()
    {var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Admin/Inventory/Types/New");var f=TypeForm(await page.Content.ReadAsStringAsync());var csrf=f["__RequestVerificationToken"];f.Remove("__RequestVerificationToken");using var missing=await b.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",f);Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);f["__RequestVerificationToken"]=csrf;f["Intent"]="tampered";using var bad=await b.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",f);Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);Assert.Null(service.SavedType);}
    [Fact]public async Task DuplicateScalarsAreRejectedAndValidationRetainsUserInput()
    {var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Admin/Inventory/Types/New");var f=TypeForm(await page.Content.ReadAsStringAsync());using var client=host.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false,HandleCookies=false});using var request=new HttpRequestMessage(HttpMethod.Post,"/Admin/Inventory/Types/New"){Content=new FormUrlEncodedContent(f.Append(new("Name","Duplicate")))};request.Headers.TryAddWithoutValidation("Cookie",string.Join("; ",b.Cookies.Select(x=>x.Key+"="+x.Value)));using var duplicate=await client.SendAsync(request);Assert.Equal(HttpStatusCode.BadRequest,duplicate.StatusCode);f["AreaSqm"]="1e3";using var invalid=await b.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",f);Assert.Equal(HttpStatusCode.UnprocessableEntity,invalid.StatusCode);Assert.Contains("value=\"1e3\"",await invalid.Content.ReadAsStringAsync());Assert.Null(service.SavedType);}
    [Fact]public async Task NativeCheckboxPostsOneTrueAndAbsentFalseWithoutHelperDuplicates()
    {var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Admin/Inventory/Amenities");var html=await page.Content.ReadAsStringAsync();Assert.Single(Regex.Matches(html,"name=\"IsActive\""));Assert.DoesNotContain("value=\"false\"",html);}
    [Fact]public async Task StaffReadProjectionAndRouteStylesDoNotExposeInternalNotes()
    {var service=new InventoryHttpStub();await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="STAFF"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Staff/Rooms");Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=await page.Content.ReadAsStringAsync();Assert.Contains("G01-ROOM",html);Assert.DoesNotContain("Nội bộ",WebUtility.HtmlDecode(html));Assert.Contains("/css/admin/inventory.css",html);using var post=await b.Send(HttpMethod.Post,"/Staff/Rooms",[]);Assert.Equal(HttpStatusCode.MethodNotAllowed,post.StatusCode);}
    [Fact]public async Task AdminOutageFallbackUsesG01TargetAndPreservesOriginalUsersFallback()
    {var service=new InventoryHttpStub{Down=true};await using var host=Host(service);host.Accounts.User=host.Accounts.User with{Role="ADMIN"};using var b=host.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Admin/Inventory");Assert.Equal(HttpStatusCode.ServiceUnavailable,page.StatusCode);Assert.Contains("href=\"/Admin/Inventory\"",await page.Content.ReadAsStringAsync());Assert.DoesNotContain("href=\"/Admin/Users\"",await page.Content.ReadAsStringAsync());}
    [Fact]public async Task AnonymousAdminAndStaffRequestsChallengeWithoutRenderingData()
    {await using var host=Host(new());using var b=host.Browser();foreach(var path in new[]{"/Admin/Inventory","/Admin/Pricing","/Staff/Rooms"}){using var page=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Redirect,page.StatusCode);Assert.Contains("/Account/Login",page.Headers.Location!.OriginalString);}}
    [Fact]public async Task OversizedCatalogRequestIs413BeforeParsingOrDispatch()
    {
        var service=new InventoryHttpStub();await using var h=Host(service);h.Accounts.User=h.Accounts.User with{Role="ADMIN"};using var b=h.Browser();await b.Login();using var client=h.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false});using var request=new HttpRequestMessage(HttpMethod.Post,"/Admin/Inventory/Types/New"){Content=new ByteArrayContent(new byte[12582913])};request.Headers.TryAddWithoutValidation("Cookie",string.Join("; ",b.Cookies.Select(x=>x.Key+"="+x.Value)));using var response=await client.SendAsync(request);Assert.Equal(HttpStatusCode.RequestEntityTooLarge,response.StatusCode);Assert.Null(service.SavedType);
    }
}
