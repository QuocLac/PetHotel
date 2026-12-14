using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Web.Areas.Admin.Models.Inventory;
namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"),Authorize(Roles="ADMIN"),AutoValidateAntiforgeryToken,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[Route("Admin/Inventory"),RequestSizeLimit(12582912),RequestFormLimits(ValueCountLimit=160,ValueLengthLimit=4096,MultipartBodyLengthLimit=12582912)]
[InventoryBodyLimit(12582912)]
public sealed class InventoryController(IInventoryAdminService inventory,ICatalogMediaService media,IPublicRoomCatalogReader catalog,IDataProtectionProvider protection,TimeProvider time):InventoryMvcController(protection,inventory)
{
    private const string Root="~/Areas/Admin/Views/Inventory/";
    [HttpGet("")]
    public Task<IActionResult> Index(int page=1,int size=20,Guid? typeId=null,int roomPage=1,bool includeRetired=false)=>Safe(async()=>
    {
        if(!Query("page","size","typeId","roomPage","includeRetired"))return BadRequest();
        if(typeId is {} id)return Redirect("/Admin/Inventory/Rooms?typeId="+id+"&includeRetired="+includeRetired.ToString().ToLowerInvariant());
        return View(Root+"Index.cshtml",new InventoryScreen{Workspace=new(){Overview=await Inventory.Overview(Actor,Ct)}});
    });
    [HttpGet("Types")]
    public Task<IActionResult> Types(string? q,string? species,string? publication,bool includeRetired=false,int page=1,int size=20,string? select=null)=>Safe(async()=>
    {
        if(!Query("q","species","publication","includeRetired","page","size","select")||select is not(null or "room"))return BadRequest();
        var rows=await Inventory.SearchTypes(Actor,new(q,species,publication,includeRetired,page,size),Ct);
        return View(Root+"Types.cshtml",new InventoryScreen{Workspace=new(){Section="types",Types=rows,Search=q,Species=species,PublicationFilter=publication,History=includeRetired,SelectingType=select=="room"}});
    });
    [HttpGet("Rooms")]
    public Task<IActionResult> Rooms(string? q,Guid? typeId,string? species,string? zone,string? status,bool includeRetired=false,int page=1,int size=20,string? origin=null)=>Safe(async()=>
    {
        if(!Query("q","typeId","species","zone","status","includeRetired","page","size","origin")||origin is not(null or "types" or "rooms" or "overview"))return BadRequest();
        var type=typeId is {} id?await Inventory.Type(Actor,id,Ct):null;if(typeId is not null&&type is null)return NotFound();
        return View(Root+"Rooms.cshtml",new InventoryScreen{Type=type,Workspace=new(){Section="rooms",TypeSection="rooms",Search=q,Species=species,Zone=zone,Status=status,History=includeRetired,Origin=origin,Rooms=await Inventory.SearchRooms(Actor,new(q,typeId,species,zone,status,includeRetired,page,size),Ct)}});
    });
    [HttpGet("Maintenance")]
    public Task<IActionResult> MaintenanceQueue(string? q,Guid? typeId,string? status,DateOnly? from,DateOnly? to,bool history=false,int page=1,int size=20)=>Safe(async()=>
    {
        if(!Query("q","typeId","status","from","to","history","page","size"))return BadRequest();
        return View(Root+"Maintenance.cshtml",new InventoryScreen{Workspace=new(){Section="rooms",Search=q,Status=status,History=history,From=from,To=to,Maintenance=await Inventory.MaintenanceQueue(Actor,new(q,typeId,status,from,to,history,page,size),Ct)}});
    });
    [HttpGet("Types/{id:guid}"),HttpGet("Types/{id:guid}/Publication")]
    public Task<IActionResult> TypeWorkspace(Guid id)=>Safe(async()=>
    {
        if(!Query())return BadRequest();var screen=await TypeScreen(id);if(screen is null)return NotFound();
        var preview=await catalog.Preview(Actor,id,ct:Ct);var rooms=await Inventory.SearchRooms(Actor,new(TypeId:id,Size:1,IncludeRetired:true),Ct);
        screen.Workspace=new(){Section="types",TypeSection=Request.Path.Value!.EndsWith("/Publication",StringComparison.Ordinal)?"publication":"overview",Publication=preview,TypeRoomCount=rooms.Total};
        return View(Root+"TypeWorkspace.cshtml",screen);
    });
    private async Task<InventoryScreen?> TypeScreen(Guid? id,InventoryFields? posted=null)
    {
        var type=id is {} key?await Inventory.Type(Actor,key,Ct):null;if(id is not null&&type is null)return null;
        var f=posted??InventoryFields.From(type?.Value??new TypeInput("","","","","","DOG",0,20,null,null,1,null,null,null,1,null,0));
        if(posted is null)f.Intent=await Issue(id is null?"INV_TYPE_CREATED":"INV_TYPE_UPDATED",id??Guid.Empty,type?.Version);
        var screen=new InventoryScreen{Type=type,Form=f};if(posted is null && type is not null)foreach(var action in new[]{"INV_TYPE_PUBLISHED","INV_TYPE_UNPUBLISHED","INV_TYPE_RETIRED"})await Token(screen,action,type.Id,type.Version);return screen;
    }
    [HttpGet("Types/New"),HttpGet("Types/{id:guid}/Edit")]
    public Task<IActionResult> TypeEditor(Guid? id)=>Safe(async()=>{if(!Query())return BadRequest();var screen=await TypeScreen(id);if(screen is not null)screen.Workspace.Section="types";return screen is null?NotFound():View(Root+"TypeEditor.cshtml",screen);});
    [HttpPost("Types/New"),HttpPost("Types/{id:guid}")]
    public Task<IActionResult> SaveType(Guid? id)=>Safe(async()=>
    {
        var f=await Read("Code","Name","Slug","ShortSummary","Description","TargetSpecies","MinWeightKg","MaxWeightKg","MaxCombinedWeightKg","MaxHeightCm","AreaSqm","LengthCm","WidthCm","HeightCm","MaxSlotsPerRoom","SuitabilityNote","DisplayOrder");if(f is null)return BadRequest();
        var screen=await TypeScreen(id,f);if(screen is null)return NotFound();InventoryResult result;
        try{result=await Inventory.SaveType(Actor,id,f.Type(),f.TrustedIntent,Ct);}catch(FormatException e){ModelState.AddModelError(e.Message,"Nhập số hợp lệ, tối đa hai số lẻ.");result=new(422,"Kiểm tra thông số đã nhập.");}
        return Outcome(result,"/Admin/Inventory/Types/"+(result.Id??id),screen,Root+"TypeEditor.cshtml");
    });
    [HttpPost("Types/{id:guid}/{actionName:regex(^(Publish|Unpublish|Retire)$)}")]
    public Task<IActionResult> TypeAction(Guid id,string actionName)=>Safe(async()=>
    {var f=await Read("Reason");if(f is null)return BadRequest();var screen=await TypeScreen(id,f);if(screen is null)return NotFound();screen.Workspace=new(){Section="types",TypeSection="publication",Publication=await catalog.Preview(Actor,id,ct:Ct)};var result=await Inventory.TypeAction(Actor,id,actionName,f.TrustedIntent,f["Reason"],Ct);return Outcome(result,"/Admin/Inventory/Types/"+id+"/Publication",screen,Root+"TypeWorkspace.cshtml");});
    [HttpGet("Types/{id:guid}/Preview")]
    public Task<IActionResult> Preview(Guid id)=>Safe(async()=>{var data=await catalog.Preview(Actor,id,ct:Ct);return data is null?NotFound():View("~/Views/PublicCatalog/Detail.cshtml",data);});
    private async Task<InventoryScreen?> RoomScreen(Guid? id,Guid? typeId,InventoryFields? posted=null)
    {
        var row=id is {} key?await Inventory.Room(Actor,key,Ct):null;if(id is not null&&row is null)return null;
        var selectedType=posted is not null&&Guid.TryParse(posted["RoomTypeId"],out var postedType)?postedType:row?.TypeId??typeId;
        var current=selectedType is {} selected?await Inventory.Type(Actor,selected,Ct):null;
        if(selectedType is not null&&current is null)return null;
        IReadOnlyList<TypeData> types=current is null?[]:[current];
        var f=posted??InventoryFields.From(row is null?new RoomInput(typeId??Guid.Empty,"","",1):new RoomInput(row.TypeId,row.Code,row.Zone??"",row.Capacity,row.Notes));
        if(posted is null)f.Intent=await Issue(id is null?"INV_ROOM_CREATED":"INV_ROOM_UPDATED",id??typeId??Guid.Empty,row?.Version??types.SingleOrDefault(t=>t.Id==typeId)?.Version);
        var screen=new InventoryScreen{Room=row,Type=current,Form=f,Types=types,Workspace=new(){Section="rooms",TypeSection="rooms"}};if(posted is null && row is not null)foreach(var a in new[]{"INV_ROOM_READY","INV_ROOM_CLEANING","INV_ROOM_UPDATED","INV_ROOM_RETIRED"})await Token(screen,a,row.Id,row.Version);return screen;
    }
    [HttpGet("Rooms/New"),HttpGet("Rooms/{id:guid}")]
    public Task<IActionResult> RoomEditor(Guid? id,Guid? typeId)=>Safe(async()=>{if(!Query("typeId"))return BadRequest();if(id is null&&typeId is null)return Redirect("/Admin/Inventory/Types?select=room");var s=await RoomScreen(id,typeId);return s is null?NotFound():View(Root+"RoomEditor.cshtml",s);});
    [HttpPost("Rooms/New"),HttpPost("Rooms/{id:guid}")]
    public Task<IActionResult> SaveRoom(Guid? id)=>Safe(async()=>
    {
        var f=await Read("RoomTypeId","RoomCode","FloorOrZone","SlotCapacity","Notes","FormAction","PickerQuery","PickerPage","SelectedTypeId");if(f is null)return BadRequest();
        var mode=f["FormAction"];if(mode==""&&f["SelectedTypeId"]!="")mode="SelectType";if(mode is not("" or "Save" or "FindType" or "SelectType" or "PreviousTypes" or "NextTypes"))return BadRequest();
        if(mode=="SelectType")
        {
            if(!Guid.TryParse(f["SelectedTypeId"],out var selected))return BadRequest();var chosen=await Inventory.Type(Actor,selected,Ct);if(chosen is null||!chosen.Active)return NotFound();
            f["RoomTypeId"]=selected.ToString();if(id is null)f.Intent=await Issue("INV_ROOM_CREATED",selected,chosen.Version);
        }
        var s=await RoomScreen(id,null,f);if(s is null)return NotFound();
        if(mode is "FindType" or "SelectType" or "PreviousTypes" or "NextTypes")
        {
            var pickerPage=1;if(f["PickerPage"]!=""&&!int.TryParse(f["PickerPage"],out pickerPage))return BadRequest();pickerPage=mode=="FindType"?1:(int)Math.Clamp((long)pickerPage+(mode=="NextTypes"?1:mode=="PreviousTypes"?-1:0),1L,1000000L);
            s.Workspace.SelectingType=true;s.Workspace.Types=await Inventory.SearchTypes(Actor,new(Search:f["PickerQuery"],Page:pickerPage,Size:10),Ct);s.Form.Notice=mode=="SelectType"?"Đã chọn loại phòng. Thông tin bạn đang nhập vẫn được giữ; hãy rà soát trước khi lưu.":"Tìm và chọn loại phòng phù hợp. Thao tác này chưa lưu thay đổi phòng.";return View(Root+"RoomEditor.cshtml",s);
        }
        InventoryResult result;try{result=await Inventory.SaveRoom(Actor,id,f.Room(),f.TrustedIntent,Ct);}catch(FormatException e){ModelState.AddModelError(e.Message,"Kiểm tra thông tin đã nhập.");result=new(422,"Kiểm tra loại phòng và sức chứa đã nhập.");}
        return Outcome(result,"/Admin/Inventory/Rooms/"+(result.Id??id),s,Root+"RoomEditor.cshtml");
    });
    [HttpPost("Rooms/{id:guid}/{actionName:regex(^(Ready|Clean|OOS|Retire)$)}")]
    public Task<IActionResult> RoomAction(Guid id,string actionName)=>Safe(async()=>
    {var f=await Read("Reason","Inspected");if(f is null)return BadRequest();var s=await RoomScreen(id,null,f);if(s is null)return NotFound();var result=await Inventory.RoomAction(Actor,id,actionName,f.TrustedIntent,f["Reason"],f.Check("Inspected"),Ct);return Outcome(result,"/Admin/Inventory/Rooms/"+id,s,Root+"RoomEditor.cshtml");});
    private async Task<InventoryScreen?> BlockScreen(Guid roomId,Guid? blockId=null,InventoryFields? posted=null)
    {
        var room=await Inventory.Room(Actor,roomId,Ct);if(room is null)return null;var b=room.Blocks.SingleOrDefault(x=>x.Id==blockId);if(blockId is not null&&b is null)return null;
        var f=posted??InventoryFields.From(b is null?new BlockInput("DEEP_CLEANING",InventoryRules.Today(time),InventoryRules.Today(time)==DateOnly.MaxValue?DateOnly.MaxValue:InventoryRules.Today(time).AddDays(1),""):new BlockInput(b.Type,b.Start,b.End,b.Reason??""));
        if(posted is null)f.Intent=await Issue("INV_BLOCK_SCHEDULED",roomId,room.Version);
        var s=new InventoryScreen{Room=room,Type=await Inventory.Type(Actor,room.TypeId,Ct),TargetId=blockId,Form=f,Workspace=new(){Section="rooms",TypeSection="rooms"}};if(posted is null)foreach(var action in new[]{"INV_BLOCK_STARTED","INV_BLOCK_COMPLETED","INV_BLOCK_CANCELLED"})await Token(s,action,roomId,room.Version);return s;
    }
    [HttpGet("Rooms/{roomId:guid}/Maintenance")]
    public Task<IActionResult> Maintenance(Guid roomId,Guid? blockId)=>Safe(async()=>{if(!Query("blockId"))return BadRequest();var s=await BlockScreen(roomId,blockId);return s is null?NotFound():View(Root+"MaintenanceEditor.cshtml",s);});
    [HttpPost("Rooms/{roomId:guid}/Maintenance/{actionName:regex(^(Schedule|Edit|Start|Complete|Cancel)$)}")]
    public Task<IActionResult> MaintenanceChange(Guid roomId,string actionName)=>Safe(async()=>
    {
        var f=await Read("BlockId","BlockType","StartDate","EndDate","Reason","Inspected");if(f is null)return BadRequest();Guid? blockId=null;InventoryResult result;
        try{blockId=f["BlockId"]==""?null:f.Id("BlockId");result=await Inventory.Block(Actor,roomId,blockId,actionName,actionName is "Schedule" or "Edit"?f.Block():null,f.TrustedIntent,f.Check("Inspected"),Ct);}catch(FormatException){result=new(422,"Ngày hoặc mã phiếu chưa hợp lệ.");}
        var s=await BlockScreen(roomId,blockId,f);return s is null?NotFound():Outcome(result,"/Admin/Inventory/Rooms/"+roomId+"/Maintenance",s,Root+"MaintenanceEditor.cshtml");
    });
    private async Task<InventoryScreen> AmenityScreen(Guid? typeId,Guid? id=null,InventoryFields? posted=null,int page=1,int size=20,bool includeInactive=false)
    {
        if(!InventoryRules.Paging(page,size))throw new ArgumentException();
        var library=await Inventory.TypeAmenities(Actor,typeId,page,size,includeInactive,Ct)??throw new KeyNotFoundException();
        var row=id is {} selected?(await Inventory.Amenities(Actor,Ct)).SingleOrDefault(x=>x.Id==selected):null;if(id is not null&&row is null)throw new KeyNotFoundException();var f=posted??InventoryFields.From(row?.Value??new AmenityInput("","","COMFORT",null,true,true));if(posted is null)f.Intent=await Issue("INV_AMENITY_CHANGED",id??Guid.Empty,row?.Version);
        var s=new InventoryScreen{Amenities=library.Library.Items.Select(x=>x.Amenity).ToArray(),GlobalPage=page,GlobalSize=size,GlobalTotal=library.Library.Total,TargetId=id,Type=library.Type,Form=f,Workspace=new(){Section="types",TypeSection="media",History=includeInactive,Amenities=library}};if(posted is null&&typeId is {} key)await Token(s,"INV_LINKS_CHANGED",key,s.Type?.Version);return s;
    }
    [HttpGet("Amenities")]
    public Task<IActionResult> Amenities(Guid? typeId,Guid? id,int page=1,int size=20,bool includeInactive=false)=>Safe(async()=>{if(!Query("typeId","id","page","size","includeInactive"))return BadRequest();return View(Root+"Amenities.cshtml",await AmenityScreen(typeId,id,page:page,size:size,includeInactive:includeInactive));});
    [HttpPost("Amenities/New"),HttpPost("Amenities/{id:guid}")]
    public Task<IActionResult> SaveAmenity(Guid? id,Guid? typeId)=>Safe(async()=>
    {if(!Query("typeId"))return BadRequest();var f=await Read("Code","Name","Category","IconKey","IsFilterable","IsActive");if(f is null)return BadRequest();var screen=await AmenityScreen(typeId,id,f);var result=await Inventory.SaveAmenity(Actor,id,f.Amenity(),f.TrustedIntent,Ct);if(result.Success&&typeId is not null)result=result with{Message="Đã lưu tiện nghi vào thư viện. Chọn áp dụng để thêm tiện nghi cho loại phòng này."};return Outcome(result,"/Admin/Inventory/Amenities"+(typeId is {} key?"?typeId="+key:""),screen,Root+"Amenities.cshtml");});
    [HttpPost("Types/{typeId:guid}/Amenities")]
    public Task<IActionResult> Link(Guid typeId)=>Safe(async()=>
    {var f=await Read("AmenityId","Linked","Note");if(f is null)return BadRequest();var screen=await MediaScreen(typeId,f);if(screen is null)return NotFound();InventoryResult result;try{result=await Inventory.LinkAmenity(Actor,typeId,f.Id("AmenityId"),f.Check("Linked"),f["Note"],f.TrustedIntent,Ct);}catch(FormatException){return BadRequest();}return Outcome(result,"/Admin/Inventory/Types/"+typeId+"/Photos#type-amenities",screen,Root+"Media.cshtml");});
    private async Task<InventoryScreen?> MediaScreen(Guid typeId,InventoryFields? posted=null,Guid? photoId=null,int page=1,int size=20)
    {
        var gallery=await media.List(Actor,typeId,Ct);if(gallery is null||photoId is not null&&gallery.Photos.All(x=>x.Id!=photoId))return null;var f=posted??new();if(posted is null)f.Intent=await Issue("PUB_ROOM_PHOTO_UPLOADED",typeId,gallery.Type.Version);var s=new InventoryScreen{Media=gallery,Type=gallery.Type,Form=f,Workspace=new(){Section="types",TypeSection="media",SelectedPhotoId=photoId??gallery.Photos.FirstOrDefault()?.Id,Amenities=await Inventory.TypeAmenities(Actor,typeId,page,size,false,Ct)}};
        if(posted is null){s.Tokens["PUB_ROOM_PHOTO_UPLOADED:"+typeId]=f.Intent;foreach(var a in new[]{"PUB_ROOM_PHOTO_REMOVED","PUB_ROOM_PHOTO_PRIMARY","PUB_ROOM_PHOTO_UPDATED","INV_LINKS_CHANGED"})await Token(s,a,typeId,gallery.Type.Version);}return s;
    }
    [HttpGet("Types/{typeId:guid}/Photos")]
    public Task<IActionResult> Photos(Guid typeId,Guid? photoId,int page=1,int size=20)=>Safe(async()=>{if(!Query("photoId","page","size"))return BadRequest();var s=await MediaScreen(typeId,photoId:photoId,page:page,size:size);return s is null?NotFound():View(Root+"Media.cshtml",s);});
    [HttpPost("Types/{typeId:guid}/Photos/Upload")]
    public Task<IActionResult> Upload(Guid typeId)=>Safe(async()=>
    {
        var f=await Read("Files","Source","Caption","Rights");if(f is null)return BadRequest();var s=await MediaScreen(typeId,f);if(s is null)return NotFound();var streams=new List<Stream>();try
        {var files=(await Request.ReadFormAsync(Ct)).Files.Select(file=>{var stream=file.OpenReadStream();streams.Add(stream);return new PetPhotoUpload(stream,file.FileName,file.ContentType);}).ToArray();var result=await media.Upload(Actor,typeId,files,f["Source"],f["Caption"],f.Check("Rights"),f.TrustedIntent,Ct);return Outcome(result,"/Admin/Inventory/Types/"+typeId+"/Photos",s,Root+"Media.cshtml");}
        finally{foreach(var stream in streams)await stream.DisposeAsync();}
    });
    [HttpPost("Types/{typeId:guid}/Photos/{photoId:guid}/{actionName:regex(^(Classify|Caption|Primary|Move|Remove)$)}")]
    public Task<IActionResult> PhotoChange(Guid typeId,Guid photoId,string actionName)=>Safe(async()=>
    {var f=await Read("Source","Caption","Rights","Order");if(f is null)return BadRequest();var s=await MediaScreen(typeId,f,photoId);if(s is null)return NotFound();InventoryResult result;try{result=await media.Change(Actor,typeId,photoId,actionName,f["Source"],f["Caption"],f.Check("Rights"),f.Integer("Order",0),f.TrustedIntent,Ct);}catch(FormatException){ModelState.AddModelError("Order","Thứ tự ảnh cần là số nguyên không âm.");result=new(422,"Thứ tự ảnh chưa hợp lệ.");}return Outcome(result,"/Admin/Inventory/Types/"+typeId+"/Photos"+(actionName=="Remove"?"":"?photoId="+photoId),s,Root+"Media.cshtml");});
    [HttpGet("Types/{typeId:guid}/Photos/{photoId:guid}/{variant}")]
    public Task<IActionResult> Image(Guid typeId,Guid photoId,string variant)=>Safe(async()=>{if(variant is not("full" or "thumb"))return NotFound();var r=await media.Image(photoId,variant=="thumb",Actor,typeId,Ct);Response.Headers.XContentTypeOptions="nosniff";Response.Headers.CacheControl="no-store";return r.Status==200?File(r.Bytes!,"image/jpeg"):StatusCode(r.Status);});
}
