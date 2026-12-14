using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Models.Payments;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff"), Authorize(Roles = "STAFF"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(SqlBookingService bookings, SqlBookingChanges changes, ILogger<BookingsController> logger) : Controller
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    [HttpGet("/Staff/Bookings")]
    public async Task<IActionResult> Index([FromQuery] BookingListQuery query, CancellationToken ct)
    {
        var page = await BookingLists.Read(this, bookings, "STAFF", Actor, query, logger, ct);
        return View("~/Areas/Staff/Views/Bookings/Index.cshtml", page);
    }

    [HttpGet("/Staff/Bookings/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        if (!BookingPaymentsPanel.IsHistoryQuery(Request.Query)) return BadRequest();
        var result = await bookings.Detail("STAFF", Actor, id, ct);
        if (result is null) return NotFound();
        ViewData["BookingActions"] = await changes.Read(new(Actor, "STAFF"), id, ct);
        return View("~/Areas/Staff/Views/Bookings/Detail.cshtml", result);
    }
}
