using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Web.Areas.Admin.Models;
using PetHotel.Web.Security.Auth;
namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin")]

[Authorize(Roles="ADMIN"),AutoValidateAntiforgeryToken,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[RequestSizeLimit(16384),RequestFormLimits(ValueCountLimit=24,ValueLengthLimit=4096)]
[Route("Admin/Users")]
public sealed class UsersController(IAdminService service,IDataProtectionProvider protection) : Controller
{
    private AdminActor Actor => new(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:Guid.Empty,User.FindFirstValue(SessionSecurity.Stamp)??"",Admission.Address(HttpContext),HttpContext.TraceIdentifier);
    private readonly IDataProtector protector=protection.CreateProtector("PetHotel.Admin.FormVersion.v1");
    private const string Root="~/Areas/Admin/Views/Users/";
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] UserSearch search)
    {try {if(!ModelState.IsValid)return BadRequest("Bộ lọc chưa hợp lệ.");return View(Root+"Index.cshtml",new UserListPage(await service.Users(Actor,search,HttpContext.RequestAborted),search));}catch(ArgumentException){return BadRequest("Bộ lọc hoặc phân trang chưa hợp lệ.");}}
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id)
    {var user=await service.Detail(Actor,id,HttpContext.RequestAborted);return user is null?NotFound():View(Root+"Detail.cshtml",new UserDetailPage(user,protector.Protect(id.ToString("D")+"|"+user.Version),Actor.Id==id));}
    [HttpGet("CreateStaff")]
    public IActionResult CreateStaff()=>View(Root+"CreateStaff.cshtml",new StaffCreateForm());
    [HttpPost("CreateStaff")]
    public async Task<IActionResult> CreateStaff(StaffCreateForm form)
    {
        var result=ModelState.IsValid?await service.Create(Actor,form.Command(),HttpContext.RequestAborted):new AdminResult(422,"Vui lòng kiểm tra các trường, gồm ngày bắt đầu làm việc.");
        if(result.Status==303){TempData["AdminSuccess"]=result.Message;Response.Headers.Location=Url.Action(nameof(Detail),new{id=result.TargetId});return StatusCode(303);}
        form.InitialPassword=null;ModelState.Remove(nameof(form.InitialPassword));if(result.Status==503)Response.Headers.RetryAfter="5";
        if(result.Status is 422 or 409){ModelState.AddModelError("",result.Message);Response.StatusCode=result.Status;return View(Root+"CreateStaff.cshtml",form);}return StatusCode(result.Status,result.Message);
    }
    [HttpPost("{id:guid}/{actionName:regex(^(Lock|Unlock|Deactivate|ChangeRole|UpdateStaffProfile)$)}")]
    public async Task<IActionResult> Change(Guid id,string actionName,AdminActionForm form)
    {
        string expected;
        try{var value=protector.Unprotect(form.Version??"");var parts=value.Split('|');if(parts.Length!=2||parts[0]!=id.ToString("D"))return Conflict("Dữ liệu đã thay đổi. Vui lòng tải lại.");expected=parts[1];}
        catch(CryptographicException){return Conflict("Dữ liệu đã thay đổi. Vui lòng tải lại.");}
        if(!ModelState.IsValid)return UnprocessableEntity("Thông tin chưa hợp lệ.");
        var result=await service.Mutate(Actor,new(id,actionName,form.Reason,form.NewRole,form.JobTitle,form.IsActiveDuty,expected),HttpContext.RequestAborted);
        if(result.Status!=303){if(result.Status==503)Response.Headers.RetryAfter="5";return StatusCode(result.Status,result.Message);}
        TempData["AdminSuccess"]=result.Message;Response.Headers.Location=Url.Action(nameof(Detail),new{id});return StatusCode(303);
    }
    [HttpGet("{id:guid}/{actionName:regex(^(Lock|Unlock|Deactivate|ChangeRole|UpdateStaffProfile)$)}")]
    public IActionResult RejectMutationGet(){Response.Headers.Allow="POST";return StatusCode(405);}
}
