using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Catalog;
namespace PetHotel.Web.Controllers;
[AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PublicPricingController(IPublicRoomCatalogReader catalog):Controller
{
    [HttpGet("/Pricing")]
    public async Task<IActionResult> Index(Guid? typeId,DateOnly? arrivalDate,int page=1)
    {
        if(!ModelState.IsValid||Request.Query.Any(x=>x.Value.Count!=1||x.Key is not("typeId" or "arrivalDate" or "page")))return BadRequest();
        try
        {
            var list=await catalog.List(page:page,ct:HttpContext.RequestAborted);ViewData["Catalog"]=list;ViewData["ArrivalDate"]=arrivalDate;
            var data=typeId is {} id?await catalog.ById(id,arrivalDate,HttpContext.RequestAborted):list.Items.FirstOrDefault() is {} first?await catalog.ById(first.Id,arrivalDate,HttpContext.RequestAborted):null;
            if(typeId is not null&&data is null)return NotFound();return View(data);
        }
        catch(ArgumentException){return BadRequest();}catch(Exception e)when(e is Microsoft.Data.SqlClient.SqlException or IOException or TimeoutException){return StatusCode(503,"Bảng giá tạm thời chưa sẵn sàng. Hãy tải lại.");}
    }
}
