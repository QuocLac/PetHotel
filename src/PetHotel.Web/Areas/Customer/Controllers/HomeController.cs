using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Web.Models.Analytics;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize(Roles = "CUSTOMER")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HomeController(IDashboardReader dashboards, TimeProvider clock) : Controller
{
    [HttpGet("/Customer/Offers")]
    public async Task<IActionResult> Offers(CancellationToken ct, string tab = "available", int page = 1)
    {
        if (!ModelState.IsValid || tab is not ("available" or "reserved" or "used" or "released") || page is < 1 or > 500)
            return BadRequest();
        var model = await dashboards.CustomerVouchers(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), tab, page, ct);
        return model is null ? Forbid() : View("~/Areas/Customer/Views/Home/Offers.cshtml", model);
    }

    // Legacy Home is a read-only rendering endpoint, including HEAD and POST.
    [Route("/Home/Customer/{id?}")]
    public async Task<IActionResult> Customer([FromQuery] DashboardFilter filter, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || filter.Service != "all" || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await dashboards.Customer(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), period, ct);
        return model is null ? Forbid() : View(model);
    }
}
