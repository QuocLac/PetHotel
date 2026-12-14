using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), Route("Admin/Finance")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FinanceController(IAdminFinanceReader reader) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] FinanceFilter filter, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        var page = await reader.Read(actor, filter, ct);
        return page is null ? Forbid() : View(page);
    }
}
