using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Grooming;

namespace PetHotel.Web.Controllers;

[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class GroomingController(SqlGroomingCatalog catalog) : Controller
{
    [HttpGet("/Grooming")]
    public async Task<IActionResult> Public(CancellationToken ct) => View(await catalog.PublicOffers(ct));
}
