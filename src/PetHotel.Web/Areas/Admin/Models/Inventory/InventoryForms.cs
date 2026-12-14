using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Web.Security.Auth;
namespace PetHotel.Web.Areas.Admin.Models.Inventory;

// Bound the body before antiforgery parses multipart data. Scoped to G01 only.
[AttributeUsage(AttributeTargets.Class)]
public sealed class InventoryBodyLimitAttribute(long bytes):Attribute,IAsyncAuthorizationFilter,IOrderedFilter
{
    public int Order=>-2000;
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request=context.HttpContext.Request;if(!HttpMethods.IsPost(request.Method))return;
        if(request.ContentLength>bytes){context.Result=new StatusCodeResult(413);return;}
        if(request.ContentLength is not null)return;
        request.EnableBuffering(65536,bytes+1);var buffer=new byte[16384];long total=0;
        try{int count;while((count=await request.Body.ReadAsync(buffer,context.HttpContext.RequestAborted))>0){total+=count;if(total>bytes){context.Result=new StatusCodeResult(413);return;}}}
        catch(BadHttpRequestException e){context.Result=new StatusCodeResult(e.StatusCode);}
        catch(IOException){context.Result=new BadRequestResult();}
        catch(OperationCanceledException){context.Result=new StatusCodeResult(499);}
        finally{request.Body.Position=0;}
    }
}

