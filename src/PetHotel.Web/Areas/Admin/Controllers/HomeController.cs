using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Web.Models.Analytics;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HomeController(IDashboardReader dashboards, TimeProvider clock) : Controller
{
    // Legacy Home is a read-only rendering endpoint, including HEAD and POST.
    [Route("/Home/Admin/{id?}")]
    public async Task<IActionResult> Admin([FromQuery] DashboardFilter filter, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await dashboards.Admin(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), period, filter.Service, ct);
        return model is null ? Forbid() : View(model);
    }
}
