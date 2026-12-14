using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Catalog;
namespace PetHotel.Web.Controllers;
[AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PublicCatalogController(IPublicRoomCatalogReader catalog):Controller
{
    [HttpGet("/Rooms")]
    public async Task<IActionResult> Index(string? species,int page=1,int size=20)
    {
        if(!ModelState.IsValid||Request.Query.Any(x=>x.Value.Count!=1||x.Key is not("species" or "page" or "size")))return BadRequest();
        try{return View(await catalog.List(species,page,size,HttpContext.RequestAborted));}catch(ArgumentException){return BadRequest();}catch(Exception e)when(e is Microsoft.Data.SqlClient.SqlException or IOException or TimeoutException){return StatusCode(503,"Danh mục tạm thời chưa sẵn sàng. Hãy tải lại.");}
    }
    [HttpGet("/Rooms/{slug}")]
    public async Task<IActionResult> Detail(string slug,Guid? photo,DateOnly? arrivalDate)
    {
        if(!ModelState.IsValid||Request.Query.Any(x=>x.Value.Count!=1||x.Key is not("photo" or "arrivalDate")))return BadRequest();
        try{var data=await catalog.Detail(slug,arrivalDate,HttpContext.RequestAborted);if(data is null||photo is {} id&&data.Type.Photos.All(x=>x.Id!=id))return NotFound();ViewData["SelectedPhoto"]=photo;return View(data);}catch(Exception e)when(e is Microsoft.Data.SqlClient.SqlException or IOException or TimeoutException){return StatusCode(503,"Không gian lưu trú tạm thời chưa sẵn sàng. Hãy tải lại.");}
    }
}
