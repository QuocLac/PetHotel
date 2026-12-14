using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Catalog;
namespace PetHotel.Web.Controllers;
[AllowAnonymous]
public sealed class RoomCatalogMediaController(ICatalogMediaService media):Controller
{
    [HttpGet("/RoomPhotos/{id:guid}/{variant}")]
    public async Task<IActionResult> Image(Guid id,string variant)
    {if(variant is not("full" or "thumb"))return NotFound();var r=await media.Image(id,variant=="thumb",ct:HttpContext.RequestAborted);Response.Headers.CacheControl="no-store";Response.Headers.XContentTypeOptions="nosniff";return r.Status==200?File(r.Bytes!,"image/jpeg"):StatusCode(r.Status);}
}
