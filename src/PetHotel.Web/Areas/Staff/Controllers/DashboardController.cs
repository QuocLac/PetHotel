using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff")]
[Authorize(Roles = "STAFF")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController : Controller
{
    [HttpGet("/Staff/Dashboard")]
    public IActionResult Index()
    {
        return Redirect("/Home/Staff");
    }
}
