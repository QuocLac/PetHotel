using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Web.Models.Analytics;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff")]
[Authorize(Roles = "STAFF")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HomeController(IDashboardReader dashboards) : Controller
{
    // Legacy Home is a read-only rendering endpoint, including HEAD and POST.
    [Route("/Home/Staff/{id?}")]
    public async Task<IActionResult> Staff(CancellationToken ct = default)
    {
        var model = await dashboards.Staff(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), ct);
        return model is null ? Forbid() : View(model);
    }
}
