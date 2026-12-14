using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("{area:regex(^(Customer|Staff|Admin)$)}/Bookings/{id:guid}/Journey")]
public sealed class StayJourneyController(SqlBookingService bookings) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string area, Guid id, CancellationToken ct)
    {
        var role = area.ToUpperInvariant();
        if (!User.IsInRole(role) || !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return NotFound();
        var journey = await bookings.CareJourney(role, userId, id, ct);
        return journey is null ? NotFound()
            : View("~/Views/Shared/StayCare/Journey.cshtml", new StayJourneyPage(journey, role switch
            {
                "CUSTOMER" => "Customer",
                "STAFF" => "Staff",
                _ => "Admin"
            }));
    }
}
