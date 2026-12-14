using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Web.Security.Auth;
namespace PetHotel.Web.Areas.Staff.Controllers;
[Area("Staff"),Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class RoomsController(IInventoryOperationsReader inventory):Controller
{
    [HttpGet("/Staff/Rooms")]
    public async Task<IActionResult> Index(Guid? typeId,string? zone,string? status,int page=1,int size=20)
    {
        if(!ModelState.IsValid||Request.Query.Any(x=>x.Value.Count!=1||x.Key is not("typeId" or "zone" or "status" or "page" or "size")))return BadRequest();
        var actor=new InventoryActor(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:Guid.Empty,User.FindFirstValue(SessionSecurity.Stamp)??"","STAFF");
        try{var rows=await inventory.Rooms(actor,typeId,zone,status,page,size,HttpContext.RequestAborted);return rows is null?StatusCode(403):View(rows);}catch(ArgumentException){return BadRequest();}catch(Microsoft.Data.SqlClient.SqlException){return StatusCode(503,"Danh sách phòng tạm thời chưa sẵn sàng.");}
    }
}
