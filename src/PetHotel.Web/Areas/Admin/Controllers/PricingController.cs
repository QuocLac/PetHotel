using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Web.Areas.Admin.Models.Inventory;
namespace PetHotel.Web.Areas.Admin.Controllers;
[Area("Admin"),Authorize(Roles="ADMIN"),AutoValidateAntiforgeryToken,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[Route("Admin/Pricing"),RequestSizeLimit(131072),RequestFormLimits(ValueCountLimit=160,ValueLengthLimit=4096)]
[InventoryBodyLimit(131072)]
public sealed class PricingController(IInventoryAdminService inventory,IPricingAdminService pricing,IDataProtectionProvider protection,TimeProvider time):InventoryMvcController(protection,inventory)
{
    private const string Root="~/Areas/Admin/Views/Pricing/";
    protected override long MaxBodyBytes=>131072;
    [HttpGet("")]
    public Task<IActionResult> Index(Guid? typeId,DateOnly? date,int page=1,int surchargePage=1,int ratePage=1,int size=20,string? section=null,bool history=false,string? q=null)=>Safe(async()=>
    {
        if(!Query("typeId","date","page","surchargePage","ratePage","size","section","history","q")||!InventoryRules.Paging(surchargePage,size)||!InventoryRules.Paging(ratePage,size)||section is not(null or "rates" or "surcharges"))return BadRequest();
        var types=await Inventory.SearchTypes(Actor,new(Search:q,Page:page,Size:size),Ct);
        var reference=date??InventoryRules.Today(time);
        ViewData["PricingReferenceDate"]=reference;
        var surcharges=(await pricing.Surcharges(Actor,Ct)).Where(x=>history||x.Active&&(x.Value.To is null||x.Value.To>=reference)).ToArray();
        var s=new InventoryScreen{Workspace=new(){Section="pricing",TypeSection="pricing",PricingSection=section??"rates",History=history,Search=q,Types=types},Surcharges=surcharges.Skip((surchargePage-1)*size).Take(size).ToArray(),GlobalPage=surchargePage,GlobalSize=size,GlobalTotal=surcharges.Length,RatePage=ratePage};
        if(typeId is {} id){var all=await pricing.Rates(Actor,id,date,Ct);if(all is null)return NotFound();ViewData["HasCurrentOrFutureRates"]=all.Rates.Any(r=>r.Active&&(r.To is null||r.To>=InventoryRules.Today(time)));var visible=all.Rates.Where(r=>history||r.Active&&(r.To is null||r.To>=all.ReferenceDate)).ToArray();s.RateTotal=visible.Length;s.Pricing=all with{Rates=visible.Skip((ratePage-1)*size).Take(size).ToArray()};s.Type=s.Pricing.Type;await Token(s,"PRICE_RATE_RETIRED",id,s.Type.Version);}return View(Root+"Index.cshtml",s);
    });
    private async Task<InventoryScreen?> TierScreen(Guid typeId,bool replace,InventoryFields? posted=null)
    {
        var p=await pricing.Rates(Actor,typeId,ct:Ct);if(p is null)return null;var f=posted??new InventoryFields();
        if(posted is null){f.Intent=await Issue(replace?"PRICE_SET_REPLACED":"PRICE_RATE_CREATED",typeId,p.Type.Version);f["From"]=p.ReferenceDate.ToString("yyyy-MM-dd");f["Rows"]= "1";f[replace?"Rows[0].Min":"Min"]=p.Type.Value.MinWeightKg.ToString(System.Globalization.CultureInfo.InvariantCulture);f[replace?"Rows[0].Max":"Max"]=(p.Type.Value.MaxWeightKg+.01m).ToString(System.Globalization.CultureInfo.InvariantCulture);f[replace?"Rows[0].UpperBoundKind":"UpperBoundKind"]="TYPE_MAX";}
        return new(){Type=p.Type,Pricing=p,Form=f,Replace=replace,Workspace=new(){Section="pricing",TypeSection="pricing"}};
    }
    [HttpGet("Types/{typeId:guid}/Tiers/New"),HttpGet("Types/{typeId:guid}/Tiers/Replace")]
    public Task<IActionResult> Tier(Guid typeId)=>Safe(async()=>{var s=await TierScreen(typeId,Request.Path.Value!.EndsWith("/Replace",StringComparison.Ordinal));return s is null?NotFound():View(Root+"TierEditor.cshtml",s);});
    [HttpPost("Types/{typeId:guid}/Tiers/New"),HttpPost("Types/{typeId:guid}/Tiers/Replace")]
    public Task<IActionResult> SaveTier(Guid typeId)=>Safe(async()=>
    {
        var replace=Request.Path.Value!.EndsWith("/Replace",StringComparison.Ordinal);var allowed=new List<string>{"Name","Min","Max","Base","Shared","Hourly","UpperBoundKind","From","To","Reason","ConfirmZero","Rows","FormAction"};
        for(var i=0;i<20;i++)foreach(var k in new[]{"Name","Min","Max","Base","Shared","Hourly","UpperBoundKind"})allowed.Add($"Rows[{i}].{k}");
        var f=await Read(allowed.ToArray());if(f is null)return BadRequest();InventoryResult result;
        var loaded=await TierScreen(typeId,replace,f);if(loaded is null)return NotFound();
        try
        {
            var count=f.Integer("Rows",1);if(count is <1 or >20||f.Values.Keys.Any(k=>k.StartsWith("Rows[",StringComparison.Ordinal)&&int.Parse(k[5..k.IndexOf(']')])>=count))return BadRequest();
            if(replace&&f["FormAction"] is "AddRow" or "RemoveRow")
            {f["Rows"]=Math.Clamp(count+(f["FormAction"]=="AddRow"?1:-1),1,20).ToString();return View(Root+"TierEditor.cshtml",await TierScreen(typeId,true,f));}
            if(f["FormAction"] is not("" or "Save" or "Preview"))return BadRequest();
            var rows=replace?Enumerable.Range(0,count).Select(i=>f.Rate(loaded.Type!.Value.MaxWeightKg,$"Rows[{i}].")).ToArray():[f.Rate(loaded.Type!.Value.MaxWeightKg)];
            if(f["FormAction"]=="Preview")
            {
                var s=await TierScreen(typeId,replace,f);if(s is null)return NotFound();
                var envelope=System.Text.Json.JsonSerializer.Deserialize<InventoryIntent>(f.TrustedIntent);
                if(envelope is null||envelope.ActorId!=Actor.Id||envelope.RootId!=typeId||envelope.Action!=(replace?"PRICE_SET_REPLACED":"PRICE_RATE_CREATED"))return BadRequest();
                if(envelope.Expires<=time.GetUtcNow()||envelope.Version!=s.Type!.Version)return Outcome(new(409,"Biểu giá đã thay đổi. Hãy tải lại trước khi xem hoặc lưu."),"",s,Root+"TierEditor.cshtml");
                var p=s.Pricing!;var from=f.Day("From");var to=f.OptionalDay("To");IReadOnlyList<RateRow> previewRates;
                if(replace){var plan=PricingRules.BuildReplacement(p.Rates,typeId,rows,from,to,p.ReferenceDate,s.Type.Value.MinWeightKg,s.Type.Value.MaxWeightKg);previewRates=p.Rates.Where(r=>r.Active&&!plan.Retire.Contains(r.Id)).Concat(plan.Insert).ToArray();}
                else
                {
                    if(!PricingRules.ValidRate(rows[0],s.Type.Value.MinWeightKg,s.Type.Value.MaxWeightKg)||to<from)throw new ArgumentException();
            var row=rows[0];var candidate=new RateRow(Guid.Empty,typeId,row.Name,row.Min,row.Max,row.Base,row.Shared,from,to,true) { Hourly = row.Hourly };
                    if(p.Rates.Any(r=>PricingRules.RatesOverlap(r,candidate)))throw new ArgumentException();previewRates=p.Rates.Where(r=>r.Active).Append(candidate).ToArray();
                }
                s.Pricing=p with{Rates=previewRates,Gaps=PricingRules.Coverage(s.Type.Value.MinWeightKg,s.Type.Value.MaxWeightKg,previewRates,p.ReferenceDate)};
                f.Notice="Xem trước mức giá và các khoảng chưa áp dụng bên dưới. Hãy rà soát trước khi lưu; biểu giá này chưa được áp dụng.";return View(Root+"TierEditor.cshtml",s);
            }
            result=replace?await pricing.Replace(Actor,typeId,rows,f.Day("From"),f.OptionalDay("To"),f["Reason"],f.TrustedIntent,Ct):await pricing.Add(Actor,typeId,rows[0],f.Day("From"),f.OptionalDay("To"),f.TrustedIntent,Ct);
        }
        catch(Exception e)when(e is FormatException or ArgumentException){if(e is FormatException&&f.Values.ContainsKey(e.Message))ModelState.AddModelError(e.Message,"Thông tin này chưa hợp lệ. Hãy kiểm tra lại giá trị đã nhập.");result=new(422,"Kiểm tra khoảng ngày, cân nặng và số tiền nguyên; không dùng dấu phân nhóm hoặc số mũ.");}
        return Outcome(result,"/Admin/Pricing?typeId="+typeId,loaded,Root+"TierEditor.cshtml");
    });
    [HttpPost("Types/{typeId:guid}/Tiers/{tierId:guid}/Retire")]
    public Task<IActionResult> Retire(Guid typeId,Guid tierId)=>Safe(async()=>
    {var f=await Read("Reason");if(f is null)return BadRequest();var s=await TierScreen(typeId,false,f);if(s is null)return NotFound();s.TargetId=tierId;s.RateTotal=s.Pricing!.Rates.Count;var r=await pricing.Retire(Actor,typeId,tierId,f["Reason"],f.TrustedIntent,Ct);return Outcome(r,"/Admin/Pricing?typeId="+typeId,s,Root+"Index.cshtml");});
    private async Task<InventoryScreen?> SurchargeScreen(Guid? id,InventoryFields? posted=null)
    {
        var rows=await pricing.Surcharges(Actor,Ct);var row=rows.SingleOrDefault(x=>x.Id==id);if(id is not null&&row is null)return null;
        var f=posted??InventoryFields.From(row?.Value??new SurchargeInput("","","OTHER","FIXED_AMOUNT",null,null,null,null,null,null,null,true));
        if(posted is null){f.Intent=await Issue(id is null?"PRICE_SURCHARGE_CREATED":"PRICE_SURCHARGE_REPLACED",id??Guid.Empty,row?.Version);if(id is not null)f["Code"]="";}
        var s=new InventoryScreen{Form=f,TargetId=id,Surcharges=rows,Workspace=new(){Section="pricing",PricingSection="surcharges"}};if(posted is null&&id is {} key)await Token(s,"PRICE_SURCHARGE_RETIRED",key,row?.Version);return s;
    }
    [HttpGet("Surcharges/New"),HttpGet("Surcharges/{id:guid}")]
    public Task<IActionResult> Surcharge(Guid? id)=>Safe(async()=>{var s=await SurchargeScreen(id);return s is null?NotFound():View(Root+"SurchargeEditor.cshtml",s);});
    [HttpPost("Surcharges/New"),HttpPost("Surcharges/{id:guid}")]
    public Task<IActionResult> SaveSurcharge(Guid? id)=>Safe(async()=>
    {var f=await Read("Code","Name","Category","Method","Flat","Percent","From","To","Start","End","Description","Listed","Reason");if(f is null)return BadRequest();var s=await SurchargeScreen(id,f);if(s is null)return NotFound();InventoryResult result;try{result=await pricing.Surcharge(Actor,id,f.Surcharge(),id is null?"Create":"Replace",f["Reason"],f.TrustedIntent,Ct);}catch(FormatException e){if(f.Values.ContainsKey(e.Message))ModelState.AddModelError(e.Message,"Thông tin này chưa hợp lệ.");result=new(422,"Kiểm tra số tiền, phần trăm, ngày và giờ đã nhập.");}return Outcome(result,"/Admin/Pricing?section=surcharges",s,Root+"SurchargeEditor.cshtml");});
    [HttpPost("Surcharges/{id:guid}/Retire")]
    public Task<IActionResult> RetireSurcharge(Guid id)=>Safe(async()=>
    {var f=await Read("Reason");if(f is null)return BadRequest();var dummy=new SurchargeInput("","","","",null,null,null,null,null,null,null,false);var r=await pricing.Surcharge(Actor,id,dummy,"Retire",f["Reason"],f.TrustedIntent,Ct);var s=await SurchargeScreen(id,f);return s is null?NotFound():Outcome(r,"/Admin/Pricing",s,Root+"SurchargeEditor.cshtml");});
}
