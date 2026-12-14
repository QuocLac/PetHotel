using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Web.Areas.Admin.Models;
using PetHotel.Web.Security.Auth;
namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles="ADMIN"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None),Route("Admin/AuditLogs")]
public sealed class AuditLogsController(IAdminService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] AuditSearch search)
    {
        if(!ModelState.IsValid)return BadRequest("Bộ lọc chưa hợp lệ. Vui lòng dùng thời gian UTC.");
        var actor=new AdminActor(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:Guid.Empty,User.FindFirstValue(SessionSecurity.Stamp)??"",Admission.Address(HttpContext),HttpContext.TraceIdentifier);
        try{search=search with {FromUtc=AdminAuditTime.Bound(Request.Query["FromUtc"],search.FromUtc,false),ToUtc=AdminAuditTime.Bound(Request.Query["ToUtc"],search.ToUtc,true)};return View("~/Areas/Admin/Views/AuditLogs/Index.cshtml",new AuditListPage(await service.Audits(actor,search,HttpContext.RequestAborted),search));}
        catch(ArgumentException){return BadRequest("Khoảng thời gian hoặc bộ lọc chưa hợp lệ. Vui lòng dùng UTC.");}
    }
}
