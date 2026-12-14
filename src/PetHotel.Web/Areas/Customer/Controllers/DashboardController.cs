using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Web.Models.Analytics;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize(Roles = "CUSTOMER")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(TimeProvider clock) : Controller
{
    [HttpGet("/Customer/Dashboard")]
    public IActionResult Index([FromQuery] DashboardFilter filter)
    {
        if (!ModelState.IsValid || filter.Service != "all" || !filter.TryPeriod(clock, out var period)) return BadRequest();
        return Redirect("/Home/Customer" + Request.QueryString);
    }
}