public sealed class InventoryFields
{
    public Dictionary<string,string> Values{get;}=new(StringComparer.Ordinal);
    public string this[string key]{get=>Values.GetValueOrDefault(key,"");set=>Values[key]=value;}
    public string Intent{get;set;}="";
    public string TrustedIntent{get;set;}="";
    public string? Error{get;set;}
    public string? Notice{get;set;}
    public int Status{get;set;}
    public bool CommitUnknown{get;set;}
    public string? ErrorCode{get;set;}
    public static InventoryFields From(object? value)
    {
        var f=new InventoryFields();if(value is not null)foreach(var p in value.GetType().GetProperties())
        {var v=p.GetValue(value);f[p.Name]=v switch{null=>"",DateOnly d=>d.ToString("yyyy-MM-dd"),TimeOnly t=>t.ToString("HH:mm:ss"),bool b=>b?"true":"",IFormattable n=>n.ToString(null,CultureInfo.InvariantCulture),_=>v.ToString()??""};}return f;
    }
    public bool Check(string key)=>this[key]=="true";
    public decimal Number(string key,bool money=false){var ok=money?InventoryRules.ParseMoney(this[key],out var n):InventoryRules.ParseDecimal(this[key],out n);if(!ok)throw new FormatException(key);return n;}
    public decimal? OptionalNumber(string key,bool money=false)=>this[key]==""?null:Number(key,money);
    public int Integer(string key,int? fallback=null)=>!Values.ContainsKey(key)&&fallback is {} d?d:int.TryParse(this[key],NumberStyles.None,CultureInfo.InvariantCulture,out var n)?n:throw new FormatException(key);
    public int? OptionalInteger(string key)=>this[key]==""?null:Integer(key);
    public DateOnly Day(string key)=>DateOnly.TryParseExact(this[key],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)?d:throw new FormatException(key);
    public DateOnly? OptionalDay(string key)=>this[key]==""?null:Day(key);
    public TimeOnly? OptionalTime(string key)=>this[key]==""?null:TimeOnly.TryParseExact(this[key],["HH:mm","HH:mm:ss"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var t)?t:throw new FormatException(key);
    public Guid Id(string key)=>Guid.TryParse(this[key],out var id)&&id!=Guid.Empty?id:throw new FormatException(key);
    public TypeInput Type()=>new(this["Code"],this["Name"],this["Slug"],this["ShortSummary"],this["Description"],this["TargetSpecies"],Number("MinWeightKg"),Number("MaxWeightKg"),OptionalNumber("MaxCombinedWeightKg"),OptionalInteger("MaxHeightCm"),Number("AreaSqm"),OptionalInteger("LengthCm"),OptionalInteger("WidthCm"),OptionalInteger("HeightCm"),Integer("MaxSlotsPerRoom",1),this["SuitabilityNote"],Integer("DisplayOrder",0));
    public RoomInput Room()=>new(Id("RoomTypeId"),this["RoomCode"],this["FloorOrZone"],Integer("SlotCapacity",1),this["Notes"]);
    public BlockInput Block()=>new(this["BlockType"],Day("StartDate"),Day("EndDate"),this["Reason"]);
    public AmenityInput Amenity()=>new(this["Code"],this["Name"],this["Category"],this["IconKey"]==""?null:this["IconKey"],Check("IsFilterable"),Check("IsActive"));
}
public sealed class InventoryScreen
{
    public InventoryWorkspaceModels Workspace{get;set;}=new();
    public InventoryFields Form{get;set;}=new();
    public InventoryPage? Page{get;set;}
    public TypeData? Type{get;set;}
    public RoomData? Room{get;set;}
    public IReadOnlyList<TypeData> Types{get;set;}=[];
    public IReadOnlyList<AmenityData> Amenities{get;set;}=[];
    public CatalogMediaPage? Media{get;set;}
    public PricingPage? Pricing{get;set;}
    public IReadOnlyList<SurchargeRow> Surcharges{get;set;}=[];
    public Guid? TargetId{get;set;}
    public bool Replace{get;set;}
    public int GlobalPage{get;set;}=1;
    public int GlobalSize{get;set;}=20;
    public int GlobalTotal{get;set;}
    public int RatePage{get;set;}=1;
    public int RateTotal{get;set;}
    public Dictionary<string,string> Tokens{get;}=[];
    public string Token(string action,Guid id)
    {
        if(Tokens.TryGetValue(action+":"+id,out var token))return token;
        if(Form.TrustedIntent!="")
        {
            try{var intent=System.Text.Json.JsonSerializer.Deserialize<InventoryIntent>(Form.TrustedIntent);if(intent?.Action==action&&intent.RootId==id)return Form.Intent;}
            catch(System.Text.Json.JsonException){ }
        }
        return "";
    }
}
public abstract class InventoryMvcController(IDataProtectionProvider protection,IInventoryAdminService inventory):Controller
{
    private readonly IDataProtector protector=protection.CreateProtector("PetHotel.G01.MvcIntent.v1");
    protected IInventoryAdminService Inventory=>inventory;
    protected InventoryActor Actor
    {
        get{var fp=HttpContext.RequestServices.GetRequiredService<AuthFingerprint>();return new(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:Guid.Empty,User.FindFirstValue(SessionSecurity.Stamp)??"",User.FindFirstValue(ClaimTypes.Role)??"",fp.Hash(Admission.Address(HttpContext)),fp.Version);}
    }
    protected CancellationToken Ct=>HttpContext.RequestAborted;
    protected virtual long MaxBodyBytes=>12582912;
    protected async Task<string> Issue(string action,Guid root,string? expectedVersion=null)=>protector.Protect((await inventory.Form(Actor,action,root,Ct,expectedVersion)).Intent);
    protected async Task Token(InventoryScreen screen,string action,Guid root,string? expectedVersion=null)=>screen.Tokens[action+":"+root]=await Issue(action,root,expectedVersion);
    protected bool Query(params string[] allowed)=>ModelState.IsValid&&Request.Query.All(x=>x.Value.Count==1&&allowed.Contains(x.Key,StringComparer.OrdinalIgnoreCase));
    protected async Task<InventoryFields?> Read(params string[] allowed)
    {
        if(!Request.HasFormContentType)return null;
        var limit=HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>()?.MaxRequestBodySize;
        if(Request.ContentLength>Math.Min(limit??MaxBodyBytes,MaxBodyBytes))throw new BadHttpRequestException("Request too large.",413);
        var posted=await Request.ReadFormAsync(Ct);var names=allowed.Append("Intent").Append("__RequestVerificationToken").ToHashSet(StringComparer.Ordinal);
        if(posted.Any(x=>!names.Contains(x.Key)||x.Value.Count!=1)||posted.Files.Any(x=>!names.Contains(x.Name)))return null;
        var f=new InventoryFields();foreach(var p in posted)if(p.Key is not("Intent" or "__RequestVerificationToken"))f[p.Key]=p.Value.ToString();
        foreach(var name in new[]{"Inspected","Rights","Linked","IsFilterable","IsActive","Listed","ConfirmZero"})if(f[name]!=""&&f[name]!="true")return null;
        f.Intent=posted["Intent"].ToString();try{f.TrustedIntent=protector.Unprotect(f.Intent);}catch(CryptographicException){return null;}return f;
    }
    protected async Task<IActionResult> Safe(Func<Task<IActionResult>> work)
    {
        try{return await work();}catch(UnauthorizedAccessException){return StatusCode(403);}catch(KeyNotFoundException){return NotFound();}catch(ArgumentException){return BadRequest("Bộ lọc chưa hợp lệ.");}
        catch(BadHttpRequestException e){return StatusCode(e.StatusCode,"Yêu cầu không hợp lệ hoặc vượt giới hạn tải lên.");}
        catch(InvalidDataException){return BadRequest("Biểu mẫu không hợp lệ hoặc có trường vượt giới hạn.");}
        catch(Exception e)when(e is Microsoft.Data.SqlClient.SqlException or Microsoft.EntityFrameworkCore.DbUpdateException or IOException or TimeoutException){Response.Headers.RetryAfter="5";return StatusCode(503);}
    }
    protected IActionResult Outcome(InventoryResult result,string destination,InventoryScreen screen,string view)
    {
        if(result.Success){TempData["InventorySuccess"]=result.Message;Response.Headers.Location=destination;return StatusCode(303);}
        if(result.Status==503)Response.Headers.RetryAfter="5";
        if(result.Status is 422 or 409 or 500 or 503){screen.Form.Error=result.Message;screen.Form.Status=result.Status;screen.Form.CommitUnknown=result.CommitUnknown;screen.Form.ErrorCode=result.ErrorCode;if(result.Errors is not null)foreach(var e in result.Errors)ModelState.AddModelError(e.Key,e.Value);Response.StatusCode=result.Status;return View(view,screen);}return StatusCode(result.Status,result.Message);
    }
}
